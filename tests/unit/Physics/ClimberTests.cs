using System;
using System.Numerics;
using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Physics;

/// <summary>Climber body rules: GDD v1.0.1 §1.2.1, §1.3.1.</summary>
public class ClimberTests
{
    private static readonly Tuning T = TestLevels.Tuning();
    private const float Dt = TestLevels.Dt;

    private static Climber Settled(Terrain terrain, float x)
    {
        var c = new Climber(T, new Vector2(x, TestLevels.FloorY));
        for (int i = 0; i < 6; i++) c.Step(InputFrame.None, terrain, Dt);
        return c;
    }

    [Fact]
    public void StandingOnFloor_BecomesGroundedOnFloorBlock()
    {
        var terrain = TestLevels.TowerTerrain();

        var c = Settled(terrain, 300f);

        Assert.True(c.Grounded);
        Assert.Equal(0, c.GroundBlock);
        Assert.Equal(TestLevels.FloorY, c.Position.Y);
    }

    [Fact]
    public void FullChargeJump_PeakMatchesMaxRiseFormula()
    {
        var terrain = TestLevels.TowerTerrain();
        var c = Settled(terrain, 300f);
        var hold = new InputFrame(false, true, true);
        int full = (int)MathF.Round(T.ChargeUpTime / Dt) + 1;

        for (int i = 0; i < full; i++) c.Step(hold, terrain, Dt);
        c.Step(hold with { Jump = false }, terrain, Dt);
        float peak = c.Position.Y;
        for (int i = 0; i < 120 && !c.Grounded; i++) { c.Step(InputFrame.None, terrain, Dt); peak = MathF.Min(peak, c.Position.Y); }

        float rise = TestLevels.FloorY - peak;
        Assert.InRange(rise, JumpLimits.MaxRise(T) - 12f, JumpLimits.MaxRise(T) + 2f);
    }

    [Fact]
    public void ReleaseWithoutDirection_CancelsAndStaysGrounded()
    {
        var terrain = TestLevels.TowerTerrain();
        var c = Settled(terrain, 300f);

        for (int i = 0; i < 10; i++) c.Step(new InputFrame(false, false, true), terrain, Dt);
        c.Step(InputFrame.None, terrain, Dt);

        Assert.True(c.Grounded);
        Assert.False(c.Jump.IsCharging);
    }

    [Fact]
    public void AirborneIntoWall_BouncesBackWithRestitution()
    {
        var terrain = TestLevels.TowerTerrain();
        var c = new Climber(T, new Vector2(20f, 700f)) { Velocity = new Vector2(-200f, 0f) };

        c.Step(InputFrame.None, terrain, Dt); // wall right edge at x = 16

        Assert.True(c.Velocity.X > 0f);
        Assert.Equal(MathF.Max(200f * T.RestitutionWall, T.MinWallBounce), c.Velocity.X, 3);
        Assert.Equal(16f + T.ColliderWidth / 2f, c.Position.X, 3);
    }

    [Fact]
    public void WalkingIntoWall_StopsWithoutBounce()
    {
        var terrain = TestLevels.TowerTerrain();
        var c = Settled(terrain, 16f + T.ColliderWidth / 2f + 1f);

        for (int i = 0; i < 5; i++) c.Step(new InputFrame(true, false, false), terrain, Dt);

        Assert.True(c.Grounded);
        Assert.Equal(0f, c.Velocity.X);
        Assert.Equal(16f + T.ColliderWidth / 2f, c.Position.X, 3);
    }

    [Fact]
    public void RisingIntoLedgeUnderside_ReversesWithCeilingRestitution()
    {
        var terrain = TestLevels.TowerTerrain(); // ledge bottom at Y = 53*16 = 848
        var c = new Climber(T, new Vector2(200f, 848f + T.ColliderHeight + 2f)) { Velocity = new Vector2(0f, -400f) };

        c.Step(InputFrame.None, terrain, Dt);

        Assert.True(c.Velocity.Y > 0f);
        Assert.Equal(848f + T.ColliderHeight, c.Position.Y, 3);
    }

    [Fact]
    public void InputFrame_PackRoundTrips()
    {
        var f = new InputFrame(true, false, true, SameTickLastPressedDir: -1, JumpReleaseCapture: 1);
        var explicitCancel = new InputFrame(false, false, false, SameTickLastPressedDir: 1, JumpReleaseCapture: InputFrame.CaptureExplicitCancel);

        Assert.Equal(f, InputFrame.Unpack(f.Pack()));
        Assert.Equal(explicitCancel, InputFrame.Unpack(explicitCancel.Pack()));
        Assert.Equal(0, InputFrame.None.Pack());
    }

    [Fact]
    public void LandingOnNormalPlatform_StopsHorizontalInertiaImmediately()
    {
        var terrain = new Terrain(new[] { new Block(0f, 300f, 640f, 332f, SurfaceKind.Normal, true) }, 640f, 360f);
        var c = new Climber(T, new Vector2(200f, 299f)) { Velocity = new Vector2(210f, 120f) };

        c.Step(InputFrame.None, terrain, Dt);

        Assert.True(c.Grounded);
        Assert.Equal(0f, c.Velocity.X);
        float landX = c.Position.X;
        for (int i = 0; i < 5; i++) c.Step(InputFrame.None, terrain, Dt);
        Assert.Equal(landX, c.Position.X);
    }

    [Fact]
    public void LandingOnSlickPlatform_PreservesHorizontalSlideInertia()
    {
        var terrain = new Terrain(new[] { new Block(0f, 300f, 640f, 332f, SurfaceKind.Slick, true) }, 640f, 360f);
        var c = new Climber(T, new Vector2(200f, 299f)) { Velocity = new Vector2(210f, 120f) };

        c.Step(InputFrame.None, terrain, Dt);

        Assert.True(c.Grounded);
        Assert.Equal(SurfaceKind.Slick, c.Surface);
        Assert.True(c.Velocity.X > 150f);
        float prevVx = c.Velocity.X;
        c.Step(InputFrame.None, terrain, Dt);
        Assert.Equal(MathF.Max(0f, prevVx - T.SlickDeceleration * Dt), c.Velocity.X, 3);
    }
}
