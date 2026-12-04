using System;
using System.IO;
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
}
