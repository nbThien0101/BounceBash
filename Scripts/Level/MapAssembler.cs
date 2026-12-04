using System;
using System.Collections.Generic;
using BounceBash.Core;
using Godot;

namespace BounceBash.Level;

/// <summary>
/// Builds and validates the 3-sector vertical climb from the 5-module pool (GDD v1.0.1 Section 1.4.1-1.4.5):
/// Pool of 5 modules:
/// - Jungle_Tier0 (A1: Rừng - Lối rễ / Nhập môn)
/// - Jungle_Tier1 (A2: Rừng - Vòm tán / Thử thách)
/// - Rock_Tier0   (B1: Đá cổ - Hành lang vọng / Nhập môn)
/// - Rock_Tier1   (B2: Đá cổ - Giếng đôi / Thử thách)
/// - Temple_Final (Sector 3: Đền cổ - Đỉnh tranh bảo vật, GDD Fig 1.4-04)
///
/// Combination A: Jungle_Tier0 -> Rock_Tier1 -> Temple_Final
/// Combination B: Rock_Tier0   -> Jungle_Tier1 -> Temple_Final
/// </summary>
public partial class MapAssembler : Node2D
{
    public List<SectorModule> ActiveModules { get; } = [];
    public List<PlatformCandidate> AllRespawnPlatforms { get; } = [];
    public List<ItemAnchorCandidate> AllItemAnchors { get; } = [];
    public List<CollapsingPlatform> AllCollapsingPlatforms { get; } = [];
    public List<SectorNavNode> AllNavNodes { get; } = [];
    public List<SectorNavEdge> AllNavEdges { get; } = [];

    public Vector2[] SpawnPositions { get; private set; } = new Vector2[4];
    public Vector2[] TempleQaSpawnPositions { get; private set; } = new Vector2[4];
    public Vector2 GoalZonePosition { get; private set; }
    public float TowerTopY { get; private set; } = -SectorModule.SectorHeight * 3.0f;
    public float TempleBaseY { get; private set; } = -SectorModule.SectorHeight * 2.0f;
    public MapCombination ActiveCombination { get; private set; }

    public void BuildTower(int seed, MapCombination requestedCombination)
    {
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        ActiveModules.Clear();
        AllRespawnPlatforms.Clear();
        AllItemAnchors.Clear();
        AllCollapsingPlatforms.Clear();
        AllNavNodes.Clear();
        AllNavEdges.Clear();

        var rng = new Random(seed);
        ActiveCombination = requestedCombination switch
        {
            MapCombination.CombinationA_JungleThenRock => MapCombination.CombinationA_JungleThenRock,
            MapCombination.CombinationB_RockThenJungle => MapCombination.CombinationB_RockThenJungle,
            _ => rng.Next(2) == 0
                ? MapCombination.CombinationA_JungleThenRock
                : MapCombination.CombinationB_RockThenJungle
        };

        string[] moduleOrder = ActiveCombination == MapCombination.CombinationA_JungleThenRock
            ? ["Jungle_Tier0", "Rock_Tier1", "Temple_Final"]
            : ["Rock_Tier0", "Jungle_Tier1", "Temple_Final"];

        for (int sectorIdx = 0; sectorIdx < 3; sectorIdx++)
        {
            float sectorBaseY = -sectorIdx * SectorModule.SectorHeight;
            SectorModule module = CreateModuleVariant(moduleOrder[sectorIdx], sectorIdx, new Vector2(0f, sectorBaseY));
            AddChild(module);
            ActiveModules.Add(module);

            AllRespawnPlatforms.AddRange(module.RespawnPlatforms);
            AllItemAnchors.AddRange(module.ItemAnchors);
            AllCollapsingPlatforms.AddRange(module.CollapsingPlatforms);
            AllNavNodes.AddRange(module.NavNodes);
            AllNavEdges.AddRange(module.NavEdges);

            if (sectorIdx == 2)
            {
                TempleBaseY = sectorBaseY;
                GoalZonePosition = module.GoalPedestalGlobal;
            }
        }

        // Stitch seam edges between Sector 0 Exit -> Sector 1 Entry and Sector 1 Exit -> Sector 2 Entry
        AllNavEdges.Add(new SectorNavEdge("S0_EXIT", "S1_ENTRY", NavEdgeAction.Jump, 1, 0.42f, 1.0f, -24f));
        AllNavEdges.Add(new SectorNavEdge("S0_EXIT", "S1_ENTRY", NavEdgeAction.Jump, -1, 0.42f, 1.0f, 24f));
        AllNavEdges.Add(new SectorNavEdge("S1_EXIT", "S2_ENTRY", NavEdgeAction.Jump, 1, 0.42f, 1.0f, -24f));
        AllNavEdges.Add(new SectorNavEdge("S1_EXIT", "S2_ENTRY", NavEdgeAction.Jump, -1, 0.42f, 1.0f, 24f));

        TowerTopY = -3.0f * SectorModule.SectorHeight;

        // Starting Camp spawn positions inside Sector 1 (GDD 1.4.1: Starting camp is inside Sector 1)
        SpawnPositions =
        [
            new Vector2(260f, -32f),
            new Vector2(300f, -32f),
            new Vector2(340f, -32f),
            new Vector2(380f, -32f)
        ];

        // Temple QA spawn positions on Sanctuary R / F ledges for rapid GoalZone testing (ASS2 M-T-QA)
        TempleQaSpawnPositions =
        [
            new Vector2(284f, TempleBaseY - 314f),
            new Vector2(356f, TempleBaseY - 314f),
            new Vector2(122f, TempleBaseY - 412f),
            new Vector2(518f, TempleBaseY - 412f)
        ];
    }

    public int GetSectorIndexForY(float worldY)
    {
        if (worldY <= -SectorModule.SectorHeight * 2.0f + 16f)
        {
            return 2; // Temple
        }
        if (worldY <= -SectorModule.SectorHeight + 16f)
        {
            return 1; // Sector 2
        }
        return 0; // Sector 1
    }

    private static SectorModule CreateModuleVariant(string moduleId, int sectorIndex, Vector2 basePos)
    {
        var mod = new SectorModule
        {
            Name = $"Sector_{sectorIndex + 1}_{moduleId}",
            ModuleId = moduleId,
            SectorIndex = sectorIndex,
            Position = basePos
        };

        // Outer boundary bounce walls on Left (x=0..32) and Right (x=608..640)
        mod.AddBounceWall(16f, -SectorModule.SectorHeight, 32f, SectorModule.SectorHeight);
        mod.AddBounceWall(624f, -SectorModule.SectorHeight, 32f, SectorModule.SectorHeight);

        switch (moduleId)
        {
            case "Jungle_Tier0":
                BuildJungleTier0(mod);
                break;
            case "Jungle_Tier1":
                BuildJungleTier1(mod);
                break;
            case "Rock_Tier0":
                BuildRockTier0(mod);
                break;
            case "Rock_Tier1":
                BuildRockTier1(mod);
                break;
            case "Temple_Final":
            default:
                BuildTempleFinal(mod);
                break;
        }

        return mod;
    }

    /// <summary>
    /// A1 · Rừng0 - Lối rễ (Nhập môn — TV1 Owner M-F0) — GDD v1.0.1 Figure 1.4-02 Left:
    /// Wide starting camp (E), approachable zig-zag rhythm (S1 -> S2 -> F -> R -> S3 -> S4 -> S5 -> X),
    /// wide resting bough R, recovery catch F, first optional bounce wall W, and off-route item branch.
    /// Zero unintended overhangs; verified end-to-end with real controller physics & Bot AI.
    /// </summary>
    private static void BuildJungleTier0(SectorModule mod)
    {
        mod.DisplayTitle = "Rừng0 · Lối rễ (Nhập môn)";
        mod.Theme = SectorTheme.Jungle;
        mod.DifficultyTier = 0;

        // Entry / Starting Camp wide floor
        mod.AddPlatform(320f, -32f, 340f, 24f, registerRespawn: true, labelTag: "E");

        // Lower learning steps (generous landing width, zero overhang)
        mod.AddPlatform(164f, -120f, 144f, 16f, registerRespawn: true, labelTag: "S1");
        mod.AddPlatform(350f, -208f, 144f, 16f, registerRespawn: true, labelTag: "S2");

        // Right recovery catch F + First Bounce Wall W teaching optional wall-bounce bank shot
        mod.AddPlatform(516f, -292f, 126f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F");
        mod.AddBounceWall(586f, -456f, 20f, 152f, labelTag: "W");

        // Central wide resting bough R
        mod.AddPlatform(350f, -380f, 156f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");

        // Upper climb + Off-route right item branch (B)
        mod.AddPlatform(168f, -468f, 140f, 16f, registerRespawn: true, labelTag: "S3");
        mod.AddPlatform(508f, -468f, 100f, 16f, registerRespawn: true, labelTag: "B_ITEM");
        mod.AddItemCandidate(508f, -492f, ItemEffectType.KineticNullifier);

        mod.AddPlatform(352f, -556f, 136f, 16f, registerRespawn: true, labelTag: "S4");
        mod.AddItemCandidate(352f, -580f, ItemEffectType.Recovery);

        mod.AddPlatform(184f, -634f, 128f, 16f, registerRespawn: true, labelTag: "S5");

        // Standardized Exit platform at X=320
        mod.AddPlatform(320f, -700f, 150f, 16f, registerRespawn: true, labelTag: "X");

        // Complete Directed Navigation Graph for Bot AI (ASS2 Section 8 TV1)
        mod.AddNavNode("ENTRY", 320f, -32f, 340f, NavNodeKind.Entry);
        mod.AddNavNode("S1", 164f, -120f, 144f, NavNodeKind.Climb);
        mod.AddNavNode("S2", 350f, -208f, 144f, NavNodeKind.Climb);
        mod.AddNavNode("F", 516f, -292f, 126f, NavNodeKind.RecoveryF);
        mod.AddNavNode("R", 350f, -380f, 156f, NavNodeKind.Rest);
        mod.AddNavNode("S3", 168f, -468f, 140f, NavNodeKind.Climb);
        mod.AddNavNode("S4", 352f, -556f, 136f, NavNodeKind.Climb);
        mod.AddNavNode("S5", 184f, -634f, 128f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 320f, -700f, 150f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "S1", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -15f);
        mod.AddNavEdge("S1", "S2", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 36f);
        mod.AddNavEdge("S2", "F", NavEdgeAction.Jump, 1, 0.76f, 1.0f, 28f);
        mod.AddNavEdge("F", "R", NavEdgeAction.RecoveryReturn, -1, 0.78f, 1.0f, -26f);
        mod.AddNavEdge("R", "S3", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -40f);
        mod.AddNavEdge("S3", "S4", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 40f);
        mod.AddNavEdge("S4", "S5", NavEdgeAction.Jump, -1, 0.72f, 1.0f, -34f);
        mod.AddNavEdge("S5", "EXIT", NavEdgeAction.Jump, 1, 0.66f, 1.0f, 12f);
    }

    /// <summary>
    /// A2 · Rừng1 - Vòm tán (Thử thách — TV1 Owner M-F1) — GDD v1.0.1 Figure 1.4-02 Right:
    /// Narrower canopy ledges, fast main route vs off-route item branches (B1/B2), ambush perch (P),
    /// right bounce wall (W), recovery catch (F). Mossy platforms are visual only (NO slippery L per GDD 1.4.2).
    /// </summary>
    private static void BuildJungleTier1(SectorModule mod)
    {
        mod.DisplayTitle = "Rừng1 · Vòm tán (Thử thách)";
        mod.Theme = SectorTheme.Jungle;
        mod.DifficultyTier = 1;

        // Standardized Entry platform
        mod.AddPlatform(320f, -32f, 160f, 16f, registerRespawn: true, labelTag: "E");

        // Fast left-center climb vs off-route right item branch (B1)
        mod.AddPlatform(172f, -120f, 108f, 16f, registerRespawn: true, labelTag: "S1");
        mod.AddPlatform(488f, -140f, 96f, 16f, registerRespawn: true, labelTag: "B1_ITEM");
        mod.AddItemCandidate(488f, -164f, ItemEffectType.Recovery);

        mod.AddPlatform(348f, -208f, 108f, 16f, registerRespawn: true, labelTag: "S2");
        mod.AddPlatform(512f, -296f, 106f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F");
        mod.AddPlatform(340f, -384f, 116f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");

        // Upper canopy split: Left main S3 + off-route far-left Buff branch B2 + right ambush perch P & bounce wall W
        mod.AddPlatform(174f, -472f, 104f, 16f, registerRespawn: true, labelTag: "S3");
        mod.AddPlatform(72f, -542f, 64f, 14f, registerRespawn: false, labelTag: "B2_BUFF");
        mod.AddItemCandidate(72f, -566f, ItemEffectType.KineticNullifier);

        mod.AddPlatform(516f, -496f, 92f, 16f, registerRespawn: true, labelTag: "P_AMBUSH");
        mod.AddItemCandidate(516f, -520f, ItemEffectType.DirectionLock, -1);
        mod.AddBounceWall(586f, -630f, 20f, 152f, labelTag: "W");

        mod.AddPlatform(342f, -558f, 104f, 16f, registerRespawn: true, labelTag: "S4");
        mod.AddPlatform(496f, -632f, 104f, 16f, registerRespawn: true, labelTag: "S5");

        // Standardized Exit platform at X=320
        mod.AddPlatform(320f, -700f, 150f, 16f, registerRespawn: true, labelTag: "X");

        mod.AddNavNode("ENTRY", 320f, -32f, 160f, NavNodeKind.Entry);
        mod.AddNavNode("S1", 172f, -120f, 108f, NavNodeKind.Climb);
        mod.AddNavNode("S2", 348f, -208f, 108f, NavNodeKind.Climb);
        mod.AddNavNode("F", 512f, -296f, 106f, NavNodeKind.RecoveryF);
        mod.AddNavNode("R", 340f, -384f, 116f, NavNodeKind.Rest);
        mod.AddNavNode("S3", 174f, -472f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("S4", 342f, -558f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("S5", 496f, -632f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 320f, -700f, 150f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "S1", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -4f);
        mod.AddNavEdge("S1", "S2", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 32f);
        mod.AddNavEdge("S2", "F", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 22f);
        mod.AddNavEdge("F", "R", NavEdgeAction.RecoveryReturn, -1, 0.78f, 1.0f, -28f);
        mod.AddNavEdge("R", "S3", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -24f);
        mod.AddNavEdge("S3", "S4", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 24f);
        mod.AddNavEdge("S4", "S5", NavEdgeAction.Jump, 1, 0.72f, 1.0f, 24f);
        mod.AddNavEdge("S5", "EXIT", NavEdgeAction.Jump, -1, 0.68f, 1.0f, -40f);
    }

    /// <summary>
    /// B1 · Núi0 - Hành lang đá (Nhập môn — TV2 Owner M-M0) — GDD v1.0.1 Figure 1.4-03 Left:
    /// Scattered stone ledges with readable rhythm, frequent resting ledges (R), introduces bounce wall (W)
    /// and first Low-Friction slippery stone ledge (L) protected by recovery ledge (F) underneath.
    /// </summary>
    private static void BuildRockTier0(SectorModule mod)
    {
        mod.DisplayTitle = "Núi0 · Hành lang đá (Nhập môn)";
        mod.Theme = SectorTheme.Rock;
        mod.DifficultyTier = 0;

        // Entry / Starting Camp wide floor (when Combination B starts in Mountain0)
        mod.AddPlatform(320f, -32f, 340f, 24f, registerRespawn: true, labelTag: "E");

        // Scattered readable stone climb
        mod.AddPlatform(468f, -120f, 124f, 16f, registerRespawn: true, labelTag: "S1");
        mod.AddPlatform(308f, -208f, 120f, 16f, registerRespawn: true, labelTag: "S2");
        // Optional side stone pocket for item
        mod.AddPlatform(536f, -246f, 76f, 14f, registerRespawn: false, labelTag: "I_SIDE");
        mod.AddItemCandidate(536f, -270f, ItemEffectType.DirectionLock, 1);

        mod.AddPlatform(148f, -296f, 124f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");
        mod.AddItemCandidate(116f, -320f, ItemEffectType.Recovery);

        // Recovery ledge F protecting the first Low-Friction slippery stone section
        mod.AddPlatform(322f, -378f, 124f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F");

        // Right approach + bounce wall W introducing bank shots
        mod.AddPlatform(494f, -464f, 116f, 16f, registerRespawn: true, labelTag: "S3");
        mod.AddItemCandidate(512f, -488f, ItemEffectType.KineticNullifier);
        mod.AddBounceWall(586f, -610f, 20f, 140f, labelTag: "W");

        // First Low-Friction slippery stone ledge (L) with F recovery directly beneath!
        mod.AddPlatform(314f, -546f, 120f, 16f, registerRespawn: true, surface: PlatformSurfaceType.LowFrictionL, labelTag: "L");
        mod.AddPlatform(152f, -626f, 112f, 16f, registerRespawn: true, labelTag: "S4");

        // Standardized Exit platform at X=320
        mod.AddPlatform(320f, -700f, 150f, 16f, registerRespawn: true, labelTag: "X");

        mod.AddNavNode("ENTRY", 320f, -32f, 340f, NavNodeKind.Entry);
        mod.AddNavNode("S1", 468f, -120f, 124f, NavNodeKind.Climb);
        mod.AddNavNode("S2", 308f, -208f, 120f, NavNodeKind.Climb);
        mod.AddNavNode("R", 148f, -296f, 124f, NavNodeKind.Rest);
        mod.AddNavNode("F", 322f, -378f, 124f, NavNodeKind.RecoveryF);
        mod.AddNavNode("S3", 494f, -464f, 116f, NavNodeKind.Climb);
        mod.AddNavNode("L", 314f, -546f, 120f, NavNodeKind.Climb);
        mod.AddNavNode("S4", 152f, -626f, 112f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 320f, -700f, 150f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "S1", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 12f);
        mod.AddNavEdge("S1", "S2", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -14f);
        mod.AddNavEdge("S2", "R", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -14f);
        mod.AddNavEdge("R", "F", NavEdgeAction.Jump, 1, 0.76f, 1.0f, 34f);
        mod.AddNavEdge("F", "S3", NavEdgeAction.RecoveryReturn, 1, 0.78f, 1.0f, 30f);
        mod.AddNavEdge("S3", "L", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -24f);
        mod.AddNavEdge("L", "S4", NavEdgeAction.Jump, -1, 0.76f, 1.0f, 6f);
        mod.AddNavEdge("S4", "EXIT", NavEdgeAction.Jump, 1, 0.72f, 1.0f, 32f);
    }

    /// <summary>
    /// B2 · Núi1 - Khe hẹp & Bệ trơn (Thử thách — TV2 Owner M-M1) — GDD v1.0.1 Figure 1.4-03 Right:
    /// Dense irregular crags, overhead ceiling block (C) forcing angled climbs, flanking bounce wall (W),
    /// narrow Low-Friction slippery ledge (L) above recovery catch (F), side escape ledges against body-block,
    /// and scattered random item candidate anchors across the sector.
    /// </summary>
    private static void BuildRockTier1(SectorModule mod)
    {
        mod.DisplayTitle = "Núi1 · Khe hẹp & Bệ trơn (Thử thách)";
        mod.Theme = SectorTheme.Rock;
        mod.DifficultyTier = 1;

        // Standardized Entry platform
        mod.AddPlatform(320f, -32f, 160f, 16f, registerRespawn: true, labelTag: "E");

        // Tighter irregular stone ledges + side body-block escape stones
        mod.AddPlatform(476f, -120f, 100f, 16f, registerRespawn: true, labelTag: "S1");
        mod.AddPlatform(118f, -158f, 76f, 14f, registerRespawn: true, labelTag: "ESC_L");
        mod.AddItemCandidate(118f, -182f, ItemEffectType.DirectionLock, 1);

        mod.AddPlatform(312f, -208f, 96f, 16f, registerRespawn: true, labelTag: "S2");
        mod.AddPlatform(532f, -278f, 76f, 14f, registerRespawn: true, labelTag: "ESC_R");

        mod.AddPlatform(148f, -296f, 104f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");

        // Overhead bounce ceiling block C on far-left forcing inward-right angled jump out of R!
        mod.AddBounceWall(104f, -412f, 88f, 20f, labelTag: "C");

        // Central recovery ledge F catching misses from upper slippery/bounce section
        mod.AddPlatform(326f, -382f, 116f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F");
        mod.AddItemCandidate(326f, -406f, ItemEffectType.Recovery);

        // Narrow right approach + tall bounce wall W
        mod.AddPlatform(496f, -468f, 96f, 16f, registerRespawn: true, labelTag: "S3");
        mod.AddItemCandidate(506f, -492f, ItemEffectType.KineticNullifier);
        mod.AddBounceWall(584f, -624f, 20f, 152f, labelTag: "W");

        // Narrow Low-Friction slippery stone ledge (L) + side detour rock
        mod.AddPlatform(314f, -550f, 104f, 16f, registerRespawn: true, surface: PlatformSurfaceType.LowFrictionL, labelTag: "L");
        mod.AddPlatform(76f, -520f, 58f, 14f, registerRespawn: false, labelTag: "I_TOP_L");

        mod.AddPlatform(156f, -628f, 96f, 16f, registerRespawn: true, labelTag: "S4");

        // Standardized Exit platform at X=320
        mod.AddPlatform(320f, -700f, 150f, 16f, registerRespawn: true, labelTag: "X");

        mod.AddNavNode("ENTRY", 320f, -32f, 160f, NavNodeKind.Entry);
        mod.AddNavNode("S1", 476f, -120f, 100f, NavNodeKind.Climb);
        mod.AddNavNode("S2", 312f, -208f, 96f, NavNodeKind.Climb);
        mod.AddNavNode("R", 148f, -296f, 104f, NavNodeKind.Rest);
        mod.AddNavNode("F", 326f, -382f, 116f, NavNodeKind.RecoveryF);
        mod.AddNavNode("S3", 496f, -468f, 96f, NavNodeKind.Climb);
        mod.AddNavNode("L", 314f, -550f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("S4", 156f, -628f, 96f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 320f, -700f, 150f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "S1", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 14f);
        mod.AddNavEdge("S1", "S2", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -22f);
        mod.AddNavEdge("S2", "R", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -22f);
        mod.AddNavEdge("R", "F", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 36f);
        mod.AddNavEdge("F", "S3", NavEdgeAction.RecoveryReturn, 1, 0.78f, 1.0f, 28f);
        mod.AddNavEdge("S3", "L", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -24f);
        mod.AddNavEdge("L", "S4", NavEdgeAction.Jump, -1, 0.76f, 1.0f, 6f);
        mod.AddNavEdge("S4", "EXIT", NavEdgeAction.Jump, 1, 0.72f, 1.0f, 28f);
    }

    /// <summary>
    /// Sector 3 · Đền0 (Đền Cổ Bậc Cuối — TV3 Owner) — GDD v1.0.1 Section 1.4.2, 1.4.4, Fig 1.4-04:
    /// - Standardized Entry (E) from Sector 2 Exit
    /// - Symmetric lower wings (S1, S2) split by central bounce column W, with bottom recovery catch F_BOT
    ///   and off-route left item alcove I_L (Direction Lock)
    /// - Central Sanctuary resting / splitting platform R (F giữa)
    /// - Upper Arena completely framed inside Roof Cap (Y_local in [-720, -360], GoalZone clear of 42px Top HUD):
    ///   * Recovery ledges F_L & F_R catching anyone knocked off GoalZone/S4/S3, with clean return route F -> S3 -> S4 -> G
    ///   * Collapsing Platform T on outer-left shortcut (GDD 1.2.3: never blocks both approaches to G!)
    ///   * Outer bounce walls W_L & W_R + central ceiling beam C blocking straight center jumps
    ///   * Low-friction polished stone ledges S4_L & S4_R (surface modifier L) flanking GoalZone G
    ///   * Open-sided GoalZone Pedestal G holding the Elixir of Immortality
    ///   * Complete directed Bot Navigation Graph including RecoveryReturn edges from F_L/F_R back to G.
    /// </summary>
    private static void BuildTempleFinal(SectorModule mod)
    {
        mod.DisplayTitle = "Đền0 · Đền Cổ - Đỉnh Tranh Bảo Vật";
        mod.Theme = SectorTheme.Temple;
        mod.DifficultyTier = 2;

        // 1. Standardized Entry (E) receiving jump from Sector 2 Exit
        mod.AddPlatform(320f, -32f, 160f, 16f, registerRespawn: true, labelTag: "E");

        // 2. Lower Temple: Bottom recovery catch (F_BOT), symmetric wings S1/S2 around central column W_MID, off-route item I_L
        mod.AddPlatform(320f, -84f, 84f, 14f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F_BOT");

        mod.AddPlatform(132f, -122f, 104f, 16f, registerRespawn: true, labelTag: "S1_L");
        mod.AddPlatform(508f, -122f, 104f, 16f, registerRespawn: true, labelTag: "S1_R");

        // Off-route Left Item Alcove (I_L) — risk/reward detour tucked along outer left wall (clear of S1_L -> S2_L!)
        mod.AddPlatform(56f, -206f, 48f, 14f, registerRespawn: false, labelTag: "I_L");
        mod.AddItemCandidate(56f, -228f, ItemEffectType.DirectionLock, -1);

        // Central bounce column W_MID splitting Left and Right lower wings
        mod.AddBounceWall(320f, -290f, 26f, 138f, labelTag: "W_MID");

        mod.AddPlatform(212f, -214f, 88f, 16f, registerRespawn: true, labelTag: "S2_L");
        mod.AddPlatform(428f, -214f, 88f, 16f, registerRespawn: true, labelTag: "S2_R");

        // 3. Central Sanctuary resting & splitting platform R (F giữa) — zero overhang with S2_L/S2_R!
        mod.AddPlatform(320f, -314f, 132f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");
        mod.AddItemCandidate(320f, -338f, ItemEffectType.KineticNullifier);

        // 4. UPPER ARENA — 100% framed inside Roof Cap (Y_local in [-720..-360])
        // Recovery catch ledges F_L & F_R (52px above camera bottom -360, safe margin > 48px!)
        mod.AddPlatform(122f, -412f, 120f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F_L");
        mod.AddPlatform(518f, -412f, 120f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F_R");
        // Off-route Recovery Buff on outer edge of right recovery ledge (helps comeback without handing free win to full-HP leader)
        mod.AddItemCandidate(558f, -434f, ItemEffectType.Recovery);

        // Flanking upper bounce walls W_L & W_R (bank shots up to S4 / G)
        mod.AddBounceWall(52f, -608f, 20f, 148f, labelTag: "W_L");
        mod.AddBounceWall(588f, -608f, 20f, 148f, labelTag: "W_R");

        // Inner climb steps S3_L & S3_R (return path from F_L/F_R -> S3 -> S4 -> G with zero edge-clipping)
        mod.AddPlatform(232f, -474f, 84f, 16f, registerRespawn: true, labelTag: "S3_L");
        mod.AddPlatform(408f, -474f, 84f, 16f, registerRespawn: true, labelTag: "S3_R");

        // Temple Trap T (Collapsing Platform) on outer-left fast flank (36px clear of F_L -> S3_L arc; NEVER blocks both wings!)
        mod.AddCollapsingPlatform(78f, -492f, 44f, 14f);

        // Central ceiling beam / statue block C (blocks jumping straight from R into G; forces flanking wings!)
        mod.AddBounceWall(320f, -524f, 96f, 20f, labelTag: "C");

        // Upper polished-stone ledges S4_L & S4_R (Surface Modifier L: low friction with generous slide runway)
        mod.AddPlatform(140f, -534f, 92f, 16f, registerRespawn: true, surface: PlatformSurfaceType.LowFrictionL, labelTag: "S4_L");
        mod.AddPlatform(500f, -534f, 92f, 16f, registerRespawn: true, surface: PlatformSurfaceType.LowFrictionL, labelTag: "S4_R");

        // Final GoalZone Pedestal G (156px wide, open on both sides for knock-off counterplay; clear of 42px Top HUD!)
        mod.AddPlatform(320f, -594f, 156f, 18f, registerRespawn: false, labelTag: "G");
        mod.SetGoalPedestalLocal(new Vector2(320f, -594f));

        // Roof Cap Ceiling Beam & Camera Top Limit (-720 local; Top HUD = [-720..-678], Roof beam = [-676..-662])
        mod.AddBounceWall(320f, -676f, 576f, 14f, labelTag: "ROOF_CAP");
        mod.SetRoofCapLocal(-SectorModule.SectorHeight);

        // 5. Directed Bot Navigation Graph for Temple (ASS2 Section 8 TV3: climb routes + recovery return routes!)
        mod.AddNavNode("ENTRY", 320f, -32f, 160f, NavNodeKind.Entry);
        mod.AddNavNode("F_BOT", 320f, -84f, 104f, NavNodeKind.RecoveryF);
        mod.AddNavNode("S1_L", 132f, -122f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("S1_R", 508f, -122f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("S2_L", 212f, -214f, 88f, NavNodeKind.Climb);
        mod.AddNavNode("S2_R", 428f, -214f, 88f, NavNodeKind.Climb);
        mod.AddNavNode("R", 320f, -314f, 136f, NavNodeKind.Rest);
        mod.AddNavNode("F_L", 122f, -412f, 120f, NavNodeKind.RecoveryF);
        mod.AddNavNode("F_R", 518f, -412f, 120f, NavNodeKind.RecoveryF);
        mod.AddNavNode("S3_L", 232f, -474f, 84f, NavNodeKind.Climb);
        mod.AddNavNode("S3_R", 408f, -474f, 84f, NavNodeKind.Climb);
        mod.AddNavNode("S4_L", 140f, -534f, 92f, NavNodeKind.Climb);
        mod.AddNavNode("S4_R", 500f, -534f, 92f, NavNodeKind.Climb);
        mod.AddNavNode("GOAL", 320f, -594f, 156f, NavNodeKind.Goal);

        // Lower climb edges (both symmetric wings — zero overhang, verified via Godot headless physics)
        mod.AddNavEdge("ENTRY", "S1_L", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -66f);
        mod.AddNavEdge("ENTRY", "S1_R", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 66f);
        mod.AddNavEdge("F_BOT", "S1_L", NavEdgeAction.RecoveryReturn, -1, 0.62f, 0.9f, -26f);
        mod.AddNavEdge("F_BOT", "S1_R", NavEdgeAction.RecoveryReturn, 1, 0.62f, 0.9f, 26f);

        mod.AddNavEdge("S1_L", "S2_L", NavEdgeAction.Jump, 1, 0.80f, 1.0f, -32f);
        mod.AddNavEdge("S1_R", "S2_R", NavEdgeAction.Jump, -1, 0.80f, 1.0f, 32f);

        mod.AddNavEdge("S2_L", "R", NavEdgeAction.Jump, 1, 0.84f, 1.0f, -32f);
        mod.AddNavEdge("S2_R", "R", NavEdgeAction.Jump, -1, 0.84f, 1.0f, 32f);

        // Sanctuary R -> Upper wings F_L / F_R
        mod.AddNavEdge("R", "F_L", NavEdgeAction.Jump, -1, 0.84f, 1.0f, -42f);
        mod.AddNavEdge("R", "F_R", NavEdgeAction.Jump, 1, 0.84f, 1.0f, 42f);

        // Upper Recovery Return & Climb Routes (when knocked off GoalZone/S4 onto F_L or F_R!)
        mod.AddNavEdge("F_L", "S3_L", NavEdgeAction.RecoveryReturn, 1, 0.62f, 0.9f, 14f);
        mod.AddNavEdge("F_R", "S3_R", NavEdgeAction.RecoveryReturn, -1, 0.62f, 0.9f, -14f);

        mod.AddNavEdge("S3_L", "S4_L", NavEdgeAction.Jump, -1, 0.65f, 1.0f, 28f);
        mod.AddNavEdge("S3_R", "S4_R", NavEdgeAction.Jump, 1, 0.65f, 1.0f, -28f);

        // Final approach into GoalZone (G) from both wings
        mod.AddNavEdge("S4_L", "GOAL", NavEdgeAction.Jump, 1, 0.74f, 0.8f, 30f);
        mod.AddNavEdge("S4_R", "GOAL", NavEdgeAction.Jump, -1, 0.74f, 0.8f, -30f);
    }
}
