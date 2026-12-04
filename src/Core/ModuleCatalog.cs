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
            Goal = new TileRect { X = 15, Y = 6, W = 10, H = 3 },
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
                ? new TileRect { X = 15, Y = 6, W = 10, H = 3 }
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
        // Chunk 3 (Entry 60..80): wide readable zig-zag + catcher F1 + bounce wall W1 (no L in Forest)
        AddBlock(level, by, 6, 72, 9, 1, "S", tag: "S1");
        AddBlock(level, by, 18, 66, 9, 1, "S", tag: "S2");
        AddBlock(level, by, 28, 61, 8, 1, "F", tag: "F1");
        AddBlock(level, by, 36, 51, 2, 10, "W", respawn: false, tag: "W1");

        // Chunk 2 (Challenge 1 40..60): rope-bridge rest R, main branch vs off-route item branch B_ITEM
        AddBlock(level, by, 15, 56, 10, 1, "R", tag: "R");
        AddBlock(level, by, 4, 50, 9, 1, "S", tag: "S3");
        AddBlock(level, by, 29, 50, 7, 1, "S", tag: "B_ITEM");
        AddItem(level, by, 32.5f, 48.5f, ItemEffectType.KineticNullifier, tag: "B_ITEM");
        AddBlock(level, by, 15, 45, 9, 1, "S", tag: "S4");
        AddItem(level, by, 19.5f, 43.5f, ItemEffectType.Recovery, tag: "S4_REC");
        AddBlock(level, by, 4, 40, 8, 1, "S", tag: "S5");

        // Chunk 1 (Challenge 2 20..40): canopy progression preserving Forest0 pacing
        AddBlock(level, by, 16, 35, 9, 1, "S", tag: "S6");
        AddBlock(level, by, 28, 30, 8, 1, "F", tag: "F2");
        AddBlock(level, by, 36, 20, 2, 10, "W", respawn: false, tag: "W2");
        AddBlock(level, by, 15, 25, 9, 1, "R", tag: "R2");
        AddItem(level, by, 19.5f, 23.5f, ItemEffectType.Recovery, tag: "B2_REC");
        AddBlock(level, by, 4, 20, 8, 1, "S", tag: "S7");

        // Chunk 0 (Exit 0..20): unified off-center LEFT top step (centerX=176, w=120, y=-1208 -> 72 px below seam)
        AddBlock(level, by, 15, 15, 7, 1, "S", tag: "S8");
        AddBlock(level, by, 23, 9.5f, 8, 1, "S", tag: "S9");
        AddPxBlock(level, sectorBottomPx, 176f, -1208f, 120f, 16f, "S", tag: "EXIT");
    }

    private static void BuildForest1(LevelData level, int by, float sectorBottomPx, bool addUnifiedGate)
    {
        if (addUnifiedGate)
            AddPxBlock(level, sectorBottomPx, 320f, -18f, 184f, 18f, "R", tag: "E");

        // Entry chunk (60..80): fast center-left climb vs right Recovery detour B1_ITEM
        AddBlock(level, by, 6, 72, 7, 1, "S", tag: "S1");
        AddBlock(level, by, 28, 71, 6, 1, "S", tag: "B1_ITEM");
        AddItem(level, by, 31f, 69.5f, ItemEffectType.Recovery, tag: "B1_REC");
        AddBlock(level, by, 17, 66, 7, 1, "S", tag: "S2");
        AddBlock(level, by, 28, 61, 7, 1, "F", tag: "F1");

        // Challenge 1 (40..60): split canopy, off-route B2_BUFF (Nullifier) left, P_AMBUSH (Lock) right + W1
        AddBlock(level, by, 15, 56, 8, 1, "R", tag: "R");
        AddBlock(level, by, 6, 50, 7, 1, "S", tag: "S3");
        AddBlock(level, by, 2, 44, 4, 1, "S", respawn: false, tag: "B2_BUFF");
        AddItem(level, by, 4f, 42.5f, ItemEffectType.KineticNullifier, tag: "B2_NULL");
        AddBlock(level, by, 29, 48, 6, 1, "S", tag: "P_AMBUSH");
        AddItem(level, by, 32f, 46.5f, ItemEffectType.DirectionLock, tag: "P_LOCK");
        AddBlock(level, by, 36, 37, 2, 11, "W", respawn: false, tag: "W1");
        AddBlock(level, by, 17, 44, 7, 1, "S", tag: "S4");

        // Challenge 2 (20..40): fast narrow canopy & side item branch B3
        AddBlock(level, by, 27, 38, 7, 1, "S", tag: "S5");
        AddBlock(level, by, 16, 32, 7, 1, "S", tag: "S6");
        AddBlock(level, by, 3, 29, 6, 1, "S", respawn: false, tag: "B3_ITEM");
        AddItem(level, by, 6f, 27.5f, ItemEffectType.Recovery, tag: "B3_REC");
        AddBlock(level, by, 29, 26, 6, 1, "S", tag: "P2_AMBUSH");
        AddItem(level, by, 32f, 24.5f, ItemEffectType.DirectionLock, tag: "P2_LOCK");
        AddBlock(level, by, 4, 24, 8, 1, "F", tag: "F2");
        AddBlock(level, by, 16, 19, 7, 1, "S", tag: "S7");

        // Exit (0..20): unified off-center RIGHT top step (centerX=472, w=112, y=-1208) launching onto Temple Gate
        AddBlock(level, by, 27, 14, 7, 1, "S", tag: "S8");
        AddBlock(level, by, 18, 9.5f, 7, 1, "S", tag: "S9");
        AddPxBlock(level, sectorBottomPx, 472f, -1208f, 112f, 16f, "S", tag: "EXIT");
    }

    private static void BuildMountain0(LevelData level, int by, float sectorBottomPx)
    {
        // Entry (60..80): readable stone steps, rest R, side item pocket
        AddBlock(level, by, 25, 72, 8, 1, "S", tag: "S1");
        AddBlock(level, by, 15, 66, 8, 1, "S", tag: "S2");
        AddBlock(level, by, 31, 63, 5, 1, "S", respawn: false, tag: "I_SIDE");
        AddItem(level, by, 33.5f, 61.5f, ItemEffectType.DirectionLock, randomPool: true, tag: "M0_I1");
        AddBlock(level, by, 4, 60, 8, 1, "R", tag: "R");
        AddItem(level, by, 8f, 58.5f, ItemEffectType.Recovery, randomPool: true, tag: "M0_I2");

        // Challenge 1 (40..60): catcher F1, bounce wall W1, first Low-Friction L1
        AddBlock(level, by, 16, 55, 8, 1, "F", tag: "F1");
        AddBlock(level, by, 27, 49, 8, 1, "S", tag: "S3");
        AddItem(level, by, 31f, 47.5f, ItemEffectType.KineticNullifier, randomPool: true, tag: "M0_I3");
        AddBlock(level, by, 36, 38, 2, 11, "W", respawn: false, tag: "W1");
        AddBlock(level, by, 15, 44, 8, 1, "S", SurfaceKind.Slick, tag: "L1");
        AddBlock(level, by, 4, 39, 7, 1, "S", tag: "S4");

        // Challenge 2 (20..40): rest R2, F2 catcher, W2, second L2
        AddBlock(level, by, 16, 34, 8, 1, "R", tag: "R2");
        AddBlock(level, by, 27, 29, 8, 1, "F", tag: "F2");
        AddBlock(level, by, 36, 18, 2, 11, "W", respawn: false, tag: "W2");
        AddBlock(level, by, 15, 25, 8, 1, "S", SurfaceKind.Slick, tag: "L2");
        AddItem(level, by, 19f, 23.5f, ItemEffectType.Recovery, randomPool: true, tag: "M0_I4");
        AddBlock(level, by, 4, 20, 8, 1, "S", tag: "S5");

        // Exit (0..20): unified off-center LEFT top step (centerX=168, w=116, y=-1208)
        AddBlock(level, by, 12, 15, 7, 1, "S", tag: "S6");
        AddBlock(level, by, 21, 9.5f, 8, 1, "S", tag: "S7");
        AddPxBlock(level, sectorBottomPx, 168f, -1208f, 116f, 16f, "S", tag: "EXIT");
    }

    private static void BuildMountain1(LevelData level, int by, float sectorBottomPx, bool addUnifiedGate)
    {
        if (addUnifiedGate)
            AddPxBlock(level, sectorBottomPx, 320f, -18f, 184f, 18f, "R", tag: "E");

        // Entry (60..80): irregular narrow crags + body-block escape ledges ESC_L / ESC_R + random anchors
        AddBlock(level, by, 26, 72, 6, 1, "S", tag: "S1");
        AddBlock(level, by, 5, 70, 5, 1, "S", tag: "ESC_L");
        AddItem(level, by, 7.5f, 68.5f, ItemEffectType.DirectionLock, randomPool: true, tag: "M1_I1");
        AddBlock(level, by, 16, 66, 6, 1, "S", tag: "S2");
        AddBlock(level, by, 30, 62, 5, 1, "S", tag: "ESC_R");
        AddBlock(level, by, 6, 60, 7, 1, "R", tag: "R");

        // Challenge 1 (40..60): ceiling C1 forcing angled jump out of R, catcher F1, W1, L1, I_TOP_L
        AddBlock(level, by, 2, 52, 6, 1, "C", respawn: false, tag: "C1");
        AddBlock(level, by, 16, 55, 8, 1, "F", tag: "F1");
        AddItem(level, by, 20f, 53.5f, ItemEffectType.Recovery, randomPool: true, tag: "M1_I2");
        AddBlock(level, by, 28, 49, 6, 1, "S", tag: "S3");
        AddItem(level, by, 31f, 47.5f, ItemEffectType.KineticNullifier, randomPool: true, tag: "M1_I3");
        AddBlock(level, by, 36, 38, 2, 11, "W", respawn: false, tag: "W1");
        AddBlock(level, by, 15, 44, 7, 1, "S", SurfaceKind.Slick, tag: "L1");
        AddBlock(level, by, 3, 47, 5, 1, "S", respawn: false, tag: "I_TOP_L");
        AddItem(level, by, 5.5f, 45.5f, ItemEffectType.Recovery, randomPool: true, tag: "M1_I4");
        AddBlock(level, by, 6, 39, 6, 1, "S", tag: "S4");

        // Challenge 2 (20..40): R2, C2, F2, W2, L2
        AddBlock(level, by, 17, 34, 7, 1, "R", tag: "R2");
        AddBlock(level, by, 31, 27, 7, 1, "C", respawn: false, tag: "C2");
        AddBlock(level, by, 27, 29, 7, 1, "F", tag: "F2");
        AddBlock(level, by, 7, 26, 7, 1, "S", SurfaceKind.Slick, tag: "L2");
        AddItem(level, by, 10.5f, 24.5f, ItemEffectType.KineticNullifier, randomPool: true, tag: "M1_I5");
        AddBlock(level, by, 2, 14, 2, 10, "W", respawn: false, tag: "W2");
        AddBlock(level, by, 16, 19, 7, 1, "S", tag: "S5");

        // Exit (0..20): unified off-center LEFT top step (centerX=168, w=112, y=-1208) launching onto Temple Portal
        AddBlock(level, by, 26, 14, 6, 1, "S", tag: "S6");
        AddBlock(level, by, 17, 9.5f, 7, 1, "S", tag: "S7");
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
        AddBlock(level, by, 19, 63, 2, 8, "W", respawn: false, tag: "W_MID");
        AddBlock(level, by, 10, 66, 6, 1, "S", tag: "S2_L");
        AddBlock(level, by, 24, 66, 6, 1, "S", tag: "S2_R");
        AddBlock(level, by, 15, 61, 10, 1, "R", tag: "R");
        AddItem(level, by, 20f, 59.5f, ItemEffectType.KineticNullifier, tag: "T_NULL_R1");

        // Challenge 1 (40..60): Symmetric Sanctuary wings with optional inner collapsing traps T1_L / T1_R
        AddBlock(level, by, 10, 55, 5, 1, "S", tag: "S2B_L");
        AddBlock(level, by, 25, 55, 5, 1, "S", tag: "S2B_R");
        AddBlock(level, by, 19, 44, 2, 10, "W", respawn: false, tag: "W_MID2");
        AddPxBlock(level, sectorBottomPx, 248f, -464f, 48f, 14f, "T", respawn: false, tag: "T1_L");
        AddPxBlock(level, sectorBottomPx, 392f, -464f, 48f, 14f, "T", respawn: false, tag: "T1_R");
        AddBlock(level, by, 4, 49, 5, 1, "S", tag: "S2C_L");
        AddBlock(level, by, 31, 49, 5, 1, "S", tag: "S2C_R");
        AddBlock(level, by, 14, 43, 12, 1, "R", tag: "R");
        AddItem(level, by, 20f, 41.5f, ItemEffectType.Recovery, tag: "T_REC_R2");

        // Challenge 2 (20..40): Precision temple ascent leading into Roof Cap Summit
        AddBlock(level, by, 5, 37, 7, 1, "S", tag: "S2D_L");
        AddBlock(level, by, 28, 37, 7, 1, "S", tag: "S2D_R");
        AddBlock(level, by, 2, 23, 2, 12, "W", respawn: false, tag: "W_MID3_L");
        AddBlock(level, by, 36, 23, 2, 12, "W", respawn: false, tag: "W_MID3_R");
        AddBlock(level, by, 7, 31, 6, 1, "S", tag: "S2E_L");
        AddBlock(level, by, 27, 31, 6, 1, "S", tag: "S2E_R");
        AddBlock(level, by, 15, 25, 10, 1, "R", tag: "R");
        AddItem(level, by, 20f, 23.5f, ItemEffectType.KineticNullifier, tag: "T_NULL_R3");

        // Exit / Upper Summit Arena (0..22.5 tiles = 360px Roof Cap frame):
        // F_L & F_R at Y=19 (56 px above 360px frame bottom >= 48 px safe margin)
        AddBlock(level, by, 4, 19, 7, 1, "F", tag: "F_L");
        AddBlock(level, by, 29, 19, 7, 1, "F", tag: "F_R");
        AddItem(level, by, 33f, 17.5f, ItemEffectType.Recovery, tag: "T_REC_SUMMIT");

        // Flanking upper bounce walls W_L & W_R
        AddBlock(level, by, 2, 4, 2, 11, "W", respawn: false, tag: "W_L");
        AddBlock(level, by, 36, 4, 2, 11, "W", respawn: false, tag: "W_R");

        // Return climb steps S3_L & S3_R
        AddBlock(level, by, 13, 16, 5, 1, "S", tag: "S3_L");
        AddBlock(level, by, 22, 16, 5, 1, "S", tag: "S3_R");

        // Temple Trap T (44x14 px OPP cracked slab) on outer-left fast flank
        AddPxBlock(level, sectorBottomPx, 56f, -1040f, 44f, 14f, "T", respawn: false, tag: "T");

        // Overhead beam C blocking straight center jump into GoalZone G
        AddBlock(level, by, 16, 12, 8, 1, "C", respawn: false, tag: "C");

        // Low-Friction S4_L & S4_R flanking GoalZone G (GDD §1.4.2)
        AddBlock(level, by, 5, 13, 6, 1, "S", SurfaceKind.Slick, tag: "S4_L");
        AddBlock(level, by, 29, 13, 6, 1, "S", SurfaceKind.Slick, tag: "S4_R");

        // Open-sided GoalZone Pedestal G holding Elixir (156x18 px, below 42 px Top HUD & Roof Cap)
        AddPxBlock(level, sectorBottomPx, 320f, -1136f, 156f, 18f, "R", respawn: false, tag: "G");

        // Roof Cap Ceiling Beam at Y=3 (y = 48..62 px, 14px thick beam keeping top 0..48 clear for Top HUD)
        AddPxBlock(level, sectorBottomPx, 320f, -1232f, 576f, 14f, "C", respawn: false, tag: "ROOF_CAP");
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
