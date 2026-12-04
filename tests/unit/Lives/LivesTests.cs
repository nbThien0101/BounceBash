using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Lives;

public class LivesTests
{
    [Fact]
    public void LoseAllLives_IsEliminated()
    {
        var lives = new BounceBash.Core.Lives(3);

        lives.LoseOne();
        lives.LoseOne();
        bool eliminated = lives.LoseOne();

        Assert.True(eliminated);
        Assert.Equal(0, lives.Current);
    }

    [Fact]
    public void Recover_AtFullHp_DoesNothing()
    {
        var lives = new BounceBash.Core.Lives(3);

        Assert.False(lives.TryRecover());
        Assert.Equal(3, lives.Current);
    }

    [Fact]
    public void Recover_WhenEliminated_DoesNotRevive()
    {
        var lives = new BounceBash.Core.Lives(1);
        lives.LoseOne();

        Assert.False(lives.TryRecover());
    }
}
