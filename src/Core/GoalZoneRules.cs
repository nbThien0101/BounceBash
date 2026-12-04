using System;

namespace BounceBash.Core;

/// <summary>
/// King-of-the-Hill timer, GDD v1.0.1 §1.2.3 (hold 10 s):
/// exactly one living player in the zone → that player's timer counts up;
/// two or more → every timer pauses; a player outside the zone → timer resets to 0.
/// First timer to reach the hold time wins.
/// </summary>
public sealed class GoalZoneRules
{
    private readonly float[] _timers;

    /// <summary>Create for <paramref name="players"/> players.</summary>
    public GoalZoneRules(int players, float holdTime)
    {
        if (players <= 0) throw new ArgumentOutOfRangeException(nameof(players));
        if (holdTime <= 0f) throw new ArgumentOutOfRangeException(nameof(holdTime));
        _timers = new float[players];
        HoldTime = holdTime;
    }

    /// <summary>Seconds needed to win.</summary>
    public float HoldTime { get; }

    /// <summary>True on ticks where two or more players contest the zone.</summary>
    public bool Contested { get; private set; }

    /// <summary>Current timer of a player (s).</summary>
    public float TimerOf(int player) => _timers[player];

    /// <summary>Advance. <paramref name="inZone"/>[i] = player i is alive and inside. Returns the winner or −1.</summary>
    public int Tick(ReadOnlySpan<bool> inZone, float dt)
    {
        int count = 0, only = -1;
        for (int i = 0; i < _timers.Length; i++)
        {
            if (inZone[i]) { count++; only = i; }
            else _timers[i] = 0f;
        }
        Contested = count >= 2;
        if (count != 1) return -1;
        _timers[only] += dt;
        return _timers[only] >= HoldTime - 1e-4f ? only : -1;
    }
}
