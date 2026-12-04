using System;

namespace BounceBash.Core;

/// <summary>
/// Cyclic jump charge Min → Max → Min → … with no plateau.
/// GDD v1.0.1 §1.3.2 "Công thức charge":
/// τ = t mod (T_up + T_down); q = τ/T_up (rising) or 1 − (τ − T_up)/T_down (falling);
/// V(t) = V_min + (V_max − V_min)·q.
/// </summary>
public static class ChargeCurve
{
    /// <summary>Normalised charge q ∈ [0, 1] after holding for <paramref name="t"/> seconds.</summary>
    public static float Q(float t, float upTime, float downTime)
    {
        if (upTime <= 0f || downTime <= 0f)
            throw new ArgumentOutOfRangeException(nameof(upTime), "Charge phase durations must be positive.");
        if (t <= 0f) return 0f;

        float period = upTime + downTime;
        float tau = t % period;
        float q = tau <= upTime ? tau / upTime : 1f - (tau - upTime) / downTime;
        return Math.Clamp(q, 0f, 1f);
    }

    /// <summary>True during the rising Min→Max half-cycle for <paramref name="t"/> seconds held.</summary>
    public static bool IsRising(float t, float upTime, float downTime)
    {
        if (upTime <= 0f || downTime <= 0f)
            throw new ArgumentOutOfRangeException(nameof(upTime), "Charge phase durations must be positive.");
        if (t <= 0f) return true;
        float tau = t % (upTime + downTime);
        return tau <= upTime;
    }

    /// <summary>Vertical launch speed V(t) (px/s, positive = upward magnitude).</summary>
    public static float VerticalSpeed(float t, Tuning tuning)
    {
        float q = Q(t, tuning.ChargeUpTime, tuning.ChargeDownTime);
        return tuning.JumpVerticalMin + (tuning.JumpVerticalMax - tuning.JumpVerticalMin) * q;
    }
}
