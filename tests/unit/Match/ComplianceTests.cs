using System.Linq;
using System.Numerics;
using BounceBash.Core;
using BounceBash.Tests;
using Xunit;

namespace BounceBash.Tests.Match;

public class ComplianceTests
{
    private const float Dt = 1f / 60f;

    [Fact]
    public void SubTickInputOrder_PackAndUnpackPreservesLaunchDirectionAndExplicitCancel()
    {
        var terrain = Terrain.FromLevel(TestLevels.FlatFloor());
        var t = Tuning.GddPreset();

        // Case 1: Hold Right + Jump on floor (y=28*16=448), then on release tick tap Left AFTER holding Right
        var cRaw = new Climber(t, new Vector2(200f, 448f));
        var cWire = new Climber(t, new Vector2(200f, 448f));
        for (int i = 0; i < 6; i++)
        {
            var hold = new InputFrame(false, true, true);
            cRaw.Step(hold, terrain, Dt);
            cWire.Step(InputFrame.Unpack(hold.Pack()), terrain, Dt);
        }

        var releaseLeft = new InputFrame(Left: true, Right: true, Jump: false, SameTickLastPressedDir: -1, JumpReleaseCapture: -1);
        cRaw.Step(releaseLeft, terrain, Dt);
        cWire.Step(InputFrame.Unpack(releaseLeft.Pack()), terrain, Dt);

        Assert.False(cRaw.Grounded);
        Assert.True(cRaw.Velocity.X < 0f);
        Assert.Equal(cRaw.Velocity, cWire.Velocity);

        // Case 2: Locked/canceled release packed with CaptureExplicitCancel (= 2) cancels jump identically over LAN
        var cCancel = new Climber(t, new Vector2(200f, 448f)) { LockedDirection = 1 };
        for (int i = 0; i < 6; i++)
            cCancel.Step(InputFrame.Unpack(new InputFrame(true, false, true).Pack()), terrain, Dt);
        var lockedRelease = new InputFrame(Left: false, Right: true, Jump: false, SameTickLastPressedDir: 1, JumpReleaseCapture: InputFrame.CaptureExplicitCancel);
        cCancel.Step(InputFrame.Unpack(lockedRelease.Pack()), terrain, Dt);

        Assert.True(cCancel.Grounded);
        Assert.Equal(0f, cCancel.Jump.ChargeQ);
    }

    [Fact]
    public void AntiStalemate_RequiresGroundedOpposingInputLowProgress_RespectsNullifier()
    {
        // Use 8px tile grid so a 3-tile (24 px < 2*14 px) deadlock corridor [16..40] pins both colliders overlapping
        var level = new LevelData
        {
            Id = "stalemate_pocket",
            TileSize = 8,
            WidthTiles = 80,
            HeightTiles = 60,
            Spawn = new TilePoint { X = 10, Y = 56 },
            Goal = new TileRect { X = 30, Y = 4, W = 8, H = 4 },
        };
        level.Platforms.Add(new PlatformData { X = 0, Y = 56, W = 80, H = 4, Kind = "ground" });
        level.Platforms.Add(new PlatformData { X = 0, Y = 0, W = 2, H = 56, Kind = "W", Respawn = false });  // left wall X=0..16
        level.Platforms.Add(new PlatformData { X = 5, Y = 50, W = 2, H = 6, Kind = "W", Respawn = false });  // right pocket wall X=40..56
        level.Validate();

        var t = Tuning.GddPreset() with
        {
            StalemateDelay = 0.15f,
            SeparationImpulse = 260f,
            StalemateProtection = 0.2f,
        };
        var roster = new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f);

        // Floor Y = 56 * 8 = 448; pocket X=[16..40] -> valid centers [23..33], separation 10px < 14px collider width
        m.Players[0].Body.Position = new Vector2(23f, 448f);
        m.Players[1].Body.Position = new Vector2(33f, 448f);

        // Passive (no opposing input) overlap -> never triggers StalemateTriggered
        var idle = new[] { InputFrame.None, InputFrame.None };
        for (int i = 0; i < 30; i++) m.Tick(idle, Dt);
        Assert.DoesNotContain(m.EventsThisTick, e => e.Kind == CoreEventKind.StalemateTriggered);

        // P1 holds Nullifier, both grounded opposing push inside 24px pocket -> StalemateTriggered fires, P2 knocked away, P1 stays immune!
        m.Players[0].Body.Position = new Vector2(23f, 448f);
        m.Players[1].Body.Position = new Vector2(33f, 448f);
        m.Players[0].NullifierLeft = 3f;
        bool triggered = false;
        var push = new[] { new InputFrame(false, true, false), new InputFrame(true, false, false) };
        for (int i = 0; i < 40; i++)
        {
            m.Tick(push, Dt);
            if (m.EventsThisTick.Any(e => e.Kind == CoreEventKind.StalemateTriggered))
            {
                triggered = true;
                Assert.True(System.MathF.Abs(m.Players[1].Body.Velocity.X) > 200f); // P2 receives SeparationImpulse (260 px/s)
                Assert.True(System.MathF.Abs(m.Players[0].Body.Velocity.X) <= t.WalkSpeed + 1f); // P1 Nullifier stays immune!
                break;
            }
        }
        Assert.True(triggered);
    }

    [Fact]
    public void GhostEndOverlapDefer_DelaysCollisionUntilPlayersSeparate()
    {
        var level = TestLevels.FlatFloor();
        var t = Tuning.GddPreset() with { GhostDuration = 0.1f };
        var roster = new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f);

        // Respawn P1 (starts Ghost) overlapped with P2 right beside them (floor y=448)
        m.Players[0].Body.Respawn(new Vector2(200f, 448f));
        m.Players[1].Body.Position = new Vector2(202f, 448f);
        var idle = new[] { InputFrame.None, InputFrame.None };

        bool ghostEnded = false;
        for (int i = 0; i < 15; i++)
        {
            m.Tick(idle, Dt);
            if (m.EventsThisTick.Any(e => e.Kind == CoreEventKind.GhostEnded && e.PlayerIndex == 0))
                ghostEnded = true;
            // While still overlapping across ghost expiration, no PlayerCollided impulse occurs
            Assert.DoesNotContain(m.EventsThisTick, e => e.Kind == CoreEventKind.PlayerCollided);
        }
        Assert.True(ghostEnded);
        Assert.False(m.Players[0].Body.IsGhost);

        // Once P2 moves clear of overlap, subsequent approach DOES trigger normal collision
        m.Players[1].Body.Position = new Vector2(250f, 448f);
        m.Tick(idle, Dt);
        m.Players[1].Body.Position = new Vector2(206f, 448f);
        m.Players[1].Body.Velocity = new Vector2(-200f, 0f);
        m.Tick(idle, Dt);
        Assert.Contains(m.EventsThisTick, e => e.Kind == CoreEventKind.PlayerCollided);
    }

    [Fact]
    public void ClientDisconnectEliminatesPlayer_AndSameTickFallCausesDraw()
    {
        var level = TestLevels.FlatFloor();
        var t = Tuning.GddPreset();
        var roster = new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false) };

        // Disconnect case
        var mDisc = new Core.Match(level, t, MatchMode.Versus, roster, 360f);
        mDisc.Eliminate(1);
        Assert.Equal(OutcomeKind.Win, mDisc.Outcome);
        Assert.Equal(0, mDisc.WinnerIndex);
        Assert.Equal(OutcomeReason.LastStanding, mDisc.Reason);

        // Same-tick mutual elimination -> Draw
        var mDraw = new Core.Match(level, t with { MaxHp = 1 }, MatchMode.Versus, roster, 360f);
        mDraw.Players[0].Body.Respawn(new Vector2(180f, mDraw.Camera.Bottom + 50f));
        mDraw.Players[1].Body.Respawn(new Vector2(220f, mDraw.Camera.Bottom + 50f));
        mDraw.Tick(new[] { InputFrame.None, InputFrame.None }, Dt);

        Assert.Equal(OutcomeKind.Draw, mDraw.Outcome);
        Assert.Equal(-1, mDraw.WinnerIndex);
        Assert.Equal(OutcomeReason.AllEliminated, mDraw.Reason);
    }

    [Fact]
    public void NavGraphReachableTo_ExcludesDeadEndLedgeFromRespawn()
    {
        var level = new LevelData
        {
            Id = "deadend_test",
            TileSize = 16,
            WidthTiles = 40,
            HeightTiles = 40,
            Spawn = new TilePoint { X = 10, Y = 36 },
            Goal = new TileRect { X = 8, Y = 22, W = 6, H = 3 },
        };
        level.Platforms.Add(new PlatformData { X = 2, Y = 36, W = 16, H = 2, Kind = "S", Tag = "main_floor" }); // block 0
        level.Platforms.Add(new PlatformData { X = 6, Y = 25, W = 10, H = 1, Kind = "S", Tag = "goal_ledge" }); // block 1
        // Dead-end block inside a walled box with no ceiling clearance or high ceiling roof preventing reaching goal
        level.Platforms.Add(new PlatformData { X = 28, Y = 34, W = 6, H = 1, Kind = "S", Tag = "dead_end" });   // block 2
        level.Platforms.Add(new PlatformData { X = 26, Y = 29, W = 10, H = 2, Kind = "C", Tag = "seal" });      // block 3 blocks upward jump out of dead_end
        level.Validate();

        var t = Tuning.GddPreset();
        var terrain = Terrain.FromLevel(level);
        var graph = NavGraph.Build(terrain, t, Dt);
        var goal = (level.Goal.X * 16f, level.Goal.Y * 16f, (level.Goal.X + level.Goal.W) * 16f, (level.Goal.Y + level.Goal.H) * 16f);
        var reach = graph.ReachableTo(b => graph.IsGoalBlock(b, goal));

        Assert.Contains(1, reach);
        Assert.DoesNotContain(2, reach); // sealed under C roof -> cannot reach Goal!

        var m = new Core.Match(level, t, MatchMode.Versus,
            new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false) },
            360f, canClimbFromBlock: reach.Contains);
        m.Tick(new[] { InputFrame.None, InputFrame.None }, Dt);

        var plan = m.LatestRespawnPlanOf(0);
        Assert.NotNull(plan);
        Assert.DoesNotContain(plan!.Ordered, c => c.BlockIndex == 2);
    }

    [Fact]
    public void SnapshotAndCoreEvents_SerializeAndDeserializeWithoutLoss()
    {
        var level = TestLevels.FlatFloor();
        var t = Tuning.GddPreset();
        var m = new Core.Match(level, t, MatchMode.Versus,
            new[] { new PlayerSlot("P1", false, CharacterGender.Male), new PlayerSlot("P2", true, CharacterGender.Female) },
            360f);
        m.Players[0].NullifierLeft = 2.5f;
        m.Players[1].ApplyDirectionLock(-1, 4.2f);
        m.Tick(new[] { new InputFrame(false, true, true), InputFrame.None }, Dt);

        var snap = m.Capture();
        var copy = MatchSnapshot.Deserialize(snap.Serialize());
        Assert.Equal(snap.Tick, copy.Tick);
        Assert.Equal(snap.GoalHolder, copy.GoalHolder);
        Assert.Equal(snap.CurrentSector, copy.CurrentSector);
        Assert.Equal(snap.Players[0].NullifierLeft, copy.Players[0].NullifierLeft, 1e-4f);
        Assert.True(copy.Players[0].NullifierLeft > 2.45f);
        Assert.Equal(-1, copy.Players[1].LockedDirection);
        Assert.Equal(CharacterGender.Female, copy.Players[1].Gender);
        Assert.True(copy.Players[0].ChargeRising);

        var evs = new[]
        {
            new CoreEvent(CoreEventKind.DirectionLocked, 0, 1, Value: -1, Magnitude: 1.5f),
            new CoreEvent(CoreEventKind.TrapWarn, 0, Value: 7),
        };
        var evCopy = MatchSnapshot.DeserializeEvents(MatchSnapshot.SerializeEvents(evs, tick: 42), out int batchTick);
        Assert.Equal(42, batchTick);
        Assert.Equal(2, evCopy.Length);
        Assert.Equal(evs[0], evCopy[0]);
        Assert.Equal(evs[1], evCopy[1]);
    }

    [Fact]
    public void BotDifficulty_ScalesReactionTimeAndChargeJitterMonotonically()
    {
        var level = ModuleCatalog.BuildTower(MapCombination.CombinationA, 42, out _);
        var terrain = Terrain.FromLevel(level);
        var t = Tuning.GddPreset();
        var graph = NavGraph.Build(terrain, t, Dt);
        var match = new Core.Match(level, t, MatchMode.Versus,
            new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", true) }, 360f);

        var easy = new BotBrain(graph, match, 1, new System.Random(1), BotDifficulty.Easy);
        var medium = new BotBrain(graph, match, 1, new System.Random(1), BotDifficulty.Medium);
        var hard = new BotBrain(graph, match, 1, new System.Random(1), BotDifficulty.Hard);

        Assert.True(easy.EffectiveReactionTime > medium.EffectiveReactionTime);
        Assert.True(medium.EffectiveReactionTime > hard.EffectiveReactionTime);
        Assert.True(easy.EffectiveChargeJitterTicks > medium.EffectiveChargeJitterTicks);
        Assert.Equal(0, hard.EffectiveChargeJitterTicks);
    }
}
