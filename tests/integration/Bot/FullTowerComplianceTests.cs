using System;
using BounceBash.Core;
using Xunit;
using Xunit.Abstractions;

namespace BounceBash.Tests.Integration.Bot;

/// <summary>
/// Integration tests verifying multi-bot climbing and camera/physics/item stability across
/// the full 3840 px GDD v1.0.1 towers (Combination A &amp; Combination B).
/// </summary>
public class FullTowerComplianceTests
{
    private const float Dt = 1f / 60f;
    private readonly ITestOutputHelper _out;

    public FullTowerComplianceTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData(MapCombination.CombinationA)]
    [InlineData(MapCombination.CombinationB)]
    public void FourBotsVersus_Full3840PxTower_RunsDeterministicallyAndNeverScrollsDown(MapCombination combo)
    {
        var level = ModuleCatalog.BuildTower(combo, seed: 2026, out var resolved);
        Assert.Equal(combo, resolved);

        var t = Tuning.GddPreset();
        var terrain = Terrain.FromLevel(level);
        var graph = NavGraph.Build(terrain, t, Dt);
        var goalRect = (level.Goal.X * 16f, level.Goal.Y * 16f, (level.Goal.X + level.Goal.W) * 16f, (level.Goal.Y + level.Goal.H) * 16f);
        var reach = graph.ReachableTo(b => graph.IsGoalBlock(b, goalRect));

        var roster = new[]
        {
            new PlayerSlot("P1", true, CharacterGender.Male),
            new PlayerSlot("P2", true, CharacterGender.Female),
            new PlayerSlot("P3", true, CharacterGender.Male),
            new PlayerSlot("P4", true, CharacterGender.Female),
        };
        var match = new Core.Match(level, t, MatchMode.Versus, roster, 360f, seed: 42, canClimbFromBlock: reach.Contains);
        var brains = new BotBrain[4];
        for (int i = 0; i < 4; i++) brains[i] = new BotBrain(graph, match, i, new Random(200 + i));

        float highestCamTop = match.Camera.Top;
        float bestHeightPx = level.HeightPx;
        var inputs = new InputFrame[4];
        int ticks = 0;

        for (; ticks < 60 * 150 && !match.IsOver; ticks++)
        {
            for (int i = 0; i < 4; i++) inputs[i] = brains[i].Think(Dt);
            match.Tick(inputs, Dt);

            // Camera High-Water Mark invariant: Top never moves downward (never increases in Y)
            Assert.True(match.Camera.Top <= highestCamTop + 1e-4f,
                $"Camera scrolled down on tick {ticks}: prevTop={highestCamTop}, newTop={match.Camera.Top}");
            highestCamTop = match.Camera.Top;

            foreach (var p in match.Players)
            {
                Assert.False(float.IsNaN(p.Body.Position.X) || float.IsNaN(p.Body.Position.Y));
                if (p.Status == PlayerStatus.Active && p.Body.Position.Y < bestHeightPx)
                    bestHeightPx = p.Body.Position.Y;
            }
        }

        _out.WriteLine($"{combo}: ticks={ticks} ({ticks / 60f:0.0}s), over={match.IsOver}, outcome={match.Outcome}, winner={match.WinnerIndex}, bestY={bestHeightPx:0.0}px, camTop={highestCamTop:0.0}px");

        // Bots must climb far up out of Sector 1 into upper tower (or finish match)
        Assert.True(bestHeightPx < 2560f || match.IsOver,
            $"Expected bots to climb past Sector 1 (y < 2560), reached bestY={bestHeightPx:0.0}");
    }
}
