using System.Numerics;
using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Physics;

public class ImpulseSolverTests
{
    private static readonly Vector2 NormalFrom2To1 = new(-1f, 0f); // body 1 is left of body 2

    [Fact]
    public void HeadOnEqualMassElastic_SwapsVelocities()
    {
        var (v1, v2) = ImpulseSolver.Resolve(new(100, 0), new(-100, 0), NormalFrom2To1, 1, 1, restitution: 1f);

        Assert.Equal(-100f, v1.X, 3);
        Assert.Equal(100f, v2.X, 3);
    }

    [Fact]
    public void MovingIntoStandingPlayer_TransfersMomentum()
    {
        var (v1, v2) = ImpulseSolver.Resolve(new(200, 0), Vector2.Zero, NormalFrom2To1, 1, 1, restitution: 0.88f);

        Assert.True(v2.X > 0f, "standing player is pushed");
        Assert.Equal(200f, v1.X + v2.X, 2); // momentum conserved
    }

    [Fact]
    public void Separating_NoImpulse()
    {
        var (v1, v2) = ImpulseSolver.Resolve(new(-50, 0), new(50, 0), NormalFrom2To1, 1, 1, 0.88f);

        Assert.Equal(-50f, v1.X);
        Assert.Equal(50f, v2.X);
    }

    [Fact]
    public void NullifierHolder_IsNotMovedAndOtherBouncesOff()
    {
        // T-GZ-04: A (body 1) holds Nullifier, B (body 2) runs into A.
        var (vA, vB) = ImpulseSolver.Resolve(Vector2.Zero, new(-100, 0), NormalFrom2To1, 1, 1, 0.88f, nullifier1: true);

        Assert.Equal(Vector2.Zero, vA);
        Assert.Equal(88f, vB.X, 2);
    }
}
