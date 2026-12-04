using System.Collections.Generic;
using BounceBash.Core;

namespace BounceBash.Tests;

/// <summary>Factory fixtures: small in-memory levels (no file I/O).</summary>
internal static class TestLevels
{
    /// <summary>Default tuning used by the tests.</summary>
    public static Tuning Tuning() => BounceBash.Core.Tuning.GddPreset();

    /// <summary>Physics tick used by the game (60 Hz).</summary>
    public const float Dt = 1f / 60f;

    /// <summary>Feet Y of the tower floor (px).</summary>
    public const float FloorY = 58 * 16;

    /// <summary>
    /// 40×60 tiles: floor at tile row 58 (Y = 928 px), side walls, one ledge at
    /// row 52 (x 10–17), goal on the ledge. Spawn on the floor at tile x 4.
    /// </summary>
    public static LevelData Tower() => new()
    {
        Id = "test_tower",
        TileSize = 16,
        WidthTiles = 40,
        HeightTiles = 60,
        Spawn = new TilePoint { X = 4, Y = 58 },
        SpawnSpacing = 3,
        Goal = new TileRect { X = 10, Y = 48, W = 8, H = 4 },
        Platforms = new List<PlatformData>
        {
            new() { X = 0, Y = 58, W = 40, H = 2, Kind = "ground" },
            new() { X = 0, Y = 0, W = 1, H = 58, Kind = "W", Respawn = false },
            new() { X = 39, Y = 0, W = 1, H = 58, Kind = "W", Respawn = false },
            new() { X = 10, Y = 52, W = 8, Kind = "S" },
        },
    };

    /// <summary>Terrain of <see cref="Tower"/>.</summary>
    public static Terrain TowerTerrain() => Terrain.FromLevel(Tower());

    /// <summary>Open flat-floor arena with side walls, ideal for isolated item/trap/collision tests.</summary>
    public static LevelData FlatFloor(int heightTiles = 30) => new()
    {
        Id = "test_flat",
        TileSize = 16,
        WidthTiles = 40,
        HeightTiles = heightTiles,
        Spawn = new TilePoint { X = 10, Y = heightTiles - 2 },
        SpawnSpacing = 4,
        Goal = new TileRect { X = 18, Y = 2, W = 4, H = 2 },
        Platforms = new List<PlatformData>
        {
            new() { X = 0, Y = heightTiles - 2, W = 40, H = 2, Kind = "ground" },
            new() { X = 0, Y = 0, W = 1, H = heightTiles - 2, Kind = "W", Respawn = false },
            new() { X = 39, Y = 0, W = 1, H = heightTiles - 2, Kind = "W", Respawn = false },
        },
    };
}
