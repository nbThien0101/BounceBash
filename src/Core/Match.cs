using System;
using System.Collections.Generic;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>Match rules set.</summary>
public enum MatchMode
{
    /// <summary>One player, auto-scroll, touch the potion to win. GDD §1.2.5 Solo.</summary>
    Solo,
    /// <summary>2–4 players (humans and/or bots), GoalZone hold or last standing. GDD §1.2.5 PvP/PvE.</summary>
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
/// <param name="Gender">Cosmetic visual explorer rig.</param>
public readonly record struct PlayerSlot(string Name, bool IsBot, CharacterGender Gender = CharacterGender.Male);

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

    /// <summary>Name, bot flag and visual gender.</summary>
    public PlayerSlot Slot { get; }

    /// <summary>Physics body.</summary>
    public Climber Body { get; }

    /// <summary>Lives.</summary>
    public Lives Lives { get; }
    internal int HighestRewardedSector { get; set; }

    /// <summary>Life-cycle status.</summary>
    public PlayerStatus Status { get; internal set; }

    /// <summary>Kinetic Nullifier seconds remaining (lost on respawn per GDD §1.2.3).</summary>
    public float NullifierLeft { get; set; }

    /// <summary>Direction Lock seconds remaining (preserved on respawn per D-06).</summary>
    public float DirectionLockLeft { get; set; }

    /// <summary>Direction forbidden while <see cref="DirectionLockLeft"/> &gt; 0 (−1 or +1).</summary>
    public int LockedDirection { get; set; }

    /// <summary>True when Kinetic Nullifier is active.</summary>
    public bool HasNullifier => NullifierLeft > 0f;

    /// <summary>True when Direction Lock is active.</summary>
    public bool HasDirectionLock => DirectionLockLeft > 0f && LockedDirection != 0;

    /// <summary>Apply or overwrite Direction Lock without stacking durations.</summary>
    public void ApplyDirectionLock(int direction, float duration)
    {
        LockedDirection = direction < 0 ? -1 : 1;
        DirectionLockLeft = duration;
        Body.LockedDirection = LockedDirection;
    }

    internal void TickEffects(float dt)
    {
        if (NullifierLeft > 0f) NullifierLeft = MathF.Max(0f, NullifierLeft - dt);
        if (DirectionLockLeft > 0f)
        {
            DirectionLockLeft = MathF.Max(0f, DirectionLockLeft - dt);
            if (DirectionLockLeft <= 0f) LockedDirection = 0;
        }
        Body.LockedDirection = DirectionLockLeft > 0f ? LockedDirection : 0;
    }
}

/// <summary>
/// Host-authoritative match simulation (no engine). Every mode runs through it;
/// the Godot presentation layer feeds <see cref="InputFrame"/>s, consumes <see cref="EventsThisTick"/>,
/// and draws snapshots.
/// </summary>
public sealed class Match
{
    private readonly Tuning _t;
    private readonly IReadOnlyList<RespawnCandidate> _candidates;
    private readonly RespawnPlan?[] _pendingPlans;
    private readonly float[,] _contactTime;
    private readonly bool[,] _ghostPairOverlap;
    private readonly bool[,] _deferredPairCollision;
    private readonly Vector2[] _prevPositions;
    private readonly bool[] _wasGhost;
    private readonly bool[] _inZone;
    private readonly (float L, float T, float R, float B) _goal;
    private readonly List<TrapTracker> _traps = new();
    private readonly List<CoreEvent> _events = new();
    private readonly Func<int, bool>? _canClimbFromBlock;

    /// <summary>Create a match on <paramref name="level"/> with the given roster.</summary>
    public Match(
        LevelData level,
        Tuning tuning,
        MatchMode mode,
        IReadOnlyList<PlayerSlot> roster,
        float viewHeight,
        int seed = 1,
        Func<int, bool>? canClimbFromBlock = null)
    {
        if (roster.Count == 0 || roster.Count > 4) throw new ArgumentOutOfRangeException(nameof(roster), "1–4 players.");
        if (mode == MatchMode.Solo && roster.Count != 1) throw new ArgumentException("Solo has exactly one player.", nameof(roster));
        _t = tuning;
        Mode = mode;
        Level = level;
        Terrain = Terrain.FromLevel(level);
        _candidates = level.RespawnCandidates();
        _canClimbFromBlock = canClimbFromBlock;
        Camera = new ClimbCamera(level.RoofCapPx, level.HeightPx, viewHeight, tuning.CameraLeaderAnchor, tuning.CameraSmoothing,
            mode == MatchMode.Solo ? tuning.SoloScrollSpeed : 0f);

        float ts = level.TileSize;
        _goal = (level.Goal.X * ts, level.Goal.Y * ts, (level.Goal.X + level.Goal.W) * ts, (level.Goal.Y + level.Goal.H) * ts);

        for (int i = 0; i < Terrain.Blocks.Count; i++)
            if (Terrain.Blocks[i].IsTrap) _traps.Add(new TrapTracker(i));

        var players = new List<MatchPlayer>(roster.Count);
        for (int i = 0; i < roster.Count; i++)
        {
            var feet = new Vector2((level.Spawn.X + i * level.SpawnSpacing) * ts, level.Spawn.Y * ts);
            var body = new Climber(tuning, feet);
            int idx = i;
            body.ChargeStarted += () => Emit(new CoreEvent(CoreEventKind.ChargeStarted, (sbyte)idx));
            body.ChargeCancelled += () => Emit(new CoreEvent(CoreEventKind.ChargeCancelled, (sbyte)idx));
            body.Jumped += () => Emit(new CoreEvent(CoreEventKind.Jumped, (sbyte)idx, Magnitude: body.Jump.ChargeQ));
            body.Landed += speed => Emit(new CoreEvent(CoreEventKind.Landed, (sbyte)idx, Magnitude: speed));
            body.WallBounced += speed => Emit(new CoreEvent(CoreEventKind.WallBounced, (sbyte)idx, Magnitude: speed));
            players.Add(new MatchPlayer(i, roster[i], body, new Lives(tuning.MaxHp)));
        }

        Players = players;
        Items = new ItemController(level, tuning, new Random(seed));
        GoalZone = new GoalZoneRules(roster.Count, tuning.GoalHoldTime);
        _pendingPlans = new RespawnPlan?[roster.Count];
        _contactTime = new float[roster.Count, roster.Count];
        _ghostPairOverlap = new bool[roster.Count, roster.Count];
        _deferredPairCollision = new bool[roster.Count, roster.Count];
        _prevPositions = new Vector2[roster.Count];
        _wasGhost = new bool[roster.Count];
        _inZone = new bool[roster.Count];
    }

    /// <summary>Rules set.</summary>
    public MatchMode Mode { get; }

    /// <summary>Source level.</summary>
    public LevelData Level { get; }

    /// <summary>Static + dynamic trap geometry.</summary>
    public Terrain Terrain { get; }

    /// <summary>Collapsing trap trackers.</summary>
    public IReadOnlyList<TrapTracker> Traps => _traps;

    /// <summary>Item spawn/pickup/buff controller.</summary>
    public ItemController Items { get; }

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

    /// <summary>Semantic gameplay events emitted during the most recent <see cref="Tick"/>.</summary>
    public IReadOnlyList<CoreEvent> EventsThisTick => _events;

    /// <summary>Current ordered respawn plan for player <paramref name="index"/> (Main/Aux1/Aux2).</summary>
    public RespawnPlan? LatestRespawnPlanOf(int index) => _pendingPlans[index];

    /// <summary>Raised when a player falls off the frame (index, eliminated?).</summary>
    public event Action<int, bool>? FellOff;

    /// <summary>Raised when a pending player respawns.</summary>
    public event Action<int, RespawnCase>? Respawned;

    /// <summary>Raised immediately as each semantic event is emitted.</summary>
    public event Action<CoreEvent>? EventEmitted;

    /// <summary>Highest current feet Y among active players (smaller = higher), or null (GDD §1.2.4).</summary>
    public float? LeaderFeetY(int exclude = -1)
    {
        float? best = null;
        foreach (var p in Players)
            if (p.Index != exclude && p.Status == PlayerStatus.Active && (best is null || p.Body.Position.Y < best))
                best = p.Body.Position.Y;
        return best;
    }

    /// <summary>Highest Last Grounded Height among active players (non-canonical telemetry/design comparison).</summary>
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

    /// <summary>Sector index (0..2) currently centered by camera.</summary>
    public byte CurrentSectorIndex()
    {
        if (Level.Sectors.Count == 0) return 0;
        float camCenterY = Camera.Top + Camera.ViewHeight * 0.5f;
        float ts = Level.TileSize;
        foreach (var s in Level.Sectors)
        {
            float top = s.TopTileY * ts;
            float bot = (s.TopTileY + s.HeightTiles) * ts;
            if (camCenterY >= top && camCenterY <= bot) return (byte)Math.Clamp(s.SectorIndex, 0, 2);
        }
        return camCenterY < (Level.Sectors[^1].TopTileY + Level.Sectors[^1].HeightTiles) * ts ? (byte)2 : (byte)0;
    }

    /// <summary>Remove a player (disconnect). Counts as elimination.</summary>
    public void Eliminate(int index)
    {
        var p = Players[index];
        while (!p.Lives.IsEliminated) p.Lives.LoseOne();
        p.Status = PlayerStatus.Eliminated;
        p.NullifierLeft = 0f;
        p.DirectionLockLeft = 0f;
        p.LockedDirection = 0;
        CheckOutcome();
    }

    /// <summary>Advance one tick. <paramref name="inputs"/>[i] is player i's keys.</summary>
    public void Tick(ReadOnlySpan<InputFrame> inputs, float dt)
    {
        if (IsOver) return;
        _events.Clear();
        TickCount++;

        foreach (var p in Players)
        {
            _prevPositions[p.Index] = p.Body.Position;
            _wasGhost[p.Index] = p.Body.IsGhost;
            if (p.Status == PlayerStatus.Active)
            {
                p.TickEffects(dt);
                p.Body.Step(inputs[p.Index], Terrain, dt);
                if (_wasGhost[p.Index] && !p.Body.IsGhost)
                    Emit(new CoreEvent(CoreEventKind.GhostEnded, (sbyte)p.Index));
            }
        }

        foreach (var trap in _traps)
            trap.Tick(dt, Terrain, _t, Players, Emit);

        ResolvePlayerContacts(dt);
        foreach (var p in Players)
        {
            if (p.Status != PlayerStatus.Active || !p.Body.Grounded) continue;
            foreach (var sector in Level.Sectors)
            {
                if (sector.SectorIndex <= p.HighestRewardedSector) continue;
                float top = sector.TopTileY * Level.TileSize;
                float bottom = (sector.TopTileY + sector.HeightTiles) * Level.TileSize;
                if (p.Body.Position.Y < top || p.Body.Position.Y >= bottom) continue;
                p.HighestRewardedSector = sector.SectorIndex;
                p.Lives.GrantThemeLife();
                Emit(new CoreEvent(CoreEventKind.ThemeLifeGranted, (sbyte)p.Index, Value: sector.SectorIndex));
                break;
            }
        }
        Camera.Tick(dt, LeaderFeetY());

        Items.Tick(dt, Mode, Camera.Band, Players, Emit);

        foreach (var p in Players)
        {
            if (p.Status != PlayerStatus.Active || !Camera.HasFallenOff(p.Body.TopY)) continue;
            bool eliminated = p.Lives.LoseOne();
            p.Status = eliminated ? PlayerStatus.Eliminated : PlayerStatus.Pending;
            p.Body.Velocity = Vector2.Zero;
            p.NullifierLeft = 0f;
            if (eliminated)
            {
                p.DirectionLockLeft = 0f;
                p.LockedDirection = 0;
            }
            Emit(new CoreEvent(CoreEventKind.FellOff, (sbyte)p.Index, Value: eliminated ? 1 : 0));
            FellOff?.Invoke(p.Index, eliminated);
        }

        // Continuously update Main/Aux1/Aux2 and attempt instant 0s respawn (D-07)
        foreach (var p in Players)
        {
            if (p.Status == PlayerStatus.Active || p.Status == PlayerStatus.Pending)
            {
                var plan = BuildPlanFor(p);
                _pendingPlans[p.Index] = plan;
                if (p.Status == PlayerStatus.Pending)
                    TryRespawn(p, plan);
            }
        }

        if (Mode == MatchMode.Solo)
        {
            var p = Players[0];
            if (InGoal(p)) End(OutcomeKind.Win, 0, OutcomeReason.Potion);
            else if (p.Status == PlayerStatus.Eliminated) End(OutcomeKind.Lose, -1, OutcomeReason.AllEliminated);
            return;
        }

        foreach (var p in Players) _inZone[p.Index] = InGoal(p);
        int holder = GoalZone.Tick(_inZone, dt, Emit);
        if (holder >= 0) { End(OutcomeKind.Win, holder, OutcomeReason.GoalHold); return; }
        CheckOutcome();
    }

    private RespawnPlan BuildPlanFor(MatchPlayer p)
    {
        float? leader = Mode == MatchMode.Versus ? LeaderFeetY(p.Index) : null;
        return RespawnSelector.Select(
            _candidates,
            p.Body.LastGroundedY,
            Camera.Band,
            _t.RespawnMargin,
            _t.ColliderHeight,
            leader,
            isBlocked: c => (c.BlockIndex >= 0 && !Terrain.IsSolid(c.BlockIndex)) || Occupied(c, p.Index),
            hasClearance: c => Terrain.HasClearance(c.X, c.Y, _t.ColliderWidth, _t.ColliderHeight),
            isClimbable: _canClimbFromBlock is null ? null : c => c.BlockIndex < 0 || _canClimbFromBlock(c.BlockIndex));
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
        Emit(new CoreEvent(CoreEventKind.MatchEnded, (sbyte)winner, Value: (int)reason));
    }

    private void TryRespawn(MatchPlayer p, RespawnPlan plan)
    {
        if (plan.Main is not RespawnCandidate spot) return;
        p.Body.Respawn(new Vector2(spot.X, spot.Y));
        p.NullifierLeft = 0f;
        p.Body.LockedDirection = p.HasDirectionLock ? p.LockedDirection : 0;
        p.Status = PlayerStatus.Active;
        Emit(new CoreEvent(CoreEventKind.Respawned, (sbyte)p.Index, Value: (int)plan.Case));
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

    // GDD §1.3.1 player–player momentum, Nullifier, Ghost overlap defer (§1.3.3) & anti-stalemate.
    private void ResolvePlayerContacts(float dt)
    {
        for (int i = 0; i < Players.Count; i++)
        for (int j = i + 1; j < Players.Count; j++)
        {
            var a = Players[i];
            var b = Players[j];
            if (a.Status != PlayerStatus.Active || b.Status != PlayerStatus.Active)
            {
                ResetPair(i, j);
                continue;
            }

            bool touching = Overlap(a.Body, b.Body, out float px, out float py);
            if (!touching)
            {
                ResetPair(i, j);
                continue;
            }

            // GDD §1.3.3: Wait until separated before restoring collision if Ghost expired while overlapping
            if (a.Body.IsGhost || b.Body.IsGhost)
            {
                _ghostPairOverlap[i, j] = true;
                _contactTime[i, j] = 0f;
                continue;
            }
            if (_ghostPairOverlap[i, j] || _deferredPairCollision[i, j])
            {
                _deferredPairCollision[i, j] = true;
                _ghostPairOverlap[i, j] = false;
                _contactTime[i, j] = 0f;
                continue;
            }

            Vector2 n;
            if (px < py)
            {
                float s = a.Body.Position.X >= b.Body.Position.X ? 1f : -1f;
                n = new Vector2(s, 0f);
                Separate(a, b, new Vector2(s * px, 0f));
            }
            else
            {
                float s = a.Body.Position.Y >= b.Body.Position.Y ? 1f : -1f;
                n = new Vector2(0f, s);
                Separate(a, b, new Vector2(0f, s * py));
            }

            Vector2 prevVa = a.Body.Velocity, prevVb = b.Body.Velocity;
            float relSpeed = (prevVa - prevVb).Length();
            var (va, vb) = ImpulseSolver.Resolve(prevVa, prevVb, n, 1f, 1f, _t.RestitutionPlayer, a.HasNullifier, b.HasNullifier);
            bool hit = va != prevVa || vb != prevVb;
            a.Body.Velocity = va;
            b.Body.Velocity = vb;
            if (hit)
            {
                if (va != prevVa) a.Body.ProtectionLeft = _t.StalemateProtection;
                if (vb != prevVb) b.Body.ProtectionLeft = _t.StalemateProtection;
                Emit(new CoreEvent(CoreEventKind.PlayerCollided, (sbyte)a.Index, (sbyte)b.Index, Magnitude: relSpeed));
            }

            // Anti-stalemate (GDD §1.3.1): grounded + opposing input + lack of progress + respects Nullifier
            bool bothGrounded = a.Body.Grounded && b.Body.Grounded;
            float relX = b.Body.Position.X - a.Body.Position.X;
            bool opposing = (relX >= 0f && a.Body.LastInputDir > 0 && b.Body.LastInputDir < 0)
                         || (relX <= 0f && a.Body.LastInputDir < 0 && b.Body.LastInputDir > 0);
            float combinedProgress = (MathF.Abs(a.Body.Position.X - _prevPositions[i].X)
                                    + MathF.Abs(b.Body.Position.X - _prevPositions[j].X)) / MathF.Max(dt, 1e-4f);

            if (bothGrounded && opposing && combinedProgress < _t.StalemateProgressThreshold)
            {
                _contactTime[i, j] += dt;
                if (_contactTime[i, j] >= _t.StalemateDelay)
                {
                    float s = a.Body.Position.X >= b.Body.Position.X ? 1f : -1f;
                    if (!a.HasNullifier)
                    {
                        a.Body.Velocity = new Vector2(s * _t.SeparationImpulse, a.Body.Velocity.Y);
                        a.Body.ProtectionLeft = _t.StalemateProtection;
                    }
                    if (!b.HasNullifier)
                    {
                        b.Body.Velocity = new Vector2(-s * _t.SeparationImpulse, b.Body.Velocity.Y);
                        b.Body.ProtectionLeft = _t.StalemateProtection;
                    }
                    _contactTime[i, j] = 0f;
                    Emit(new CoreEvent(CoreEventKind.StalemateTriggered, (sbyte)a.Index, (sbyte)b.Index));
                }
            }
            else
            {
                _contactTime[i, j] = 0f;
            }
        }
    }

    private void ResetPair(int i, int j)
    {
        _contactTime[i, j] = 0f;
        _ghostPairOverlap[i, j] = false;
        _deferredPairCollision[i, j] = false;
    }

    private static bool Overlap(Climber a, Climber b, out float px, out float py)
    {
        px = MathF.Min(a.RightX, b.RightX) - MathF.Max(a.LeftX, b.LeftX);
        py = MathF.Min(a.Position.Y, b.Position.Y) - MathF.Max(a.TopY, b.TopY);
        return px > 0f && py > 0f;
    }

    private void Separate(MatchPlayer a, MatchPlayer b, Vector2 d)
    {
        Vector2 half = d / 2f;
        bool aNull = a.HasNullifier && !b.HasNullifier;
        bool bNull = b.HasNullifier && !a.HasNullifier;
        bool aOk = !aNull && Free(a.Body, a.Body.Position + half);
        bool bOk = !bNull && Free(b.Body, b.Body.Position - half);

        if (aNull && Free(b.Body, b.Body.Position - d)) { b.Body.Position -= d; return; }
        if (bNull && Free(a.Body, a.Body.Position + d)) { a.Body.Position += d; return; }
        if (aOk && bOk) { a.Body.Position += half; b.Body.Position -= half; }
        else if (!aNull && Free(a.Body, a.Body.Position + d)) a.Body.Position += d;
        else if (!bNull && Free(b.Body, b.Body.Position - d)) b.Body.Position -= d;
    }

    private bool Free(Climber c, Vector2 feet)
    {
        float hw = _t.ColliderWidth / 2f;
        return Terrain.FirstOverlap(feet.X - hw, feet.Y - _t.ColliderHeight, feet.X + hw, feet.Y) < 0;
    }

    private void Emit(CoreEvent ev)
    {
        _events.Add(ev);
        EventEmitted?.Invoke(ev);
    }

    /// <summary>Capture the state clients need to draw.</summary>
    public MatchSnapshot Capture()
    {
        var ps = new PlayerSnapshot[Players.Count];
        foreach (var p in Players)
        {
            var b = p.Body;
            ps[p.Index] = new PlayerSnapshot(
                b.Position.X,
                b.Position.Y,
                (sbyte)b.Facing,
                b.Jump.ChargeQ,
                b.Jump.ChargeRising,
                p.Status,
                (byte)p.Lives.Current,
                GoalZone.TimerOf(p.Index),
                b.IsGhost,
                b.Grounded,
                b.IsWalking,
                p.Slot.Gender,
                p.NullifierLeft,
                p.DirectionLockLeft,
                (sbyte)(p.HasDirectionLock ? p.LockedDirection : 0),
                b.LastInputDir);
        }

        var tr = new TrapSnapshot[_traps.Count];
        for (int i = 0; i < _traps.Count; i++)
            tr[i] = new TrapSnapshot(_traps[i].BlockIndex, _traps[i].State, _traps[i].Timer);

        var items = Items.ActiveItems;
        var it = new ItemSnapshot[items.Count];
        for (int i = 0; i < items.Count; i++)
            it[i] = new ItemSnapshot(items[i].Id, items[i].X, items[i].Y, items[i].Type);

        return new MatchSnapshot(TickCount, Camera.Top, Outcome, (sbyte)WinnerIndex, Reason, GoalZone.Contested, (sbyte)GoalZone.HolderIndex, CurrentSectorIndex(), ps, tr, it);
    }
}
