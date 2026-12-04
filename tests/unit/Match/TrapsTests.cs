using System.Linq;
using System.Numerics;
using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Match;

public class TrapsTests
{
    private const float Dt = 1f / 60f;

    private static LevelData TrapArena()
    {
        var level = new LevelData
        {
            Id = "trap_arena",
            TileSize = 16,
            WidthTiles = 40,
            HeightTiles = 40,
            Spawn = new TilePoint { X = 10, Y = 30 },
            Goal = new TileRect { X = 18, Y = 4, W = 4, H = 2 },
        };
        level.Platforms.Add(new PlatformData { X = 1, Y = 30, W = 38, H = 2, Kind = "S", Tag = "safety_floor" }); // block 0
        level.Platforms.Add(new PlatformData { X = 16, Y = 22, W = 8, H = 1, Kind = "T", Respawn = false, Tag = "T_main" }); // block 1
        level.Platforms.Add(new PlatformData { X = 0, Y = 0, W = 1, H = 40, Kind = "W" });
        level.Platforms.Add(new PlatformData { X = 39, Y = 0, W = 1, H = 40, Kind = "W" });
        level.Validate();
        return level;
    }

    [Fact]
    public void CollapsingPlatformT_FollowsFullLifecycle_OverlapDefersRestore_ZeroHpDamage()
    {
        var level = TrapArena();
        var t = Tuning.GddPreset() with
        {
            SoloScrollSpeed = 0f,
            CollapseTriggerDelay = 1.5f,
            CollapseInactiveDuration = 4.0f,
            CollapseRestoreWarning = 0.5f,
        };
        var m = new Core.Match(level, t, MatchMode.Solo, new[] { new PlayerSlot("P1", false) }, 360f);
        var trap = Assert.Single(m.Traps);
        Assert.Equal(TrapState.Ready, trap.State);
        Assert.True(m.Terrain.IsSolid(trap.BlockIndex));

        // Put P1 standing directly on trap T (y=22*16=352, x=20*16=320)
        m.Players[0].Body.Respawn(new Vector2(320f, 352f));
        var inputs = new[] { InputFrame.None };

        // Step 1: Grounded on T -> Triggered + TrapWarn, remains solid during 1.5s trigger delay
        m.Tick(inputs, Dt);
        Assert.Equal(TrapState.Triggered, trap.State);
        Assert.True(m.Terrain.IsSolid(trap.BlockIndex));
        Assert.Contains(m.EventsThisTick, e => e.Kind == CoreEventKind.TrapWarn && e.PlayerIndex == 0);

        // Advance almost through trigger delay (~1.4s = 84 ticks)
        for (int i = 0; i < 84; i++) m.Tick(inputs, Dt);
        Assert.Equal(TrapState.Triggered, trap.State);
        Assert.True(m.Terrain.IsSolid(trap.BlockIndex));

        // Cross 1.5s boundary -> Collapsed, TrapCollapsed emitted, non-solid, player falls to safety_floor with 0 HP lost
        bool collapsedSeen = false;
        for (int i = 0; i < 15; i++)
        {
            m.Tick(inputs, Dt);
            if (m.EventsThisTick.Any(e => e.Kind == CoreEventKind.TrapCollapsed)) collapsedSeen = true;
        }
        Assert.True(collapsedSeen);
        Assert.Equal(TrapState.Collapsed, trap.State);
        Assert.False(m.Terrain.IsSolid(trap.BlockIndex));

        // Wait for player to land cleanly on safety floor below
        for (int i = 0; i < 60; i++) m.Tick(inputs, Dt);
        Assert.Equal(t.MaxHp, m.Players[0].Lives.Current); // zero direct HP damage from T!
        Assert.True(m.Players[0].Body.Grounded);

        // Advance through remainder of 4.0s Collapsed -> transitions to Restoring (still non-solid)
        for (int i = 0; i < 190 && trap.State == TrapState.Collapsed; i++) m.Tick(inputs, Dt);
        Assert.Equal(TrapState.Restoring, trap.State);
        Assert.False(m.Terrain.IsSolid(trap.BlockIndex));

        // Hold P1 overlapping the trap box past RestoreWarning (0.5s) -> trap MUST defer Ready & stay non-solid
        for (int i = 0; i < 45; i++)
        {
            m.Players[0].Body.Position = new Vector2(320f, 352f);
            m.Players[0].Body.Velocity = Vector2.Zero;
            m.Tick(inputs, Dt);
        }
        Assert.Equal(PlayerStatus.Active, m.Players[0].Status);
        Assert.Equal(TrapState.Restoring, trap.State);
        Assert.False(m.Terrain.IsSolid(trap.BlockIndex));

        // Move P1 away -> next tick immediately restores Ready & TrapRestored
        m.Players[0].Body.Respawn(new Vector2(120f, 30 * 16f));
        m.Tick(inputs, Dt);
        Assert.Equal(TrapState.Ready, trap.State);
        Assert.True(m.Terrain.IsSolid(trap.BlockIndex));
        Assert.Contains(m.EventsThisTick, e => e.Kind == CoreEventKind.TrapRestored);
    }

    [Fact]
    public void CollapsingPlatformT_IsNeverChosenAsRespawnPoint()
    {
        var level = TrapArena();
        var candidates = level.RespawnCandidates();
        Assert.DoesNotContain(candidates, c => c.BlockIndex == 1);
        Assert.Contains(candidates, c => c.BlockIndex == 0);

        var t = Tuning.GddPreset();
        var m = new Core.Match(level, t, MatchMode.Solo, new[] { new PlayerSlot("P1", false) }, 360f);
        m.Players[0].Body.Respawn(new Vector2(160f, 30 * 16f));
        m.Tick(new[] { InputFrame.None }, Dt);

        var plan = m.LatestRespawnPlanOf(0);
        Assert.NotNull(plan);
        Assert.DoesNotContain(plan!.Ordered, c => c.BlockIndex == 1);
    }
}
