using System;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Builds the greybox level visuals from <see cref="LevelData"/>: one coloured rect
/// per block (map-legend kind) and the potion / GoalZone marker. Collision is not
/// here: the engine-independent <see cref="Terrain"/> owns it (src/Core).
/// GDD v1.0.1 §1.4.5 legend: S climb, R rest, F catcher, W bounce wall, C ceiling, L slick.
/// </summary>
public static class LevelBuilder
{
    private static readonly Color Background = new(0.12f, 0.16f, 0.2f);
    private static readonly Color ChunkLine = new(1f, 1f, 1f, 0.05f);

    /// <summary>Add the level visuals under <paramref name="parent"/>. <paramref name="zone"/> labels the goal as a GoalZone (Versus).</summary>
    public static void Build(Node2D parent, LevelData level, bool zone)
    {
        float ts = level.TileSize;
        parent.AddChild(new ColorRect { Size = new Vector2(level.WidthPx, level.HeightPx), Color = Background, ZIndex = -10 });

        const float chunkHeight = 320f; // GDD §1.4.3 chunk 640x320
        for (float y = chunkHeight; y < level.HeightPx; y += chunkHeight)
            parent.AddChild(new ColorRect { Position = new Vector2(0, y), Size = new Vector2(level.WidthPx, 1), Color = ChunkLine, ZIndex = -9 });

        foreach (var p in level.Platforms)
        {
            var size = new Vector2(p.W * ts, p.H * ts);
            var pos = new Vector2(p.X * ts, p.Y * ts);
            parent.AddChild(new ColorRect { Position = pos, Size = size, Color = ColorFor(p) });
            if (p.Surface == SurfaceKind.Slick)
                parent.AddChild(new ColorRect { Position = pos, Size = new Vector2(size.X, 2f), Color = new Color(0.6f, 0.9f, 1f) });
        }

        var g = level.Goal;
        var goalSize = new Vector2(g.W * ts, g.H * ts);
        var goal = new Node2D { Position = new Vector2(g.X * ts, g.Y * ts) + goalSize / 2f };
        goal.AddChild(new ColorRect { Position = -goalSize / 2f, Size = goalSize, Color = new Color(1f, 0.85f, 0.3f, zone ? 0.22f : 0.12f) });
        if (zone)
            goal.AddChild(new Label
            {
                Text = "VÙNG ĐÍCH",
                Position = new Vector2(-goalSize.X / 2f, -goalSize.Y / 2f - 14f),
                LabelSettings = new LabelSettings { FontSize = 8, OutlineSize = 2, OutlineColor = Colors.Black, FontColor = new Color(1f, 0.9f, 0.4f) },
            });
        // potion bottle
        goal.AddChild(new ColorRect { Position = new Vector2(-4, goalSize.Y / 2f - 14), Size = new Vector2(8, 12), Color = new Color(0.3f, 0.95f, 0.55f) });
        goal.AddChild(new ColorRect { Position = new Vector2(-2, goalSize.Y / 2f - 18), Size = new Vector2(4, 4), Color = new Color(0.7f, 0.5f, 0.3f) });
        parent.AddChild(goal);
    }

    private static Color ColorFor(PlatformData p) => p.Kind.ToUpperInvariant() switch
    {
        "W" => new Color(0.35f, 0.33f, 0.42f),
        "C" => new Color(0.3f, 0.28f, 0.36f),
        "R" => new Color(0.36f, 0.55f, 0.32f),
        "F" => new Color(0.55f, 0.45f, 0.3f),
        "GROUND" => new Color(0.3f, 0.42f, 0.25f),
        _ when p.Surface == SurfaceKind.Slick => new Color(0.5f, 0.6f, 0.68f),
        _ => new Color(0.55f, 0.53f, 0.5f),
    };
}
