using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Jump;

/// <summary>Covers T-IN-01..03 and T-DL-05/06 from design/gdd/bounce-bash-v1.0.1-changes.md.</summary>
public class JumpControllerTests
{
    private const float Dt = 1f / 60f;
    private readonly Tuning _tuning = Tuning.GddPreset();

    private static JumpTickInput Hold(int dir = 0, int locked = 0) =>
        new(Grounded: true, JumpHeld: true, HeldDirection: dir, LockedDirection: locked, InertiaVx: 0f);

    private static JumpTickInput Release(int dir, int locked = 0, sbyte releaseOverride = 0) =>
        new(Grounded: true, JumpHeld: false, HeldDirection: dir, LockedDirection: locked, InertiaVx: 0f, ReleaseDirOverride: releaseOverride);

    private JumpController Charging(int ticks = 10)
    {
        var jc = new JumpController(_tuning);
        for (int i = 0; i < ticks; i++) jc.Tick(Hold(), Dt);
        return jc;
    }

    [Fact]
    public void ReleaseWhileHoldingD_LaunchesRightAndUp()
    {
        var jc = Charging();

        var r = jc.Tick(Release(dir: 1), Dt);

        Assert.Equal(JumpEvent.Launched, r.Event);
        Assert.True(r.LaunchVelocity.X > 0f);
        Assert.True(r.LaunchVelocity.Y < 0f);
    }

    [Fact]
    public void ReleaseAfterLettingGoOfD_CancelsJump()
    {
        // T-IN-01: direction was held earlier but released before Jump.
        var jc = Charging();
        jc.Tick(Hold(dir: 1), Dt);

        var r = jc.Tick(Release(dir: 0), Dt);

        Assert.Equal(JumpEvent.Cancelled, r.Event);
        Assert.False(jc.IsCharging);
        Assert.Equal(0f, jc.ChargeTime);
    }

    [Fact]
    public void ReleaseAfterDirectionReleasedSameTick_CancelsWithoutLaunching()
    {
        // D-08/D-09: No dedicated S/Down cancel key; releasing direction before Jump in same tick cancels.
        var jc = Charging();

        var r = jc.Tick(Release(dir: 1, releaseOverride: InputFrame.CaptureExplicitCancel), Dt);

        Assert.Equal(JumpEvent.Cancelled, r.Event);
        Assert.False(jc.IsCharging);
        Assert.False(jc.RequireRepress);
        Assert.Equal(0f, jc.ChargeTime);
    }

    [Fact]
    public void AfterCancel_PressJumpAgain_ChargesFromMin()
    {
        var jc = Charging();
        jc.Tick(Release(dir: 0), Dt);

        var r = jc.Tick(Hold(), Dt);

        Assert.Equal(JumpEvent.ChargeStarted, r.Event);
        Assert.Equal(0f, jc.ChargeQ);
    }

    [Fact]
    public void ReleaseTowardLockedDirection_CancelsJump()
    {
        // T-DL-05: Lock Left, release while holding A.
        var jc = Charging();

        var r = jc.Tick(Release(dir: -1, locked: -1), Dt);

        Assert.Equal(JumpEvent.Cancelled, r.Event);
    }

    [Fact]
    public void LockAppliedMidCharge_ChargingContinues()
    {
        // T-DL-06
        var jc = Charging(5);
        float before = jc.ChargeTime;

        jc.Tick(Hold(dir: 1, locked: 1), Dt);

        Assert.True(jc.IsCharging);
        Assert.True(jc.ChargeTime > before);
    }

    [Fact]
    public void LeavingGroundWhileCharging_DropsCharge()
    {
        var jc = Charging();

        var r = jc.Tick(Hold() with { Grounded = false }, Dt);

        Assert.Equal(JumpEvent.LostGround, r.Event);
        Assert.False(jc.IsCharging);
    }

    [Fact]
    public void ResetForRespawn_HoldingJump_DoesNotCharge()
    {
        var jc = Charging();

        jc.ResetForRespawn();
        var r = jc.Tick(Hold(), Dt);

        Assert.Equal(JumpEvent.None, r.Event);
        Assert.False(jc.IsCharging);
    }

    [Fact]
    public void LandingRecovery_BlocksChargeUntilElapsed()
    {
        var jc = new JumpController(_tuning);
        jc.NotifyLanded();

        var blocked = jc.Tick(Hold(), Dt);
        for (int i = 0; i < 5; i++) jc.Tick(Hold(), Dt);

        Assert.Equal(JumpEvent.None, blocked.Event);
        Assert.True(jc.IsCharging);
    }

    [Fact]
    public void LaunchVelocity_InertiaAgainstDirection_NeverReversesDirection()
    {
        var v = JumpController.LaunchVelocity(direction: 1, verticalSpeed: 300f, inertiaVx: -1000f, _tuning);

        Assert.Equal(_tuning.JumpHorizontalMinDir, v.X, 3);
    }

    [Fact]
    public void LaunchVelocity_InertiaWithDirection_ClampedToCap()
    {
        var v = JumpController.LaunchVelocity(direction: -1, verticalSpeed: 300f, inertiaVx: -1000f, _tuning);

        Assert.Equal(-_tuning.JumpHorizontalCap, v.X, 3);
    }
}
