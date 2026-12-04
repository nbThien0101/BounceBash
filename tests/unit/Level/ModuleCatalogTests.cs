using System;
using System.Collections.Generic;
using System.Linq;
using BounceBash.Core;
using Xunit;
using Xunit.Abstractions;

namespace BounceBash.Tests.Level;

public class ModuleCatalogTests
{
    private const float Dt = 1f / 60f;
    private readonly ITestOutputHelper _out;

    public ModuleCatalogTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData("Forest0")]
    [InlineData("Forest1")]
    [InlineData("Mountain0")]
    [InlineData("Mountain1")]
    [InlineData("Temple0")]
    public void SingleModule_HasCanonicalSectorDimensionsAndFullReachability(string moduleId)
    {
        var level = ModuleCatalog.BuildSingleModule(moduleId);
        Assert.Equal(16, level.TileSize);
        Assert.Equal(40, level.WidthTiles);
        Assert.Equal(80, level.HeightTiles);
        Assert.Equal(640f, level.WidthPx);
        Assert.Equal(1280f, level.HeightPx);

        var t = Tuning.GddPreset();
        var unreachable = LevelValidator.FindUnreachable(level, t);
        if (unreachable.Count > 0)
            _out.WriteLine($"LevelValidator flags ({moduleId}):\n" + string.Join("\n", unreachable));

        var terrain = Terrain.FromLevel(level);
        var graph = NavGraph.Build(terrain, t, Dt);
        var m = new Core.Match(level, t, MatchMode.Solo, new[] { new PlayerSlot("BOT", true) }, 360f);
        var brain = new BotBrain(graph, m, 0, new Random(42));

        // Ground is at block index 2 (after W_L=0, W_R=1)
        var path = graph.FindPath(2, brain.IsGoalBlock);
        if (path is null)
        {
            var reach = graph.ReachableTo(brain.IsGoalBlock);
            for (int i = 0; i < level.Platforms.Count; i++)
            {
                var p = level.Platforms[i];
                if (!terrain.Blocks[i].Standable) continue;
                _out.WriteLine($"  [{i:D2}] {p.Tag} ({p.X},{p.Y} w={p.W}) out=[{string.Join(",", graph.Neighbours(i))}] reachGoal={reach.Contains(i)} goal={brain.IsGoalBlock(i)}");
            }
        }
        _out.WriteLine($"{moduleId} NavGraph path: {(path is null ? "NULL" : string.Join(" -> ", path))}");
        Assert.NotNull(path);
        Assert.Empty(unreachable);
        Assert.DoesNotContain(level.Platforms, p => p.Tag is "X_MID" or "X_L" or "X_R");
        if (moduleId is "Forest0" or "Mountain0" or "Mountain1")
        {
            var exit = Assert.Single(level.Platforms, p => p.Tag == "EXIT");
            Assert.True(exit.X + exit.W * 0.5f < 15f, $"{moduleId} EXIT should be off-center left.");
        }
        else if (moduleId == "Forest1")
        {
            var exit = Assert.Single(level.Platforms, p => p.Tag == "EXIT");
            Assert.True(exit.X + exit.W * 0.5f > 25f, "Forest1 EXIT should be off-center right.");
        }
    }

    [Theory]
    [InlineData(MapCombination.CombinationA)]
    [InlineData(MapCombination.CombinationB)]
    public void FullTower_Has3840Height_AndNavGraphReachesGoalFromGround(MapCombination combo)
    {
        var level = ModuleCatalog.BuildTower(combo, seed: 2026, out var resolved);
        Assert.Equal(combo, resolved);
        Assert.Equal(640f, level.WidthPx);
        Assert.Equal(3840f, level.HeightPx);
        Assert.Equal(3, level.Sectors.Count);
        Assert.DoesNotContain(level.Platforms, p => p.Tag is "X_MID" or "X_L" or "X_R");
        Assert.Null(level.Sectors[0].PreviousTheme);
        Assert.Equal(level.Sectors[1].Theme, level.Sectors[0].NextTheme);
        Assert.Equal(level.Sectors[0].Theme, level.Sectors[1].PreviousTheme);
        Assert.Equal(level.Sectors[2].Theme, level.Sectors[1].NextTheme);
        Assert.Equal(level.Sectors[1].Theme, level.Sectors[2].PreviousTheme);
        Assert.Null(level.Sectors[2].NextTheme);

        var t = Tuning.GddPreset();
        var unreachable = LevelValidator.FindUnreachable(level, t);
        if (unreachable.Count > 0)
            _out.WriteLine($"Unreachable in {combo}:\n" + string.Join("\n", unreachable));
        Assert.Empty(unreachable);

        var terrain = Terrain.FromLevel(level);
        var graph = NavGraph.Build(terrain, t, Dt);
        var m = new Core.Match(level, t, MatchMode.Versus, new[] { new PlayerSlot("P1", true), new PlayerSlot("P2", true) }, 360f);
        var brain = new BotBrain(graph, m, 0, new Random(99));

        var path = graph.FindPath(2, brain.IsGoalBlock);
        _out.WriteLine($"{combo} full path ({path?.Count ?? 0} hops): {(path is null ? "NULL" : string.Join(" -> ", path))}");
        Assert.NotNull(path);

        // Also verify Temple Roof Cap recovery routes (F_L and F_R -> Goal) exist!
        int fL = level.Platforms.FindIndex(p => p.Tag == "F_L");
        int fR = level.Platforms.FindIndex(p => p.Tag == "F_R");
        Assert.True(fL >= 0 && fR >= 0);
        Assert.NotNull(graph.FindPath(fL, brain.IsGoalBlock));
        Assert.NotNull(graph.FindPath(fR, brain.IsGoalBlock));
    }

    [Theory]
    [InlineData("Forest0")]
    [InlineData("Forest1")]
    [InlineData("Mountain0")]
    [InlineData("Mountain1")]
    [InlineData("Temple0")]
    public void BotDrivingSingleModule_PhysicallyClimbsToExitOrGoal(string moduleId)
    {
        var level = ModuleCatalog.BuildSingleModule(moduleId);
        var baseT = Tuning.GddPreset();
        // Zero auto-scroll & zero jitter so the test asserts true physical reachability from Entry floor to Exit/Goal.
        var t = new Tuning
        {
            WalkSpeed = baseT.WalkSpeed, Gravity = baseT.Gravity, MaxFallSpeed = baseT.MaxFallSpeed,
            ChargeUpTime = baseT.ChargeUpTime, ChargeDownTime = baseT.ChargeDownTime,
            JumpVerticalMin = baseT.JumpVerticalMin, JumpVerticalMax = baseT.JumpVerticalMax,
            JumpHorizontalSpeed = baseT.JumpHorizontalSpeed, JumpHorizontalCap = baseT.JumpHorizontalCap,
            JumpHorizontalMinDir = baseT.JumpHorizontalMinDir, RestitutionWall = baseT.RestitutionWall,
            RestitutionCeiling = baseT.RestitutionCeiling, RestitutionPlayer = baseT.RestitutionPlayer,
            GroundDeceleration = baseT.GroundDeceleration, SlickDeceleration = baseT.SlickDeceleration,
            LandingRecovery = baseT.LandingRecovery, FacingEpsilon = baseT.FacingEpsilon,
            MinWallBounce = baseT.MinWallBounce, SoloScrollSpeed = 0f,
            RespawnMargin = baseT.RespawnMargin, RespawnDelay = baseT.RespawnDelay,
            MaxHp = baseT.MaxHp, GhostDuration = baseT.GhostDuration, LghStableTime = baseT.LghStableTime,
            ColliderWidth = baseT.ColliderWidth, ColliderHeight = baseT.ColliderHeight,
            CameraLeaderAnchor = baseT.CameraLeaderAnchor, CameraSmoothing = baseT.CameraSmoothing,
            GoalHoldTime = baseT.GoalHoldTime, StalemateDelay = baseT.StalemateDelay,
            StalemateProtection = baseT.StalemateProtection, SeparationImpulse = baseT.SeparationImpulse,
            StalemateProgressThreshold = baseT.StalemateProgressThreshold,
            NullifierDuration = baseT.NullifierDuration, NullifierCooldown = baseT.NullifierCooldown,
            DirectionLockDuration = baseT.DirectionLockDuration, DirectionLockCooldown = baseT.DirectionLockCooldown,
            RecoveryCooldown = baseT.RecoveryCooldown, CollapseTriggerDelay = baseT.CollapseTriggerDelay,
            CollapseInactiveDuration = baseT.CollapseInactiveDuration, CollapseRestoreWarning = baseT.CollapseRestoreWarning,
            GoalCaptureHeight = baseT.GoalCaptureHeight,
            BotReactionTime = baseT.BotReactionTime, BotChargeJitterTicks = 0, LanPort = baseT.LanPort,
        };
        var m = new Core.Match(level, t, MatchMode.Solo, new[] { new PlayerSlot("BOT", true) }, 360f, seed: 7);
        var graph = NavGraph.Build(m.Terrain, t, Dt);
        var brain = new BotBrain(graph, m, 0, new Random(7));
        var input = new InputFrame[1];

        int ticks = 0;
        for (; ticks < 60 * 120 && !m.IsOver; ticks++)
        {
            input[0] = brain.Think(Dt);
            m.Tick(input, Dt);
        }

        _out.WriteLine($"{moduleId}: outcome={m.Outcome} reason={m.Reason} pos=({m.Players[0].Body.Position.X:0},{m.Players[0].Body.Position.Y:0}) ticks={ticks} ({ticks / 60f:0.0}s) lives={m.Players[0].Lives.Current}");
        Assert.Equal(OutcomeKind.Win, m.Outcome);
        Assert.Equal(OutcomeReason.Potion, m.Reason);
    }

    [Fact]
    public void ForestAndMountain_ComplyWithMapDesignLanguage()
    {
        var t = Tuning.GddPreset();

        var f0 = ModuleCatalog.BuildSingleModule("Forest0");
        var f1 = ModuleCatalog.BuildSingleModule("Forest1");
        var m0 = ModuleCatalog.BuildSingleModule("Mountain0");
        var m1 = ModuleCatalog.BuildSingleModule("Mountain1");

        // Forest: NO SurfaceKind.Slick (L) and NO C ceiling blocks; items strictly on off-route B* branches
        foreach (var forest in new[] { f0, f1 })
        {
            Assert.DoesNotContain(forest.Platforms, p => p.Surface == SurfaceKind.Slick);
            Assert.DoesNotContain(forest.Platforms, p => p.Kind.Equals("C", StringComparison.OrdinalIgnoreCase));
            Assert.NotEmpty(forest.ItemAnchors);
            Assert.All(forest.ItemAnchors, a => Assert.StartsWith("B", a.Tag ?? ""));
        }
        Assert.Contains(f1.Platforms, p => (p.Tag ?? "").StartsWith("P", StringComparison.Ordinal));
        Assert.True(f1.ItemAnchors.Count(a => (a.Tag ?? "").StartsWith("B", StringComparison.Ordinal)) >= 3);

        // Mountain0: >= 20 standable ledges, >= 2 Slick (L), >= 6 RandomPool=true anchors (all RandomPool=true)
        int m0Standable = m0.Platforms.Count(p => !p.Kind.Equals("W", StringComparison.OrdinalIgnoreCase) && !p.Kind.Equals("C", StringComparison.OrdinalIgnoreCase) && !p.Kind.Equals("ground", StringComparison.OrdinalIgnoreCase));
        Assert.True(m0Standable >= 20, $"Expected Mountain0 >= 20 standable ledges, got {m0Standable}");
        Assert.True(m0.Platforms.Count(p => p.Surface == SurfaceKind.Slick) >= 2);
        Assert.True(m0.ItemAnchors.Count >= 6);
        Assert.All(m0.ItemAnchors, a => Assert.True(a.RandomPool));

        // Mountain1: >= 28 standable ledges, narrower S platforms than Mountain0, >= 3 L, >= 2 C, >= 2 interior W, >= 8 RandomPool=true anchors
        int m1Standable = m1.Platforms.Count(p => !p.Kind.Equals("W", StringComparison.OrdinalIgnoreCase) && !p.Kind.Equals("C", StringComparison.OrdinalIgnoreCase) && !p.Kind.Equals("ground", StringComparison.OrdinalIgnoreCase));
        Assert.True(m1Standable >= 28, $"Expected Mountain1 >= 28 standable ledges, got {m1Standable}");
        float m0AvgS = m0.Platforms.Where(p => p.Kind == "S" && p.Tag != "EXIT").Average(p => p.W);
        float m1AvgS = m1.Platforms.Where(p => p.Kind == "S" && p.Tag != "EXIT").Average(p => p.W);
        Assert.True(m1AvgS < m0AvgS, $"Expected Mountain1 avg S width ({m1AvgS:0.00}) < Mountain0 ({m0AvgS:0.00})");
        Assert.True(m1.Platforms.Count(p => p.Surface == SurfaceKind.Slick) >= 3);
        Assert.True(m1.Platforms.Count(p => p.Kind.Equals("C", StringComparison.OrdinalIgnoreCase)) >= 2);
        Assert.True(m1.Platforms.Count(p => p.Kind.Equals("W", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(p.Tag)) >= 2);
        Assert.True(m1.ItemAnchors.Count >= 8);
        Assert.All(m1.ItemAnchors, a => Assert.True(a.RandomPool));

        // CV-05: Every F catcher across all 4 modules has a valid NavGraph path back to Exit
        foreach (var lvl in new[] { f0, f1, m0, m1 })
        {
            var terrain = Terrain.FromLevel(lvl);
            var graph = NavGraph.Build(terrain, t, Dt);
            var m = new Core.Match(lvl, t, MatchMode.Solo, new[] { new PlayerSlot("BOT", true) }, 360f);
            var brain = new BotBrain(graph, m, 0, new Random(1));
            for (int i = 0; i < lvl.Platforms.Count; i++)
            {
                if (!lvl.Platforms[i].Kind.Equals("F", StringComparison.OrdinalIgnoreCase)) continue;
                var fPath = graph.FindPath(i, brain.IsGoalBlock);
                Assert.True(fPath is not null, $"{lvl.Id}: catcher F '{lvl.Platforms[i].Tag}' has no NavGraph recovery path to Exit.");
            }
        }
    }

    [Theory]
    [InlineData("Forest0")]
    [InlineData("Mountain1")]
    [InlineData("Temple0")]
    public void NavGraph_SimulateLanding_MatchesRealClimberExactly(string moduleId)
    {
        var level = ModuleCatalog.BuildSingleModule(moduleId);
        var t = Tuning.GddPreset();
        var terrain = Terrain.FromLevel(level);
        float hw = t.ColliderWidth / 2f;
        int maxTicks = (int)MathF.Round(t.ChargeUpTime / Dt) + 1;
        int settle = (int)MathF.Ceiling(t.LandingRecovery / Dt) + 2;

        for (int from = 0; from < terrain.Blocks.Count; from++)
        {
            Block b = terrain.Blocks[from];
            if (!b.Standable) continue;
            for (float x = b.Left + hw + 1f; x <= b.Right - hw - 1f; x += 24f)
            {
                if (terrain.FirstOverlap(x - hw, b.Top - t.ColliderHeight, x + hw, b.Top) >= 0) continue;
                var feet = new System.Numerics.Vector2(x, b.Top);
                foreach (int dir in new[] { -1, 1 })
                for (int n = 1; n <= maxTicks; n += 4)
                {
                    int fast = NavGraph.SimulateLanding(terrain, t, Dt, feet, dir, n, maxDropPx: 440f);

                    var c = new Climber(t, feet);
                    for (int s = 0; s < settle; s++) c.Step(InputFrame.None, terrain, Dt);
                    int slow = -1;
                    if (c.Grounded)
                    {
                        var hold = new InputFrame(dir < 0, dir > 0, true);
                        for (int k = 0; k < n; k++) c.Step(hold, terrain, Dt);
                        c.Step(hold with { Jump = false }, terrain, Dt);
                        if (!c.Grounded)
                        {
                            float dropLimit = feet.Y + 440f;
                            for (int k = 0; k < 240; k++)
                            {
                                c.Step(InputFrame.None, terrain, Dt);
                                if (c.Grounded && MathF.Abs(c.Velocity.X) < 1f) { slow = c.GroundBlock; break; }
                                if (c.Position.Y > terrain.Height + 64f || c.Position.Y > dropLimit) break;
                            }
                        }
                    }

                    Assert.Equal(slow, fast);
                }
            }
        }
    }
}
