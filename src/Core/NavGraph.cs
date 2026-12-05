using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace BounceBash.Core;

/// <summary>A jump that the planner verified by simulation.</summary>
/// <param name="X">Feet X to launch from (px).</param>
/// <param name="Dir">Direction held at release (−1/+1).</param>
/// <param name="ChargeTicks">Ticks Jump is held, counting the tick charging starts.</param>
public readonly record struct Launch(float X, int Dir, int ChargeTicks);

/// <summary>
/// Platform graph for the bot. Nodes are standable blocks; an edge A→B exists
/// when a jump from A, simulated with the real <see cref="Climber"/> rules,
/// lands on B. Built once per match on the host. GDD v1.0.1 §1.2.6.
/// </summary>
public sealed class NavGraph
{
    private readonly Dictionary<(int, int), List<Launch>> _launches = new();
    private readonly List<int>[] _out;

    private NavGraph(Terrain terrain, Tuning tuning, float dt)
    {
        Terrain = terrain;
        Tuning = tuning;
        Dt = dt;
        _out = new List<int>[terrain.Blocks.Count];
        for (int i = 0; i < _out.Length; i++) _out[i] = new List<int>();
    }

    /// <summary>Geometry the graph was built on.</summary>
    public Terrain Terrain { get; }

    /// <summary>Tuning used for the simulations.</summary>
    public Tuning Tuning { get; }

    /// <summary>Physics tick (s).</summary>
    public float Dt { get; }

    /// <summary>Most charge ticks worth trying: one full rise of the charge curve.</summary>
    public int MaxChargeTicks => (int)MathF.Round(Tuning.ChargeUpTime / Dt) + 1;

    /// <summary>Blocks reachable from <paramref name="from"/> in one jump.</summary>
    public IReadOnlyList<int> Neighbours(int from) => from >= 0 && from < _out.Length ? _out[from] : Array.Empty<int>();

    /// <summary>Verified launches from one block to another.</summary>
    public IReadOnlyList<Launch> Launches(int from, int to) =>
        _launches.TryGetValue((from, to), out var l) ? l : Array.Empty<Launch>();

    /// <summary>Build by sampling launch spots every <paramref name="sampleStep"/> px, both directions, every charge length.</summary>
    public static NavGraph Build(Terrain terrain, Tuning tuning, float dt, float sampleStep = 8f)
    {
        var g = new NavGraph(terrain, tuning, dt);
        float hw = tuning.ColliderWidth / 2f;
        int maxTicks = g.MaxChargeTicks;
        int blockCount = terrain.Blocks.Count;
        bool hasSlick = false;
        for (int i = 0; i < blockCount; i++)
        {
            if (terrain.Blocks[i].Standable && terrain.Blocks[i].Surface == SurfaceKind.Slick)
            {
                hasSlick = true;
                break;
            }
        }
        var perBlock = new List<(int To, Launch Launch)>?[blockCount];

        Parallel.For(0, blockCount, from =>
        {
            Block b = terrain.Blocks[from];
            if (!b.Standable) return;
            var local = new List<(int To, Launch Launch)>();
            for (float x = b.Left + hw + 1f; x <= b.Right - hw - 1f; x += sampleStep)
            {
                if (terrain.FirstOverlap(x - hw, b.Top - tuning.ColliderHeight, x + hw, b.Top) >= 0) continue;
                foreach (int dir in new[] { -1, 1 })
                for (int n = 1; n <= maxTicks; n++)
                {
                    var feet = new Vector2(x, b.Top);
                    int to = SimulateLanding(terrain, tuning, dt, feet, dir, n, maxDropPx: 440f);
                    if (to >= 0 && to != from && terrain.Blocks[to].Standable)
                        local.Add((to, new Launch(x, dir, n)));

                    if (hasSlick)
                    {
                        int braked = SimulateLandingCore(terrain, tuning, dt, feet, dir, n, 240, 440f, slickBrake: true);
                        if (braked >= 0 && braked != from && braked != to && terrain.Blocks[braked].Standable)
                            local.Add((braked, new Launch(x, dir, n)));
                    }
                }
            }
            if (local.Count > 0) perBlock[from] = local;
        });

        for (int from = 0; from < blockCount; from++)
        {
            var local = perBlock[from];
            if (local is null) continue;
            foreach (var (to, launch) in local)
                AddLaunch(g, from, to, launch);
        }
        return g;
    }

    private static void AddLaunch(NavGraph g, int from, int to, Launch launch)
    {
        if (!g._launches.TryGetValue((from, to), out var list))
        {
            list = new List<Launch>();
            g._launches[(from, to)] = list;
            g._out[from].Add(to);
        }
        list.Add(launch);
    }

    /// <summary>
    /// Simulate one jump from standstill at <paramref name="feet"/>: settle, hold Jump+dir for
    /// <paramref name="chargeTicks"/> ticks, release Jump holding dir, then no keys until landing.
    /// Returns the block landed on, or −1 (fell out / timed out / never launched).
    /// </summary>
    public static int SimulateLanding(
        Terrain terrain,
        Tuning tuning,
        float dt,
        Vector2 feet,
        int dir,
        int chargeTicks,
        int maxAirTicks = 240,
        float maxDropPx = float.PositiveInfinity) =>
        SimulateLandingCore(terrain, tuning, dt, feet, dir, chargeTicks, maxAirTicks, maxDropPx, slickBrake: false);

    private static int SimulateLandingCore(
        Terrain terrain,
        Tuning tuning,
        float dt,
        Vector2 feet,
        int dir,
        int chargeTicks,
        int maxAirTicks,
        float maxDropPx,
        bool slickBrake)
    {
        if (chargeTicks < 1) return -1;
        float hw = tuning.ColliderWidth / 2f;
        float h = tuning.ColliderHeight;
        int headroom = terrain.FirstOverlap(feet.X - hw, feet.Y - h, feet.X + hw, feet.Y);
        int under = terrain.FirstOverlap(feet.X - hw, feet.Y - h + 0.5f, feet.X + hw, feet.Y + 0.5f);
        if (headroom >= 0 || under < 0 || MathF.Abs(terrain.Blocks[under].Top - feet.Y) > 1e-4f)
            return SimulateLandingFallback(terrain, tuning, dt, feet, dir, chargeTicks, maxAirTicks, maxDropPx);

        float chargeTime = 0f;
        for (int i = 1; i < chargeTicks; i++) chargeTime += dt;

        Vector2 v = JumpController.LaunchVelocity(dir, ChargeCurve.VerticalSpeed(chargeTime, tuning), 0f, tuning);
        Vector2 p = feet;
        bool grounded = false;
        int groundBlock = -1;
        SurfaceKind surface = SurfaceKind.Normal;
        float dropLimit = feet.Y + maxDropPx;
        float outOfBoundsY = terrain.Height + 64f;

        // Release tick (Grounded becomes false before Move, so wasGrounded = false)
        StepJumpBody(terrain, tuning, dt, hw, h, ref p, ref v, ref grounded, ref groundBlock, ref surface);
        if (grounded) return -1;

        for (int i = 0; i < maxAirTicks; i++)
        {
            if (grounded)
            {
                if (slickBrake && surface == SurfaceKind.Slick && groundBlock >= 0 && MathF.Abs(v.X) >= 12f)
                {
                    Block gb = terrain.Blocks[groundBlock];
                    float stopDist = (v.X * v.X) / (2f * tuning.SlickDeceleration);
                    float predictedX = p.X + MathF.Sign(v.X) * stopDist;
                    if (predictedX < gb.Left + 2f || predictedX > gb.Right - 2f)
                        v.X = -MathF.Sign(v.X) * tuning.WalkSpeed;
                    else
                        v.X = MathF.Sign(v.X) * MathF.Max(0f, MathF.Abs(v.X) - tuning.SlickDeceleration * dt);
                }
                else
                {
                    float decel = surface == SurfaceKind.Slick ? tuning.SlickDeceleration : tuning.GroundDeceleration;
                    v.X = MathF.Sign(v.X) * MathF.Max(0f, MathF.Abs(v.X) - decel * dt);
                }
            }

            StepJumpBody(terrain, tuning, dt, hw, h, ref p, ref v, ref grounded, ref groundBlock, ref surface);
            if (grounded && MathF.Abs(v.X) < 1f) return groundBlock;
            if (p.Y > outOfBoundsY || p.Y > dropLimit) return -1;
        }
        return -1;
    }

    private static void StepJumpBody(
        Terrain terrain,
        Tuning tuning,
        float dt,
        float hw,
        float h,
        ref Vector2 p,
        ref Vector2 v,
        ref bool grounded,
        ref int groundBlock,
        ref SurfaceKind surface)
    {
        v.Y = MathF.Min(v.Y + tuning.Gravity * dt, tuning.MaxFallSpeed);
        bool wasGrounded = grounded;
        grounded = false;
        groundBlock = -1;

        float dx = v.X * dt;
        if (dx != 0f)
        {
            p.X += dx;
            int hit = terrain.FirstOverlap(p.X - hw, p.Y - h, p.X + hw, p.Y);
            if (hit >= 0)
            {
                Block b = terrain.Blocks[hit];
                p.X = dx > 0f ? b.Left - hw : b.Right + hw;
                v.X = wasGrounded ? 0f : -MathF.Sign(dx) * MathF.Max(MathF.Abs(v.X) * tuning.RestitutionWall, tuning.MinWallBounce);
            }
        }

        float dy = v.Y * dt;
        if (dy != 0f)
        {
            p.Y += dy;
            int hit = terrain.FirstOverlap(p.X - hw, p.Y - h, p.X + hw, p.Y);
            if (hit >= 0)
            {
                Block b = terrain.Blocks[hit];
                if (dy > 0f)
                {
                    p.Y = b.Top;
                    v.Y = 0f;
                    if (!wasGrounded && b.Surface == SurfaceKind.Normal)
                        v.X = 0f;
                    grounded = true;
                    groundBlock = hit;
                    surface = b.Surface;
                }
                else
                {
                    p.Y = b.Bottom + h;
                    v.Y = -v.Y * tuning.RestitutionCeiling;
                }
            }
        }
    }

    private static int SimulateLandingFallback(
        Terrain terrain,
        Tuning tuning,
        float dt,
        Vector2 feet,
        int dir,
        int chargeTicks,
        int maxAirTicks,
        float maxDropPx)
    {
        var c = new Climber(tuning, feet);
        int settle = (int)MathF.Ceiling(tuning.LandingRecovery / dt) + 2;
        for (int i = 0; i < settle; i++) c.Step(InputFrame.None, terrain, dt);
        if (!c.Grounded) return -1;

        var hold = new InputFrame(dir < 0, dir > 0, true);
        for (int i = 0; i < chargeTicks; i++) c.Step(hold, terrain, dt);
        c.Step(hold with { Jump = false }, terrain, dt);
        if (c.Grounded) return -1;

        float dropLimit = feet.Y + maxDropPx;
        for (int i = 0; i < maxAirTicks; i++)
        {
            c.Step(InputFrame.None, terrain, dt);
            if (c.Grounded && MathF.Abs(c.Velocity.X) < 1f) return c.GroundBlock;
            if (c.Position.Y > terrain.Height + 64f || c.Position.Y > dropLimit) return -1;
        }
        return -1;
    }

    /// <summary>Fewest-jumps (BFS) or crowd-weighted (Dijkstra) path to any goal block, or null.</summary>
    public List<int>? FindPath(
        int from,
        Func<int, bool> isGoal,
        ISet<(int, int)>? blocked = null,
        Func<int, bool>? isNodeAvailable = null,
        int forbiddenDir = 0,
        Func<int, float>? nodePenalty = null)
    {
        if (from < 0 || from >= _out.Length) return null;
        var prev = new int[_out.Length];
        Array.Fill(prev, -2);
        prev[from] = -1;

        if (nodePenalty is null)
        {
            var queue = new Queue<int>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                if (isGoal(cur))
                {
                    var path = new List<int>();
                    for (int n = cur; n != -1; n = prev[n]) path.Add(n);
                    path.Reverse();
                    return path;
                }
                foreach (int nxt in _out[cur])
                {
                    if (prev[nxt] != -2 || (blocked?.Contains((cur, nxt)) ?? false)) continue;
                    if (isNodeAvailable != null && !isNodeAvailable(nxt)) continue;
                    if (forbiddenDir != 0 && !HasAllowedLaunch(cur, nxt, forbiddenDir)) continue;
                    prev[nxt] = cur;
                    queue.Enqueue(nxt);
                }
            }
            return null;
        }

        var dist = new float[_out.Length];
        Array.Fill(dist, float.PositiveInfinity);
        dist[from] = 0f;
        var pq = new PriorityQueue<int, float>();
        pq.Enqueue(from, 0f);
        while (pq.TryDequeue(out int cur, out float curDist))
        {
            if (curDist > dist[cur] + 1e-4f) continue;
            if (isGoal(cur))
            {
                var path = new List<int>();
                for (int n = cur; n != -1; n = prev[n]) path.Add(n);
                path.Reverse();
                return path;
            }
            foreach (int nxt in _out[cur])
            {
                if (blocked?.Contains((cur, nxt)) ?? false) continue;
                if (isNodeAvailable != null && !isNodeAvailable(nxt)) continue;
                if (forbiddenDir != 0 && !HasAllowedLaunch(cur, nxt, forbiddenDir)) continue;
                float nd = curDist + 1f + MathF.Max(0f, nodePenalty(nxt));
                if (nd < dist[nxt] - 1e-4f)
                {
                    dist[nxt] = nd;
                    prev[nxt] = cur;
                    pq.Enqueue(nxt, nd);
                }
            }
        }
        return null;
    }

    /// <summary>True when <paramref name="block"/> is a standable platform lying within <paramref name="goal"/>.</summary>
    public bool IsGoalBlock(int block, (float L, float T, float R, float B) goal)
    {
        if (block < 0 || block >= Terrain.Blocks.Count) return false;
        var b = Terrain.Blocks[block];
        return b.Standable && b.Left < goal.R && b.Right > goal.L && b.Top >= goal.T && b.Top <= goal.B + 1f;
    }

    /// <summary>Compute the set of block indices from which <paramref name="isGoal"/> is reachable.</summary>
    public HashSet<int> ReachableTo(Func<int, bool> isGoal)
    {
        var rev = new List<int>[_out.Length];
        for (int i = 0; i < rev.Length; i++) rev[i] = new List<int>();
        for (int u = 0; u < _out.Length; u++)
            foreach (int v in _out[u])
                rev[v].Add(u);

        var reach = new HashSet<int>();
        var q = new Queue<int>();
        for (int i = 0; i < _out.Length; i++)
        {
            if (Terrain.Blocks[i].Standable && isGoal(i))
            {
                reach.Add(i);
                q.Enqueue(i);
            }
        }
        while (q.Count > 0)
        {
            int v = q.Dequeue();
            foreach (int u in rev[v])
                if (reach.Add(u)) q.Enqueue(u);
        }
        return reach;
    }

    private bool HasAllowedLaunch(int from, int to, int forbiddenDir)
    {
        foreach (var l in Launches(from, to))
            if (l.Dir != forbiddenDir) return true;
        return false;
    }
}
