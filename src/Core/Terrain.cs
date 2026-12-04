using System;
using System.Collections.Generic;

namespace BounceBash.Core;

/// <summary>Solid axis-aligned block in px (screen space, Y down).</summary>
/// <param name="Left">Left edge.</param>
/// <param name="Top">Top edge (standing surface).</param>
/// <param name="Right">Right edge.</param>
/// <param name="Bottom">Bottom edge.</param>
/// <param name="Surface">Friction modifier of the top surface.</param>
/// <param name="Standable">True when the top is a place to stand and plan from (not a W/C block).</param>
public readonly record struct Block(float Left, float Top, float Right, float Bottom, SurfaceKind Surface, bool Standable)
{
    /// <summary>Width in px.</summary>
    public float Width => Right - Left;

    /// <summary>True when the open box (l,t,r,b) overlaps this block with positive area.</summary>
    public bool Overlaps(float l, float t, float r, float b) => l < Right && r > Left && t < Bottom && b > Top;
}

/// <summary>
/// Static level geometry used by the engine-independent simulation. Built from
/// <see cref="LevelData"/>; block order matches <see cref="LevelData.Platforms"/>.
/// </summary>
public sealed class Terrain
{
    /// <summary>Create from explicit blocks (tests).</summary>
    public Terrain(IReadOnlyList<Block> blocks, float width, float height)
    {
        Blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
        Width = width;
        Height = height;
    }

    /// <summary>All blocks.</summary>
    public IReadOnlyList<Block> Blocks { get; }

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
            list.Add(new Block(p.X * ts, p.Y * ts, (p.X + p.W) * ts, (p.Y + p.H) * ts, p.Surface,
                Standable: kind is not ("W" or "C")));
        }
        return new Terrain(list, level.WidthPx, level.HeightPx);
    }

    /// <summary>Index of the first block overlapping the box, or −1.</summary>
    public int FirstOverlap(float l, float t, float r, float b)
    {
        for (int i = 0; i < Blocks.Count; i++)
            if (Blocks[i].Overlaps(l, t, r, b)) return i;
        return -1;
    }
}
