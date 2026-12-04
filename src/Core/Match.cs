using System;
using System.Collections.Generic;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>Match rules set.</summary>
public enum MatchMode
{
    /// <summary>One player, auto-scroll, touch the potion to win. GDD §1.2.3 Solo.</summary>
    Solo,
    /// <summary>2–4 players (humans and/or bots), GoalZone hold or last standing. GDD §1.2.3 PvP/PvE.</summary>
    Versus,
}

/// <summary>Where a player is in the life cycle.</summary>
public enum PlayerStatus : byte
{
    /// <summary>In play.</summary>
    Active,
    /// <summary>Fell off, waiting for a valid respawn point (PendingRespawn).</summary>
    Pending,
    /// <summary>No lives left.</summary>
    Eliminated,
}

/// <summary>Match result.</summary>
public enum OutcomeKind : byte
{
    /// <summary>Still running.</summary>
    None,
    /// <summary><see cref="Match.WinnerIndex"/> won.</summary>
    Win,
    /// <summary>Solo: out of lives.</summary>
    Lose,
    /// <summary>Everyone was eliminated on the same tick.</summary>
    Draw,
}

/// <summary>Why the match ended.</summary>
public enum OutcomeReason : byte
{
    /// <summary>Not ended.</summary>
    None,
    /// <summary>Solo potion touched.</summary>
    Potion,
    /// <summary>GoalZone held for the full time.</summary>
    GoalHold,
    /// <summary>Only one player had lives left.</summary>
    LastStanding,
    /// <summary>No player had lives left.</summary>
    AllEliminated,
}

/// <summary>Roster entry.</summary>
/// <param name="Name">Display name ("P1", "BOT 2").</param>
/// <param name="IsBot">Controlled by <see cref="BotBrain"/> on the host.</param>
public readonly record struct PlayerSlot(string Name, bool IsBot);

/// <summary>One participant.</summary>
public sealed class MatchPlayer
{
    internal MatchPlayer(int index, PlayerSlot slot, Climber body, Lives lives)
    {
        Index = index;
        Slot = slot;
        Body = body;
        Lives = lives;
    }

    /// <summary>Roster index (P1 = 0).</summary>
    public int Index { get; }

    /// <summary>Name and bot flag.</summary>
    public PlayerSlot Slot { get; }

    /// <summary>Physics body.</summary>
    public Climber Body { get; }

    /// <summary>Lives.</summary>
    public Lives Lives { get; }

    /// <summary>Life-cycle status.</summary>
    public PlayerStatus Status { get; internal set; }
}

/// <summary>
/// Host-authoritative match simulation (no engine). Every mode runs through it;
/// the Godot layer only feeds <see cref="InputFrame"/>s and draws snapshots.
/// GDD v1.0.1 §1.2.2 lives, §1.2.3 win rules, §1.3.1 collisions, §1.3.3 respawn/LGH,
/// §1.4.2 camera (leader-follow, rise-only).
/// </summary>
public sealed class Match
{
    private readonly Tuning _t;
    private readonly IReadOnlyList<RespawnCandidate> _candidates;
    private readonly float[,] _contactTime;
    private readonly bool[] _inZone;
    private readonly (float L, float T, float R, float B) _goal;

    /// <summary>Create a match on <paramref name="level"/> with the given roster.</summary>
    public Match(LevelData level, Tuning tuning, MatchMode mode, IReadOnlyList<PlayerSlot> roster, float viewHeight)
    {
        if (roster.Count == 0 || roster.Count > 4) throw new ArgumentOutOfRangeException(nameof(roster), "1–4 players.");
        if (mode == MatchMode.Solo && roster.Count != 1) throw new ArgumentException("Solo has exactly one player.", nameof(roster));
        _t = tuning;
        Mode = mode;
        Level = level;
        Terrain = Terrain.FromLevel(level);
        _candidates = level.RespawnCandidates();
        Camera = new ClimbCamera(0f, level.HeightPx, viewHeight, tuning.CameraLeaderAnchor, tuning.CameraSmoothing,
            mode == MatchMode.Solo ? tuning.SoloScrollSpeed : 0f);

        float ts = level.TileSize;
        _goal = (level.Goal.X * ts, level.Goal.Y * ts, (level.Goal.X + level.Goal.W) * ts, (level.Goal.Y + level.Goal.H) * ts);

        var players = new List<MatchPlayer>(roster.Count);
        for (int i = 0; i < roster.Count; i++)
        {
            var feet = new Vector2((level.Spawn.X + i * level.SpawnSpacing) * ts, level.Spawn.Y * ts);
            players.Add(new MatchPlayer(i, roster[i], new Climber(tuning, feet), new Lives(tuning.MaxHp)));
        }
        Players = players;
        GoalZone = new GoalZoneRules(roster.Count, tuning.GoalHoldTime);
        _contactTime = new float[roster.Count, roster.Count];
        _inZone = new bool[roster.Count];
    }

    /// <summary>Rules set.</summary>
    public MatchMode Mode { get; }

    /// <summary>Source level.</summary>
    public LevelData Level { get; }

    /// <summary>Static geometry.</summary>
    public Terrain Terrain { get; }

    /// <summary>Shared camera.</summary>
    public ClimbCamera Camera { get; }

    /// <summary>Participants.</summary>
    public IReadOnlyList<MatchPlayer> Players { get; }

    /// <summary>GoalZone timers (Versus).</summary>
    public GoalZoneRules GoalZone { get; }

    /// <summary>Tuning in use.</summary>
    public Tuning Tuning => _t;

    /// <summary>Goal rectangle in px (Solo potion trigger / Versus GoalZone).</summary>
    public (float L, float T, float R, float B) Goal => _goal;

    /// <summary>Ticks simulated.</summary>
    public int TickCount { get; private set; }

    /// <summary>Result so far.</summary>
    public OutcomeKind Outcome { get; private set; }

    /// <summary>Why it ended.</summary>
    public OutcomeReason Reason { get; private set; }

    /// <summary>Winning player index, −1 if none.</summary>
    public int WinnerIndex { get; private set; } = -1;

    /// <summary>True once decided.</summary>
    public bool IsOver => Outcome != OutcomeKind.None;

    /// <summary>Raised when a player falls off the frame (index, eliminated?).</summary>
    public event Action<int, bool>? FellOff;

    /// <summary>Raised when a pending player respawns.</summary>
    public event Action<int, RespawnCase>? Respawned;

    /// <summary>Highest feet Y among active players (smaller = higher), or null.</summary>
    public float? LeaderFeetY(int exclude = -1)
    {
        float? best = null;
        foreach (var p in Players)
            if (p.Index != exclude && p.Status == PlayerStatus.Active && (best is null || p.Body.Position.Y < best))
                best = p.Body.Position.Y;
        return best;
    }

    /// <summary>
    /// Camera target: the highest Last Grounded Height among active players. Using the
    /// stable ground (not the airborne position) means a missed jump cannot raise the
    /// rise-only camera and push trailing players off; the top margin (H·anchor) is larger
    /// than a max jump, so the leader's jumps stay in frame.
    /// </summary>
    public float? LeaderGroundY()
    {
        float? best = null;
        foreach (var p in Players)
            if (p.Status == PlayerStatus.Active && (best is null || p.Body.LastGroundedY < best))
                best = p.Body.LastGroundedY;
        return best;
    }

    /// <summary>True when the player's collider overlaps the goal rectangle.</summary>
    public bool InGoal(MatchPlayer p) =>
        p.Status == PlayerStatus.Active
        && p.Body.LeftX < _goal.R && p.Body.RightX > _goal.L && p.Body.TopY < _goal.B && p.Body.Position.Y > _goal.T;

    /// <summary>Remove a player (disconnect). Counts as elimination.</summary>
    public void Eliminate(int index)
    {
        var p = Players[index];
        while (!p.Lives.IsEliminated) p.Lives.LoseOne();
        p.Status = PlayerStatus.Eliminated;
        CheckOutcome();
    }

    /// <summary>Advance one tick. <paramref name="inputs"/>[i] is player i's keys.</summary>
    public void Tick(ReadOnlySpan<InputFrame> inputs, float dt)
    {
        if (IsOver) return;
        TickCount++;

        foreach (var p in Players)
            if (p.Status == PlayerStatus.Active)
                p.Body.Step(inputs[p.Index], Terrain, dt);

        ResolvePlayerContacts(dt);
        Camera.Tick(dt, LeaderGroundY());

        foreach (var p in Players)
        {
            if (p.Status != PlayerStatus.Active || !Camera.HasFallenOff(p.Body.TopY)) continue;
            bool out_ = p.Lives.LoseOne();
            p.Status = out_ ? PlayerStatus.Eliminated : PlayerStatus.Pending;
            p.Body.Velocity = Vector2.Zero;
            FellOff?.Invoke(p.Index, out_);
        }

        foreach (var p in Players)
            if (p.Status == PlayerStatus.Pending) TryRespawn(p);

        if (Mode == MatchMode.Solo)
        {
            var p = Players[0];
            if (InGoal(p)) End(OutcomeKind.Win, 0, OutcomeReason.Potion);
            else if (p.Status == PlayerStatus.Eliminated) End(OutcomeKind.Lose, -1, OutcomeReason.AllEliminated);
            return;
        }

        foreach (var p in Players) _inZone[p.Index] = InGoal(p);
        int holder = GoalZone.Tick(_inZone, dt);
        if (holder >= 0) { End(OutcomeKind.Win, holder, OutcomeReason.GoalHold); return; }
        CheckOutcome();
    }

    private void CheckOutcome()
    {
        if (IsOver || Mode == MatchMode.Solo) return;
        int alive = 0, last = -1;
        foreach (var p in Players)
            if (p.Status != PlayerStatus.Eliminated) { alive++; last = p.Index; }
        if (alive == 0) End(OutcomeKind.Draw, -1, OutcomeReason.AllEliminated);
        else if (alive == 1 && Players.Count > 1) End(OutcomeKind.Win, last, OutcomeReason.LastStanding);
    }

    private void End(OutcomeKind kind, int winner, OutcomeReason reason)
    {
        Outcome = kind;
        WinnerIndex = winner;
        Reason = reason;
    }

    private void TryRespawn(MatchPlayer p)
    {
        float? leader = Mode == MatchMode.Versus ? LeaderFeetY(p.Index) : null;
        var plan = RespawnSelector.Select(_candidates, p.Body.LastGroundedY, Camera.Band, _t.RespawnMargin,
            _t.ColliderHeight, leader, c => Occupied(c, p.Index));
        if (plan.Main is not RespawnCandidate spot) return;
        p.Body.Respawn(new Vector2(spot.X, spot.Y));
        p.Status = PlayerStatus.Active;
        Respawned?.Invoke(p.Index, plan.Case);
    }

    private bool Occupied(RespawnCandidate c, int self)
    {
        foreach (var o in Players)
            if (o.Index != self && o.Status == PlayerStatus.Active
                && MathF.Abs(o.Body.Position.X - c.X) < _t.ColliderWidth
                && MathF.Abs(o.Body.Position.Y - c.Y) < _t.ColliderHeight)
                return true;
        return false;
    }

    // GDD §1.3.1 player–player momentum + §1.3.1 anti-stalemate.
    private void ResolvePlayerContacts(float dt)
    {
        for (int i = 0; i < Players.Count; i++)
        for (int j = i + 1; j < Players.Count; j++)
        {
            var a = Players[i];
            var b = Players[j];
            bool can = a.Status == PlayerStatus.Active && b.Status == PlayerStatus.Active && !a.Body.IsGhost && !b.Body.IsGhost;
            float px = 0f, py = 0f;
            bool touching = can && Overlap(a.Body, b.Body, out px, out py);
            if (!touching) { _contactTime[i, j] = 0f; continue; }

            Vector2 n;
            if (px < py)
            {
                float s = a.Body.Position.X >= b.Body.Position.X ? 1f : -1f;
                n = new Vector2(s, 0f);
                Separate(a.Body, b.Body, new Vector2(s * px, 0f));
            }
            else
            {
                float s = a.Body.Position.Y >= b.Body.Position.Y ? 1f : -1f;
                n = new Vector2(0f, s);
                Separate(a.Body, b.Body, new Vector2(0f, s * py));
            }

            var (va, vb) = ImpulseSolver.Resolve(a.Body.Velocity, b.Body.Velocity, n, 1f, 1f, _t.RestitutionPlayer);
            bool hit = va != a.Body.Velocity;
            a.Body.Velocity = va;
            b.Body.Velocity = vb;
            if (hit)
            {
                a.Body.ProtectionLeft = _t.StalemateProtection;
                b.Body.ProtectionLeft = _t.StalemateProtection;
            }

            _contactTime[i, j] += dt;
            if (_contactTime[i, j] >= _t.StalemateDelay)
            {
                float s = a.Body.Position.X >= b.Body.Position.X ? 1f : -1f;
                a.Body.Velocity = new Vector2(s * _t.SeparationImpulse, a.Body.Velocity.Y);
                b.Body.Velocity = new Vector2(-s * _t.SeparationImpulse, b.Body.Velocity.Y);
                a.Body.ProtectionLeft = _t.StalemateProtection;
                b.Body.ProtectionLeft = _t.StalemateProtection;
                _contactTime[i, j] = 0f;
            }
        }
    }

    private static bool Overlap(Climber a, Climber b, out float px, out float py)
    {
        px = MathF.Min(a.RightX, b.RightX) - MathF.Max(a.LeftX, b.LeftX);
        py = MathF.Min(a.Position.Y, b.Position.Y) - MathF.Max(a.TopY, b.TopY);
        return px > 0f && py > 0f;
    }

    // Push the pair apart along d (a moves +d/2, b −d/2) without entering terrain.
    private void Separate(Climber a, Climber b, Vector2 d)
    {
        Vector2 half = d / 2f;
        bool aOk = Free(a, a.Position + half);
        bool bOk = Free(b, b.Position - half);
        if (aOk && bOk) { a.Position += half; b.Position -= half; }
        else if (aOk) a.Position += d;
        else if (bOk) b.Position -= d;
    }

    private bool Free(Climber c, Vector2 feet)
    {
        float hw = _t.ColliderWidth / 2f;
        return Terrain.FirstOverlap(feet.X - hw, feet.Y - _t.ColliderHeight, feet.X + hw, feet.Y) < 0;
    }

    /// <summary>Capture the state the clients need to draw.</summary>
    public MatchSnapshot Capture()
    {
        var ps = new PlayerSnapshot[Players.Count];
        foreach (var p in Players)
        {
            var b = p.Body;
            ps[p.Index] = new PlayerSnapshot(b.Position.X, b.Position.Y, (sbyte)b.Facing, b.Jump.ChargeQ,
                p.Status, (byte)p.Lives.Current, GoalZone.TimerOf(p.Index), b.IsGhost);
        }
        return new MatchSnapshot(TickCount, Camera.Top, Outcome, (sbyte)WinnerIndex, Reason, GoalZone.Contested, ps);
    }
}
