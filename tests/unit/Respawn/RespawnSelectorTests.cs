using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Respawn;

/// <summary>Covers T-EL-01, 02, 04 and T-RS-02 (Y down: smaller = higher).</summary>
public class RespawnSelectorTests
{
    private const float Margin = 48f;
    private const float Body = 26f;
    private static readonly CameraBand Frame = new(Top: 600f, Bottom: 960f);

    private static readonly RespawnCandidate Low = new(100, 900);
    private static readonly RespawnCandidate Mid = new(200, 800);
    private static readonly RespawnCandidate High = new(300, 700);

    [Fact]
    public void SelfFall_RespawnsAtHighestPointNotAboveLastGround()
    {
        // T-EL-01: last ground at Y=800 is inside the frame.
        var plan = RespawnSelector.Select(new[] { Low, Mid, High }, lghY: 800f, Frame, Margin, Body);

        Assert.Equal(RespawnCase.SelfFall, plan.Case);
        Assert.Equal(Mid, plan.Main);
        Assert.DoesNotContain(High, plan.Ordered);
    }

    [Fact]
    public void LeftBehind_RespawnsAtLowestPointInFrame()
    {
        // T-EL-02: last ground at Y=1100 is below the frame.
        var plan = RespawnSelector.Select(new[] { High, Low, Mid }, lghY: 1100f, Frame, Margin, Body);

        Assert.Equal(RespawnCase.LeftBehind, plan.Case);
        Assert.Equal(Low, plan.Main);
        Assert.Equal(new[] { Low, Mid, High }, plan.Ordered);
    }

    [Fact]
    public void LastGroundCollapsed_UsesNextPointNotAboveIt()
    {
        // T-EL-04
        var collapsed = Mid with { Stable = false };

        var plan = RespawnSelector.Select(new[] { Low, collapsed, High }, lghY: 800f, Frame, Margin, Body);

        Assert.Equal(Low, plan.Main);
    }

    [Fact]
    public void NoValidPoint_IsPending()
    {
        // T-RS-02: only point sits inside the bottom margin.
        var tooLow = new RespawnCandidate(100, Frame.Bottom - Margin + 1);

        var plan = RespawnSelector.Select(new[] { tooLow }, lghY: 900f, Frame, Margin, Body);

        Assert.Equal(RespawnCase.Pending, plan.Case);
        Assert.Null(plan.Main);
    }

    [Fact]
    public void LeaderLimit_ExcludesPointsAboveLeader()
    {
        var plan = RespawnSelector.Select(new[] { Low, Mid, High }, lghY: 1100f, Frame, Margin, Body, leaderY: 750f);

        Assert.DoesNotContain(High, plan.Ordered);
    }

    [Fact]
    public void BlockedPoint_IsSkipped()
    {
        var plan = RespawnSelector.Select(new[] { Low, Mid }, lghY: 1100f, Frame, Margin, Body, isBlocked: c => c == Low);

        Assert.Equal(Mid, plan.Main);
    }
}
