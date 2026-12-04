using System;

namespace BounceBash.Core;

/// <summary>
/// King-of-the-Hill timer, GDD v1.0.1 §1.2.5 &amp; D-01 (hold 10 s):
/// exactly one living player in the zone → that player's timer counts up;
/// two or more → every timer pauses preserving progress; a player outside → resets to 0.
/// First timer to reach the hold time wins.
/// </summary>
public sealed class GoalZoneRules
{
    private readonly float[] _timers;
    private readonly bool[] _prevInZone;
    private readonly int[] _prevWholeSec;
    private bool _prevContested;
    private int _prevHolder = -1;

    /// <summary>Create for <paramref name="players"/> players.</summary>
    public GoalZoneRules(int players, float holdTime)
    {
        if (players <= 0) throw new ArgumentOutOfRangeException(nameof(players));
        if (holdTime <= 0f) throw new ArgumentOutOfRangeException(nameof(holdTime));
        _timers = new float[players];
        _prevInZone = new bool[players];
        _prevWholeSec = new int[players];
        HoldTime = holdTime;
    }

    /// <summary>Seconds needed to win.</summary>
    public float HoldTime { get; }

    /// <summary>True on ticks where two or more players contest the zone.</summary>
    public bool Contested { get; private set; }

    /// <summary>Index of lone current holder, or −1 when empty/contested.</summary>
    public int HolderIndex { get; private set; } = -1;

    /// <summary>Current timer of a player (s).</summary>
    public float TimerOf(int player) => _timers[player];

    /// <summary>Advance. <paramref name="inZone"/>[i] = player i is alive and inside. Returns the winner or −1.</summary>
    public int Tick(ReadOnlySpan<bool> inZone, float dt, Action<CoreEvent>? emit = null)
    {
        int count = 0, only = -1;
        for (int i = 0; i < _timers.Length; i++)
        {
            if (inZone[i])
            {
                count++;
                only = i;
            }
            else
            {
                if (_prevInZone[i] && _timers[i] > 0.15f)
                    emit?.Invoke(new CoreEvent(CoreEventKind.GoalReset, (sbyte)i));
                _timers[i] = 0f;
                _prevWholeSec[i] = 0;
            }
            _prevInZone[i] = inZone[i];
        }

        Contested = count >= 2;
        HolderIndex = count == 1 ? only : -1;

        if (Contested && !_prevContested)
            emit?.Invoke(new CoreEvent(CoreEventKind.GoalContested, Value: count));
        _prevContested = Contested;

        if (count != 1)
        {
            _prevHolder = -1;
            return -1;
        }

        if (_prevHolder != only)
        {
            _prevHolder = only;
            emit?.Invoke(new CoreEvent(CoreEventKind.GoalEntered, (sbyte)only, Magnitude: _timers[only]));
        }

        _timers[only] += dt;
        int wholeSec = (int)MathF.Floor(_timers[only]);
        if (wholeSec > _prevWholeSec[only] && _timers[only] < HoldTime)
        {
            _prevWholeSec[only] = wholeSec;
            emit?.Invoke(new CoreEvent(CoreEventKind.GoalTick, (sbyte)only, Value: wholeSec));
        }

        return _timers[only] >= HoldTime - 1e-4f ? only : -1;
    }
}
