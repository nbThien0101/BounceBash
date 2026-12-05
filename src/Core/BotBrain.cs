using System;
using System.Collections.Generic;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>Selectable difficulty preset for AI bots.</summary>
public enum BotDifficulty : byte
{
    Easy = 0,
    Medium = 1,
    Hard = 2,
}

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
    private readonly record struct LaunchPlan(Launch Launch, int Margin);

    private readonly NavGraph _graph;
    private readonly Match _match;
    private readonly int _index;
    private readonly Random _rng;
    private readonly BotDifficulty _difficulty;
    private readonly Dictionary<(int, int), float> _blocked = new();
    private readonly HashSet<(int, int)> _blockedSet = new();

    private State _state = State.Wait;
    private float _waitLeft;
    private float _walkTime;
    private float _stuckWalkTime;
    private float _lastWalkX;
    private float _itemWalkTime;
    private float _itemStuckTime;
    private float _lastItemWalkX;
    private int _itemBlock = -1;
    private int _lastItemId = -1;
    private int _from = -1, _to = -1;
    private List<LaunchPlan> _options = new();
    private int _option;
    private LaunchPlan _launchPlan;
    private int _chargeLeft;
    private float _contestTime;
    private float _contestThreshold;

    /// <summary>Create a brain for player <paramref name="index"/> of <paramref name="match"/>.</summary>
    public BotBrain(NavGraph graph, Match match, int index, Random rng, BotDifficulty difficulty = BotDifficulty.Medium)
    {
        _graph = graph;
        _match = match;
        _index = index;
        _rng = rng;
        _difficulty = difficulty;
        _contestThreshold = NextContestThreshold();
    }

    /// <summary>Configured AI difficulty preset.</summary>
    public BotDifficulty Difficulty => _difficulty;

    /// <summary>Reaction delay between landings and re-plans after scaling by <see cref="Difficulty"/>.</summary>
    public float EffectiveReactionTime => _difficulty switch
    {
        BotDifficulty.Easy => MathF.Max(0.42f, _match.Tuning.BotReactionTime * 1.9f),
        BotDifficulty.Hard => MathF.Min(0.08f, _match.Tuning.BotReactionTime * 0.32f),
        _ => _match.Tuning.BotReactionTime,
    };

    /// <summary>Random release-tick jitter applied at launch after scaling by <see cref="Difficulty"/>.</summary>
    public int EffectiveChargeJitterTicks => _difficulty switch
    {
        BotDifficulty.Easy => _match.Tuning.BotChargeJitterTicks > 0 ? _match.Tuning.BotChargeJitterTicks + 2 : 0,
        BotDifficulty.Hard => 0,
        _ => _match.Tuning.BotChargeJitterTicks,
    };

    private float NextContestThreshold() => _difficulty switch
    {
        BotDifficulty.Easy => 1.5f + (float)_rng.NextDouble() * 1.0f,
        BotDifficulty.Hard => 0.35f + (float)_rng.NextDouble() * 0.5f,
        _ => 0.8f + (float)_rng.NextDouble() * 0.9f,
    };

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
            _waitLeft = EffectiveReactionTime;
            _contestTime = 0f;
            _itemWalkTime = 0f;
            _itemStuckTime = 0f;
            _stuckWalkTime = 0f;
            return InputFrame.None;
        }

        switch (_state)
        {
            case State.Charge:
                if (!body.Grounded) { _state = State.Airborne; return InputFrame.None; }
                // Abort safely if Direction Lock forbids our planned release direction or Jump requires repress
                if (body.LockedDirection == _launchPlan.Launch.Dir || body.Jump.RequireRepress)
                {
                    _state = State.Wait;
                    _waitLeft = 0.05f;
                    return InputFrame.None;
                }
                var hold = Dir(_launchPlan.Launch.Dir) with { Jump = true };
                if (_chargeLeft-- > 0) return hold;
                _state = State.Airborne;
                return hold with { Jump = false };

            case State.Airborne:
                if (!body.Grounded)
                {
                    _itemWalkTime = 0f;
                    return InputFrame.None;
                }
                _state = State.Wait;
                _waitLeft = EffectiveReactionTime;
                if (GuardPlatformEdge(body, out var landSave)) return landSave;
                return InputFrame.None;

            case State.Hold:
                if (!body.Grounded) { _contestTime = 0f; _state = State.Airborne; return InputFrame.None; }
                if (!IsGoalBlock(body.GroundBlock)) { _contestTime = 0f; _state = State.Wait; return InputFrame.None; }
                return ThinkHoldGoal(p, body, dt);

            case State.Walk:
                return DoWalk(p, body, dt);

            default:
                if (!body.Grounded)
                {
                    _itemWalkTime = 0f;
                    return InputFrame.None;
                }
                if (GuardPlatformEdge(body, out var waitSave)) return waitSave;
                if (TryWalkToSamePlatformItem(p, body, dt, inGoalOnly: false, out var waitItem)) return waitItem;
                _waitLeft -= dt;
                if (_waitLeft > 0f) return InputFrame.None;
                Plan(body);
                if (_state == State.Walk) return DoWalk(p, body, dt);
                return InputFrame.None;
        }
    }

    private bool GuardPlatformEdge(Climber body, out InputFrame saveInput)
    {
        saveInput = InputFrame.None;
        if (!body.Grounded || body.GroundBlock < 0 || body.GroundBlock >= _graph.Terrain.Blocks.Count) return false;
        if (body.ProtectionLeft > 0f || MathF.Abs(body.Velocity.X) < 12f) return false;

        Block b = _graph.Terrain.Blocks[body.GroundBlock];
        float decel = body.Surface == SurfaceKind.Slick ? _match.Tuning.SlickDeceleration : _match.Tuning.GroundDeceleration;
        float stopDist = (body.Velocity.X * body.Velocity.X) / (2f * decel);
        float predictedX = body.Position.X + MathF.Sign(body.Velocity.X) * stopDist;
        float minSafe = b.Left + 2f;
        float maxSafe = b.Right - 2f;
        if (predictedX < minSafe || predictedX > maxSafe)
        {
            saveInput = Dir(-MathF.Sign(body.Velocity.X));
            return true;
        }
        return false;
    }

    private bool TryWalkToSamePlatformItem(MatchPlayer player, Climber body, float dt, bool inGoalOnly, out InputFrame walkInput)
    {
        walkInput = InputFrame.None;
        if (_match.Mode != MatchMode.Versus || !body.Grounded || body.ProtectionLeft > 0f) return false;
        if (body.GroundBlock < 0 || body.GroundBlock >= _graph.Terrain.Blocks.Count) return false;

        if (_itemBlock != body.GroundBlock)
        {
            _itemBlock = body.GroundBlock;
            _itemWalkTime = 0f;
            _itemStuckTime = 0f;
            _lastItemWalkX = body.Position.X;
            _lastItemId = -1;
        }

        Block b = _graph.Terrain.Blocks[body.GroundBlock];
        float hw = _match.Tuning.ColliderWidth * 0.5f;
        var goal = _match.Goal;

        WorldItem? bestItem = null;
        float bestDist = float.PositiveInfinity;
        foreach (var item in _match.Items.ActiveItems)
        {
            if (!item.Active) continue;
            if (item.Type == ItemEffectType.Recovery && player.Lives.Current >= _match.Tuning.MaxHp) continue;
            if (item.Type == ItemEffectType.KineticNullifier && player.HasNullifier) continue;
            if (item.X < b.Left - 4f || item.X > b.Right + 4f) continue;
            if (item.Y < b.Top - 33f || item.Y > b.Top + 6f) continue;
            if (inGoalOnly && (item.X < goal.L - 8f || item.X > goal.R + 8f)) continue;

            float d = MathF.Abs(item.X - body.Position.X);
            if (d < bestDist)
            {
                bestDist = d;
                bestItem = item;
            }
        }

        if (bestItem is null)
        {
            _itemWalkTime = 0f;
            _itemStuckTime = 0f;
            _lastItemId = -1;
            return false;
        }

        if (bestItem.Id != _lastItemId)
        {
            _lastItemId = bestItem.Id;
            _itemWalkTime = 0f;
            _itemStuckTime = 0f;
            _lastItemWalkX = body.Position.X;
        }

        if (_itemWalkTime >= 1.4f) return false;
        _itemWalkTime += dt;

        float minX = b.Left + hw + 2f;
        float maxX = b.Right - hw - 2f;
        float targetX = minX <= maxX ? Math.Clamp(bestItem.X, minX, maxX) : (b.Left + b.Right) * 0.5f;
        walkInput = WalkTo(body, targetX, 2.5f);
        if (walkInput.Left || walkInput.Right)
        {
            if (MathF.Abs(body.Position.X - _lastItemWalkX) < 1.5f)
            {
                _itemStuckTime += dt;
                if (_itemStuckTime >= 0.45f)
                {
                    _itemWalkTime = 1.4f;
                    _itemStuckTime = 0f;
                    return false;
                }
            }
            else
            {
                _itemStuckTime = 0f;
                _lastItemWalkX = body.Position.X;
            }
            return true;
        }
        return false;
    }

    private InputFrame ThinkHoldGoal(MatchPlayer player, Climber body, float dt)
    {
        if (GuardPlatformEdge(body, out var holdSave)) return holdSave;
        if (TryWalkToSamePlatformItem(player, body, dt, inGoalOnly: true, out var holdItem)) return holdItem;

        // Legal physical contestation inside GoalZone (§1.2.6): push rival outward and bump if stalled
        var g = _match.Goal;
        float goalCenter = (g.L + g.R) * 0.5f;
        foreach (var other in _match.Players)
        {
            if (other.Index == _index || other.Status != PlayerStatus.Active || other.Body.IsGhost) continue;
            if (_match.InGoal(other))
            {
                _contestTime += dt;
                if (_contestTime >= _contestThreshold)
                {
                    int dir = other.Body.Position.X >= body.Position.X ? 1 : -1;
                    _contestTime = 0f;
                    _contestThreshold = NextContestThreshold();
                    if (body.LockedDirection != dir && !body.Jump.RequireRepress && !body.Jump.IsInLandingRecovery)
                    {
                        int ticks = _rng.Next(3, 8);
                        _launchPlan = new LaunchPlan(new Launch(body.Position.X, dir, ticks), 3);
                        _chargeLeft = ticks - 1;
                        _state = State.Charge;
                        return Dir(dir) with { Jump = true };
                    }
                }
                // Walk from the center side toward the rival to push them outward off GoalZone
                float targetX = MathF.Abs(body.Position.X - goalCenter) <= MathF.Abs(other.Body.Position.X - goalCenter) + 6f
                    ? other.Body.Position.X
                    : (other.Body.Position.X >= goalCenter ? other.Body.Position.X - 6f : other.Body.Position.X + 6f);
                return WalkTo(body, Math.Clamp(targetX, g.L + 4f, g.R - 4f), 2f);
            }
        }
        _contestTime = 0f;
        return WalkTo(body, goalCenter, 3f);
    }

    private float BlockCrowdPenalty(int block)
    {
        if (IsGoalBlock(block) || block < 0 || block >= _graph.Terrain.Blocks.Count) return 0f;
        Block b = _graph.Terrain.Blocks[block];
        float penalty = 0f;
        foreach (var other in _match.Players)
        {
            if (other.Index == _index || other.Status != PlayerStatus.Active || other.Body.IsGhost) continue;
            if (other.Body.Grounded && other.Body.GroundBlock == block)
                penalty += 2.5f;
            else if (!other.Body.Grounded
                && other.Body.Position.X >= b.Left - 8f && other.Body.Position.X <= b.Right + 8f
                && other.Body.Position.Y >= b.Top - 48f && other.Body.Position.Y <= b.Top + 12f)
                penalty += 1.25f;
        }
        return penalty;
    }

    private bool ClearBlockedFrom(int from)
    {
        var toRemove = new List<(int, int)>();
        foreach (var key in _blocked.Keys)
            if (key.Item1 == from) toRemove.Add(key);
        if (toRemove.Count == 0) return false;
        foreach (var key in toRemove)
        {
            _blocked.Remove(key);
            _blockedSet.Remove(key);
        }
        return true;
    }

    private void Plan(Climber body)
    {
        int cur = body.GroundBlock;
        if (IsGoalBlock(cur)) { _state = State.Hold; return; }

        int forbidden = body.LockedDirection;
        var path = _graph.FindPath(cur, IsGoalBlock, _blockedSet, n => _graph.Terrain.IsSolid(n), forbidden, BlockCrowdPenalty);
        int next = path is { Count: >= 2 } ? path[1] : HighestNeighbour(cur, forbidden);
        if (next < 0 && ClearBlockedFrom(cur))
        {
            path = _graph.FindPath(cur, IsGoalBlock, _blockedSet, n => _graph.Terrain.IsSolid(n), forbidden, BlockCrowdPenalty);
            next = path is { Count: >= 2 } ? path[1] : HighestNeighbour(cur, forbidden);
        }
        if (next < 0)
        {
            _waitLeft = forbidden != 0 ? 0.2f : 0.25f;
            _state = State.Wait;
            return;
        }

        _from = cur;
        _to = next;

        var raw = new List<Launch>();
        foreach (var opt in _graph.Launches(cur, next))
            if (opt.Dir != forbidden) raw.Add(opt);
        if (raw.Count == 0)
        {
            if (forbidden == 0) Block(cur, next);
            _waitLeft = 0.2f;
            _state = State.Wait;
            return;
        }

        // Group by takeoff spot & direction to find widest contiguous charge window (Margin)
        var groups = new Dictionary<(float X, int Dir), List<int>>();
        foreach (var opt in raw)
        {
            var key = (opt.X, opt.Dir);
            if (!groups.TryGetValue(key, out var ticks))
            {
                ticks = new List<int>();
                groups[key] = ticks;
            }
            ticks.Add(opt.ChargeTicks);
        }

        _options = new List<LaunchPlan>(groups.Count);
        foreach (var ((optX, optDir), ticks) in groups)
        {
            ticks.Sort();
            var (centerTick, runLen) = BestContiguousWindow(ticks);
            _options.Add(new LaunchPlan(new Launch(optX, optDir, centerTick), runLen));
        }

        Block curBlock = _graph.Terrain.Blocks[cur];
        float hw = _match.Tuning.ColliderWidth * 0.5f;
        float posX = body.Position.X;
        float Score(LaunchPlan lp)
        {
            bool edgeSafe = lp.Launch.X >= curBlock.Left + hw + 5f && lp.Launch.X <= curBlock.Right - hw - 5f;
            float score = MathF.Min(lp.Margin, 6) * 14f + (edgeSafe ? 10f : 0f) - MathF.Abs(lp.Launch.X - posX) * 0.45f;
            foreach (var other in _match.Players)
            {
                if (other.Index == _index || other.Status != PlayerStatus.Active || other.Body.IsGhost) continue;
                if (!other.Body.Grounded || other.Body.GroundBlock != cur) continue;
                float ox = other.Body.Position.X;
                if (MathF.Abs(lp.Launch.X - ox) < 24f) score -= 32f;
                if ((ox - posX) * (lp.Launch.X - ox) > 0f && MathF.Abs(ox - posX) < MathF.Abs(lp.Launch.X - posX))
                    score -= 24f;
            }
            return score;
        }
        _options.Sort((a, b) => Score(b).CompareTo(Score(a)));

        _option = (_difficulty == BotDifficulty.Easy && _options.Count > 1 && _match.Tuning.BotChargeJitterTicks > 0 && _rng.NextDouble() < 0.35) ? 1 : 0;
        _launchPlan = _options[_option];
        _walkTime = 0f;
        _stuckWalkTime = 0f;
        _lastWalkX = posX;
        _state = State.Walk;
    }

    private static (int CenterTick, int RunLen) BestContiguousWindow(List<int> sortedTicks)
    {
        int bestStart = 0, bestLen = 1;
        int curStart = 0, curLen = 1;
        for (int i = 1; i < sortedTicks.Count; i++)
        {
            if (sortedTicks[i] == sortedTicks[i - 1] + 1)
            {
                curLen++;
            }
            else if (sortedTicks[i] > sortedTicks[i - 1])
            {
                if (curLen > bestLen) { bestStart = curStart; bestLen = curLen; }
                curStart = i;
                curLen = 1;
            }
        }
        if (curLen > bestLen) { bestStart = curStart; bestLen = curLen; }
        int center = sortedTicks[bestStart + bestLen / 2];
        return (center, bestLen);
    }

    private int HighestNeighbour(int cur, int forbiddenDir)
    {
        int best = -1;
        float bestScore = float.PositiveInfinity;
        foreach (int n in _graph.Neighbours(cur))
        {
            if (!_graph.Terrain.IsSolid(n) || _blockedSet.Contains((cur, n))) continue;
            if (forbiddenDir != 0)
            {
                bool anyAllowed = false;
                foreach (var l in _graph.Launches(cur, n)) if (l.Dir != forbiddenDir) { anyAllowed = true; break; }
                if (!anyAllowed) continue;
            }
            float score = _graph.Terrain.Blocks[n].Top + BlockCrowdPenalty(n) * 24f;
            if (best < 0 || score < bestScore)
            {
                best = n;
                bestScore = score;
            }
        }
        return best;
    }

    private InputFrame DoWalk(MatchPlayer player, Climber body, float dt)
    {
        if (!body.Grounded || body.GroundBlock != _from) { _state = State.Airborne; return InputFrame.None; }
        if ((body.Surface == SurfaceKind.Slick || MathF.Abs(body.Velocity.X) > _match.Tuning.WalkSpeed + 5f)
            && GuardPlatformEdge(body, out var walkSave))
            return walkSave;
        if (TryWalkToSamePlatformItem(player, body, dt, inGoalOnly: false, out var walkItem)) return walkItem;

        _walkTime += dt;
        if (_walkTime > 4f || !_graph.Terrain.IsSolid(_to)) { Block(_from, _to); _state = State.Wait; return InputFrame.None; }

        if (body.LockedDirection != 0 && body.LockedDirection == _launchPlan.Launch.Dir)
        {
            int allowedIdx = -1;
            for (int i = _option + 1; i < _options.Count; i++)
            {
                if (_options[i].Launch.Dir != body.LockedDirection)
                {
                    allowedIdx = i;
                    break;
                }
            }
            if (allowedIdx >= 0)
            {
                _option = allowedIdx;
                _launchPlan = _options[allowedIdx];
                _stuckWalkTime = 0f;
                _lastWalkX = body.Position.X;
            }
            else
            {
                _state = State.Wait;
                _waitLeft = 0.08f;
                return InputFrame.None;
            }
        }

        float dx = _launchPlan.Launch.X - body.Position.X;
        bool stopped = MathF.Abs(body.Velocity.X) < 1f;
        float advanceBand = body.Surface == SurfaceKind.Slick ? 18f : 4.5f;
        if (stopped && MathF.Abs(dx) <= 24f && body.LockedDirection != _launchPlan.Launch.Dir)
        {
            if (body.Jump.RequireRepress || body.Jump.IsInLandingRecovery)
                return InputFrame.None;

            int n = VerifyFromHere(body, out int margin);
            if (n > 0 && (MathF.Abs(dx) <= advanceBand || (MathF.Abs(dx) <= 18f && margin >= Math.Min(3, _launchPlan.Margin))))
            {
                int jitter = EffectiveChargeJitterTicks;
                _chargeLeft = Math.Clamp(n + _rng.Next(-jitter, jitter + 1), 1, _graph.MaxChargeTicks) - 1;
                _state = State.Charge;
                return Dir(_launchPlan.Launch.Dir) with { Jump = true };
            }
            if (MathF.Abs(dx) <= advanceBand)
            {
                if (++_option >= _options.Count) { Block(_from, _to); _state = State.Wait; return InputFrame.None; }
                _launchPlan = _options[_option];
                _stuckWalkTime = 0f;
                dx = _launchPlan.Launch.X - body.Position.X;
            }
        }

        float tolerance = body.Surface == SurfaceKind.Slick && MathF.Abs(dx) <= 16f ? 16f : 3.5f;
        InputFrame cmd = WalkTo(body, _launchPlan.Launch.X, tolerance);
        if (body.ProtectionLeft <= 0f)
        {
            if (MathF.Abs(body.Position.X - _lastWalkX) < 1.5f)
            {
                _stuckWalkTime += dt;
                if (_stuckWalkTime >= 0.45f)
                {
                    _stuckWalkTime = 0f;
                    _lastWalkX = body.Position.X;
                    int nextIdx = -1;
                    if (cmd.Left || cmd.Right)
                    {
                        int blockedDir = cmd.Right ? 1 : -1;
                        for (int i = _option + 1; i < _options.Count; i++)
                        {
                            if (_options[i].Launch.Dir == body.LockedDirection) continue;
                            float altDx = _options[i].Launch.X - body.Position.X;
                            if (MathF.Abs(altDx) < 3f || MathF.Sign(altDx) != blockedDir)
                            {
                                nextIdx = i;
                                break;
                            }
                        }
                    }
                    if (nextIdx < 0)
                    {
                        for (int i = _option + 1; i < _options.Count; i++)
                        {
                            if (_options[i].Launch.Dir != body.LockedDirection)
                            {
                                nextIdx = i;
                                break;
                            }
                        }
                    }
                    if (nextIdx < 0)
                    {
                        Block(_from, _to);
                        _state = State.Wait;
                        return InputFrame.None;
                    }
                    _option = nextIdx;
                    _launchPlan = _options[_option];
                    dx = _launchPlan.Launch.X - body.Position.X;
                    tolerance = body.Surface == SurfaceKind.Slick && MathF.Abs(dx) <= 16f ? 16f : 3.5f;
                    cmd = WalkTo(body, _launchPlan.Launch.X, tolerance);
                }
            }
            else
            {
                _stuckWalkTime = 0f;
                _lastWalkX = body.Position.X;
            }
        }
        else
        {
            _stuckWalkTime = 0f;
            _lastWalkX = body.Position.X;
        }
        return cmd;
    }

    private int VerifyFromHere(Climber body, out int margin)
    {
        int max = _graph.MaxChargeTicks;
        int dir = _launchPlan.Launch.Dir;
        int preferred = _launchPlan.Launch.ChargeTicks;
        int bestCenter = 0, bestLen = 0, bestDist = int.MaxValue;
        int curStart = 0, curLen = 0;

        for (int n = 1; n <= max; n++)
        {
            if (NavGraph.SimulateLanding(_graph.Terrain, _match.Tuning, _graph.Dt, body.Position, dir, n, maxDropPx: 440f) == _to)
            {
                if (curLen == 0) curStart = n;
                curLen++;
            }
            else if (curLen > 0)
            {
                int center = curStart + curLen / 2;
                int dist = Math.Abs(center - preferred);
                if (curLen > bestLen || (curLen == bestLen && dist < bestDist))
                {
                    bestLen = curLen;
                    bestCenter = center;
                    bestDist = dist;
                }
                curLen = 0;
            }
        }
        if (curLen > 0)
        {
            int center = curStart + curLen / 2;
            int dist = Math.Abs(center - preferred);
            if (curLen > bestLen || (curLen == bestLen && dist < bestDist))
            {
                bestLen = curLen;
                bestCenter = center;
            }
        }

        margin = bestLen;
        return bestCenter;
    }

    private InputFrame WalkTo(Climber body, float x, float tolerance)
    {
        float dx = x - body.Position.X;
        if (MathF.Abs(dx) <= tolerance) return InputFrame.None;
        int wantDir = MathF.Sign(dx);
        if (MathF.Sign(body.Velocity.X) == wantDir)
        {
            float decel = body.Surface == SurfaceKind.Slick ? _match.Tuning.SlickDeceleration : _match.Tuning.GroundDeceleration;
            float v = MathF.Abs(body.Velocity.X);
            float stopDist = v * v / (2f * decel);
            if (MathF.Abs(dx) <= stopDist) return InputFrame.None;
        }
        return Dir(wantDir);
    }

    private static InputFrame Dir(int d) => new(d < 0, d > 0, false);

    private void Block(int from, int to)
    {
        _blocked[(from, to)] = 2.5f;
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
