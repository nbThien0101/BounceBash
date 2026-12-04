using System;
using System.IO;
using System.Numerics;
using BounceBash.Core;
using Xunit;
using Xunit.Abstractions;

namespace BounceBash.Tests.Integration.Bot;

/// <summary>
/// Integration: NavGraph + BotBrain + Match on the shipped greybox level
/// (assets/data/level_greybox_solo.json, copied next to the test binary).
/// Proves the level is climbable with the real physics and that bots play it.
/// </summary>
public class BotClimbTests
{
    private const float Dt = 1f / 60f;
    private readonly ITestOutputHelper _out;

    /// <summary>xUnit injects the output sink.</summary>
    public BotClimbTests(ITestOutputHelper output) => _out = output;

    private static LevelData Greybox() =>
        LevelData.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "level_greybox_solo.json")));

    [Fact]
    public void NavGraph_GroundConnectsToGoalBlock()
    {
        var level = Greybox();
        var t = Tuning.GddPreset();
        var graph = NavGraph.Build(Terrain.FromLevel(level), t, Dt);
        var m = new Core.Match(level, t, MatchMode.Solo, new[] { new PlayerSlot("P1", true) }, 360f);
        var brain = new BotBrain(graph, m, 0, new Random(1));

        var path = graph.FindPath(0, brain.IsGoalBlock);

        Assert.NotNull(path);
        _out.WriteLine("path: " + string.Join(" -> ", path!));
    }

    [Fact]
    public void BotDrivingSoloPlayer_ReachesPotion()
    {
        var level = Greybox();
        var t = Tuning.GddPreset();
        var m = new Core.Match(level, t, MatchMode.Solo, new[] { new PlayerSlot("BOT", true) }, 360f);
        var brain = new BotBrain(NavGraph.Build(m.Terrain, t, Dt), m, 0, new Random(7));
        var input = new InputFrame[1];

        int ticks = 0;
        for (; ticks < 60 * 180 && !m.IsOver; ticks++)
        {
            input[0] = brain.Think(Dt);
            m.Tick(input, Dt);
        }

        _out.WriteLine($"outcome {m.Outcome} after {ticks / 60f:0.0}s, lives {m.Players[0].Lives.Current}");
        Assert.Equal(OutcomeKind.Win, m.Outcome);
    }

    [Fact]
    public void FourBotsVersus_MatchEndsWithAResult()
    {
        var level = Greybox();
        var t = Tuning.GddPreset();
        var roster = new[] { new PlayerSlot("B1", true), new PlayerSlot("B2", true), new PlayerSlot("B3", true), new PlayerSlot("B4", true) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f);
        var graph = NavGraph.Build(m.Terrain, t, Dt);
        var brains = new BotBrain[4];
        for (int i = 0; i < 4; i++) brains[i] = new BotBrain(graph, m, i, new Random(100 + i));
        var input = new InputFrame[4];

        int ticks = 0;
        for (; ticks < 60 * 300 && !m.IsOver; ticks++)
        {
            for (int i = 0; i < 4; i++) input[i] = brains[i].Think(Dt);
            m.Tick(input, Dt);
        }

        _out.WriteLine($"outcome {m.Outcome} winner {m.WinnerIndex} reason {m.Reason} after {ticks / 60f:0.0}s");
        Assert.True(m.IsOver);
    }

    [Fact]
    public void Bot_CounterWalksToSaveItselfOnSlickPlatform()
    {
        var level = new LevelData
        {
            Id = "slick_save",
            TileSize = 16,
            WidthTiles = 40,
            HeightTiles = 30,
            Spawn = new TilePoint { X = 14, Y = 20 },
            Goal = new TileRect { X = 14, Y = 4, W = 4, H = 2 },
        };
        level.Platforms.Add(new PlatformData { X = 10, Y = 20, W = 10, H = 1, Kind = "S", Surface = SurfaceKind.Slick }); // x=160..320
        level.Platforms.Add(new PlatformData { X = 13, Y = 14, W = 6, H = 1, Kind = "S" });
        level.Validate();

        var t = Tuning.GddPreset();
        var m = new Core.Match(level, t, MatchMode.Solo, new[] { new PlayerSlot("BOT", true) }, 360f);
        var graph = NavGraph.Build(m.Terrain, t, Dt);
        var brain = new BotBrain(graph, m, 0, new Random(1));

        // Bot touches down on Slick ledge (block 0) near right edge moving right at 210 px/s
        m.Players[0].Body.Position = new Vector2(278f, 19.95f * 16f);
        m.Players[0].Body.Velocity = new Vector2(210f, 30f);

        bool brakedLeft = false;
        var inputs = new InputFrame[1];
        for (int i = 0; i < 20; i++)
        {
            inputs[0] = brain.Think(Dt);
            if (inputs[0].Left) brakedLeft = true;
            m.Tick(inputs, Dt);
        }

        Assert.True(brakedLeft);
        Assert.True(m.Players[0].Body.Grounded);
        Assert.Equal(0, m.Players[0].Body.GroundBlock);
    }

    [Fact]
    public void Bot_WalksToCollectItemOnCurrentPlatform()
    {
        var level = new LevelData
        {
            Id = "item_walk",
            TileSize = 16,
            WidthTiles = 40,
            HeightTiles = 30,
            Spawn = new TilePoint { X = 12, Y = 24 },
            Goal = new TileRect { X = 18, Y = 4, W = 4, H = 2 },
        };
        level.Platforms.Add(new PlatformData { X = 4, Y = 24, W = 28, H = 2, Kind = "S" });
        level.Platforms.Add(new PlatformData { X = 16, Y = 18, W = 8, H = 1, Kind = "S" });
        level.ItemAnchors.Add(new ItemAnchorData { X = 18, Y = 22.8f, Effect = ItemEffectType.KineticNullifier });
        level.Validate();

        var t = Tuning.GddPreset() with { NullifierCooldown = 0.01f };
        var roster = new[] { new PlayerSlot("BOT", true), new PlayerSlot("P2", false) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f, seed: 5);
        m.Players[1].Body.Position = new Vector2(18 * 16f, 18 * 16f); // P2 away from item
        var graph = NavGraph.Build(m.Terrain, t, Dt);
        var brain = new BotBrain(graph, m, 0, new Random(1));

        // Settle P1 at x = 10*16 = 160 (over 120 px away from Nullifier at x=288)
        m.Players[0].Body.Position = new Vector2(160f, 24 * 16f);
        var inputs = new InputFrame[2];
        for (int i = 0; i < 140 && !m.Players[0].HasNullifier; i++)
        {
            inputs[0] = brain.Think(Dt);
            m.Tick(inputs, Dt);
        }

        Assert.True(m.Players[0].HasNullifier);
    }

    [Fact]
    public void Bot_SidestepsBodyBlockerOnSamePlatform()
    {
        var level = new LevelData
        {
            Id = "sidestep_walk",
            TileSize = 16,
            WidthTiles = 40,
            HeightTiles = 30,
            Spawn = new TilePoint { X = 20, Y = 24 },
            Goal = new TileRect { X = 18, Y = 14, W = 6, H = 3 },
        };
        level.Platforms.Add(new PlatformData { X = 4, Y = 24, W = 32, H = 2, Kind = "S" });
        // Narrow high goal ledge near left side + alternative ledge on right side reachable by walking right
        level.Platforms.Add(new PlatformData { X = 16, Y = 17, W = 8, H = 1, Kind = "S" });
        level.Validate();

        var t = Tuning.GddPreset();
        var roster = new[] { new PlayerSlot("BOT", true), new PlayerSlot("BLOCKER", false) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f);
        var graph = NavGraph.Build(m.Terrain, t, Dt);
        var brain = new BotBrain(graph, m, 0, new Random(2));

        // Bot starts at center x=320; blocker holds left side right beside bot at x=304 pushing slightly right or idle,
        // blocking left walk toward left-side takeoffs. Bot must sidestep / switch to right-side takeoff and still climb to block 1!
        m.Players[0].Body.Position = new Vector2(320f, 24 * 16f);
        m.Players[1].Body.Position = new Vector2(304f, 24 * 16f);
        var inputs = new InputFrame[2];
        for (int i = 0; i < 60 * 8 && m.Players[0].Body.GroundBlock != 1; i++)
        {
            inputs[0] = brain.Think(Dt);
            // Blocker resists leftward push while staying on the left side of the bot
            inputs[1] = new InputFrame(Left: false, Right: true, Jump: false);
            m.Tick(inputs, Dt);
        }

        Assert.Equal(1, m.Players[0].Body.GroundBlock);
    }

    [Fact]
    public void Bot_ChoosesOpenAlternateRouteWhenPrimaryRouteIsOccupied()
    {
        var level = ModuleCatalog.BuildGreyboxChunk("Forest1");
        var t = Tuning.GddPreset();
        var graph = NavGraph.Build(Terrain.FromLevel(level), t, Dt);

        static int FindBlock(LevelData lvl, string tag)
        {
            for (int i = 0; i < lvl.Platforms.Count; i++)
                if (lvl.Platforms[i].Tag == tag) return i;
            return -1;
        }

        int eIdx = FindBlock(level, "C1_E");
        int aIdx = FindBlock(level, "C1_A");
        int kIdx = FindBlock(level, "C1_K");
        int xIdx = FindBlock(level, "C1_X");
        Assert.True(eIdx >= 0 && aIdx >= 0 && kIdx >= 0 && xIdx >= 0);

        // Case 1: Occupy C1_K -> Bot must reach C1_X without stepping on C1_K
        {
            var m = new Core.Match(level, t, MatchMode.Versus, new[] { new PlayerSlot("BOT", true), new PlayerSlot("RIVAL", false) }, 360f, seed: 3);
            var eBlk = m.Terrain.Blocks[eIdx];
            var kBlk = m.Terrain.Blocks[kIdx];
            m.Players[0].Body.Position = new Vector2((eBlk.Left + eBlk.Right) * 0.5f, eBlk.Top);
            m.Players[1].Body.Position = new Vector2((kBlk.Left + kBlk.Right) * 0.5f, kBlk.Top);
            var brain = new BotBrain(graph, m, 0, new Random(3));
            var inputs = new InputFrame[2];

            // Settle both on their starting ledges and run
            bool touchedOccupied = false;
            for (int i = 0; i < 60 * 15 && m.Players[0].Body.GroundBlock != xIdx; i++)
            {
                if (i >= 10) inputs[0] = brain.Think(Dt);
                m.Tick(inputs, Dt);
                if (m.Players[0].Body.Grounded && m.Players[0].Body.GroundBlock == kIdx)
                    touchedOccupied = true;
            }
            Assert.Equal(xIdx, m.Players[0].Body.GroundBlock);
            Assert.False(touchedOccupied);
        }

        // Case 2: Occupy C1_A -> Bot must switch to alternate open route and reach C1_X without stepping on C1_A
        {
            var m = new Core.Match(level, t, MatchMode.Versus, new[] { new PlayerSlot("BOT", true), new PlayerSlot("RIVAL", false) }, 360f, seed: 3);
            var eBlk = m.Terrain.Blocks[eIdx];
            var aBlk = m.Terrain.Blocks[aIdx];
            m.Players[0].Body.Position = new Vector2((eBlk.Left + eBlk.Right) * 0.5f, eBlk.Top);
            m.Players[1].Body.Position = new Vector2((aBlk.Left + aBlk.Right) * 0.5f, aBlk.Top);
            var brain = new BotBrain(graph, m, 0, new Random(3));
            var inputs = new InputFrame[2];

            bool touchedOccupied = false;
            for (int i = 0; i < 60 * 15 && m.Players[0].Body.GroundBlock != xIdx; i++)
            {
                if (i >= 10) inputs[0] = brain.Think(Dt);
                m.Tick(inputs, Dt);
                if (m.Players[0].Body.Grounded && m.Players[0].Body.GroundBlock == aIdx)
                    touchedOccupied = true;
            }
            Assert.Equal(xIdx, m.Players[0].Body.GroundBlock);
            Assert.False(touchedOccupied);
        }
    }

    [Fact]
    public void Bot_DoesNotFreezeUnderDirectionLockOrBlockedEdges()
    {
        var level = new LevelData
        {
            Id = "dir_lock_no_freeze",
            TileSize = 16,
            WidthTiles = 40,
            HeightTiles = 30,
            Spawn = new TilePoint { X = 20, Y = 24 },
            Goal = new TileRect { X = 16, Y = 11, W = 8, H = 2 },
        };
        level.Platforms.Add(new PlatformData { X = 4, Y = 24, W = 32, H = 2, Kind = "S" }); // block 0
        level.Platforms.Add(new PlatformData { X = 6, Y = 18, W = 8, H = 1, Kind = "S" });  // block 1 (left)
        level.Platforms.Add(new PlatformData { X = 26, Y = 18, W = 8, H = 1, Kind = "S" }); // block 2 (right)
        level.Platforms.Add(new PlatformData { X = 16, Y = 12, W = 8, H = 1, Kind = "S" }); // block 3 (goal)
        level.Validate();

        var t = Tuning.GddPreset();
        var m = new Core.Match(level, t, MatchMode.Versus, new[] { new PlayerSlot("BOT", true), new PlayerSlot("RIVAL", false) }, 360f, seed: 5);
        var graph = NavGraph.Build(m.Terrain, t, Dt);
        var brain = new BotBrain(graph, m, 0, new Random(5));

        var inputs = new InputFrame[2];
        // Settle bot on block 0
        for (int i = 0; i < 10; i++) m.Tick(inputs, Dt);

        // Apply DirectionLock forbidding Left (-1), forcing bot to take right route (block 2) cleanly
        m.Players[0].ApplyDirectionLock(-1, 5f);

        int maxIdleTicks = 0;
        int curIdleTicks = 0;
        Vector2 prevPos = m.Players[0].Body.Position;
        bool reachedUpper = false;

        for (int i = 0; i < 60 * 5; i++)
        {
            inputs[0] = brain.Think(Dt);
            m.Tick(inputs, Dt);

            var body = m.Players[0].Body;
            if (body.Grounded && body.GroundBlock is 1 or 2 or 3)
            {
                reachedUpper = true;
                break;
            }

            bool moved = MathF.Abs(body.Position.X - prevPos.X) > 0.1f || MathF.Abs(body.Position.Y - prevPos.Y) > 0.1f;
            bool charging = body.Jump.IsCharging;
            if (moved || charging) curIdleTicks = 0;
            else if (++curIdleTicks > maxIdleTicks) maxIdleTicks = curIdleTicks;
            prevPos = body.Position;
        }

        Assert.True(reachedUpper, "Bot failed to climb onto upper platform under Direction Lock.");
        Assert.True(maxIdleTicks <= 90, $"Bot froze motionless for {maxIdleTicks / 60f:0.00}s (> 1.5s).");
    }
}
