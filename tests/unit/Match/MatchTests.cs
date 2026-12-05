using System.Numerics;
using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Match;

/// <summary>Match flow: lives, respawn, win/draw rules, player collisions, snapshots.</summary>
public class MatchTests
{
    private const float Dt = TestLevels.Dt;
    private const float View = 360f;

    private static Core.Match Versus(int players)
    {
        var roster = new PlayerSlot[players];
        for (int i = 0; i < players; i++) roster[i] = new PlayerSlot($"P{i + 1}", false);
        return new Core.Match(TestLevels.Tower(), TestLevels.Tuning(), MatchMode.Versus, roster, View);
    }

    private static void Run(Core.Match m, int ticks)
    {
        var frames = new InputFrame[m.Players.Count];
        for (int i = 0; i < ticks && !m.IsOver; i++) m.Tick(frames, Dt);
    }

    [Fact]
    public void Spawn_PlayersSpacedBySpawnSpacing()
    {
        var m = Versus(3);

        Assert.Equal(4 * 16f, m.Players[0].Body.Position.X);
        Assert.Equal(7 * 16f, m.Players[1].Body.Position.X);
        Assert.Equal(10 * 16f, m.Players[2].Body.Position.X);
    }

    [Fact]
    public void LeaderClimbs_CameraRisesAndLeftBehindPlayerLosesALife()
    {
        var m = Versus(2);
        Run(m, 5);
        float startTop = m.Camera.Top;
        var leader = m.Players[0].Body;

        // Put the leader on ever higher ground (Respawn records its Last Grounded Height);
        // the camera follows that and never comes back down for P2.
        for (int i = 0; i < 300 && m.Players[1].Lives.Current == 3; i++)
        {
            leader.Respawn(new Vector2(30 * 16f, 52 * 16f - i * 3f));
            m.Tick(new InputFrame[2], Dt);
        }

        Assert.True(m.Camera.Top < startTop);
        Assert.Equal(2, m.Players[1].Lives.Current);
    }

    [Fact]
    public void LeaderRises_CameraFollowsHighestLivingPlayerAndNeverLowers()
    {
        // GDD v1.0.1 §1.2.4: shared camera tracks highest living player and only ever rises.
        var m = Versus(2);
        Run(m, 5);
        float startTop = m.Camera.Top;

        m.Players[0].Body.Position = new Vector2(30 * 16f, 200f);
        m.Players[0].Body.Velocity = Vector2.Zero;
        m.Tick(new InputFrame[2], Dt);
        float raisedTop = m.Camera.Top;

        Assert.True(raisedTop < startTop);

        m.Players[0].Body.Position = new Vector2(30 * 16f, TestLevels.FloorY);
        m.Tick(new InputFrame[2], Dt);

        Assert.Equal(raisedTop, m.Camera.Top);
    }

    [Fact]
    public void AllButOneEliminated_LastStandingWins()
    {
        var m = Versus(3);

        m.Eliminate(1);
        m.Eliminate(2);

        Assert.Equal(OutcomeKind.Win, m.Outcome);
        Assert.Equal(0, m.WinnerIndex);
        Assert.Equal(OutcomeReason.LastStanding, m.Reason);
    }

    [Fact]
    public void HoldingGoalZoneTenSeconds_Wins()
    {
        var m = Versus(2);
        var p = m.Players[1].Body;

        for (int i = 0; i < 610 && !m.IsOver; i++)
        {
            p.Position = new Vector2(13 * 16f, 52 * 16f);
            m.Tick(new InputFrame[2], Dt);
        }

        Assert.Equal(OutcomeKind.Win, m.Outcome);
        Assert.Equal(1, m.WinnerIndex);
        Assert.Equal(OutcomeReason.GoalHold, m.Reason);
    }

    [Fact]
    public void Solo_TouchingGoal_WinsWithPotion()
    {
        var m = new Core.Match(TestLevels.Tower(), TestLevels.Tuning(), MatchMode.Solo, new[] { new PlayerSlot("P1", false) }, View);
        m.Players[0].Body.Position = new Vector2(13 * 16f, 52 * 16f);

        m.Tick(new InputFrame[1], Dt);

        Assert.Equal(OutcomeKind.Win, m.Outcome);
        Assert.Equal(OutcomeReason.Potion, m.Reason);
    }

    [Fact]
    public void HeadOnCollision_BothBounceApart()
    {
        var m = Versus(2);
        Run(m, 70); // settle
        var a = m.Players[0].Body;
        var b = m.Players[1].Body;
        a.Position = new Vector2(200f, 700f); a.Velocity = new Vector2(150f, 0f);
        b.Position = new Vector2(212f, 700f); b.Velocity = new Vector2(-150f, 0f);

        m.Tick(new InputFrame[2], Dt);

        Assert.True(a.Velocity.X < 0f);
        Assert.True(b.Velocity.X > 0f);
        Assert.True(b.LeftX >= a.RightX - 0.01f);
    }

    [Fact]
    public void Ghost_PassesThroughPlayers()
    {
        var m = Versus(2);
        var a = m.Players[0].Body;
        var b = m.Players[1].Body;
        a.Respawn(new Vector2(200f, TestLevels.FloorY));
        a.Position = new Vector2(200f, 700f); a.Velocity = new Vector2(150f, 0f);
        b.Position = new Vector2(208f, 700f); b.Velocity = new Vector2(-150f, 0f);

        m.Tick(new InputFrame[2], Dt);

        Assert.True(a.Velocity.X > 0f);
    }

    [Fact]
    public void Snapshot_SerializeRoundTrips()
    {
        var m = Versus(3);
        Run(m, 10);
        var snap = m.Capture();

        var back = MatchSnapshot.Deserialize(snap.Serialize());

        Assert.Equal(snap.Tick, back.Tick);
        Assert.Equal(snap.CameraTop, back.CameraTop);
        Assert.Equal(snap.Players, back.Players);
    }

    [Fact]
    public void CrossingIntoNewThemeSector_GrantsOneLifeOncePerSector_OnlyWhenGroundedAndAlive()
    {
        var level = ModuleCatalog.BuildTower(MapCombination.CombinationA, 2026, out _);
        var roster = new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false), new PlayerSlot("P3", false) };
        var m = new Core.Match(level, Tuning.GddPreset(), MatchMode.Versus, roster, 360f);
        var inputs = new[] { InputFrame.None, InputFrame.None, InputFrame.None };

        // Start in Sector 0 (Forest0) with 3 lives each; eliminate P2 (match continues with P1 & P3 active)
        Assert.Equal(3, m.Players[0].Lives.Current);
        m.Eliminate(1);
        Assert.False(m.IsOver);
        Assert.Equal(0, m.Players[1].Lives.Current);

        // Keep P3 in-band on Forest0 EXIT (y=2632) while testing Sector 1 so match stays live
        m.Players[2].Body.Respawn(new Vector2(176f, 2631.5f));

        // Move P1 airborne above Sector 1 E (y=2536, 6 px above E top=2542): must NOT grant life mid-air
        m.Players[0].Body.Respawn(new Vector2(320f, 2536f));
        m.Tick(inputs, Dt);
        Assert.False(m.Players[0].Body.Grounded);
        Assert.Equal(3, m.Players[0].Lives.Current);

        // Land P1 on Mountain1 Entry E (sectorBottom=2560, E top=2542): grants +1 life -> 4 and emits ThemeLifeGranted
        bool grantedSec1 = false;
        m.Players[0].Body.Respawn(new Vector2(320f, 2541.5f));
        for (int i = 0; i < 4; i++)
        {
            m.Tick(inputs, Dt);
            foreach (var ev in m.EventsThisTick)
                if (ev.Kind == CoreEventKind.ThemeLifeGranted && ev.PlayerIndex == 0 && ev.Value == 1) grantedSec1 = true;
        }
        Assert.True(m.Players[0].Body.Grounded);
        Assert.True(grantedSec1);
        Assert.Equal(4, m.Players[0].Lives.Current);
        Assert.Equal(0, m.Players[1].Lives.Current);
        Assert.False(m.Players[0].Lives.TryRecover()); // Recovery still capped by MaxHp (no over-heal hoarding)

        // Drop back to Forest0 EXIT (y=2632, within camera band) then return to Mountain1 E -> must stay 4 lives (no double-grant)
        m.Players[0].Body.Respawn(new Vector2(140f, 2631.5f));
        for (int i = 0; i < 4; i++) m.Tick(inputs, Dt);
        m.Players[0].Body.Respawn(new Vector2(320f, 2541.5f));
        for (int i = 0; i < 4; i++) m.Tick(inputs, Dt);
        Assert.Equal(4, m.Players[0].Lives.Current);

        // Advance both active contenders (P1 & P3) to Temple0 Entry E (sectorBottom=1280, E top=1262): grants P1 +1 life -> 5
        m.Players[2].Body.Respawn(new Vector2(360f, 1261.5f));
        bool grantedSec2 = false;
        m.Players[0].Body.Respawn(new Vector2(320f, 1261.5f));
        for (int i = 0; i < 4; i++)
        {
            m.Tick(inputs, Dt);
            foreach (var ev in m.EventsThisTick)
                if (ev.Kind == CoreEventKind.ThemeLifeGranted && ev.PlayerIndex == 0 && ev.Value == 2) grantedSec2 = true;
        }
        Assert.True(grantedSec2, $"isOver={m.IsOver} outcome={m.Outcome} reason={m.Reason} p1Status={m.Players[0].Status} grounded={m.Players[0].Body.Grounded} y={m.Players[0].Body.Position.Y} lives={m.Players[0].Lives.Current}");
        Assert.Equal(5, m.Players[0].Lives.Current);
    }
}
