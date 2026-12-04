using System;
using System.Collections.Generic;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>
/// PvE bot. Produces the same <see cref="InputFrame"/> a human would; it gets no
/// extra physics. GDD v1.0.1 §1.5 (bot climbs, contests the GoalZone).
///
/// States and transitions:
/// <code>
/// Wait     --reaction time over, grounded--&gt; Walk (planned launch) | Hold (on goal block)
/// Walk     --stopped near launch X, jump verified from real X--&gt; Charge
/// Walk     --no verified jump / timeout--&gt; Wait (edge blocked for a while)
/// Charge   --held N ticks--&gt; release --&gt; Airborne
/// Charge   --knocked off ground--&gt; Airborne
/// Airborne --grounded--&gt; Wait
/// Hold     --pushed off goal block--&gt; Airborne / Wait
/// any      --not Active (pending/eliminated)--&gt; Wait, all keys released
/// </code>
/// Before charging, the bot re-simulates the jump from where it actually stands,
/// so imperfect walking does not cause misses; charge jitter (tuning) adds human error.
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

    /// <summary>Current state name (debug HUD).</summary>
    public string StateName => _state.ToString();

    /// <summary>Blocks the bot treats as goal: their top lies in the goal rectangle's span.</summary>
    public bool IsGoalBlock(int block)
    {
        if (block < 0) return false;
        var b = _graph.Terrain.Blocks[block];
        var g = _match.Goal;
        return b.Standable && b.Left < g.R && b.Right > g.L && b.Top >= g.T && b.Top <= g.B + 1f;
    }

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
                return WalkTo(body, (_match.Goal.L + _match.Goal.R) / 2f, 3f);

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

    private void Plan(Climber body)
    {
        int cur = body.GroundBlock;
        if (IsGoalBlock(cur)) { _state = State.Hold; return; }

        var path = _graph.FindPath(cur, IsGoalBlock, _blockedSet);
        int next = path is { Count: >= 2 } ? path[1] : HighestNeighbour(cur);
        if (next < 0) { _waitLeft = 0.5f; return; }

        _from = cur;
        _to = next;
        _options = new List<Launch>(_graph.Launches(cur, next));
        float x = body.Position.X;
        _options.Sort((a, b) => MathF.Abs(a.X - x).CompareTo(MathF.Abs(b.X - x)));
        _option = 0;
        _launch = _options[0];
        _walkTime = 0f;
        _state = State.Walk;
    }

    private int HighestNeighbour(int cur)
    {
        int best = -1;
        foreach (int n in _graph.Neighbours(cur))
            if (!_blockedSet.Contains((cur, n)) && (best < 0 || _graph.Terrain.Blocks[n].Top < _graph.Terrain.Blocks[best].Top))
                best = n;
        return best;
    }

    private InputFrame DoWalk(Climber body, float dt)
    {
        if (!body.Grounded || body.GroundBlock != _from) { _state = State.Airborne; return InputFrame.None; }
        _walkTime += dt;
        if (_walkTime > 4f) { Block(_from, _to); _state = State.Wait; return InputFrame.None; }

        float dx = _launch.X - body.Position.X;
        bool stopped = MathF.Abs(body.Velocity.X) < 1f;
        if (stopped && MathF.Abs(dx) <= 24f)
        {
            int n = VerifyFromHere(body);
            if (n > 0)
            {
                int jitter = _match.Tuning.BotChargeJitterTicks;
                _chargeLeft = Math.Clamp(n + _rng.Next(-jitter, jitter + 1), 1, _graph.MaxChargeTicks) - 1;
                _state = State.Charge;
                return Dir(_launch.Dir) with { Jump = true };
            }
            // Not verifiable from here: try the next planned spot, give up on the edge when none is left.
            if (++_option >= _options.Count) { Block(_from, _to); _state = State.Wait; return InputFrame.None; }
            _launch = _options[_option];
        }
        return WalkTo(body, _launch.X, 2f);
    }

    // Charge length (ticks) that lands on _to from the real position, closest to the plan; 0 if none.
    private int VerifyFromHere(Climber body)
    {
        int max = _graph.MaxChargeTicks;
        for (int d = 0; d <= max; d++)
        foreach (int n in new[] { _launch.ChargeTicks - d, _launch.ChargeTicks + d })
        {
            if (n < 1 || n > max || (d == 0 && n != _launch.ChargeTicks)) continue;
            if (NavGraph.SimulateLanding(_graph.Terrain, _match.Tuning, _graph.Dt, body.Position, _launch.Dir, n) == _to)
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

    private static InputFrame Dir(int d) => new(d < 0, d > 0, false, false);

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
