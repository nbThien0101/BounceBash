using System;
using System.Collections.Generic;
using System.Linq;
using BounceBash.Core;
using BounceBash.Gameplay;
using BounceBash.Level;
using BounceBash.Player;
using Godot;

namespace BounceBash.AI;

public enum BotFsmState
{
    Observe = 0,
    Plan = 1,
    Position = 2,
    Charge = 3,
    Airborne = 4,
    HoldGoal = 5,
    Replan = 6
}

/// <summary>
/// Local AI Bot Controller implementing GDD v1.0.1 Section 1.2.6 & ASS2 Section 8:
/// - FSM (Observe -> Plan -> Position -> Charge -> Airborne -> HoldGoal / Replan) + A* on directed Sector NavGraph.
/// - Emits ONLY legal inputs (NetMoveInput, NetJumpHeld, NetJumpReleasedBuffer) to PlayerController.
/// - Zero teleportation, zero air control, respects cyclic Min-Max-Min charge, Direction Lock, 3 HP, and GoalZone rules.
/// </summary>
public class BotController
{
    public BotFsmState State { get; private set; } = BotFsmState.Observe;
    public string? CurrentNodeId { get; private set; }
    public string? PlannedTargetNodeId { get; private set; }

    private readonly PlayerController _player;
    private readonly MapAssembler _map;
    private readonly GoalZone _goalZone;
    private readonly Random _rng;

    private readonly Dictionary<string, SectorNavNode> _nodesById = [];
    private readonly Dictionary<string, List<SectorNavEdge>> _edgesFrom = [];

    private SectorNavEdge? _activeEdge;
    private float _targetTakeoffX;
    private float _targetChargeRatio;
    private float _thinkCooldown;
    private float _stuckTimer;
    private Vector2 _lastGroundPos;
    private int _failedAttemptsOnNode;

    public BotController(PlayerController player, MapAssembler map, GoalZone goalZone, int seed)
    {
        _player = player;
        _map = map;
        _goalZone = goalZone;
        _rng = new Random(seed ^ (player.SlotIndex * 7919 + 31));
        RebuildGraphIndex();
    }

    public void RebuildGraphIndex()
    {
        _nodesById.Clear();
        _edgesFrom.Clear();

        foreach (var n in _map.AllNavNodes)
        {
            _nodesById[n.NodeId] = n;
            if (!_edgesFrom.ContainsKey(n.NodeId))
            {
                _edgesFrom[n.NodeId] = [];
            }
        }

        foreach (var e in _map.AllNavEdges)
        {
            if (!_edgesFrom.ContainsKey(e.FromNodeId))
            {
                _edgesFrom[e.FromNodeId] = [];
            }
            _edgesFrom[e.FromNodeId].Add(e);
        }
    }

    public void StepBot(float dt, IReadOnlyList<PlayerController> allPlayers)
    {
        if (_player.IsEliminated)
        {
            ClearInputs();
            return;
        }

        // Respect post-respawn jump release rule legally
        if (_player.RequireJumpReleaseAfterRespawn)
        {
            _player.NetJumpHeld = false;
            _player.NetJumpReleasedBuffer = false;
            _player.NetMoveInput = 0f;
            State = BotFsmState.Observe;
            return;
        }

        // If airborne, do NOT apply air control (strictly obeys GDD 1.2.1 & 1.2.6)
        if (_player.CurrentState == Core.PlayerState.Airborne)
        {
            _player.NetMoveInput = 0f;
            _player.NetJumpHeld = false;
            State = BotFsmState.Airborne;
            return;
        }

        if (_thinkCooldown > 0f)
        {
            _thinkCooldown -= dt;
        }

        // Check if currently inside GoalZone on Temple pedestal
        Vector2 center = _player.GlobalPosition + new Vector2(0f, -12f);
        if (_goalZone.ZoneBoundsGlobal.HasPoint(center) && _player.IsGroundedNow)
        {
            State = BotFsmState.HoldGoal;
            HandleGoalZoneBehavior(allPlayers);
            return;
        }

        switch (State)
        {
            case BotFsmState.Airborne:
            case BotFsmState.HoldGoal:
            case BotFsmState.Replan:
            case BotFsmState.Observe:
                ClearInputs();
                if (_thinkCooldown > 0f)
                {
                    return;
                }
                CurrentNodeId = FindClosestNavNode(_player.GlobalPosition);
                State = BotFsmState.Plan;
                break;

            case BotFsmState.Plan:
                PlanNextEdge();
                break;

            case BotFsmState.Position:
                StepPositioning(dt);
                break;

            case BotFsmState.Charge:
                StepCharging(dt);
                break;
        }
    }

    private void HandleGoalZoneBehavior(IReadOnlyList<PlayerController> allPlayers)
    {
        _player.NetJumpHeld = false;
        _player.NetJumpReleasedBuffer = false;

        // If contested, push/walk toward nearest opponent inside GoalZone to contest physically (no teleport/cheats)
        if (_goalZone.IsContested)
        {
            PlayerController? closestOpponent = null;
            float bestDist = float.MaxValue;
            foreach (var other in allPlayers)
            {
                if (other == _player || other.IsEliminated)
                {
                    continue;
                }
                Vector2 oCenter = other.GlobalPosition + new Vector2(0f, -12f);
                if (_goalZone.ZoneBoundsGlobal.HasPoint(oCenter))
                {
                    float d = Mathf.Abs(other.GlobalPosition.X - _player.GlobalPosition.X);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        closestOpponent = other;
                    }
                }
            }

            if (closestOpponent != null)
            {
                // Stay safely within pedestal bounds while pressuring opponent toward edge
                float dx = closestOpponent.GlobalPosition.X - _player.GlobalPosition.X;
                float distFromCenter = _player.GlobalPosition.X - _map.GoalZonePosition.X;
                if (Mathf.Abs(distFromCenter) > 52f)
                {
                    _player.NetMoveInput = distFromCenter > 0f ? -1f : 1f;
                }
                else
                {
                    _player.NetMoveInput = dx >= 0f ? 1f : -1f;
                }
                return;
            }
        }

        // Holding GoalZone uncontested: walk calmly toward safe pedestal center
        float offsetFromGoalCenter = _map.GoalZonePosition.X - _player.GlobalPosition.X;
        if (Mathf.Abs(offsetFromGoalCenter) > 10f)
        {
            _player.NetMoveInput = Mathf.Sign(offsetFromGoalCenter);
        }
        else
        {
            _player.NetMoveInput = 0f;
        }
    }

    private void PlanNextEdge()
    {
        if (string.IsNullOrEmpty(CurrentNodeId) || !_nodesById.ContainsKey(CurrentNodeId))
        {
            PlanFallbackClimb();
            return;
        }

        string goalId = "S2_GOAL";
        var pathEdge = FindFirstEdgeAStar(CurrentNodeId, goalId);

        if (pathEdge.HasValue)
        {
            var edge = pathEdge.Value;
            // Respect Direction Lock: if chosen jump direction is locked, look for alternate edge or wait briefly
            if (_player.HasDirectionLock && edge.JumpDirection == _player.LockedJumpDirection)
            {
                var alt = _edgesFrom.GetValueOrDefault(CurrentNodeId)?
                    .FirstOrDefault(e => e.JumpDirection != _player.LockedJumpDirection);
                if (alt.HasValue && !string.IsNullOrEmpty(alt.Value.ToNodeId))
                {
                    edge = alt.Value;
                }
                else
                {
                    // Wait slightly until Direction Lock expires rather than spamming cancelled jumps
                    ClearInputs();
                    _thinkCooldown = 0.25f;
                    State = BotFsmState.Observe;
                    return;
                }
            }

            var fromNode = _nodesById[edge.FromNodeId];
            float jitter = ((float)_rng.NextDouble() * 2f - 1f) * 0.02f;
            float retryOffset = _failedAttemptsOnNode > 0 ? (_failedAttemptsOnNode % 2 == 0 ? 8f : -8f) : 0f;
            float maxOffset = Mathf.Max(6f, fromNode.PlatformWidth * 0.5f - 10f);

            _activeEdge = edge;
            PlannedTargetNodeId = edge.ToNodeId;
            _targetTakeoffX = fromNode.GlobalPos.X + Mathf.Clamp(edge.TakeoffOffsetX + retryOffset, -maxOffset, maxOffset);
            _targetChargeRatio = Mathf.Clamp(edge.RecommendedCharge + jitter, 0.28f, 0.96f);
            _stuckTimer = 0f;
            _lastGroundPos = _player.GlobalPosition;
            State = BotFsmState.Position;
        }
        else
        {
            PlanFallbackClimb();
        }
    }

    private void PlanFallbackClimb()
    {
        // Dynamic recovery fallback if bot landed on a non-graph platform: jump toward nearest higher platform
        PlatformCandidate? bestAbove = null;
        float bestScore = float.MaxValue;

        foreach (var p in _map.AllRespawnPlatforms)
        {
            float dy = _player.GlobalPosition.Y - p.TopCenterGlobal.Y;
            if (dy < 25f || dy > 135f)
            {
                continue;
            }
            float dx = Mathf.Abs(p.TopCenterGlobal.X - _player.GlobalPosition.X);
            if (dx > 210f)
            {
                continue;
            }
            float score = dx + dy * 0.7f;
            if (score < bestScore)
            {
                bestScore = score;
                bestAbove = p;
            }
        }

        int dir = bestAbove.HasValue
            ? (bestAbove.Value.TopCenterGlobal.X >= _player.GlobalPosition.X ? 1 : -1)
            : (_player.GlobalPosition.X > 320f ? -1 : 1);

        if (_player.HasDirectionLock && dir == _player.LockedJumpDirection)
        {
            dir = -dir;
        }

        _activeEdge = new SectorNavEdge("FALLBACK", "TARGET", NavEdgeAction.Jump, dir, 0.78f, 1.0f);
        _targetTakeoffX = _player.GlobalPosition.X;
        _targetChargeRatio = 0.78f;
        _stuckTimer = 0f;
        _lastGroundPos = _player.GlobalPosition;
        State = BotFsmState.Charge;
    }

    private void StepPositioning(float dt)
    {
        if (!_activeEdge.HasValue)
        {
            State = BotFsmState.Replan;
            return;
        }

        _stuckTimer += dt;
        float dx = _targetTakeoffX - _player.GlobalPosition.X;
        bool settledOnSlippery = !_player.IsOnSlipperySurface || Mathf.Abs(_player.Velocity.X) < 35f || _stuckTimer > 0.85f;
        if ((Mathf.Abs(dx) <= 6.0f && settledOnSlippery) || _stuckTimer > 1.35f)
        {
            _player.NetMoveInput = _activeEdge.Value.JumpDirection;
            _player.NetJumpHeld = true;
            _stuckTimer = 0f;
            State = BotFsmState.Charge;
            return;
        }

        if (Mathf.Abs(dx) <= 6.0f)
        {
            _player.NetMoveInput = 0f;
            _player.NetJumpHeld = false;
            return;
        }

        _player.NetMoveInput = dx > 0f ? 1f : -1f;
        _player.NetJumpHeld = false;
    }

    private void StepCharging(float dt)
    {
        if (!_activeEdge.HasValue)
        {
            ClearInputs();
            State = BotFsmState.Replan;
            return;
        }

        var edge = _activeEdge.Value;
        // Abort cleanly if Direction Lock hit mid-charge
        if (_player.HasDirectionLock && edge.JumpDirection == _player.LockedJumpDirection)
        {
            _player.NetMoveInput = 0f; // Cancel charge cleanly per D-09
            _player.NetJumpHeld = false;
            _player.NetJumpReleasedBuffer = true;
            _thinkCooldown = 0.25f;
            State = BotFsmState.Replan;
            return;
        }

        _player.NetMoveInput = edge.JumpDirection;
        _player.NetJumpHeld = true;

        // Release when cyclic charge reaches target ratio (tight 0.02 tolerance so jump height matches plan)
        bool reachedTarget = _player.CurrentState == Core.PlayerState.Charging &&
                             Mathf.Abs(_player.ChargeRatio - _targetChargeRatio) <= 0.02f &&
                             _player.ChargePhaseIncreasing;

        // Safety release if cycle overshot target on rising edge
        bool overshotRising = _player.CurrentState == Core.PlayerState.Charging &&
                              _player.ChargeRatio >= _targetChargeRatio;

        if (reachedTarget || overshotRising)
        {
            _player.NetMoveInput = edge.JumpDirection;
            _player.NetJumpHeld = false;
            _player.NetJumpReleasedBuffer = true;

            if (_player.GlobalPosition.DistanceSquaredTo(_lastGroundPos) < 16f)
            {
                _failedAttemptsOnNode++;
            }
            else
            {
                _failedAttemptsOnNode = 0;
            }

            _thinkCooldown = 0.14f;
            State = BotFsmState.Observe;
        }
    }

    private string? FindClosestNavNode(Vector2 pos)
    {
        string? bestId = null;
        float bestDistSq = float.MaxValue;

        foreach (var kvp in _nodesById)
        {
            var n = kvp.Value;
            float dy = Mathf.Abs(n.GlobalPos.Y - pos.Y);
            float dx = Mathf.Abs(n.GlobalPos.X - pos.X);
            if (dy <= 26f && dx <= n.PlatformWidth * 0.55f + 18f)
            {
                float dSq = dx * dx + dy * dy * 4f;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestId = n.NodeId;
                }
            }
        }

        return bestId;
    }

    private SectorNavEdge? FindFirstEdgeAStar(string startId, string goalId)
    {
        if (startId == goalId || !_nodesById.ContainsKey(goalId))
        {
            return null;
        }

        Vector2 goalPos = _nodesById[goalId].GlobalPos;
        var open = new PriorityQueue<string, float>();
        var cameFrom = new Dictionary<string, (string Prev, SectorNavEdge Edge)>();
        var gScore = new Dictionary<string, float> { [startId] = 0f };
        var closed = new HashSet<string>();

        open.Enqueue(startId, Heuristic(_nodesById[startId].GlobalPos, goalPos));

        while (open.Count > 0)
        {
            string current = open.Dequeue();
            if (!closed.Add(current))
            {
                continue;
            }

            if (current == goalId)
            {
                // Backtrack to the first edge leaving startId
                string walk = goalId;
                SectorNavEdge? firstEdge = null;
                while (cameFrom.TryGetValue(walk, out var step))
                {
                    firstEdge = step.Edge;
                    walk = step.Prev;
                    if (walk == startId)
                    {
                        return firstEdge;
                    }
                }
                return firstEdge;
            }

            if (!_edgesFrom.TryGetValue(current, out var edges))
            {
                continue;
            }

            foreach (var edge in edges)
            {
                if (!_nodesById.ContainsKey(edge.ToNodeId) || closed.Contains(edge.ToNodeId))
                {
                    continue;
                }

                float tentativeG = gScore[current] + edge.Cost;
                if (!gScore.TryGetValue(edge.ToNodeId, out float existingG) || tentativeG < existingG)
                {
                    gScore[edge.ToNodeId] = tentativeG;
                    cameFrom[edge.ToNodeId] = (current, edge);
                    float f = tentativeG + Heuristic(_nodesById[edge.ToNodeId].GlobalPos, goalPos);
                    open.Enqueue(edge.ToNodeId, f);
                }
            }
        }

        return null;
    }

    private static float Heuristic(Vector2 a, Vector2 b)
    {
        return a.DistanceTo(b) / 120.0f;
    }

    private void ClearInputs()
    {
        _player.NetMoveInput = 0f;
        _player.NetJumpHeld = false;
        _player.NetJumpReleasedBuffer = false;
    }
}
