using System;
using System.Collections.Generic;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>Runtime state of one collapsing platform trap T (GDD v1.0.1 §1.2.3 &amp; §1.3.2).</summary>
public sealed class TrapTracker
{
    /// <summary>Block index inside <see cref="Terrain"/>.</summary>
    public int BlockIndex { get; }
    /// <summary>Current trap lifecycle state.</summary>
    public TrapState State { get; private set; } = TrapState.Ready;
    /// <summary>Seconds left in current timed state.</summary>
    public float Timer { get; private set; }

    /// <summary>Create tracker for a trap block.</summary>
    public TrapTracker(int blockIndex) => BlockIndex = blockIndex;

    /// <summary>True when the platform provides solid support.</summary>
    public bool IsSolid => State is TrapState.Ready or TrapState.Triggered;

    /// <summary>Advance one physics tick, updating terrain solidity and emitting semantic audio cues.</summary>
    public void Tick(float dt, Terrain terrain, Tuning tuning, IReadOnlyList<MatchPlayer> players, Action<CoreEvent> emit)
    {
        switch (State)
        {
            case TrapState.Ready:
                terrain.SetSolid(BlockIndex, true);
                foreach (var p in players)
                {
                    if (p.Status == PlayerStatus.Active && p.Body.Grounded && p.Body.GroundBlock == BlockIndex)
                    {
                        State = TrapState.Triggered;
                        Timer = tuning.CollapseTriggerDelay;
                        emit(new CoreEvent(CoreEventKind.TrapWarn, (sbyte)p.Index, Value: BlockIndex));
                        break;
                    }
                }
                break;

            case TrapState.Triggered:
                terrain.SetSolid(BlockIndex, true);
                Timer -= dt;
                if (Timer <= 0f)
                {
                    State = TrapState.Collapsed;
                    Timer = tuning.CollapseInactiveDuration;
                    terrain.SetSolid(BlockIndex, false);
                    emit(new CoreEvent(CoreEventKind.TrapCollapsed, Value: BlockIndex));
                }
                break;

            case TrapState.Collapsed:
                terrain.SetSolid(BlockIndex, false);
                Timer -= dt;
                if (Timer <= 0f)
                {
                    State = TrapState.Restoring;
                    Timer = tuning.CollapseRestoreWarning;
                }
                break;

            case TrapState.Restoring:
                terrain.SetSolid(BlockIndex, false);
                Timer -= dt;
                if (Timer <= 0f && !AnyPlayerOverlapping(terrain.Blocks[BlockIndex], players))
                {
                    State = TrapState.Ready;
                    Timer = 0f;
                    terrain.SetSolid(BlockIndex, true);
                    emit(new CoreEvent(CoreEventKind.TrapRestored, Value: BlockIndex));
                }
                break;
        }
    }

    private static bool AnyPlayerOverlapping(in Block block, IReadOnlyList<MatchPlayer> players)
    {
        foreach (var p in players)
        {
            if (p.Status != PlayerStatus.Active) continue;
            var b = p.Body;
            if (block.Overlaps(b.LeftX - 1f, b.TopY - 1f, b.RightX + 1f, b.Position.Y + 1f))
                return true;
        }
        return false;
    }
}
