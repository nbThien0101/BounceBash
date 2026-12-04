using System;
using System.Collections.Generic;
using System.Linq;
using BounceBash.Camera;
using BounceBash.Config;
using BounceBash.Core;
using BounceBash.Level;
using BounceBash.Player;
using Godot;

namespace BounceBash.Gameplay;

public class SpawnedWorldItem
{
    public int ItemId { get; set; }
    public Vector2 Position { get; set; }
    public ItemEffectType EffectType { get; set; }
    public int LockedDirection { get; set; } // -1 = Left, +1 = Right (GDD v1.0.1 D-06)
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// Manages Buff (Kinetic Nullifier), Debuff (Direction Lock), and Recovery (+1 HP) items
/// per GDD v1.0.1 Section 1.2.3, D-04, D-06:
/// - Solo mode: No competitive items (Nullifier/Lock) and Recovery cap = 0.
/// - Kinetic Nullifier (D-04): Camera-scoped spawn; spawns inside camera only when NO Nullifier item
///   exists inside the camera AND NO active character (including bot) currently holds Nullifier buff.
/// - Direction Lock (D-06): Picks a random alive opponent and randomly locks Left (-1) or Right (+1).
/// - Recovery Buff: Heals +1 HP immediately (full-HP characters cannot pick it up); global soft cap max(0, N_alive - 1).
/// </summary>
public partial class ItemSystem : Node2D
{
    public event Action<string, Color>? FeedbackEmitted;

    public List<SpawnedWorldItem> WorldItems { get; } = [];

    private Texture2D? _iconKineticNullifier;
    private Texture2D? _iconDirLockLeft;
    private Texture2D? _iconDirLockRight;
    private Texture2D? _iconRecovery;

    private float _nullifierRespawnCooldown;
    private float _lockRespawnCooldown;
    private float _recoveryRespawnCooldown;
    private float _visualClock;
    private int _nextItemId = 1;

    private readonly List<ItemAnchorCandidate> _nullifierAnchors = [];
    private readonly List<ItemAnchorCandidate> _lockAnchors = [];
    private readonly List<ItemAnchorCandidate> _recoveryAnchors = [];
    private readonly Random _rng = new();

    private TuningConfig Tuning => GameSession.Instance.Tuning;

    public override void _Ready()
    {
        _iconKineticNullifier = LoadIcon("res://Assets/Sprites/Icons/icon_kinetic_nullifier.png");
        _iconDirLockLeft = LoadIcon("res://Assets/Sprites/Icons/icon_direction_lock_left.png");
        _iconDirLockRight = LoadIcon("res://Assets/Sprites/Icons/icon_direction_lock_right.png");
        _iconRecovery = LoadIcon("res://Assets/Sprites/Icons/icon_recovery.png");
    }

    private static Texture2D? LoadIcon(string path)
    {
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    public void InitializeItemsFromAnchors(IReadOnlyList<ItemAnchorCandidate> anchors, GameMode mode)
    {
        WorldItems.Clear();
        _nullifierAnchors.Clear();
        _lockAnchors.Clear();
        _recoveryAnchors.Clear();
        _nullifierRespawnCooldown = 0f;
        _lockRespawnCooldown = 0f;
        _recoveryRespawnCooldown = 0f;
        _nextItemId = 1;

        // GDD v1.0.1 1.2.3 & 1.2.5: Solo has no competitive items and Recovery = 0
        if (mode == GameMode.SinglePlayer)
        {
            QueueRedraw();
            return;
        }

        foreach (var anchor in anchors)
        {
            switch (anchor.PreferredType)
            {
                case ItemEffectType.KineticNullifier:
                    _nullifierAnchors.Add(anchor);
                    break;
                case ItemEffectType.DirectionLock:
                    _lockAnchors.Add(anchor);
                    break;
                case ItemEffectType.Recovery:
                    _recoveryAnchors.Add(anchor);
                    break;
            }
        }

        QueueRedraw();
    }

    public void UpdateItems(float dt, IReadOnlyList<PlayerController> players, CameraRig camera, GameMode mode)
    {
        _visualClock += dt;

        if (mode == GameMode.SinglePlayer)
        {
            return;
        }

        float camTop = camera.TopEdgeY + 24f;
        float camBottom = camera.BottomEdgeY - 12f;

        int aliveCount = 0;
        bool anyNullifierActiveOnPlayer = false;
        bool anyLockActiveOnPlayer = false;

        foreach (var p in players)
        {
            if (p.IsEliminated)
            {
                continue;
            }
            aliveCount++;
            if (p.HasKineticNullifier)
            {
                anyNullifierActiveOnPlayer = true;
            }
            if (p.HasDirectionLock)
            {
                anyLockActiveOnPlayer = true;
            }
        }

        // 1. Evaluate pickups for active world items
        foreach (var item in WorldItems)
        {
            if (!item.IsActive)
            {
                continue;
            }

            foreach (var player in players)
            {
                if (player.IsEliminated)
                {
                    continue;
                }

                Vector2 playerCenter = player.GlobalPosition + new Vector2(0f, -12f);
                if (playerCenter.DistanceSquaredTo(item.Position) > 20f * 20f)
                {
                    continue;
                }

                if (item.EffectType == ItemEffectType.Recovery)
                {
                    // GDD v1.0.1 1.2.2: Full-HP character cannot pick up or consume Recovery!
                    if (player.RemainingLives >= Tuning.InitialLives)
                    {
                        continue;
                    }
                    item.IsActive = false;
                    player.RemainingLives = Mathf.Min(Tuning.InitialLives, player.RemainingLives + 1);
                    _recoveryRespawnCooldown = Tuning.RecoveryRespawnDelay;
                    GameSession.Instance.Audio?.PlayItemEffect(ItemEffectType.Recovery);
                    FeedbackEmitted?.Invoke($"{player.PlayerTag} hồi +1 lượt! ({player.RemainingLives}/{Tuning.InitialLives})", new Color("80ed99"));
                    break;
                }

                if (item.EffectType == ItemEffectType.KineticNullifier)
                {
                    item.IsActive = false;
                    player.ActivateKineticNullifier(Tuning.KineticNullifierDuration);
                    _nullifierRespawnCooldown = Tuning.KineticNullifierRespawnDelay;
                    anyNullifierActiveOnPlayer = true;
                    FeedbackEmitted?.Invoke($"{player.PlayerTag} kích hoạt Kinetic Nullifier ({Tuning.KineticNullifierDuration:0}s)!", new Color("5fcde4"));
                    break;
                }

                if (item.EffectType == ItemEffectType.DirectionLock)
                {
                    item.IsActive = false;
                    _lockRespawnCooldown = Tuning.DirectionLockRespawnDelay;
                    anyLockActiveOnPlayer = true;

                    // GDD v1.0.1 D-06: Pick random alive OPPONENT and random Left (-1) or Right (+1)
                    var opponents = players.Where(o => !o.IsEliminated && o != player).ToList();
                    var target = opponents.Count > 0 ? opponents[_rng.Next(opponents.Count)] : player;
                    int randomDir = _rng.Next(2) == 0 ? -1 : 1;
                    target.ApplyDirectionLock(randomDir, Tuning.DirectionLockDuration);
                    string dirVn = randomDir < 0 ? "TRÁI (A)" : "PHẢI (D)";
                    FeedbackEmitted?.Invoke(
                        $"{player.PlayerTag} khóa nhảy {dirVn} của {target.PlayerTag} ({Tuning.DirectionLockDuration:0}s)!",
                        new Color("ff595e"));
                    break;
                }
            }
        }

        // 2. Camera-scoped spawn evaluation (GDD v1.0.1 D-04)
        _nullifierRespawnCooldown = Mathf.Max(0f, _nullifierRespawnCooldown - dt);
        _lockRespawnCooldown = Mathf.Max(0f, _lockRespawnCooldown - dt);
        _recoveryRespawnCooldown = Mathf.Max(0f, _recoveryRespawnCooldown - dt);

        bool nullifierInCamera = WorldItems.Any(i =>
            i.IsActive &&
            i.EffectType == ItemEffectType.KineticNullifier &&
            i.Position.Y >= camTop && i.Position.Y <= camBottom);

        if (!nullifierInCamera && !anyNullifierActiveOnPlayer && _nullifierRespawnCooldown <= 0f)
        {
            TrySpawnInCamera(_nullifierAnchors, ItemEffectType.KineticNullifier, camTop, camBottom);
        }

        // Direction Lock cap = 1 (item + active effect)
        bool anyLockInWorld = WorldItems.Any(i => i.IsActive && i.EffectType == ItemEffectType.DirectionLock);
        if (!anyLockInWorld && !anyLockActiveOnPlayer && _lockRespawnCooldown <= 0f)
        {
            TrySpawnInCamera(_lockAnchors, ItemEffectType.DirectionLock, camTop, camBottom);
        }

        // Recovery cap = max(0, N_alive - 1)
        int recoveryCap = Mathf.Max(0, aliveCount - 1);
        int activeRecoveries = WorldItems.Count(i => i.IsActive && i.EffectType == ItemEffectType.Recovery);
        if (activeRecoveries < recoveryCap && _recoveryRespawnCooldown <= 0f)
        {
            TrySpawnInCamera(_recoveryAnchors, ItemEffectType.Recovery, camTop, camBottom);
        }

        QueueRedraw();
    }

    private void TrySpawnInCamera(List<ItemAnchorCandidate> anchors, ItemEffectType type, float camTop, float camBottom)
    {
        foreach (var anchor in anchors)
        {
            if (anchor.GlobalPos.Y < camTop || anchor.GlobalPos.Y > camBottom)
            {
                continue;
            }
            bool occupied = WorldItems.Any(w => w.IsActive && w.Position.DistanceSquaredTo(anchor.GlobalPos) < 16f);
            if (occupied)
            {
                continue;
            }

            WorldItems.Add(new SpawnedWorldItem
            {
                ItemId = _nextItemId++,
                Position = anchor.GlobalPos,
                EffectType = type,
                LockedDirection = anchor.LockedDirectionVariant < 0 ? -1 : 1,
                IsActive = true
            });
            return;
        }
    }

    public Texture2D? GetDirectionLockIcon(int lockedDirection)
    {
        return lockedDirection < 0 ? _iconDirLockLeft : _iconDirLockRight;
    }

    public Texture2D? GetKineticNullifierIcon() => _iconKineticNullifier;
    public Texture2D? GetRecoveryIcon() => _iconRecovery;

    public override void _Draw()
    {
        float bob = Mathf.Sin(_visualClock * 3.8f) * 2.0f;

        foreach (var item in WorldItems)
        {
            if (!item.IsActive)
            {
                continue;
            }

            Vector2 pos = item.Position + new Vector2(0f, bob);
            Color haloCol = item.EffectType switch
            {
                ItemEffectType.KineticNullifier => new Color(0.37f, 0.80f, 0.89f, 0.25f),
                ItemEffectType.Recovery => new Color(0.50f, 0.93f, 0.60f, 0.25f),
                _ => new Color(0.95f, 0.35f, 0.45f, 0.25f)
            };
            DrawCircle(pos, 13f, haloCol);

            Texture2D? tex = item.EffectType switch
            {
                ItemEffectType.KineticNullifier => _iconKineticNullifier,
                ItemEffectType.Recovery => _iconRecovery,
                _ => GetDirectionLockIcon(item.LockedDirection)
            };

            if (tex != null)
            {
                Rect2 dst = new(pos - new Vector2(11f, 11f), new Vector2(22f, 22f));
                DrawTextureRect(tex, dst, false);
            }
            else
            {
                DrawCircle(pos, 8f, haloCol with { A = 1f });
            }
        }
    }
}
