namespace BounceBash.Core;

/// <summary>
/// Resolves A/D into a single horizontal direction using "Last Input Wins":
/// the most recently pressed key that is still held wins; releasing it falls
/// back to the other key if still held. GDD v1.0.1 §1.2.1.
/// Both keys pressed in the same tick with no prior order resolves to 0
/// (no direction), so an ambiguous release cancels instead of guessing.
/// </summary>
public sealed class DirectionResolver
{
    private int _last;

    /// <summary>Direction after the last update: −1 left, +1 right, 0 none.</summary>
    public int Current { get; private set; }

    /// <summary>Feed this tick's key state and return the resolved direction.</summary>
    public int Update(bool leftHeld, bool rightHeld, bool leftPressed, bool rightPressed)
    {
        if (leftPressed && !rightPressed) _last = -1;
        else if (rightPressed && !leftPressed) _last = 1;
        else if (leftPressed && rightPressed) _last = 0;

        if (leftHeld && rightHeld) Current = _last;
        else if (leftHeld) { _last = -1; Current = -1; }
        else if (rightHeld) { _last = 1; Current = 1; }
        else { _last = 0; Current = 0; }

        return Current;
    }
}
