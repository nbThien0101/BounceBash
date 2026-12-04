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
    public void LeavingZone_ResetsTimer()
    {
        var gz = new GoalZoneRules(2, 10f);
        Run(gz, new[] { true, false }, 300);

        Run(gz, new[] { false, false }, 1);

        Assert.Equal(0f, gz.TimerOf(0));
    }
}
