using System;
using System.Collections.Generic;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>
/// PvE / Bot Fill AI controller. Produces the exact same <see cref="InputFrame"/>
/// a human would; obeys all collider, gravity, charge Min–Max–Min, Direction Lock,
/// and anti-stalemate rules (GDD v1.0.1 §1.2.6).
///
/// FSM states: Wait (Observe) → Walk (Position) → Charge → Airborne → Evaluate/Replan / Hold.
/// </summary>
public sealed class BotBrain
{
    private enum State { Wait, Walk, Charge, Airborne, Hold }

    private readonly NavGraph _graph;
    private readonly Match _match;
    private readonly int _index;
    private readonly Random _rng;
    private readonly Dictionary<(int, int), float> _blocked = new();
    private readonly HashSet<(int, int)> _blockedSet = new();

    private State _state = State.Wait;
    private float _waitLeft;
    private float _walkTime;
    private int _from = -1, _to = -1;
    private List<Launch> _options = new();
    private int _option;
    private Launch _launch;
    private int _chargeLeft;

    /// <summary>Create a brain for player <paramref name="index"/> of <paramref name="match"/>.</summary>
    public BotBrain(NavGraph graph, Match match, int index, Random rng)
    {
        _graph = graph;
        _match = match;
        _index = index;
        _rng = rng;
    }

    /// <summary>Current FSM state name (for HUD/debug logs).</summary>
    public string StateName => _state.ToString();

    /// <summary>Blocks the bot treats as goal: their top lies in the goal rectangle's span.</summary>
    public bool IsGoalBlock(int block) => _graph.IsGoalBlock(block, _match.Goal);

    /// <summary>Decide this tick's keys.</summary>
    public InputFrame Think(float dt)
    {
        var p = _match.Players[_index];
        Climber body = p.Body;
        TickBlocked(dt);

        if (p.Status != PlayerStatus.Active || _match.IsOver)
        {
            _state = State.Wait;
            _waitLeft = _match.Tuning.BotReactionTime;
            return InputFrame.None;
        }

        switch (_state)
        {
            case State.Charge:
                if (!body.Grounded) { _state = State.Airborne; return InputFrame.None; }
                // Abort safely if Direction Lock forbids our planned release direction
                if (body.LockedDirection == _launch.Dir)
                {
                    _state = State.Wait;
                    _waitLeft = 0.08f;
                    return new InputFrame(false, false, false);
                }
                var hold = Dir(_launch.Dir) with { Jump = true };
                if (_chargeLeft-- > 0) return hold;
                _state = State.Airborne;
                return hold with { Jump = false };

            case State.Airborne:
                if (!body.Grounded) return InputFrame.None;
                _state = State.Wait;
                _waitLeft = _match.Tuning.BotReactionTime;
                return InputFrame.None;

            case State.Hold:
                if (!body.Grounded) { _state = State.Airborne; return InputFrame.None; }
                if (!IsGoalBlock(body.GroundBlock)) { _state = State.Wait; return InputFrame.None; }
                return ThinkHoldGoal(body);

            case State.Walk:
                return DoWalk(body, dt);

            default:
                if (!body.Grounded) return InputFrame.None;
                _waitLeft -= dt;
                if (_waitLeft > 0f) return InputFrame.None;
                Plan(body);
                return InputFrame.None;
        }
    }

    private InputFrame ThinkHoldGoal(Climber body)
    {
        // Legal physical contestation inside GoalZone (§1.2.6): nudge rival overlapping GoalZone if any
        var g = _match.Goal;
        foreach (var other in _match.Players)
        {
            if (other.Index == _index || other.Status != PlayerStatus.Active || other.Body.IsGhost) continue;
            if (_match.InGoal(other))
                return WalkTo(body, other.Body.Position.X, 4f);
        }
        return WalkTo(body, (g.L + g.R) / 2f, 3f);
    }

    private void Plan(Climber body)
    {
        int cur = body.GroundBlock;
        if (IsGoalBlock(cur)) { _state = State.Hold; return; }

        int forbidden = body.LockedDirection;
        var path = _graph.FindPath(cur, IsGoalBlock, _blockedSet, n => _graph.Terrain.IsSolid(n), forbidden)
                   ?? _graph.FindPath(cur, IsGoalBlock, _blockedSet, n => _graph.Terrain.IsSolid(n), 0);

        int next = path is { Count: >= 2 } ? path[1] : HighestNeighbour(cur, forbidden);
        if (next < 0) next = HighestNeighbour(cur, 0);
        if (next < 0) { _waitLeft = 0.35f; return; }

        _from = cur;
        _to = next;
        _options = new List<Launch>();
        foreach (var opt in _graph.Launches(cur, next))
            if (opt.Dir != forbidden) _options.Add(opt);
        if (_options.Count == 0) _options.AddRange(_graph.Launches(cur, next));

        float x = body.Position.X;
        _options.Sort((a, b) => MathF.Abs(a.X - x).CompareTo(MathF.Abs(b.X - x)));
        _option = 0;
        _launch = _options[0];
        _walkTime = 0f;
        _state = State.Walk;
    }

    private int HighestNeighbour(int cur, int forbiddenDir)
    {
        int best = -1;
        foreach (int n in _graph.Neighbours(cur))
        {
            if (!_graph.Terrain.IsSolid(n) || _blockedSet.Contains((cur, n))) continue;
            if (forbiddenDir != 0)
            {
                bool anyAllowed = false;
                foreach (var l in _graph.Launches(cur, n)) if (l.Dir != forbiddenDir) { anyAllowed = true; break; }
                if (!anyAllowed) continue;
            }
            if (best < 0 || _graph.Terrain.Blocks[n].Top < _graph.Terrain.Blocks[best].Top)
                best = n;
        }
        return best;
    }

    private InputFrame DoWalk(Climber body, float dt)
    {
        if (!body.Grounded || body.GroundBlock != _from) { _state = State.Airborne; return InputFrame.None; }
        _walkTime += dt;
        if (_walkTime > 4f || !_graph.Terrain.IsSolid(_to)) { Block(_from, _to); _state = State.Wait; return InputFrame.None; }

        float dx = _launch.X - body.Position.X;
        bool stopped = MathF.Abs(body.Velocity.X) < 1f;
        float advanceBand = body.Surface == SurfaceKind.Slick ? 18f : 4.5f;
        if (stopped && MathF.Abs(dx) <= 24f && body.LockedDirection != _launch.Dir)
        {
            int n = VerifyFromHere(body);
            if (n > 0)
            {
                int jitter = _match.Tuning.BotChargeJitterTicks;
                _chargeLeft = Math.Clamp(n + _rng.Next(-jitter, jitter + 1), 1, _graph.MaxChargeTicks) - 1;
                _state = State.Charge;
                return Dir(_launch.Dir) with { Jump = true };
            }
            if (MathF.Abs(dx) <= advanceBand)
            {
                if (++_option >= _options.Count) { Block(_from, _to); _state = State.Wait; return InputFrame.None; }
                _launch = _options[_option];
            }
        }
        float tolerance = body.Surface == SurfaceKind.Slick && MathF.Abs(dx) <= 16f ? 16f : 3.5f;
        return WalkTo(body, _launch.X, tolerance);
    }

    private int VerifyFromHere(Climber body)
    {
        int max = _graph.MaxChargeTicks;
        for (int d = 0; d <= max; d++)
        foreach (int n in new[] { _launch.ChargeTicks - d, _launch.ChargeTicks + d })
        {
            if (n < 1 || n > max || (d == 0 && n != _launch.ChargeTicks)) continue;
            if (NavGraph.SimulateLanding(_graph.Terrain, _match.Tuning, _graph.Dt, body.Position, _launch.Dir, n, maxDropPx: 440f) == _to)
                return n;
        }
        return 0;
    }

    private InputFrame WalkTo(Climber body, float x, float tolerance)
    {
        float dx = x - body.Position.X;
        float decel = body.Surface == SurfaceKind.Slick ? _match.Tuning.SlickDeceleration : _match.Tuning.GroundDeceleration;
        float v = MathF.Abs(body.Velocity.X);
        float stopDist = v * v / (2f * decel);
        if (MathF.Abs(dx) <= MathF.Max(tolerance, stopDist)) return InputFrame.None;
        return Dir(MathF.Sign(dx));
    }

    private static InputFrame Dir(int d) => new(d < 0, d > 0, false);

    private void Block(int from, int to)
    {
        _blocked[(from, to)] = 6f;
        _blockedSet.Add((from, to));
    }

    private void TickBlocked(float dt)
    {
        if (_blocked.Count == 0) return;
        foreach (var key in new List<(int, int)>(_blocked.Keys))
        {
            float left = _blocked[key] - dt;
            if (left > 0f) _blocked[key] = left;
            else { _blocked.Remove(key); _blockedSet.Remove(key); }
        }
    }
}
