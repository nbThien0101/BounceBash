using System;
using System.Collections.Generic;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>A jump that the planner verified by simulation.</summary>
/// <param name="X">Feet X to launch from (px).</param>
/// <param name="Dir">Direction held at release (−1/+1).</param>
/// <param name="ChargeTicks">Ticks Jump is held, counting the tick charging starts.</param>
public readonly record struct Launch(float X, int Dir, int ChargeTicks);

/// <summary>
/// Platform graph for the bot. Nodes are standable blocks; an edge A→B exists
/// when a jump from A, simulated with the real <see cref="Climber"/> rules,
/// lands on B. Built once per match on the host. GDD v1.0.1 §1.5 (bot uses the
/// same physics as players, no cheating).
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
        for (int from = 0; from < terrain.Blocks.Count; from++)
        {
            Block b = terrain.Blocks[from];
            if (!b.Standable) continue;
            for (float x = b.Left + hw + 1f; x <= b.Right - hw - 1f; x += sampleStep)
            {
                if (terrain.FirstOverlap(x - hw, b.Top - tuning.ColliderHeight, x + hw, b.Top) >= 0) continue;
                foreach (int dir in new[] { -1, 1 })
                for (int n = 1; n <= g.MaxChargeTicks; n++)
                {
                    int to = SimulateLanding(terrain, tuning, dt, new Vector2(x, b.Top), dir, n);
                    if (to < 0 || to == from || !terrain.Blocks[to].Standable) continue;
                    if (!g._launches.TryGetValue((from, to), out var list))
                    {
                        list = new List<Launch>();
                        g._launches[(from, to)] = list;
                        g._out[from].Add(to);
                    }
                    list.Add(new Launch(x, dir, n));
                }
            }
        }
        return g;
    }

    /// <summary>
    /// Simulate one jump from standstill at <paramref name="feet"/>: settle, hold Jump+dir for
    /// <paramref name="chargeTicks"/> ticks, release Jump holding dir, then no keys until landing.
    /// Returns the block landed on, or −1 (fell out / timed out / never launched).
    /// </summary>
    public static int SimulateLanding(Terrain terrain, Tuning tuning, float dt, Vector2 feet, int dir, int chargeTicks, int maxAirTicks = 300)
    {
        var c = new Climber(tuning, feet);
        int settle = (int)MathF.Ceiling(tuning.LandingRecovery / dt) + 2;
        for (int i = 0; i < settle; i++) c.Step(InputFrame.None, terrain, dt);
        if (!c.Grounded) return -1;

        var hold = new InputFrame(dir < 0, dir > 0, true, false);
        for (int i = 0; i < chargeTicks; i++) c.Step(hold, terrain, dt);
        c.Step(hold with { Jump = false }, terrain, dt);
        if (c.Grounded) return -1;

        for (int i = 0; i < maxAirTicks; i++)
        {
            c.Step(InputFrame.None, terrain, dt);
            if (c.Grounded) return c.GroundBlock;
            if (c.Position.Y > terrain.Height + 64f) return -1;
        }
        return -1;
    }

    /// <summary>Fewest-jumps path (BFS; every jump costs the same) to any goal block, or null.</summary>
    /// <param name="from">Start block.</param>
    /// <param name="isGoal">Goal test.</param>
    /// <param name="blocked">Edges to skip (recently failed).</param>
    public List<int>? FindPath(int from, Func<int, bool> isGoal, ISet<(int, int)>? blocked = null)
    {
        if (from < 0 || from >= _out.Length) return null;
        var prev = new int[_out.Length];
        Array.Fill(prev, -2);
        prev[from] = -1;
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
                prev[nxt] = cur;
                queue.Enqueue(nxt);
            }
        }
        return null;
    }
}
