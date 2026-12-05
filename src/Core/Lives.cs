using System;

namespace BounceBash.Core;

/// <summary>
/// Remaining lives (HP). GDD v1.0.1 §1.2.2: start at max, lose one when falling
/// off the camera bottom, eliminated at 0. Recovery heals 1 and never overheals.
/// </summary>
public sealed class Lives
{
    /// <summary>Create with full lives.</summary>
    public Lives(int max)
    {
        if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max));
        Max = max;
        Current = max;
    }

    /// <summary>Maximum lives.</summary>
    public int Max { get; }

    /// <summary>Lives left.</summary>
    public int Current { get; private set; }

    /// <summary>True when no lives remain.</summary>
    public bool IsEliminated => Current <= 0;

    /// <summary>Lose one life. Returns true if the character is now eliminated.</summary>
    public bool LoseOne()
    {
        if (Current > 0) Current--;
        return IsEliminated;
    }

    internal void GrantThemeLife() => Current++;

    /// <summary>Recovery Buff: +1 if missing a life and not eliminated. Returns true if healed.</summary>
    public bool TryRecover()
    {
        if (IsEliminated || Current >= Max) return false;
        Current++;
        return true;
    }
}
