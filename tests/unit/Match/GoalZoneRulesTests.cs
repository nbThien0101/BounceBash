using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Match;

/// <summary>T-GZ-01..03 (GDD v1.0.1 §1.2.3, hold 10 s).</summary>
public class GoalZoneRulesTests
{
    private const float Dt = 1f / 60f;

    private static int Run(GoalZoneRules gz, bool[] inZone, int ticks)
    {
        int w = -1;
        for (int i = 0; i < ticks && w < 0; i++) w = gz.Tick(inZone, Dt);
        return w;
    }

    [Fact]
    public void LonePlayerHoldsTenSeconds_Wins()
    {
        var gz = new GoalZoneRules(2, 10f);

        Assert.Equal(-1, Run(gz, new[] { true, false }, 599));
        Assert.Equal(0, Run(gz, new[] { true, false }, 1));
    }

    [Fact]
    public void TwoPlayersInZone_TimersPause()
    {
        var gz = new GoalZoneRules(2, 10f);
        Run(gz, new[] { true, false }, 300);

        int w = Run(gz, new[] { true, true }, 600);

        Assert.Equal(-1, w);
        Assert.True(gz.Contested);
        Assert.Equal(5f, gz.TimerOf(0), 2);
    }

    [Fact]
    public void LeavingZone_PreservesTimer_AndResumesOnReentry()
    {
        var gz = new GoalZoneRules(2, 10f);
        var events = new System.Collections.Generic.List<CoreEvent>();
        for (int i = 0; i < 300; i++) gz.Tick(new[] { true, false }, Dt, events.Add);
        Assert.Equal(5f, gz.TimerOf(0), 2);
        Assert.Equal(0, gz.HolderIndex);

        for (int i = 0; i < 120; i++) gz.Tick(new[] { false, false }, Dt, events.Add);
        Assert.Equal(5f, gz.TimerOf(0), 2);
        Assert.Equal(-1, gz.HolderIndex);
        Assert.DoesNotContain(events, e => e.Kind == CoreEventKind.GoalReset);

        for (int i = 0; i < 120; i++) gz.Tick(new[] { false, true }, Dt, events.Add);
        Assert.Equal(2f, gz.TimerOf(1), 2);
        Assert.Equal(5f, gz.TimerOf(0), 2);
        Assert.Equal(1, gz.HolderIndex);

        Assert.Equal(-1, Run(gz, new[] { true, false }, 299));
        Assert.Equal(0, Run(gz, new[] { true, false }, 1));
    }
}
