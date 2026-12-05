using System;

namespace BounceBash.Core;

/// <summary>
/// Canonical 5-module pool &amp; 3-sector unified-seam tower assembler (GDD v1.0.1 §1.4.1–1.4.5, OPP Visual Revision 3):
/// - Tile: 16×16 px; Chunk: 640×320 px (40×20 tiles);
/// - Sector: 640×1280 px (40×80 tiles = 1 Entry + 2 Challenge + 1 Exit);
/// - Full tower: 3 sectors = 640×3840 px (40×240 tiles);
/// - Combination A: Forest0 → Mountain1 → Temple0; Combination B: Mountain0 → Forest1 → Temple0;
/// - Unified Sector Seams (a09b22b): eliminates double-stacked Exit/Entry pairs; each non-Temple sector ends with
///   one off-center top approach ledge (EXIT @ 72 px below seam) launching directly onto the next sector's
///   central Grand Gateway platform (E, 184×18 px flush with sector bottom).
/// All coordinates use screen space (Y down, row 0 = summit Roof Cap).
/// </summary>
public static class ModuleCatalog
{
    public const int TileSize = 16;
    public const int SectorWidthTiles = 40;
    public const int SectorHeightTiles = 80;
    public const int ChunkHeightTiles = 20;
    public const int FullHeightTiles = SectorHeightTiles * 3; // 240 tiles = 3840 px

    /// <summary>Build a complete 3-sector (3840 px) match level for Combination A, B, or Random (seed-chosen).</summary>
    public static LevelData BuildTower(MapCombination requested, int seed, out MapCombination resolved)
    {
        var rng = new Random(seed);
        resolved = requested switch
        {
            MapCombination.CombinationA => MapCombination.CombinationA,
            MapCombination.CombinationB => MapCombination.CombinationB,
            _ => rng.Next(2) == 0 ? MapCombination.CombinationA : MapCombination.CombinationB,
        };

        string[] modules = resolved == MapCombination.CombinationA
            ? ["Forest0", "Mountain1", "Temple0"]
            : ["Mountain0", "Forest1", "Temple0"];

        SectorTheme[] themes = resolved == MapCombination.CombinationA
            ? [SectorTheme.Forest, SectorTheme.Mountain, SectorTheme.Temple]
            : [SectorTheme.Mountain, SectorTheme.Forest, SectorTheme.Temple];

        var level = new LevelData
        {
            Id = resolved == MapCombination.CombinationA ? "tower_combination_a" : "tower_combination_b",
            CatalogVersion = LevelData.CurrentCatalogVersion,
            TileSize = TileSize,
            WidthTiles = SectorWidthTiles,
            HeightTiles = FullHeightTiles,
            RoofCapTiles = 0f,
            // Starting Camp E sits at top = 3840 - 24 = 3816 px (row 238.5), four players spaced 40 px centered at 320 px
            Spawn = new TilePoint { X = 16.25f, Y = FullHeightTiles - 1.5f },
            SpawnSpacing = 2.5f,
            Goal = new TileRect { X = 18, Y = 7, W = 4, H = 3 },
        };

        // Top to bottom tile offsets: Sector 2 (Temple) @ y=0..80, Sector 1 @ y=80..160, Sector 0 @ y=160..240
        for (int sectorIdx = 0; sectorIdx < 3; sectorIdx++)
        {
            int topTileY = (2 - sectorIdx) * SectorHeightTiles;
            SectorTheme? prevTheme = sectorIdx > 0 ? themes[sectorIdx - 1] : null;
            SectorTheme? nextTheme = sectorIdx < 2 ? themes[sectorIdx + 1] : null;
            AppendModule(level, modules[sectorIdx], sectorIdx, topTileY, prevTheme, nextTheme, singleModuleFloor: false);
        }

        level.Validate();
        return level;
    }

    /// <summary>Build a standalone single-sector 640×1280 level (useful for QA or per-module verification).</summary>
    public static LevelData BuildSingleModule(string moduleId)
    {
        bool isStarterCam = moduleId is "Forest0" or "Mountain0";
        float entryTopTiles = SectorHeightTiles - (isStarterCam ? 24f : 18f) / TileSize;

        var level = new LevelData
        {
            Id = $"module_{moduleId.ToLowerInvariant()}",
            CatalogVersion = LevelData.CurrentCatalogVersion,
            TileSize = TileSize,
            WidthTiles = SectorWidthTiles,
            HeightTiles = SectorHeightTiles,
            RoofCapTiles = 0f,
            Spawn = new TilePoint { X = 17f, Y = entryTopTiles },
            SpawnSpacing = 2f,
            Goal = moduleId == "Temple0"
                ? new TileRect { X = 18, Y = 7, W = 4, H = 3 }
                : new TileRect { X = 6, Y = 2, W = 18, H = 5 },
        };

        AppendModule(level, moduleId, 0, 0, null, null, singleModuleFloor: true);
        if (moduleId == "Forest1")
        {
            // Forest1's unified off-center EXIT sits on the right (x=416..528)
            level.Goal = new TileRect { X = 25, Y = 2, W = 9, H = 5 };
        }
        level.Validate();
        return level;
    }

    /// <summary>
    /// Build a standalone 40×22.5-tile (640×360 px) single-frame greybox level for any of the
    /// four Rừng/Núi QA/QC draft chunks (PDF pages 2–5). Offset by +2.5 tiles in Y so the 40×20
    /// draft grid sits cleanly below the 40 px top HUD strip.
    /// </summary>
    public static LevelData BuildGreyboxChunk(string chunkId)
    {
        const int oy = 3;
        string norm = chunkId.Trim().ToLowerInvariant();
        var (id, theme, spawnX, spawnY, goalX, goalY, goalW) = norm switch
        {
            "forest0" => ("greybox_forest0", SectorTheme.Forest, 18.5f, 19f + oy, 8, 2 + oy, 8),
            "forest1" => ("greybox_forest1", SectorTheme.Forest, 19.5f, 19f + oy, 10, 2 + oy, 10),
            "mountain0" => ("greybox_mountain0", SectorTheme.Mountain, 18.5f, 19f + oy, 18, 2 + oy, 8),
            "mountain1" => ("greybox_mountain1", SectorTheme.Mountain, 16.5f, 19f + oy, 15, 2 + oy, 8),
            _ => throw new ArgumentException($"Unknown greybox chunk '{chunkId}'. Expected Forest0, Forest1, Mountain0, or Mountain1.", nameof(chunkId)),
        };

        var level = new LevelData
        {
            Id = id,
            CatalogVersion = LevelData.CurrentCatalogVersion,
            TileSize = TileSize,
            WidthTiles = SectorWidthTiles,
            HeightTiles = 23,
            RoofCapTiles = 0f,
            Spawn = new TilePoint { X = spawnX, Y = spawnY },
            SpawnSpacing = 1.5f,
            Goal = new TileRect { X = goalX, Y = goalY - 2, W = goalW, H = 2 },
        };

        level.Sectors.Add(new SectorMetaData
        {
            SectorIndex = 0,
            ModuleId = chunkId,
            DisplayTitle = $"GREYBOX · {chunkId}",
            Theme = theme,
            TopTileY = 0,
            HeightTiles = 23,
        });

        // Outer bounce walls along full 368px frame
        AddBlock(level, 0, 0f, 0f, 2f, 23f, "W", respawn: false);
        AddBlock(level, 0, 38f, 0f, 2f, 23f, "W", respawn: false);

        switch (norm)
        {
            case "forest0":
                AppendDraftForest0Chunk(level, 0, oy);
                break;
            case "forest1":
                AppendDraftForest1Chunk(level, 0, oy);
                break;
            case "mountain0":
                AppendDraftMountain0Chunk(level, 0, oy);
                break;
            case "mountain1":
                AppendDraftMountain1Chunk(level, 0, oy);
                break;
        }

        level.Validate();
        return level;
    }

    private static void AppendDraftForest0Chunk(LevelData level, int by, float cy)
    {
        AddBlock(level, by, 15, cy + 19, 8, 1, "R", tag: "C1_E");
        AddBlock(level, by, 7, cy + 13, 7, 1, "S", tag: "C1_S");
        AddBlock(level, by, 16, cy + 7, 8, 1, "R", tag: "C1_R");
        AddBlock(level, by, 8, cy + 2, 8, 1, "S", tag: "C1_X");
        AddBlock(level, by, 24, cy + 16, 5, 1, "S", tag: "C1_B");
        AddBlock(level, by, 32, cy + 11, 4, 1, "S", respawn: false, tag: "B1_ITEM");
        AddItem(level, by, 34f, cy + 9.5f, ItemEffectType.KineticNullifier, tag: "B1_NULL");
        AddBlock(level, by, 25, cy + 19, 8, 1, "F", tag: "C1_F");
    }

    private static void AppendDraftForest1Chunk(LevelData level, int by, float cy)
    {
        AddBlock(level, by, 16, cy + 19, 9, 1, "R", tag: "C1_E");
        AddBlock(level, by, 8, cy + 15, 7, 1, "S", tag: "C1_A");
        AddBlock(level, by, 15, cy + 10, 6, 1, "S", tag: "C1_B");
        AddBlock(level, by, 5, cy + 6, 7, 1, "S", respawn: false, tag: "B2_ITEM");
        AddItem(level, by, 8.5f, cy + 4.5f, ItemEffectType.KineticNullifier, tag: "B2_NULL");
        AddBlock(level, by, 10, cy + 2, 10, 1, "S", tag: "C1_X");
        AddBlock(level, by, 28, cy + 12, 4, 1, "S", tag: "C1_K");
        AddBlock(level, by, 20, cy + 6, 5, 1, "S", tag: "P1_AMBUSH");
        AddBlock(level, by, 33, cy + 18, 5, 1, "F", tag: "C1_F");
    }

    private static void AppendDraftMountain0Chunk(LevelData level, int by, float cy)
    {
        AddBlock(level, by, 15, cy + 19, 8, 1, "R", tag: "C1_E");
        AddBlock(level, by, 4, cy + 14, 6, 1, "S", tag: "C1_A");
        AddBlock(level, by, 7, cy + 8, 7, 1, "R", tag: "C1_R");
        AddItem(level, by, 10.5f, cy + 6.5f, ItemEffectType.KineticNullifier, randomPool: true, tag: "M0_I3");
        AddBlock(level, by, 22, cy + 13, 6, 1, "S", tag: "C1_B");
        AddBlock(level, by, 18, cy + 2, 8, 1, "S", tag: "C1_X");
        AddBlock(level, by, 11, cy + 18, 5, 1, "F", tag: "C1_F");
    }

    private static void AppendDraftMountain1Chunk(LevelData level, int by, float cy)
    {
        AddBlock(level, by, 13, cy + 19, 8, 1, "R", tag: "C1_E");
        AddBlock(level, by, 6, cy + 14, 7, 1, "S", tag: "C1_A");
        AddBlock(level, by, 13, cy + 10, 6, 1, "S", tag: "C1_B");
        AddBlock(level, by, 6, cy + 6, 7, 1, "R", tag: "C1_R");
        AddItem(level, by, 9.5f, cy + 4.5f, ItemEffectType.KineticNullifier, randomPool: true, tag: "M1_I4");
        AddBlock(level, by, 15, cy + 2, 8, 1, "S", tag: "C1_X");
        AddBlock(level, by, 24, cy + 13, 5, 1, "S", tag: "C1_K");
        AddBlock(level, by, 30, cy + 7, 5, 1, "S", SurfaceKind.Slick, tag: "C1_L");
        AddBlock(level, by, 35, cy + 7, 2, 1, "S", SurfaceKind.Normal, tag: "C1_H");
        AddBlock(level, by, 20, cy + 6, 2, 3, "C", respawn: false, tag: "C1_C");
        AddBlock(level, by, 32, cy + 18, 5, 1, "F", tag: "C1_F");
        AddItem(level, by, 34.5f, cy + 16.5f, ItemEffectType.Recovery, randomPool: true, tag: "M1_I3");
    }

    private static void AppendModule(
        LevelData level,
        string moduleId,
        int sectorIdx,
        int baseY,
        SectorTheme? prevTheme,
        SectorTheme? nextTheme,
        bool singleModuleFloor)
    {
        // Standardized 32px bounce walls on left (0..2) and right (38..40)
        AddBlock(level, baseY, 0, 0, 2, SectorHeightTiles, "W", respawn: false);
        AddBlock(level, baseY, 38, 0, 2, SectorHeightTiles, "W", respawn: false);

        float sectorBottomPx = (baseY + SectorHeightTiles) * TileSize;
        if (sectorIdx == 0)
        {
            // Starting Camp E (a09b22b): 360×24 px centered at x=320, flush with tower floor
            AddPxBlock(level, sectorBottomPx, 320f, -24f, 360f, 24f, "ground", respawn: true, tag: "E");
        }
        else if (singleModuleFloor)
        {
            // Standalone unit verification floor matching gateway height (-18 px)
            AddPxBlock(level, sectorBottomPx, 320f, -18f, 576f, 18f, "ground", respawn: true, tag: "E");
        }

        switch (moduleId)
        {
            case "Forest0":
                level.Sectors.Add(new SectorMetaData
                {
                    SectorIndex = sectorIdx,
                    ModuleId = "Forest0",
                    DisplayTitle = "Rừng0 · Lối rễ (Nhập môn)",
                    Theme = SectorTheme.Forest,
                    PreviousTheme = prevTheme,
                    NextTheme = nextTheme,
                    TopTileY = baseY,
                    HeightTiles = SectorHeightTiles,
                });
                BuildForest0(level, baseY, sectorBottomPx);
                break;
            case "Forest1":
                level.Sectors.Add(new SectorMetaData
                {
                    SectorIndex = sectorIdx,
                    ModuleId = "Forest1",
                    DisplayTitle = "Rừng1 · Vòm tán (Thử thách)",
                    Theme = SectorTheme.Forest,
                    PreviousTheme = prevTheme,
                    NextTheme = nextTheme,
                    TopTileY = baseY,
                    HeightTiles = SectorHeightTiles,
                });
                BuildForest1(level, baseY, sectorBottomPx, addUnifiedGate: !singleModuleFloor);
                break;
            case "Mountain0":
                level.Sectors.Add(new SectorMetaData
                {
                    SectorIndex = sectorIdx,
                    ModuleId = "Mountain0",
                    DisplayTitle = "Núi0 · Hành lang đá (Nhập môn)",
                    Theme = SectorTheme.Mountain,
                    PreviousTheme = prevTheme,
                    NextTheme = nextTheme,
                    TopTileY = baseY,
                    HeightTiles = SectorHeightTiles,
                });
                BuildMountain0(level, baseY, sectorBottomPx);
                break;
            case "Mountain1":
                level.Sectors.Add(new SectorMetaData
                {
                    SectorIndex = sectorIdx,
                    ModuleId = "Mountain1",
                    DisplayTitle = "Núi1 · Khe hẹp & Bệ trơn (Thử thách)",
                    Theme = SectorTheme.Mountain,
                    PreviousTheme = prevTheme,
                    NextTheme = nextTheme,
                    TopTileY = baseY,
                    HeightTiles = SectorHeightTiles,
                });
                BuildMountain1(level, baseY, sectorBottomPx, addUnifiedGate: !singleModuleFloor);
                break;
            case "Temple0":
            default:
                level.Sectors.Add(new SectorMetaData
                {
                    SectorIndex = sectorIdx,
                    ModuleId = "Temple0",
                    DisplayTitle = "Đền0 · Đền Cổ - Đỉnh Tranh Bảo Vật",
                    Theme = SectorTheme.Temple,
                    PreviousTheme = prevTheme,
                    NextTheme = nextTheme,
                    TopTileY = baseY,
                    HeightTiles = SectorHeightTiles,
                });
                BuildTemple0(level, baseY, sectorBottomPx, addUnifiedGate: !singleModuleFloor);
                break;
        }
    }

    private static void BuildForest0(LevelData level, int by, float sectorBottomPx)
    {
        // Chunk 3 (Entry 60..80): wide forgiving zig-zag (no L/C in Forest), catcher F1, intro bounce wall W1 + safe alternative S2_ALT + early off-route B0
        AddBlock(level, by, 5, 72, 9, 1, "S", tag: "S1");
        AddBlock(level, by, 2, 67, 5, 1, "S", respawn: false, tag: "B0_ITEM");
        AddItem(level, by, 4.5f, 65.5f, ItemEffectType.DirectionLock, tag: "B0_LOCK");
        AddBlock(level, by, 18, 67, 9, 1, "S", tag: "S2");
        AddBlock(level, by, 29, 70, 7, 1, "F", tag: "F1");
        AddBlock(level, by, 36, 61, 2, 9, "W", respawn: false, tag: "W1");
        AddBlock(level, by, 6, 63, 8, 1, "S", tag: "S2_ALT");

        // Chunk 2 (Challenge 1 40..60): PDF Page 2 "Ngã rẽ dưới tán cây" (E -> S -> R -> X vs E -> B -> I -> R -> X, F -> E)
        AppendDraftForest0Chunk(level, by, 40f);

        // Chunk 1 (Challenge 2 20..40): clean seam from C1_X (8..16, y=42) -> S5 (20, 37) with clear headroom above C1_X
        AddBlock(level, by, 20, 37, 8, 1, "S", tag: "S5");
        AddBlock(level, by, 10, 32, 10, 1, "R", tag: "R2");
        AddBlock(level, by, 27, 35, 7, 1, "F", tag: "F3");
        AddBlock(level, by, 4, 26, 8, 1, "S", tag: "S6");
        AddBlock(level, by, 28, 27, 7, 1, "S", respawn: false, tag: "B2_ITEM");
        AddItem(level, by, 31.5f, 25.5f, ItemEffectType.Recovery, tag: "B2_REC");
        AddBlock(level, by, 36, 16, 2, 10, "W", respawn: false, tag: "W2");
        AddBlock(level, by, 16, 21, 9, 1, "S", tag: "S7");

        // Chunk 0 (Exit 0..20): off-route left item branch B3 + unified off-center LEFT top step (centerX=176, w=120, y=-1208 -> 72 px below seam)
        AddBlock(level, by, 4, 15, 5, 1, "S", respawn: false, tag: "B3_ITEM");
        AddItem(level, by, 6.5f, 13.5f, ItemEffectType.DirectionLock, tag: "B3_LOCK");
        AddBlock(level, by, 26, 15, 8, 1, "S", tag: "S8");
        AddBlock(level, by, 17, 10, 8, 1, "S", tag: "S9");
        AddPxBlock(level, sectorBottomPx, 176f, -1208f, 120f, 16f, "S", tag: "EXIT");
    }

    private static void BuildForest1(LevelData level, int by, float sectorBottomPx, bool addUnifiedGate)
    {
        if (addUnifiedGate)
            AddPxBlock(level, sectorBottomPx, 320f, -18f, 184f, 18f, "R", tag: "E");

        // Entry chunk (60..80): left stable vs right fast climb + off-route B1 item detour + F1 -> clean approach to C1_E (16..25, y=59)
        AddBlock(level, by, 6, 73, 7, 1, "S", tag: "S1_L");
        AddBlock(level, by, 26, 72, 6, 1, "S", tag: "S1_R");
        AddBlock(level, by, 31, 66, 6, 1, "S", respawn: false, tag: "B1_ITEM");
        AddItem(level, by, 34f, 64.5f, ItemEffectType.Recovery, tag: "B1_REC");
        AddBlock(level, by, 15, 67, 7, 1, "S", tag: "S2_L");
        AddBlock(level, by, 4, 65, 7, 1, "F", tag: "F1");
        AddBlock(level, by, 26, 64, 6, 1, "S", tag: "S2_FAST");

        // Challenge 1 (40..60): PDF Page 3 "Hai tầng chạc cây" (K-J narrow vs A-B-D wide loop, F -> E)
        AppendDraftForest1Chunk(level, by, 40f);

        // Challenge 2 (20..40): clean seam from C1_X (10..20, y=42) -> S5_L / S5_FAST with open headroom above C1_X
        AddBlock(level, by, 3, 36, 6, 1, "S", tag: "S5_L");
        AddBlock(level, by, 24, 36, 6, 1, "S", tag: "S5_FAST");
        AddBlock(level, by, 14, 31, 8, 1, "R", tag: "R2");
        AddBlock(level, by, 2, 26, 5, 1, "S", respawn: false, tag: "B3_ITEM");
        AddItem(level, by, 4.5f, 24.5f, ItemEffectType.DirectionLock, tag: "B3_LOCK");
        AddBlock(level, by, 12, 25, 6, 1, "S", tag: "S6_L");
        AddBlock(level, by, 16, 29, 7, 1, "F", tag: "F3");
        AddBlock(level, by, 28, 24, 6, 1, "S", tag: "P2_AMBUSH");
        AddBlock(level, by, 36, 22, 2, 11, "W", respawn: false, tag: "W1");
        AddBlock(level, by, 33, 18, 5, 1, "S", respawn: false, tag: "B4_ITEM");
        AddItem(level, by, 35.5f, 16.5f, ItemEffectType.Recovery, tag: "B4_REC");
        AddBlock(level, by, 16, 19, 8, 1, "R", tag: "R3");

        // Exit (0..20): unified off-center RIGHT top step (centerX=472, w=112, y=-1208) + left bypass S7_ALT_L
        AddBlock(level, by, 6, 13.5f, 6, 1, "S", tag: "S7_ALT_L");
        AddBlock(level, by, 27, 14, 7, 1, "S", tag: "S7");
        AddBlock(level, by, 18, 9.5f, 7, 1, "S", tag: "S8");
        AddPxBlock(level, sectorBottomPx, 472f, -1208f, 112f, 16f, "S", tag: "EXIT");
    }

    private static void BuildMountain0(LevelData level, int by, float sectorBottomPx)
    {
        // Entry (60..80): dense readable stone stepping clusters -> clean approach to C1_E (15..23, y=59)
        AddBlock(level, by, 13, 73, 6, 1, "S", tag: "S1_A");
        AddBlock(level, by, 4, 71, 5, 1, "S", tag: "S1_ALT_L");
        AddBlock(level, by, 28, 72, 5.5f, 1, "S", tag: "S1_ALT_R");
        AddItem(level, by, 30.75f, 70.5f, ItemEffectType.DirectionLock, randomPool: true, tag: "M0_I1");
        AddBlock(level, by, 21, 67, 6, 1, "S", tag: "S2");
        AddBlock(level, by, 4, 65, 5, 1, "S", tag: "S2_ALT_L");
        AddBlock(level, by, 27, 63, 6, 1, "S", tag: "S2_MID_R");
        AddItem(level, by, 30f, 61.5f, ItemEffectType.Recovery, randomPool: true, tag: "M0_I2");

        // Challenge 1 (40..60): PDF Page 4 "Vách dội cạnh yên đá" (B -> R vs A -> W -> R, F -> A)
        AppendDraftMountain0Chunk(level, by, 40f);

        // Challenge 2 (20..40): clean seam from C1_X (18..26, y=42) -> R2 / F2 with open headroom above C1_X
        AddBlock(level, by, 6, 36, 8, 1, "R", tag: "R2");
        AddItem(level, by, 10f, 34.5f, ItemEffectType.Recovery, randomPool: true, tag: "M0_I4");
        AddBlock(level, by, 28, 36, 7, 1, "F", tag: "F2");
        AddBlock(level, by, 16, 30, 6, 1, "S", SurfaceKind.Slick, tag: "L1");
        AddBlock(level, by, 4, 29, 5.5f, 1, "S", tag: "S5_L");
        AddBlock(level, by, 28, 29, 5.5f, 1, "S", tag: "S5_R");
        AddItem(level, by, 30.75f, 27.5f, ItemEffectType.DirectionLock, randomPool: true, tag: "M0_I5");
        AddBlock(level, by, 2, 18, 2, 10, "W", respawn: false, tag: "W2");
        AddBlock(level, by, 15, 24, 6, 1, "S", SurfaceKind.Slick, tag: "L2");
        AddBlock(level, by, 5, 19, 5.5f, 1, "S", tag: "S6_L");
        AddItem(level, by, 7.75f, 17.5f, ItemEffectType.KineticNullifier, randomPool: true, tag: "M0_I6");
        AddBlock(level, by, 27, 19, 5.5f, 1, "S", tag: "S6_R");

        // Exit (0..20): unified off-center LEFT top step (centerX=168, w=116, y=-1208) + left bypass S7_ALT_L
        AddBlock(level, by, 6, 13, 5.5f, 1, "S", tag: "S7_ALT_L");
        AddBlock(level, by, 16, 14, 6, 1, "S", tag: "S7");
        AddBlock(level, by, 29, 13, 5, 1, "S", tag: "S7_ALT_R");
        AddItem(level, by, 31.5f, 11.5f, ItemEffectType.Recovery, randomPool: true, tag: "M0_I7");
        AddBlock(level, by, 21, 9.5f, 6, 1, "S", tag: "S8");
        AddPxBlock(level, sectorBottomPx, 168f, -1208f, 116f, 16f, "S", tag: "EXIT");
    }

    private static void BuildMountain1(LevelData level, int by, float sectorBottomPx, bool addUnifiedGate)
    {
        if (addUnifiedGate)
            AddPxBlock(level, sectorBottomPx, 320f, -18f, 184f, 18f, "R", tag: "E");

        // Entry (60..80): dense irregular crags + ESC_R + interior wall W1 + clean approach to C1_E (13..21, y=59)
        AddBlock(level, by, 5, 73, 4.5f, 1, "S", tag: "S1_L");
        AddBlock(level, by, 15, 72, 4.5f, 1, "S", tag: "S1_MID");
        AddBlock(level, by, 29, 73, 4.5f, 1, "S", tag: "S1_R");
        AddItem(level, by, 31.25f, 71.5f, ItemEffectType.DirectionLock, randomPool: true, tag: "M1_I1");
        AddBlock(level, by, 5, 65, 4.5f, 1, "S", tag: "S2_DEC_L");
        AddBlock(level, by, 23, 64, 5, 1, "S", tag: "S2_MAIN");
        AddBlock(level, by, 31, 65, 4, 1, "S", tag: "ESC_R");
        AddItem(level, by, 33f, 63.5f, ItemEffectType.Recovery, randomPool: true, tag: "M1_I2");
        AddBlock(level, by, 36, 65, 2, 9, "W", respawn: false, tag: "W1");

        // Challenge 1 (40..60): PDF Page 5 "Khe đá và gờ hãm" (C barrier + L(5) + H(2) brake lip + F -> K)
        AppendDraftMountain1Chunk(level, by, 40f);

        // Challenge 2 (20..40): clean seam from C1_X (15..23, y=42) -> S5_L / S5_R_ENTRY with open headroom above C1_X
        AddBlock(level, by, 5, 36, 5, 1, "S", tag: "S5_L");
        AddBlock(level, by, 26, 36, 5, 1, "S", tag: "S5_R_ENTRY");
        AddBlock(level, by, 15, 31, 6.5f, 1, "R", tag: "R2");
        AddBlock(level, by, 27, 32, 6.5f, 1, "F", tag: "F2");
        AddBlock(level, by, 6, 26, 5, 1, "S", SurfaceKind.Slick, tag: "L2");
        AddItem(level, by, 8.5f, 24.5f, ItemEffectType.KineticNullifier, randomPool: true, tag: "M1_I6");
        AddBlock(level, by, 19, 26, 4.5f, 1, "S", tag: "S5_MID");
        AddBlock(level, by, 28, 24, 6, 1, "C", respawn: false, tag: "C3");
        AddBlock(level, by, 31, 28, 4, 1, "S", tag: "S5_R");
        AddItem(level, by, 33f, 26.5f, ItemEffectType.Recovery, randomPool: true, tag: "M1_I7");
        AddBlock(level, by, 2, 14, 2, 11, "W", respawn: false, tag: "W2");
        AddBlock(level, by, 15, 20, 5, 1, "S", SurfaceKind.Slick, tag: "L3");
        AddBlock(level, by, 28, 20, 4.5f, 1, "S", tag: "S6_DEC_R");
        AddItem(level, by, 30.25f, 18.5f, ItemEffectType.DirectionLock, randomPool: true, tag: "M1_I8");

        // Exit (0..20): unified off-center LEFT top step (centerX=168, w=112, y=-1208) + F3 beneath L4
        AddBlock(level, by, 5, 15, 4.5f, 1, "S", tag: "S6_L");
        AddBlock(level, by, 14, 15.5f, 6, 1, "F", tag: "F3");
        AddBlock(level, by, 24, 14, 5, 1, "S", tag: "S6_R");
        AddBlock(level, by, 16, 10, 5, 1, "S", SurfaceKind.Slick, tag: "L4");
        AddItem(level, by, 18.5f, 8.5f, ItemEffectType.Recovery, randomPool: true, tag: "M1_I9");
        AddBlock(level, by, 29, 9.5f, 4.5f, 1, "S", tag: "S7_ALT_R");
        AddPxBlock(level, sectorBottomPx, 168f, -1208f, 112f, 16f, "S", tag: "EXIT");
    }

    private static void BuildTemple0(LevelData level, int by, float sectorBottomPx, bool addUnifiedGate)
    {
        // Unified Temple Grand Portal E (320, -18, 184x18) — F_BOT removed per a09b22b so takeoff to S1_L/R is unobstructed
        if (addUnifiedGate)
            AddPxBlock(level, sectorBottomPx, 320f, -18f, 184f, 18f, "R", tag: "E");

        // Entry Chunk (60..80): Lower Temple symmetric wings around central bounce pillar W_MID
        AddBlock(level, by, 5, 72, 7, 1, "S", tag: "S1_L");
        AddBlock(level, by, 28, 72, 7, 1, "S", tag: "S1_R");
        AddBlock(level, by, 2, 66, 4, 1, "S", respawn: false, tag: "I_L");
        AddItem(level, by, 4f, 64.5f, ItemEffectType.DirectionLock, tag: "T_LOCK_L");
        AddBlock(level, by, 34, 66, 4, 1, "S", respawn: false, tag: "I_R1");
        AddItem(level, by, 36f, 64.5f, ItemEffectType.KineticNullifier, tag: "T_NULL_R1");
        AddBlock(level, by, 19, 63, 2, 8, "W", respawn: false, tag: "W_MID");
        AddBlock(level, by, 10, 66, 6, 1, "S", tag: "S2_L");
        AddBlock(level, by, 24, 66, 6, 1, "S", tag: "S2_R");
        AddBlock(level, by, 15, 61, 10, 1, "R", tag: "R");

        // Challenge 1 (40..60): Symmetric Sanctuary wings + F_C1 under choke + off-route I_L2
        AddBlock(level, by, 17, 57, 6, 1, "F", tag: "F_C1");
        AddBlock(level, by, 10, 55, 5, 1, "S", tag: "S2B_L");
        AddBlock(level, by, 25, 55, 5, 1, "S", tag: "S2B_R");
        AddBlock(level, by, 19, 44, 2, 10, "W", respawn: false, tag: "W_MID2");
        AddPxBlock(level, sectorBottomPx, 248f, -464f, 48f, 14f, "T", respawn: false, tag: "T1_L");
        AddPxBlock(level, sectorBottomPx, 392f, -464f, 48f, 14f, "T", respawn: false, tag: "T1_R");
        AddBlock(level, by, 2, 44, 4, 1, "S", respawn: false, tag: "I_L2");
        AddItem(level, by, 4f, 42.5f, ItemEffectType.Recovery, tag: "T_REC_R2");
        AddBlock(level, by, 4, 49, 5, 1, "S", tag: "S2C_L");
        AddBlock(level, by, 31, 49, 5, 1, "S", tag: "S2C_R");
        AddBlock(level, by, 14, 43, 12, 1, "R", tag: "R");

        // Challenge 2 (20..40): Precision temple ascent + F_C2 under choke + off-route I_R3
        AddBlock(level, by, 5, 37, 7, 1, "S", tag: "S2D_L");
        AddBlock(level, by, 28, 37, 7, 1, "S", tag: "S2D_R");
        AddBlock(level, by, 17, 34, 6, 1, "F", tag: "F_C2");
        AddBlock(level, by, 2, 23, 2, 12, "W", respawn: false, tag: "W_MID3_L");
        AddBlock(level, by, 36, 23, 2, 12, "W", respawn: false, tag: "W_MID3_R");
        AddBlock(level, by, 7, 31, 6, 1, "S", tag: "S2E_L");
        AddBlock(level, by, 27, 31, 6, 1, "S", tag: "S2E_R");
        AddBlock(level, by, 32, 26, 4, 1, "S", respawn: false, tag: "I_R3");
        AddItem(level, by, 34f, 24.5f, ItemEffectType.KineticNullifier, tag: "T_NULL_R3");
        AddBlock(level, by, 15, 25, 10, 1, "R", tag: "R");

        // Exit / Upper Summit Arena (4-tier layout matching summit sketch):
        // Flanking upper bounce walls W_L & W_R extended to top of Temple (open ceiling)
        AddBlock(level, by, 2, 0, 2, 15, "W", respawn: false, tag: "W_L");
        AddBlock(level, by, 36, 0, 2, 15, "W", respawn: false, tag: "W_R");

        // Tier 1 (bottom, y=304 px): 3 normal/recovery Grey platforms (left, center, right)
        AddBlock(level, by, 4.0f, 19f, 5.5f, 1f, "F", tag: "F_L");
        AddBlock(level, by, 16.0f, 19f, 8.0f, 1f, "S", tag: "S3_C");
        AddBlock(level, by, 30.5f, 19f, 5.5f, 1f, "F", tag: "F_R");
        AddItem(level, by, 33.5f, 17.5f, ItemEffectType.Recovery, tag: "T_REC_SUMMIT");

        // Tier 2 (lower-mid, y=216 px): 2 Blue Slick platforms flanking under GoalZone
        AddBlock(level, by, 10.0f, 13.5f, 5.5f, 1f, "S", SurfaceKind.Slick, tag: "S4_L");
        AddBlock(level, by, 24.5f, 13.5f, 5.5f, 1f, "S", SurfaceKind.Slick, tag: "S4_R");

        // Tier 3 (center, y=160 px): Green contested GoalZone pedestal G holding Elixir chest (52x18 px, slick surface)
        AddPxBlock(level, sectorBottomPx, 320f, -1120f, 52f, 18f, "R", SurfaceKind.Slick, respawn: false, tag: "G");

        // Tier 4 (top, y=80 px): 2 Yellow Counterplay Ledges flanking high & wide (+80 px above G, 81 px outward gap)
        AddBlock(level, by, 7.5f, 5.0f, 5.0f, 0.875f, "R", respawn: false, tag: "G_HIGH_L");
        AddBlock(level, by, 27.5f, 5.0f, 5.0f, 0.875f, "R", respawn: false, tag: "G_HIGH_R");
    }

    private static void AddBlock(
        LevelData level,
        int baseY,
        float x,
        float localY,
        float w,
        float h,
        string kind,
        SurfaceKind surface = SurfaceKind.Normal,
        bool respawn = true,
        string? tag = null)
    {
        level.Platforms.Add(new PlatformData
        {
            X = x,
            Y = baseY + localY,
            W = w,
            H = h,
            Kind = kind,
            Surface = surface,
            Respawn = respawn,
            Tag = tag,
        });
    }

    private static void AddPxBlock(
        LevelData level,
        float sectorBottomPx,
        float centerX,
        float topLocalYPx,
        float widthPx,
        float heightPx,
        string kind,
        SurfaceKind surface = SurfaceKind.Normal,
        bool respawn = true,
        string? tag = null)
    {
        float topWorldPx = sectorBottomPx + topLocalYPx;
        level.Platforms.Add(new PlatformData
        {
            X = (centerX - widthPx * 0.5f) / TileSize,
            Y = topWorldPx / TileSize,
            W = widthPx / TileSize,
            H = heightPx / TileSize,
            Kind = kind,
            Surface = surface,
            Respawn = respawn,
            Tag = tag,
        });
    }

    private static void AddItem(
        LevelData level,
        int baseY,
        float x,
        float localY,
        ItemEffectType effect,
        bool randomPool = false,
        string? tag = null)
    {
        level.ItemAnchors.Add(new ItemAnchorData
        {
            X = x,
            Y = baseY + localY,
            Effect = effect,
            RandomPool = randomPool,
            Tag = tag,
        });
    }
}
