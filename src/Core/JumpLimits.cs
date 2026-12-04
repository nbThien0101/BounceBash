namespace BounceBash.Core;

/// <summary>
/// Reach limits derived from tuning, for map validation (GDD v1.0.1 §1.4.3,
/// "Giới hạn nhảy cho Map Technical Contract").
/// </summary>
public static class JumpLimits
{
    /// <summary>Highest rise of a max-charge jump: V_max² / 2g (px).</summary>
    public static float MaxRise(Tuning t) => t.JumpVerticalMax * t.JumpVerticalMax / (2f * t.Gravity);

    /// <summary>Lowest rise of a min-charge jump: V_min² / 2g (px).</summary>
    public static float MinRise(Tuning t) => t.JumpVerticalMin * t.JumpVerticalMin / (2f * t.Gravity);

    /// <summary>Airtime of a max jump landing at launch height: 2·V_max / g (s).</summary>
    public static float MaxAirtimeLevel(Tuning t) => 2f * t.JumpVerticalMax / t.Gravity;

    /// <summary>Horizontal reach of a max jump landing at launch height, from standstill: v_h · 2V_max / g (px).</summary>
    public static float MaxReachLevel(Tuning t) => t.JumpHorizontalSpeed * MaxAirtimeLevel(t);
}
