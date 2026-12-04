using System;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>Per-tick input to <see cref="JumpController"/>.</summary>
/// <param name="Grounded">Character stands on a platform this tick.</param>
/// <param name="JumpHeld">Jump key (Space/W) is held.</param>
/// <param name="CancelPressed">Cancel key (S/↓) was pressed this tick.</param>
/// <param name="HeldDirection">Direction held right now (from <see cref="DirectionResolver"/>): −1, 0, +1.</param>
/// <param name="LockedDirection">Direction forbidden by Direction Lock: −1, +1, or 0 for none.</param>
/// <param name="InertiaVx">Current horizontal velocity, added to the launch (px/s).</param>
public readonly record struct JumpTickInput(
    bool Grounded,
    bool JumpHeld,
    bool CancelPressed,
    int HeldDirection,
    int LockedDirection,
    float InertiaVx);

/// <summary>What happened to the jump this tick.</summary>
public enum JumpEvent
{
    /// <summary>Nothing changed.</summary>
    None,
    /// <summary>Charging started this tick.</summary>
    ChargeStarted,
    /// <summary>Jump launched; see <see cref="JumpTickResult.LaunchVelocity"/>.</summary>
    Launched,
    /// <summary>Charge cancelled (S, no direction, locked direction). Charge reset to 0.</summary>
    Cancelled,
    /// <summary>Charge dropped because the character left the ground.</summary>
    LostGround,
}

/// <summary>Result of one <see cref="JumpController.Tick"/>.</summary>
public readonly record struct JumpTickResult(JumpEvent Event, Vector2 LaunchVelocity, int LaunchDirection);

/// <summary>
/// Charge-and-release jump state machine. GDD v1.0.1 §1.2.1, §1.2.3.
///
/// States and transitions:
/// <code>
/// Idle      --JumpHeld &amp;&amp; Grounded &amp;&amp; recovery done--&gt; Charging
/// Charging  --Cancel pressed--------------------------&gt; Idle (RequireRepress)
/// Charging  --!Grounded------------------------------&gt; Idle (LostGround)
/// Charging  --Jump released, no/locked direction-----&gt; Idle (Cancelled)
/// Charging  --Jump released, valid direction---------&gt; Idle (Launched)
/// any       --ResetForRespawn------------------------&gt; Idle (RequireRepress)
/// RequireRepress clears only once Jump is seen released.
/// </code>
/// Direction is read only at the moment Jump is released.
/// </summary>
public sealed class JumpController
{
    private readonly Tuning _tuning;
    private float _landingRecoveryLeft;

    /// <summary>Create a controller bound to the given tuning.</summary>
    public JumpController(Tuning tuning) => _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));

    /// <summary>True while the jump key is being held to build charge.</summary>
    public bool IsCharging { get; private set; }

    /// <summary>Seconds spent in the current charge.</summary>
    public float ChargeTime { get; private set; }

    /// <summary>True when Jump must be released and pressed again before charging.</summary>
    public bool RequireRepress { get; private set; }

    /// <summary>Normalised charge q of the current charge, 0 when not charging.</summary>
    public float ChargeQ => IsCharging ? ChargeCurve.Q(ChargeTime, _tuning.ChargeUpTime, _tuning.ChargeDownTime) : 0f;

    /// <summary>Call when the character touches down, to start landing recovery.</summary>
    public void NotifyLanded() => _landingRecoveryLeft = _tuning.LandingRecovery;

    /// <summary>Reset after respawn: charge to 0 and Jump must be pressed again.</summary>
    public void ResetForRespawn()
    {
        IsCharging = false;
        ChargeTime = 0f;
        RequireRepress = true;
        _landingRecoveryLeft = 0f;
    }

    /// <summary>Advance one physics tick.</summary>
    public JumpTickResult Tick(in JumpTickInput input, float dt)
    {
        if (_landingRecoveryLeft > 0f) _landingRecoveryLeft = MathF.Max(0f, _landingRecoveryLeft - dt);

        if (RequireRepress)
        {
            if (!input.JumpHeld) RequireRepress = false;
            return default;
        }

        if (!input.Grounded)
        {
            if (!IsCharging) return default;
            IsCharging = false;
            ChargeTime = 0f;
            return new JumpTickResult(JumpEvent.LostGround, default, 0);
        }

        if (!IsCharging)
        {
            if (!input.JumpHeld || _landingRecoveryLeft > 0f) return default;
            IsCharging = true;
            ChargeTime = 0f;
            return new JumpTickResult(JumpEvent.ChargeStarted, default, 0);
        }

        if (input.CancelPressed)
        {
            Cancel(requireRepress: input.JumpHeld);
            return new JumpTickResult(JumpEvent.Cancelled, default, 0);
        }

        if (input.JumpHeld)
        {
            ChargeTime += dt;
            return default;
        }

        // Jump released: read the direction held at this instant.
        int dir = input.HeldDirection;
        if (dir == 0 || dir == input.LockedDirection)
        {
            Cancel(requireRepress: false);
            return new JumpTickResult(JumpEvent.Cancelled, default, 0);
        }

        Vector2 v = LaunchVelocity(dir, ChargeCurve.VerticalSpeed(ChargeTime, _tuning), input.InertiaVx, _tuning);
        IsCharging = false;
        ChargeTime = 0f;
        return new JumpTickResult(JumpEvent.Launched, v, dir);
    }

    /// <summary>
    /// Launch velocity (screen space, Y down). GDD §1.3.1:
    /// v_x = sign(d)·clamp(v_h + sign(d)·v_x,inertia, v_min,dir, v_cap); v_y = −V(t).
    /// </summary>
    public static Vector2 LaunchVelocity(int direction, float verticalSpeed, float inertiaVx, Tuning tuning)
    {
        float s = Math.Sign(direction);
        if (s == 0f) throw new ArgumentException("Launch needs a left or right direction.", nameof(direction));
        float along = tuning.JumpHorizontalSpeed + s * inertiaVx;
        float vx = s * Math.Clamp(along, tuning.JumpHorizontalMinDir, tuning.JumpHorizontalCap);
        return new Vector2(vx, -verticalSpeed);
    }

    private void Cancel(bool requireRepress)
    {
        IsCharging = false;
        ChargeTime = 0f;
        RequireRepress = requireRepress;
    }
}
