using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BounceBash.Core;
using BounceBash.Tests;
using Xunit;

namespace BounceBash.Tests.Match;

public class ItemsTests
{
    private const float Dt = 1f / 60f;

    private static LevelData ArenaWithAnchors(params ItemAnchorData[] anchors)
    {
        var level = TestLevels.FlatFloor(heightTiles: 30);
        // Elevate floor so items inside camera band (top ~120..480) have clear anchors
        level.Platforms.Clear();
        level.Platforms.Add(new PlatformData { X = 1, Y = 26, W = 38, H = 2, Kind = "S", Tag = "floor" });
        level.Platforms.Add(new PlatformData { X = 1, Y = 18, W = 38, H = 1, Kind = "S", Tag = "mid" });
        level.Platforms.Add(new PlatformData { X = 0, Y = 0, W = 1, H = 30, Kind = "W" });
        level.Platforms.Add(new PlatformData { X = 39, Y = 0, W = 1, H = 30, Kind = "W" });
        level.Spawn = new TilePoint { X = 10, Y = 26 };
        level.Goal = new TileRect { X = 18, Y = 2, W = 4, H = 2 };
        level.ItemAnchors.AddRange(anchors);
        level.Validate();
        return level;
    }

    [Fact]
    public void Solo_NeverSpawnsCompetitiveOrRecoveryItems()
    {
        var level = ArenaWithAnchors(
            new ItemAnchorData { X = 15, Y = 24, Effect = ItemEffectType.KineticNullifier },
            new ItemAnchorData { X = 20, Y = 24, Effect = ItemEffectType.DirectionLock },
            new ItemAnchorData { X = 25, Y = 24, Effect = ItemEffectType.Recovery });

        var m = new Core.Match(level, Tuning.GddPreset(), MatchMode.Solo, new[] { new PlayerSlot("P1", false) }, 360f, seed: 11);
        var inputs = new[] { InputFrame.None };
        for (int i = 0; i < 120; i++) m.Tick(inputs, Dt);

        Assert.Empty(m.Items.ActiveItems);
    }

    [Fact]
    public void Nullifier_D04_RespectsCameraBoundsAndActiveHolderAcrossAllFourCases()
    {
        // Floor is at y=416 (tile 26), cam bottom at y=480, cam top at y=120.
        // In-camera anchor at y=24*16=384, offscreen-above anchor at y=4*16=64.
        var level = ArenaWithAnchors(
            new ItemAnchorData { X = 15, Y = 24, Effect = ItemEffectType.KineticNullifier },
            new ItemAnchorData { X = 20, Y = 4, Effect = ItemEffectType.KineticNullifier });

        var t = Tuning.GddPreset() with { NullifierCooldown = 0.05f, NullifierDuration = 2f };
        var roster = new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f, seed: 5);
        var inputs = new[] { InputFrame.None, InputFrame.None };

        // Case 0: Initial spawn in camera (anchor 0)
        m.Tick(inputs, Dt);
        var spawned = Assert.Single(m.Items.ActiveItems, i => i.Type == ItemEffectType.KineticNullifier);
        Assert.Equal(24 * 16f, spawned.Y);

        // Case 3: Item exists inside camera & no active holder -> cannot spawn a 2nd item
        level.ItemAnchors.Add(new ItemAnchorData { X = 22, Y = 24, Effect = ItemEffectType.KineticNullifier });
        var m2 = new Core.Match(level, t, MatchMode.Versus, roster, 360f, seed: 5);
        m2.Tick(inputs, Dt);
        for (int i = 0; i < 20; i++) m2.Tick(inputs, Dt);
        Assert.Single(m2.Items.ActiveItems, i => i.Type == ItemEffectType.KineticNullifier);

        // Case 1 & 2: P1 picks up Nullifier -> P1 holds buff (in cam) AND even if P2 leads high so offscreen, active buff blocks new spawn
        var pickupX = spawned.X;
        m.Players[0].Body.Respawn(new Vector2(pickupX, spawned.Y + t.ColliderHeight * 0.5f));
        m.Tick(inputs, Dt);
        Assert.True(m.Players[0].HasNullifier);
        Assert.Empty(m.Items.ActiveItems);

        for (int i = 0; i < 10; i++) m.Tick(inputs, Dt);
        Assert.Empty(m.Items.ActiveItems); // Case 1: holder active in camera blocks spawn

        // Case 2: P2 climbs high while P1 still holds active buff -> active buff still blocks Nullifier spawn even offscreen
        m.Players[1].Body.Position = new Vector2(300f, 18 * 16f);
        for (int i = 0; i < 10; i++) m.Tick(inputs, Dt);
        Assert.Empty(m.Items.ActiveItems);

        // Case 4: Uncollected Nullifier item left offscreen below camera & no active holder -> new Nullifier CAN spawn in camera
        var lvlClimb = TestLevels.FlatFloor(heightTiles: 60);
        lvlClimb.Platforms.Add(new PlatformData { X = 1, Y = 30, W = 38, H = 1, Kind = "S" });
        lvlClimb.ItemAnchors.Add(new ItemAnchorData { X = 15, Y = 56, Effect = ItemEffectType.KineticNullifier }); // y=896 in cam1
        lvlClimb.ItemAnchors.Add(new ItemAnchorData { X = 15, Y = 26, Effect = ItemEffectType.KineticNullifier }); // y=416 (above cam1!)
        var mCase4 = new Core.Match(lvlClimb, t, MatchMode.Versus, roster, 360f, seed: 7);
        mCase4.Tick(inputs, Dt);
        Assert.Single(mCase4.Items.ActiveItems);
        Assert.Equal(56 * 16f, mCase4.Items.ActiveItems[0].Y); // spawned inside cam1

        // Move leader way up to y=30*16=480 and advance camera until cam.Bottom < 896 (so y=896 is offscreen below!)
        for (int s = 0; s < 180; s++)
        {
            mCase4.Players[0].Body.Position = new Vector2(240f, 30 * 16f);
            mCase4.Players[1].Body.Position = new Vector2(360f, 30 * 16f);
            mCase4.Tick(inputs, Dt);
            if (mCase4.Camera.Bottom < 880f && mCase4.Items.ActiveItems.Any(i => i.Y == 26 * 16f))
                break;
        }

        // Case 4 verified: offscreen item at y=896 stayed uncollected, yet new Nullifier at y=416 STILL spawned!
        Assert.Contains(mCase4.Items.ActiveItems, i => i.Y == 56 * 16f);
        Assert.Contains(mCase4.Items.ActiveItems, i => i.Y == 26 * 16f);
    }

    [Fact]
    public void DirectionLock_HitsRandomAliveOpponent_PreventsSpawnWhileActive_AndPersistsOnRespawn()
    {
        var level = ArenaWithAnchors(new ItemAnchorData { X = 8, Y = 25, Effect = ItemEffectType.DirectionLock });
        var t = Tuning.GddPreset() with { DirectionLockCooldown = 0.05f, DirectionLockDuration = 5f, NullifierDuration = 5f };
        var roster = new[]
        {
            new PlayerSlot("P1", false),
            new PlayerSlot("P2", false),
            new PlayerSlot("P3", false),
        };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f, seed: 17);
        m.Eliminate(2); // P3 is eliminated; only P2 is an eligible opponent for P1

        var inputs = new[] { InputFrame.None, InputFrame.None, InputFrame.None };
        m.Tick(inputs, Dt);
        var lockItem = Assert.Single(m.Items.ActiveItems, i => i.Type == ItemEffectType.DirectionLock);

        // Give P2 Nullifier too to test Nullifier reset on falloff vs DirectionLock preservation
        m.Players[1].NullifierLeft = 4f;

        // P1 picks up Direction Lock -> must hit alive opponent P2 (never self P1, never eliminated P3)
        m.Players[0].Body.Respawn(new Vector2(lockItem.X, lockItem.Y + t.ColliderHeight * 0.5f));
        m.Tick(inputs, Dt);

        Assert.False(m.Players[0].HasDirectionLock);
        Assert.False(m.Players[2].HasDirectionLock);
        Assert.True(m.Players[1].HasDirectionLock);
        Assert.Contains(m.Players[1].LockedDirection, new[] { -1, 1 });
        Assert.Contains(m.EventsThisTick, e => e.Kind == CoreEventKind.DirectionLocked && e.PlayerIndex == 0 && e.TargetIndex == 1);

        // Global cap 1: no new DirectionLock spawns while P2 is debuffed
        for (int i = 0; i < 20; i++) m.Tick(inputs, Dt);
        Assert.Empty(m.Items.ActiveItems);

        // While Direction Lock is active, holding Jump + LockedDirection still builds charge,
        // and releasing Jump toward LockedDirection cancels the jump cleanly instead of launching/flipping (D-06/D-09).
        int lockedDir = m.Players[1].LockedDirection;
        var badHold = new InputFrame(lockedDir < 0, lockedDir > 0, true);
        var holdP2 = new InputFrame[3];
        for (int i = 0; i < 6; i++) { holdP2[1] = badHold; m.Tick(holdP2, Dt); }
        Assert.True(m.Players[1].Body.Jump.ChargeQ > 0f);
        holdP2[1] = badHold with { Jump = false };
        m.Tick(holdP2, Dt);
        Assert.True(m.Players[1].Body.Grounded); // never launched in forbidden direction!
        Assert.Equal(0f, m.Players[1].Body.Jump.ChargeQ); // charge cancelled cleanly

        // P2 falls off camera bottom -> respawns immediately -> Nullifier is CLEARED (§1.2.3), DirectionLock PERSISTS (D-06)!
        m.Players[1].Body.Respawn(new Vector2(300f, m.Camera.Bottom + 50f));
        m.Tick(inputs, Dt);
        Assert.Equal(PlayerStatus.Active, m.Players[1].Status);
        Assert.Equal(0f, m.Players[1].NullifierLeft);
        Assert.True(m.Players[1].HasDirectionLock);
        Assert.Equal(lockedDir, m.Players[1].LockedDirection);
    }

    [Fact]
    public void RecoveryBuff_EnforcesAliveMinusOneCap_BlocksFullHp_AndPreservesAntiElevator()
    {
        var level = ArenaWithAnchors(
            new ItemAnchorData { X = 10, Y = 25, Effect = ItemEffectType.Recovery },
            new ItemAnchorData { X = 18, Y = 25, Effect = ItemEffectType.Recovery },
            new ItemAnchorData { X = 26, Y = 25, Effect = ItemEffectType.Recovery });

        var t = Tuning.GddPreset() with { RecoveryCooldown = 0.01f };
        var roster = new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false), new PlayerSlot("P3", false) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f, seed: 9);
        var inputs = new[] { InputFrame.None, InputFrame.None, InputFrame.None };

        for (int i = 0; i < 10; i++) m.Tick(inputs, Dt);

        // Cap = max(0, 3 - 1) = 2 even though 3 anchors exist!
        Assert.Equal(2, m.Items.ActiveItems.Count(i => i.Type == ItemEffectType.Recovery));

        // Full HP (3/3) cannot consume Recovery
        var rec = m.Items.ActiveItems[0];
        m.Players[0].Body.Respawn(new Vector2(rec.X, rec.Y + t.ColliderHeight * 0.5f));
        m.Tick(inputs, Dt);
        Assert.Equal(3, m.Players[0].Lives.Current);
        Assert.Contains(m.Items.ActiveItems, i => i.Id == rec.Id && i.Active);

        // Set P1 on high mid platform (y=18*16=288) so LGH records 288, then take 1 HP damage and confirm anti-elevator with Recovery
        m.Players[0].Body.Respawn(new Vector2(200f, 18 * 16f));
        m.Tick(inputs, Dt);
        Assert.Equal(18 * 16f, m.Players[0].Body.LastGroundedY);

        // P1 falls off -> respawns at floor (below or equal LGH) with 2/3 HP, then moves over Recovery item and heals back to 3/3
        m.Players[0].Body.Respawn(new Vector2(200f, m.Camera.Bottom + 50f));
        m.Tick(inputs, Dt);
        Assert.Equal(2, m.Players[0].Lives.Current);
        Assert.True(m.Players[0].Body.Position.Y >= m.Players[0].Body.LastGroundedY); // anti-elevator

        m.Players[0].Body.Respawn(new Vector2(rec.X, rec.Y + t.ColliderHeight * 0.5f));
        m.Tick(inputs, Dt);
        Assert.Equal(3, m.Players[0].Lives.Current);
        Assert.DoesNotContain(m.Items.ActiveItems, i => i.Id == rec.Id);
        Assert.True(m.Players[0].Body.Position.Y >= m.Players[0].Body.LastGroundedY); // never granted height elevation!

        // Eliminate P3 -> alive becomes 2 -> cap = 1. Existing spawned items stay, but consuming one leaves 1 and prevents a 2nd from respawning!
        m.Eliminate(2);
        Assert.Equal(2, m.Items.ActiveItems.Count(i => i.Type == ItemEffectType.Recovery));
        m.Players[0].Lives.LoseOne(); // 2/3 HP so P1 can consume one Recovery
        var rec2 = m.Items.ActiveItems.First(i => i.Type == ItemEffectType.Recovery);
        m.Players[0].Body.Position = new Vector2(rec2.X, rec2.Y + t.ColliderHeight * 0.5f);
        for (int i = 0; i < 15; i++) m.Tick(inputs, Dt);
        Assert.Equal(3, m.Players[0].Lives.Current);
        Assert.Single(m.Items.ActiveItems, i => i.Type == ItemEffectType.Recovery);
    }

    [Fact]
    public void OffscreenBelowCamera_UncollectedLockAndRecovery_DoNotStarveUpperSectors()
    {
        var level = TestLevels.FlatFloor(heightTiles: 60);
        level.Platforms.Add(new PlatformData { X = 1, Y = 30, W = 38, H = 1, Kind = "S" });
        // Lower-sector anchors at y=55*16=880 (inside initial cam 600..960), upper-sector anchors at y=26*16=416
        level.ItemAnchors.Add(new ItemAnchorData { X = 12, Y = 55, Effect = ItemEffectType.DirectionLock });
        level.ItemAnchors.Add(new ItemAnchorData { X = 22, Y = 55, Effect = ItemEffectType.Recovery });
        level.ItemAnchors.Add(new ItemAnchorData { X = 12, Y = 26, Effect = ItemEffectType.DirectionLock });
        level.ItemAnchors.Add(new ItemAnchorData { X = 22, Y = 26, Effect = ItemEffectType.Recovery });

        var t = Tuning.GddPreset() with { DirectionLockCooldown = 0.01f, RecoveryCooldown = 0.01f };
        var roster = new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f, seed: 3);
        var inputs = new[] { InputFrame.None, InputFrame.None };

        m.Tick(inputs, Dt);
        Assert.Contains(m.Items.ActiveItems, i => i.Type == ItemEffectType.DirectionLock && i.Y == 55 * 16f);
        Assert.Contains(m.Items.ActiveItems, i => i.Type == ItemEffectType.Recovery && i.Y == 55 * 16f);

        // Climb to y=30*16=480 so camera rises past the lower anchors (cam.Bottom + 16 < 880)
        for (int s = 0; s < 180; s++)
        {
            m.Players[0].Body.Position = new Vector2(240f, 30 * 16f);
            m.Players[1].Body.Position = new Vector2(360f, 30 * 16f);
            m.Tick(inputs, Dt);
            if (m.Camera.Bottom < 850f
                && m.Items.ActiveItems.Any(i => i.Type == ItemEffectType.DirectionLock && i.Y == 26 * 16f)
                && m.Items.ActiveItems.Any(i => i.Type == ItemEffectType.Recovery && i.Y == 26 * 16f))
                break;
        }

        // Old uncollected items remain intact (no despawn) AND upper items spawned cleanly without starvation
        Assert.Contains(m.Items.ActiveItems, i => i.Type == ItemEffectType.DirectionLock && i.Y == 55 * 16f);
        Assert.Contains(m.Items.ActiveItems, i => i.Type == ItemEffectType.Recovery && i.Y == 55 * 16f);
        Assert.Contains(m.Items.ActiveItems, i => i.Type == ItemEffectType.DirectionLock && i.Y == 26 * 16f);
        Assert.Contains(m.Items.ActiveItems, i => i.Type == ItemEffectType.Recovery && i.Y == 26 * 16f);
    }

    [Fact]
    public void Pickup_DoesNotImmediatelyRespawnAnotherItemAtSameAnchor()
    {
        var level = ArenaWithAnchors(
            new ItemAnchorData { X = 12, Y = 24, Effect = ItemEffectType.KineticNullifier, RandomPool = true },
            new ItemAnchorData { X = 24, Y = 24, Effect = ItemEffectType.Recovery, RandomPool = true });

        var t = Tuning.GddPreset(); // NullifierCd=6s, LockCd=10s, RecoveryCd=12s
        var roster = new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false), new PlayerSlot("P3", false) };
        var m = new Core.Match(level, t, MatchMode.Versus, roster, 360f, seed: 42);
        m.Players[0].Lives.LoseOne(); // Allow Recovery pickup too
        var inputs = new[] { InputFrame.None, InputFrame.None, InputFrame.None };

        m.Tick(inputs, Dt);
        var first = Assert.Single(m.Items.ActiveItems, i => i.AnchorIndex == 0);
        Assert.Contains(m.Items.ActiveItems, i => i.AnchorIndex == 1);

        // Move P1 to pick up the item at anchor 0
        m.Players[0].Body.Respawn(new Vector2(first.X, first.Y + t.ColliderHeight * 0.5f));
        m.Tick(inputs, Dt);

        // Another competing item type (e.g. Lock or Recovery) must NOT spawn immediately at anchor 0
        Assert.DoesNotContain(m.Items.ActiveItems, i => i.AnchorIndex == 0);

        // Still blocked during the cooldown window (first 3 seconds = 180 ticks)
        for (int i = 0; i < 180; i++) m.Tick(inputs, Dt);
        Assert.DoesNotContain(m.Items.ActiveItems, i => i.AnchorIndex == 0);

        // Wait past max item cooldown (13s = 780 more ticks -> total 16s) with P1 no longer holding Nullifier/Recovery blocker
        m.Players[0].Body.Respawn(new Vector2(5 * 16f, 26 * 16f));
        m.Players[0].NullifierLeft = 0f;
        m.Players[1].DirectionLockLeft = 0f;
        m.Players[1].LockedDirection = 0;
        m.Players[1].Body.LockedDirection = 0;
        m.Players[2].DirectionLockLeft = 0f;
        m.Players[2].LockedDirection = 0;
        m.Players[2].Body.LockedDirection = 0;
        for (int i = 0; i < 780; i++) m.Tick(inputs, Dt);

        Assert.Contains(m.Items.ActiveItems, i => i.AnchorIndex == 0);
    }
}
