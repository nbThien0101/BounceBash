namespace BounceBash.Core;

/// <summary>
/// Keys held by one player during one physics tick, plus sub-tick key-order hints
/// so same-tick press/release ordering behaves identically offline and over LAN.
/// GDD v1.0.1 §1.2.1 &amp; Change Notes D-08/D-09 (no dedicated cancel key).
/// </summary>
/// <param name="Left">A / ← held at end of tick.</param>
/// <param name="Right">D / → held at end of tick.</param>
/// <param name="Jump">Space / W / ↑ held at end of tick.</param>
/// <param name="SameTickLastPressedDir">−1 Left pressed last this tick, +1 Right pressed last, 0 unspecified.</param>
/// <param name="JumpReleaseCapture">Sub-tick capture when Jump released this tick: 0 evaluate end-of-tick held keys, −1 Left held at Jump release, +1 Right held at Jump release, 2 explicit cancel (directions released before Jump in same tick).</param>
public readonly record struct InputFrame(
    bool Left,
    bool Right,
    bool Jump,
    sbyte SameTickLastPressedDir = 0,
    sbyte JumpReleaseCapture = 0)
{
    /// <summary>No keys held.</summary>
    public static readonly InputFrame None = default;

    /// <summary>Explicit cancel capture sentinel when directions were released prior to Jump in the same tick.</summary>
    public const sbyte CaptureExplicitCancel = 2;

    /// <summary>Pack into one byte for the network (bits 0..2 held keys, 3..4 last dir order, 5..6 release capture).</summary>
    public byte Pack()
    {
        int d = SameTickLastPressedDir < 0 ? 1 : (SameTickLastPressedDir > 0 ? 2 : 0);
        int c = JumpReleaseCapture < 0 ? 1 : (JumpReleaseCapture == 1 ? 2 : (JumpReleaseCapture == CaptureExplicitCancel ? 3 : 0));
        return (byte)((Left ? 1 : 0) | (Right ? 2 : 0) | (Jump ? 4 : 0) | (d << 3) | (c << 5));
    }

    /// <summary>Inverse of <see cref="Pack"/>.</summary>
    public static InputFrame Unpack(byte b)
    {
        sbyte d = ((b >> 3) & 3) switch { 1 => -1, 2 => 1, _ => 0 };
        sbyte c = ((b >> 5) & 3) switch { 1 => -1, 2 => 1, 3 => CaptureExplicitCancel, _ => 0 };
        return new InputFrame((b & 1) != 0, (b & 2) != 0, (b & 4) != 0, d, c);
    }
}
