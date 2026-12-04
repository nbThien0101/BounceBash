namespace BounceBash.Core;

/// <summary>
/// Keys held by one player during one physics tick. Pressed edges are derived
/// by comparing with the previous frame, so a frame is all a remote client or
/// a bot needs to send. GDD v1.0.1 §1.2.1.
/// </summary>
/// <param name="Left">A / ← held.</param>
/// <param name="Right">D / → held.</param>
/// <param name="Jump">Space / W / ↑ held.</param>
/// <param name="Cancel">S / ↓ held.</param>
public readonly record struct InputFrame(bool Left, bool Right, bool Jump, bool Cancel)
{
    /// <summary>No keys held.</summary>
    public static readonly InputFrame None = default;

    /// <summary>Pack into one byte for the network (bit 0 Left, 1 Right, 2 Jump, 3 Cancel).</summary>
    public byte Pack() => (byte)((Left ? 1 : 0) | (Right ? 2 : 0) | (Jump ? 4 : 0) | (Cancel ? 8 : 0));

    /// <summary>Inverse of <see cref="Pack"/>.</summary>
    public static InputFrame Unpack(byte b) => new((b & 1) != 0, (b & 2) != 0, (b & 4) != 0, (b & 8) != 0);
}
