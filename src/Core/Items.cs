using System;
using System.Collections.Generic;
using System.Linq;

namespace BounceBash.Core;

/// <summary>One spawned collectible item in the world.</summary>
public sealed class WorldItem
{
    /// <summary>Unique sequential id for deterministic network sync.</summary>
    public int Id { get; init; }
    /// <summary>Anchor index in <see cref="LevelData.ItemAnchors"/>.</summary>
    public int AnchorIndex { get; init; }
    /// <summary>World center X in px.</summary>
    public float X { get; init; }
    /// <summary>World center Y in px.</summary>
    public float Y { get; init; }
    /// <summary>Effect granted upon pickup.</summary>
    public ItemEffectType Type { get; init; }
    /// <summary>True until collected.</summary>
    public bool Active { get; set; } = true;
}

/// <summary>
/// Deterministic GDD v1.0.1 §1.2.3 &amp; D-04/D-06 item lifecycle &amp; spawn controller:
/// - Solo: no competitive items and Recovery cap = max(0, 1 - 1) = 0.
/// - Kinetic Nullifier (D-04): camera-scoped spawn ONLY when NO Nullifier item exists inside camera
///   AND NO character (incl. bot) currently holds Nullifier buff; offscreen uncollected items do not block new spawns.
/// - Direction Lock (D-06): global cap 1 (active item + active debuff); picks random alive opponent &amp; random L/R.
/// - Recovery Buff: global soft cap max(0, N_alive - 1); full-HP cannot pick up or consume; heals +1 HP immediately.
/// </summary>
public sealed class ItemController
{
    private readonly List<(int Index, ItemAnchorData Data, float X, float Y)> _anchors = new();
    private readonly List<WorldItem> _items = new();
    private readonly Random _rng;
    private readonly Tuning _t;
    private int _nextId = 1;

    private float _nullifierCd;
    private float _lockCd;
    private float _recoveryCd;
    private readonly float[] _anchorCd;

    /// <summary>Create controller for the match.</summary>
    public ItemController(LevelData level, Tuning tuning, Random rng)
    {
        _t = tuning;
        _rng = rng;
        float ts = level.TileSize;
        for (int i = 0; i < level.ItemAnchors.Count; i++)
        {
            var a = level.ItemAnchors[i];
            _anchors.Add((i, a, a.X * ts, a.Y * ts));
        }
        _anchorCd = new float[level.ItemAnchors.Count];
    }

    /// <summary>Currently active items in the world.</summary>
    public IReadOnlyList<WorldItem> ActiveItems => _items;

    /// <summary>Cooldown remaining per type (for diagnostics/tests).</summary>
    public (float Nullifier, float Lock, float Recovery) Cooldowns => (_nullifierCd, _lockCd, _recoveryCd);

    /// <summary>Advance pickup evaluation and camera-scoped spawning for one tick.</summary>
    public void Tick(
        float dt,
        MatchMode mode,
        CameraBand camera,
        IReadOnlyList<MatchPlayer> players,
        Action<CoreEvent> emit)
    {
        if (mode == MatchMode.Solo) return;

        float camTop = camera.Top + 48f;
        float camBot = camera.Bottom - 12f;

        int aliveCount = 0;
        bool anyNullifierActive = false;
        bool anyLockActive = false;
        foreach (var p in players)
        {
            if (p.Status == PlayerStatus.Eliminated) continue;
            aliveCount++;
            if (p.HasNullifier) anyNullifierActive = true;
            if (p.HasDirectionLock) anyLockActive = true;
        }

        EvaluatePickups(players, ref anyNullifierActive, ref anyLockActive, emit);

        _nullifierCd = MathF.Max(0f, _nullifierCd - dt);
        _lockCd = MathF.Max(0f, _lockCd - dt);
        _recoveryCd = MathF.Max(0f, _recoveryCd - dt);
        for (int i = 0; i < _anchorCd.Length; i++)
            _anchorCd[i] = MathF.Max(0f, _anchorCd[i] - dt);

        // Clean inactive entries so ActiveItems list stays compact
        _items.RemoveAll(i => !i.Active);

        // 1. Kinetic Nullifier (D-04: neither item inside camera NOR buff on any active character)
        bool nullifierInCamera = _items.Any(i => i.Active && i.Type == ItemEffectType.KineticNullifier
            && i.Y >= camTop && i.Y <= camBot);
        if (!nullifierInCamera && !anyNullifierActive && _nullifierCd <= 0f)
        {
            TrySpawnInBand(ItemEffectType.KineticNullifier, camTop, camBot, emit);
        }

        // 2. Direction Lock (Global cap = 1 counting reachable item + active effect; offscreen-below items do not starve upper sectors)
        bool lockInPlay = _items.Any(i => i.Active && i.Type == ItemEffectType.DirectionLock && i.Y <= camera.Bottom + 16f);
        if (!lockInPlay && !anyLockActive && _lockCd <= 0f)
        {
            TrySpawnInBand(ItemEffectType.DirectionLock, camTop, camBot, emit);
        }

        // 3. Recovery Buff (R_max = max(0, N_alive - 1); reducing cap never removes already spawned items)
        int recoveryCap = Math.Max(0, aliveCount - 1);
        int activeRecoveries = _items.Count(i => i.Active && i.Type == ItemEffectType.Recovery && i.Y <= camera.Bottom + 16f);
        if (activeRecoveries < recoveryCap && _recoveryCd <= 0f)
        {
            TrySpawnInBand(ItemEffectType.Recovery, camTop, camBot, emit);
        }
    }

    private void EvaluatePickups(
        IReadOnlyList<MatchPlayer> players,
        ref bool anyNullifierActive,
        ref bool anyLockActive,
        Action<CoreEvent> emit)
    {
        const float pickupRadiusSq = 20f * 20f;
        foreach (var item in _items)
        {
            if (!item.Active) continue;

            foreach (var p in players)
            {
                if (p.Status != PlayerStatus.Active) continue;
                float cx = p.Body.Position.X;
                float cy = p.Body.Position.Y - _t.ColliderHeight * 0.5f;
                float dx = cx - item.X;
                float dy = cy - item.Y;
                if (dx * dx + dy * dy > pickupRadiusSq) continue;

                if (item.Type == ItemEffectType.Recovery)
                {
                    if (!p.Lives.TryRecover()) continue; // Full HP: cannot collect or trigger cooldown (GDD §1.2.2)
                    item.Active = false;
                    _recoveryCd = _t.RecoveryCooldown;
                    StartAnchorCooldown(item.AnchorIndex, _t.RecoveryCooldown);
                    emit(new CoreEvent(CoreEventKind.ItemCollected, (sbyte)p.Index, Value: (int)ItemEffectType.Recovery));
                    break;
                }

                if (item.Type == ItemEffectType.KineticNullifier)
                {
                    item.Active = false;
                    p.NullifierLeft = _t.NullifierDuration;
                    _nullifierCd = _t.NullifierCooldown;
                    StartAnchorCooldown(item.AnchorIndex, _t.NullifierCooldown);
                    anyNullifierActive = true;
                    emit(new CoreEvent(CoreEventKind.ItemCollected, (sbyte)p.Index, Value: (int)ItemEffectType.KineticNullifier));
                    break;
                }

                if (item.Type == ItemEffectType.DirectionLock)
                {
                    var opponents = players.Where(o => o.Status != PlayerStatus.Eliminated && o.Index != p.Index).ToList();
                    if (opponents.Count == 0) continue;

                    item.Active = false;
                    _lockCd = _t.DirectionLockCooldown;
                    StartAnchorCooldown(item.AnchorIndex, _t.DirectionLockCooldown);
                    anyLockActive = true;
                    var target = opponents[_rng.Next(opponents.Count)];
                    int dir = _rng.Next(2) == 0 ? -1 : 1;
                    target.ApplyDirectionLock(dir, _t.DirectionLockDuration);
                    emit(new CoreEvent(CoreEventKind.DirectionLocked, (sbyte)p.Index, (sbyte)target.Index, Value: dir));
                    break;
                }
            }
        }
    }

    private void StartAnchorCooldown(int anchorIndex, float typeCooldown)
    {
        if (anchorIndex >= 0 && anchorIndex < _anchorCd.Length)
            _anchorCd[anchorIndex] = MathF.Max(_anchorCd[anchorIndex], MathF.Max(typeCooldown, 0.5f));
    }

    private void TrySpawnInBand(ItemEffectType type, float camTop, float camBot, Action<CoreEvent> emit)
    {
        var eligible = _anchors.Where(a =>
            a.Y >= camTop && a.Y <= camBot
            && (a.Data.Effect == type || a.Data.RandomPool)
            && _anchorCd[a.Index] <= 0f
            && !_items.Any(w => w.Active && w.AnchorIndex == a.Index))
            .ToList();

        if (eligible.Count == 0) return;

        var chosen = eligible.Count == 1 ? eligible[0] : eligible[_rng.Next(eligible.Count)];
        var item = new WorldItem
        {
            Id = _nextId++,
            AnchorIndex = chosen.Index,
            X = chosen.X,
            Y = chosen.Y,
            Type = type,
            Active = true,
        };
        _items.Add(item);
        emit(new CoreEvent(CoreEventKind.ItemSpawned, Value: (int)type));
    }
}
