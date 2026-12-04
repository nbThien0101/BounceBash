using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Jump;

public class DirectionResolverTests
{
    [Fact]
    public void HoldAThenPressD_BothHeld_RightWins()
    {
        var r = new DirectionResolver();
        r.Update(leftHeld: true, rightHeld: false, leftPressed: true, rightPressed: false);

        int dir = r.Update(leftHeld: true, rightHeld: true, leftPressed: false, rightPressed: true);

        Assert.Equal(1, dir);
    }

    [Fact]
    public void ReleaseLatestKey_OtherStillHeld_FallsBackToOther()
    {
        var r = new DirectionResolver();
        r.Update(true, false, true, false);
        r.Update(true, true, false, true);

        int dir = r.Update(leftHeld: true, rightHeld: false, leftPressed: false, rightPressed: false);

        Assert.Equal(-1, dir);
    }

    [Fact]
    public void BothPressedSameTick_NoPriorOrder_ReturnsNone()
    {
        var r = new DirectionResolver();

        int dir = r.Update(true, true, true, true);

        Assert.Equal(0, dir);
    }

    [Fact]
    public void NothingHeld_ReturnsNone()
    {
        var r = new DirectionResolver();
        r.Update(true, false, true, false);

        int dir = r.Update(false, false, false, false);

        Assert.Equal(0, dir);
    }
}
