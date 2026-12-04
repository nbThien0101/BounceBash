using System;
using System.Collections.Generic;
using System.Linq;

namespace BounceBash.Core;

/// <summary>Solid axis-aligned block in px (screen space, Y down).</summary>
public readonly record struct Block(
    float Left,
    float Top,
    float Right,
    float Bottom,
    SurfaceKind Surface,
    bool Standable,
    bool IsTrap = false)
{
    /// <summary>Width in px.</summary>
    public float Width => Right - Left;

    /// <summary>True when the open box (l,t,r,b) overlaps this block with positive area.</summary>
    public bool Overlaps(float l, float t, float r, float b) => l < Right && r > Left && t < Bottom && b > Top;
}

/// <summary>
/// Level geometry used by the engine-independent simulation. Built from
/// <see cref="LevelData"/>; block order matches <see cref="LevelData.Platforms"/>.
/// Uses 128 px vertical spatial buckets so <see cref="FirstOverlap"/> stays fast on 3840 px towers
/// while preserving exact ascending block index priority.
/// </summary>
public sealed class Terrain
{
    private const float BucketHeight = 128f;
    private readonly Block[] _blocks;
    private readonly bool[] _solid;
    private readonly int[][] _buckets;

    /// <summary>Create from explicit blocks (tests).</summary>
    public Terrain(IReadOnlyList<Block> blocks, float width, float height)
    {
        if (blocks is null) throw new ArgumentNullException(nameof(blocks));
        _blocks = blocks as Block[] ?? blocks.ToArray();
        Width = width;
        Height = height;
        _solid = new bool[_blocks.Length];
        Array.Fill(_solid, true);

        int count = Math.Max(1, (int)MathF.Ceiling(height / BucketHeight) + 2);
        var lists = new List<int>[count];
        for (int b = 0; b < count; b++) lists[b] = new List<int>();

        for (int i = 0; i < _blocks.Length; i++)
        {
            int b0 = Math.Clamp((int)MathF.Floor(_blocks[i].Top / BucketHeight), 0, count - 1);
            int b1 = Math.Clamp((int)MathF.Floor(_blocks[i].Bottom / BucketHeight), 0, count - 1);
            for (int b = b0; b <= b1; b++) lists[b].Add(i);
        }

        _buckets = new int[count][];
        for (int b = 0; b < count; b++) _buckets[b] = lists[b].ToArray();
    }

    /// <summary>All blocks.</summary>
    public IReadOnlyList<Block> Blocks => _blocks;

    /// <summary>Map width (px).</summary>
    public float Width { get; }

    /// <summary>Map height (px).</summary>
    public float Height { get; }

    /// <summary>Convert a level's tile blocks into px blocks.</summary>
    public static Terrain FromLevel(LevelData level)
    {
        float ts = level.TileSize;
        var list = new List<Block>(level.Platforms.Count);
        foreach (var p in level.Platforms)
        {
            string kind = p.Kind.ToUpperInvariant();
            list.Add(new Block(
                p.X * ts, p.Y * ts, (p.X + p.W) * ts, (p.Y + p.H) * ts,
                p.Surface,
                Standable: kind is not ("W" or "C"),
                IsTrap: kind == "T"));
        }
        return new Terrain(list, level.WidthPx, level.HeightPx);
    }

    /// <summary>Set whether a dynamic block (trap T) is currently solid.</summary>
    public void SetSolid(int blockIndex, bool solid)
    {
        if (blockIndex >= 0 && blockIndex < _solid.Length) _solid[blockIndex] = solid;
    }

    /// <summary>True if the block index is currently solid.</summary>
    public bool IsSolid(int blockIndex) => blockIndex >= 0 && blockIndex < _solid.Length && _solid[blockIndex];

    /// <summary>True if standing on <paramref name="blockIndex"/> may update Last Grounded Height.</summary>
    public bool CanRecordLgh(int blockIndex) =>
        blockIndex >= 0 && blockIndex < _blocks.Length && _blocks[blockIndex].Standable && !_blocks[blockIndex].IsTrap;

    /// <summary>Index of the first solid block overlapping the box, or −1.</summary>
    public int FirstOverlap(float l, float t, float r, float b)
    {
        int b0 = Math.Clamp((int)MathF.Floor(t / BucketHeight), 0, _buckets.Length - 1);
        int b1 = Math.Clamp((int)MathF.Floor(b / BucketHeight), 0, _buckets.Length - 1);
        if (b0 == b1)
        {
            foreach (int i in _buckets[b0])
                if (_solid[i] && _blocks[i].Overlaps(l, t, r, b)) return i;
            return -1;
        }

        int best = int.MaxValue;
        for (int bk = b0; bk <= b1; bk++)
        {
            foreach (int i in _buckets[bk])
            {
                if (i >= best) break;
                if (_solid[i] && _blocks[i].Overlaps(l, t, r, b))
                {
                    best = i;
                    break;
                }
            }
        }
        return best == int.MaxValue ? -1 : best;
    }

    /// <summary>True when a collider placed at (<paramref name="x"/>, <paramref name="feetY"/>) has clear headroom above the surface.</summary>
    public bool HasClearance(float x, float feetY, float width, float height)
    {
        float hw = width * 0.5f;
        return FirstOverlap(x - hw, feetY - height, x + hw, feetY - 0.5f) < 0;
    }
}
