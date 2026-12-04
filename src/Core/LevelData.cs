using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BounceBash.Core;

/// <summary>Surface modifier of a platform. GDD §1.3.1 "Bề mặt L".</summary>
public enum SurfaceKind
{
    /// <summary>Normal friction.</summary>
    Normal,
    /// <summary>L — low but positive friction.</summary>
    Slick,
}

/// <summary>Axis-aligned rectangle in tile units.</summary>
public sealed class TileRect
{
    /// <summary>Left tile.</summary>
    public int X { get; set; }
    /// <summary>Top tile.</summary>
    public int Y { get; set; }
    /// <summary>Width in tiles.</summary>
    public int W { get; set; }
    /// <summary>Height in tiles.</summary>
    public int H { get; set; }
}

/// <summary>One solid block of the level.</summary>
public sealed class PlatformData
{
    /// <summary>Left tile.</summary>
    public int X { get; set; }
    /// <summary>Top tile (the standing surface).</summary>
    public int Y { get; set; }
    /// <summary>Width in tiles.</summary>
    public int W { get; set; }
    /// <summary>Height in tiles.</summary>
    public int H { get; set; } = 1;
    /// <summary>Map legend kind: S, R, F, W, C, ground.</summary>
    public string Kind { get; set; } = "S";
    /// <summary>Surface modifier.</summary>
    public SurfaceKind Surface { get; set; } = SurfaceKind.Normal;
    /// <summary>Whether the top of this block is a respawn candidate.</summary>
    public bool Respawn { get; set; } = true;
}

/// <summary>Tile position.</summary>
public sealed class TilePoint
{
    /// <summary>Tile X.</summary>
    public float X { get; set; }
    /// <summary>Tile Y.</summary>
    public float Y { get; set; }
}

/// <summary>
/// A hand-made level module, loaded from assets/data/level_*.json (snake_case keys).
/// Schema: assets/data/data_schema.md.
/// </summary>
public sealed class LevelData
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Module identifier, e.g. "greybox_solo".</summary>
    public string Id { get; set; } = "";
    /// <summary>Tile size in px.</summary>
    public int TileSize { get; set; } = 16;
    /// <summary>Map width in tiles.</summary>
    public int WidthTiles { get; set; }
    /// <summary>Map height in tiles.</summary>
    public int HeightTiles { get; set; }
    /// <summary>Feet position of the starting camp (tile units).</summary>
    public TilePoint Spawn { get; set; } = new();
    /// <summary>Horizontal distance between player spawn spots in tiles (P2 = spawn + spacing, …).</summary>
    public float SpawnSpacing { get; set; } = 2f;
    /// <summary>Potion trigger area / Versus GoalZone (tile units).</summary>
    public TileRect Goal { get; set; } = new();
    /// <summary>All solid blocks.</summary>
    public List<PlatformData> Platforms { get; set; } = new();

    /// <summary>Map width in px.</summary>
    public float WidthPx => WidthTiles * TileSize;
    /// <summary>Map height in px.</summary>
    public float HeightPx => HeightTiles * TileSize;

    /// <summary>Parse a level from JSON text and validate it.</summary>
    public static LevelData Parse(string json)
    {
        var level = JsonSerializer.Deserialize<LevelData>(json, JsonOptions)
                    ?? throw new FormatException("Level JSON is empty.");
        level.Validate();
        return level;
    }

    /// <summary>Respawn candidates: centre of every respawn-enabled top surface, in px.</summary>
    public IReadOnlyList<RespawnCandidate> RespawnCandidates() =>
        Platforms.Where(p => p.Respawn)
                 .Select(p => new RespawnCandidate((p.X + p.W / 2f) * TileSize, p.Y * TileSize))
                 .ToList();

    /// <summary>Throw if the level breaks structural rules.</summary>
    public void Validate()
    {
        if (TileSize <= 0 || WidthTiles <= 0 || HeightTiles <= 0)
            throw new FormatException("Level size must be positive.");
        foreach (var p in Platforms)
        {
            if (p.W <= 0 || p.H <= 0)
                throw new FormatException($"Platform at ({p.X},{p.Y}) has non-positive size.");
            if (p.X < 0 || p.Y < 0 || p.X + p.W > WidthTiles || p.Y + p.H > HeightTiles)
                throw new FormatException($"Platform at ({p.X},{p.Y}) is outside the map.");
        }
        if (Goal.W <= 0 || Goal.H <= 0) throw new FormatException("Goal area must have a size.");
    }
}
