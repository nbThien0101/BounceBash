using System;
using System.Collections.Generic;
using BounceBash.Core;
using Godot;

namespace BounceBash.Level;

/// <summary>
/// Builds and validates the 3-sector vertical climb from the 5-module pool (GDD v1.0.1 Section 1.4.1-1.4.5):
/// - Combination A: Jungle_Tier0 (Forest0) -> Rock_Tier1 (Mountain1) -> Temple_Final (Đền0)
/// - Combination B: Rock_Tier0 (Mountain0) -> Jungle_Tier1 (Forest1) -> Temple_Final (Đền0)
///
/// UNIFIED SEAM ARCHITECTURE:
/// - Eliminates double-stacked Exit+Entry ledges at X=320.
/// - Sector 0 & Sector 1 end on clean off-center top approach steps (Y_local = -648),
///   giving an unobstructed ~90px arc directly onto the next sector's Grand Seam Gate Threshold (X=320, Y_local = -18).
/// - Each SectorModule receives PreviousSectorTheme / NextSectorTheme for smooth atmospheric crossfades & archway transitions.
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

        SectorTheme[] themeOrder = ActiveCombination == MapCombination.CombinationA_JungleThenRock
            ? [SectorTheme.Jungle, SectorTheme.Rock, SectorTheme.Temple]
            : [SectorTheme.Rock, SectorTheme.Jungle, SectorTheme.Temple];

        for (int sectorIdx = 0; sectorIdx < 3; sectorIdx++)
        {
            float sectorBaseY = -sectorIdx * SectorModule.SectorHeight;
            SectorTheme? prevTheme = sectorIdx > 0 ? themeOrder[sectorIdx - 1] : null;
            SectorTheme? nextTheme = sectorIdx < 2 ? themeOrder[sectorIdx + 1] : null;

            SectorModule module = CreateModuleVariant(
                moduleOrder[sectorIdx],
                sectorIdx,
                new Vector2(0f, sectorBaseY),
                prevTheme,
                nextTheme);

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

        // Clean unified seam jumps:
        // Sector 0 top step (S0_EXIT, left side x=168, y=-648) -> Sector 1 Gate Threshold (S1_ENTRY, x=320, y=-738)
        AllNavEdges.Add(new SectorNavEdge("S0_EXIT", "S1_ENTRY", NavEdgeAction.Jump, 1, 0.80f, 1.0f, -18f));

        // Sector 1 top step (S1_EXIT) -> Temple Grand Portal (S2_ENTRY, x=320, y=-1458)
        if (ActiveCombination == MapCombination.CombinationA_JungleThenRock)
        {
            // Mountain1 S4_EXIT is on the left (x=168) -> jump Right onto Temple Portal
            AllNavEdges.Add(new SectorNavEdge("S1_EXIT", "S2_ENTRY", NavEdgeAction.Jump, 1, 0.80f, 1.0f, -18f));
        }
        else
        {
            // Forest1 S5_EXIT is on the right (x=472) -> jump Left onto Temple Portal
            AllNavEdges.Add(new SectorNavEdge("S1_EXIT", "S2_ENTRY", NavEdgeAction.Jump, -1, 0.80f, 1.0f, 18f));
        }

        TowerTopY = -3.0f * SectorModule.SectorHeight;

        // Starting Camp spawn positions inside Sector 1 (on wide Starting Camp floor y=-24)
        SpawnPositions =
        [
            new Vector2(260f, -24f),
            new Vector2(300f, -24f),
            new Vector2(340f, -24f),
            new Vector2(380f, -24f)
        ];

        // Temple QA spawn positions on Sanctuary R / F ledges for rapid GoalZone testing (ASS2 M-T-QA)
        TempleQaSpawnPositions =
        [
            new Vector2(284f, TempleBaseY - 312f),
            new Vector2(356f, TempleBaseY - 312f),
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

    private static SectorModule CreateModuleVariant(
        string moduleId,
        int sectorIndex,
        Vector2 basePos,
        SectorTheme? prevTheme,
        SectorTheme? nextTheme)
    {
        var mod = new SectorModule
        {
            Name = $"Sector_{sectorIndex + 1}_{moduleId}",
            ModuleId = moduleId,
            SectorIndex = sectorIndex,
            Position = basePos,
            PreviousSectorTheme = prevTheme,
            NextSectorTheme = nextTheme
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
    /// Wide starting camp (E) with explorer tent & lantern, readable zig-zag climb, rope-bridge rest R,
    /// recovery catch F, first bounce wall W, and clean off-center top step S5 launching directly onto Sector 2 Gate!
    /// </summary>
    private static void BuildJungleTier0(SectorModule mod)
    {
        mod.DisplayTitle = "Rừng0 · Lối rễ";
        mod.Theme = SectorTheme.Jungle;
        mod.DifficultyTier = 0;

        // Starting Camp floor (flush with bottom of tower y=0)
        mod.AddPlatform(320f, -24f, 360f, 24f, registerRespawn: true, labelTag: "E");

        // Approachable learning steps (zero overhang!)
        mod.AddPlatform(164f, -114f, 144f, 16f, registerRespawn: true, labelTag: "S1");
        mod.AddPlatform(350f, -204f, 144f, 16f, registerRespawn: true, labelTag: "S2");

        // Right recovery catch F + First Bounce Wall W teaching wall-bounce
        mod.AddPlatform(516f, -290f, 126f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F");
        mod.AddBounceWall(586f, -456f, 20f, 152f, labelTag: "W");

        // Central wide resting bough R (with OPP wooden rope bridge rails!)
        mod.AddPlatform(350f, -378f, 156f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");

        // Upper climb + Off-route right item branch (B)
        mod.AddPlatform(168f, -468f, 140f, 16f, registerRespawn: true, labelTag: "S3");
        mod.AddPlatform(508f, -468f, 100f, 16f, registerRespawn: true, labelTag: "B_ITEM");
        mod.AddItemCandidate(508f, -492f, ItemEffectType.KineticNullifier);

        mod.AddPlatform(352f, -558f, 136f, 16f, registerRespawn: true, labelTag: "S4");
        mod.AddItemCandidate(352f, -582f, ItemEffectType.Recovery);

        // Clean off-center top approach ledge (S5 / EXIT) launching directly onto Sector 2 Gate at (320, -738)!
        mod.AddPlatform(168f, -648f, 124f, 16f, registerRespawn: true, labelTag: "S5");

        // Complete Directed Navigation Graph for Bot AI (ASS2 Section 8 TV1)
        mod.AddNavNode("ENTRY", 320f, -24f, 360f, NavNodeKind.Entry);
        mod.AddNavNode("S1", 164f, -114f, 144f, NavNodeKind.Climb);
        mod.AddNavNode("S2", 350f, -204f, 144f, NavNodeKind.Climb);
        mod.AddNavNode("F", 516f, -290f, 126f, NavNodeKind.RecoveryF);
        mod.AddNavNode("R", 350f, -378f, 156f, NavNodeKind.Rest);
        mod.AddNavNode("S3", 168f, -468f, 140f, NavNodeKind.Climb);
        mod.AddNavNode("S4", 352f, -558f, 136f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 168f, -648f, 124f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "S1", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -15f);
        mod.AddNavEdge("S1", "S2", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 36f);
        mod.AddNavEdge("S2", "F", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 28f);
        mod.AddNavEdge("F", "R", NavEdgeAction.RecoveryReturn, -1, 0.80f, 1.0f, -26f);
        mod.AddNavEdge("R", "S3", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -40f);
        mod.AddNavEdge("S3", "S4", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 40f);
        mod.AddNavEdge("S4", "EXIT", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -34f);
    }

    /// <summary>
    /// A2 · Rừng1 - Vòm tán (Thử thách — TV1 Owner M-F1) — GDD v1.0.1 Figure 1.4-02 Right:
    /// Unified Seam Gate Entry (E), narrower canopy ledges, fast main route vs off-route item branches (B1/B2),
    /// ambush perch (P), right bounce wall (W), clean off-center top step S5 launching onto Temple Grand Portal!
    /// </summary>
    private static void BuildJungleTier1(SectorModule mod)
    {
        mod.DisplayTitle = "Rừng1 · Vòm tán";
        mod.Theme = SectorTheme.Jungle;
        mod.DifficultyTier = 1;

        // Unified Seam Gate Threshold platform (flush with seam y=0, no duplicate Exit underneath!)
        mod.AddPlatform(320f, -18f, 184f, 18f, registerRespawn: true, labelTag: "E");

        // Fast left-center climb vs off-route right item branch (B1)
        mod.AddPlatform(164f, -108f, 110f, 16f, registerRespawn: true, labelTag: "S1");
        mod.AddPlatform(488f, -134f, 96f, 16f, registerRespawn: true, labelTag: "B1_ITEM");
        mod.AddItemCandidate(488f, -158f, ItemEffectType.Recovery);

        mod.AddPlatform(344f, -198f, 108f, 16f, registerRespawn: true, labelTag: "S2");
        mod.AddPlatform(512f, -288f, 106f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F");
        mod.AddPlatform(340f, -378f, 116f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");

        // Upper canopy split: Left main S3 + off-route far-left Buff branch B2 + right ambush perch P & bounce wall W
        mod.AddPlatform(172f, -468f, 104f, 16f, registerRespawn: true, labelTag: "S3");
        mod.AddPlatform(70f, -538f, 62f, 14f, registerRespawn: false, labelTag: "B2_BUFF");
        mod.AddItemCandidate(70f, -562f, ItemEffectType.KineticNullifier);

        mod.AddPlatform(516f, -496f, 92f, 16f, registerRespawn: true, labelTag: "P_AMBUSH");
        mod.AddItemCandidate(516f, -520f, ItemEffectType.DirectionLock, -1);
        mod.AddBounceWall(586f, -630f, 20f, 152f, labelTag: "W");

        mod.AddPlatform(336f, -558f, 104f, 16f, registerRespawn: true, labelTag: "S4");

        // Clean off-center top approach ledge (S5 / EXIT on right x=472) launching directly onto Temple Portal!
        mod.AddPlatform(472f, -648f, 112f, 16f, registerRespawn: true, labelTag: "S5");

        mod.AddNavNode("ENTRY", 320f, -18f, 184f, NavNodeKind.Entry);
        mod.AddNavNode("S1", 164f, -108f, 110f, NavNodeKind.Climb);
        mod.AddNavNode("S2", 344f, -198f, 108f, NavNodeKind.Climb);
        mod.AddNavNode("F", 512f, -288f, 106f, NavNodeKind.RecoveryF);
        mod.AddNavNode("R", 340f, -378f, 116f, NavNodeKind.Rest);
        mod.AddNavNode("S3", 172f, -468f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("S4", 336f, -558f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 472f, -648f, 112f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "S1", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -14f);
        mod.AddNavEdge("S1", "S2", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 32f);
        mod.AddNavEdge("S2", "F", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 22f);
        mod.AddNavEdge("F", "R", NavEdgeAction.RecoveryReturn, -1, 0.80f, 1.0f, -28f);
        mod.AddNavEdge("R", "S3", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -24f);
        mod.AddNavEdge("S3", "S4", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 24f);
        mod.AddNavEdge("S4", "EXIT", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 12f);
    }

    /// <summary>
    /// B1 · Núi0 - Hành lang đá (Nhập môn — TV2 Owner M-M0) — GDD v1.0.1 Figure 1.4-03 Left:
    /// Bare slate-grey alpine crags, frequent rest ledges, first Glacier-Ice Low-Friction ledge (L) above F,
    /// flanking bounce wall W, and clean off-center top step S4 launching directly onto Sector 2 Gate!
    /// </summary>
    private static void BuildRockTier0(SectorModule mod)
    {
        mod.DisplayTitle = "Núi0 · Hành lang đá";
        mod.Theme = SectorTheme.Rock;
        mod.DifficultyTier = 0;

        // Starting Camp wide rocky terrace (flush with bottom of tower y=0)
        mod.AddPlatform(320f, -24f, 360f, 24f, registerRespawn: true, labelTag: "E");

        // Scattered readable alpine stone steps
        mod.AddPlatform(468f, -114f, 124f, 16f, registerRespawn: true, labelTag: "S1");
        mod.AddPlatform(308f, -204f, 120f, 16f, registerRespawn: true, labelTag: "S2");
        mod.AddPlatform(536f, -246f, 76f, 14f, registerRespawn: false, labelTag: "I_SIDE");
        mod.AddItemCandidate(536f, -270f, ItemEffectType.DirectionLock, 1);

        mod.AddPlatform(148f, -294f, 124f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");
        mod.AddItemCandidate(116f, -318f, ItemEffectType.Recovery);

        // Recovery catch F protecting the first glacier-ice Low-Friction L section
        mod.AddPlatform(322f, -380f, 124f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F");

        mod.AddPlatform(494f, -468f, 116f, 16f, registerRespawn: true, labelTag: "S3");
        mod.AddItemCandidate(512f, -492f, ItemEffectType.KineticNullifier);
        mod.AddBounceWall(586f, -616f, 20f, 144f, labelTag: "W");

        // First Low-Friction glacier-ice stone ledge (L) above recovery F
        mod.AddPlatform(314f, -554f, 120f, 16f, registerRespawn: true, surface: PlatformSurfaceType.LowFrictionL, labelTag: "L");

        // Clean off-center top approach ledge (S4 / EXIT) launching directly onto Sector 2 Gate at (320, -738)!
        mod.AddPlatform(168f, -648f, 116f, 16f, registerRespawn: true, labelTag: "S4");

        mod.AddNavNode("ENTRY", 320f, -24f, 360f, NavNodeKind.Entry);
        mod.AddNavNode("S1", 468f, -114f, 124f, NavNodeKind.Climb);
        mod.AddNavNode("S2", 308f, -204f, 120f, NavNodeKind.Climb);
        mod.AddNavNode("R", 148f, -294f, 124f, NavNodeKind.Rest);
        mod.AddNavNode("F", 322f, -380f, 124f, NavNodeKind.RecoveryF);
        mod.AddNavNode("S3", 494f, -468f, 116f, NavNodeKind.Climb);
        mod.AddNavNode("L", 314f, -554f, 120f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 168f, -648f, 116f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "S1", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 12f);
        mod.AddNavEdge("S1", "S2", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -14f);
        mod.AddNavEdge("S2", "R", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -14f);
        mod.AddNavEdge("R", "F", NavEdgeAction.Jump, 1, 0.78f, 1.0f, 34f);
        mod.AddNavEdge("F", "S3", NavEdgeAction.RecoveryReturn, 1, 0.80f, 1.0f, 30f);
        mod.AddNavEdge("S3", "L", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -24f);
        mod.AddNavEdge("L", "EXIT", NavEdgeAction.Jump, -1, 0.82f, 1.0f, 6f);
    }

    /// <summary>
    /// B2 · Núi1 - Khe hẹp & Bệ trơn (Thử thách — TV2 Owner M-M1) — GDD v1.0.1 Figure 1.4-03 Right:
    /// Unified Seam Gate Entry (E), dense irregular crags, ceiling block C, flanking bounce wall W,
    /// narrow glacier-ice Low-Friction L above recovery F, and clean off-center top step S4 launching onto Temple Portal!
    /// </summary>
    private static void BuildRockTier1(SectorModule mod)
    {
        mod.DisplayTitle = "Núi1 · Khe hẹp & Bệ trơn";
        mod.Theme = SectorTheme.Rock;
        mod.DifficultyTier = 1;

        // Unified Seam Gate Threshold platform (flush with seam y=0)
        mod.AddPlatform(320f, -18f, 184f, 18f, registerRespawn: true, labelTag: "E");

        // Tighter irregular alpine crags + side body-block escape stones
        mod.AddPlatform(476f, -108f, 104f, 16f, registerRespawn: true, labelTag: "S1");
        mod.AddPlatform(118f, -154f, 76f, 14f, registerRespawn: true, labelTag: "ESC_L");
        mod.AddItemCandidate(118f, -178f, ItemEffectType.DirectionLock, 1);

        mod.AddPlatform(312f, -198f, 96f, 16f, registerRespawn: true, labelTag: "S2");
        mod.AddPlatform(532f, -276f, 76f, 14f, registerRespawn: true, labelTag: "ESC_R");

        mod.AddPlatform(148f, -290f, 104f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");

        // Overhead bounce ceiling block C forcing angled climb out of R
        mod.AddBounceWall(104f, -412f, 88f, 20f, labelTag: "C");

        // Recovery catch F protecting upper glacier-ice & bounce section
        mod.AddPlatform(326f, -380f, 116f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F");
        mod.AddItemCandidate(326f, -404f, ItemEffectType.Recovery);

        mod.AddPlatform(496f, -468f, 96f, 16f, registerRespawn: true, labelTag: "S3");
        mod.AddItemCandidate(506f, -492f, ItemEffectType.KineticNullifier);
        mod.AddBounceWall(584f, -624f, 20f, 152f, labelTag: "W");

        // Narrow glacier-ice Low-Friction ledge (L) + side detour rock
        mod.AddPlatform(314f, -554f, 104f, 16f, registerRespawn: true, surface: PlatformSurfaceType.LowFrictionL, labelTag: "L");
        mod.AddPlatform(76f, -520f, 58f, 14f, registerRespawn: false, labelTag: "I_TOP_L");

        // Clean off-center top approach ledge (S4 / EXIT) launching directly onto Temple Grand Portal at (320, -1458)!
        mod.AddPlatform(168f, -648f, 104f, 16f, registerRespawn: true, labelTag: "S4");

        mod.AddNavNode("ENTRY", 320f, -18f, 184f, NavNodeKind.Entry);
        mod.AddNavNode("S1", 476f, -108f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("S2", 312f, -198f, 96f, NavNodeKind.Climb);
        mod.AddNavNode("R", 148f, -290f, 104f, NavNodeKind.Rest);
        mod.AddNavNode("F", 326f, -380f, 116f, NavNodeKind.RecoveryF);
        mod.AddNavNode("S3", 496f, -468f, 96f, NavNodeKind.Climb);
        mod.AddNavNode("L", 314f, -554f, 104f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 168f, -648f, 104f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "S1", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 14f);
        mod.AddNavEdge("S1", "S2", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -22f);
        mod.AddNavEdge("S2", "R", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -22f);
        mod.AddNavEdge("R", "F", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 36f);
        mod.AddNavEdge("F", "S3", NavEdgeAction.RecoveryReturn, 1, 0.80f, 1.0f, 28f);
        mod.AddNavEdge("S3", "L", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -24f);
        mod.AddNavEdge("L", "EXIT", NavEdgeAction.Jump, -1, 0.82f, 1.0f, 6f);
    }

    /// <summary>
    /// Sector 3 · Đền0 (Đền Cổ Bậc Cuối — TV3 Owner) — GDD v1.0.1 Section 1.4.2, 1.4.4, Fig 1.4-04:
    /// - Unified Grand Temple Portal Entry (E) at Y_local=-18 with OPP carved temple doorway & twin braziers
    ///   (ZERO cluttered platforms blocking the portal!)
    /// - Symmetric lower wings (S1, S2) split by central monolith column W_MID + off-route item alcove I_L
    /// - Central Sanctuary R leading cleanly to Upper Summit Arena (100% framed inside Roof Cap!)
    /// - Recovery ledges F_L/F_R -> S3 -> S4 (LowFrictionL) -> Open-sided GoalZone Pedestal G + Collapsing Slab T.
    /// </summary>
    private static void BuildTempleFinal(SectorModule mod)
    {
        mod.DisplayTitle = "Đền0 · Đỉnh Tranh Bảo Vật";
        mod.Theme = SectorTheme.Temple;
        mod.DifficultyTier = 2;

        // 1. Unified Grand Temple Portal Threshold (flush with seam y=0; unobstructed headroom above!)
        mod.AddPlatform(320f, -18f, 184f, 18f, registerRespawn: true, isRecoveryLedge: true, labelTag: "E");

        // 2. Lower Temple symmetric wings S1/S2 around central monolith column W_MID + off-route item I_L
        mod.AddPlatform(114f, -114f, 112f, 16f, registerRespawn: true, labelTag: "S1_L");
        mod.AddPlatform(526f, -114f, 112f, 16f, registerRespawn: true, labelTag: "S1_R");

        // Off-route Left Item Alcove (I_L) tucked cleanly along left wall (clear above S1_L takeoff!)
        mod.AddPlatform(52f, -234f, 44f, 14f, registerRespawn: false, labelTag: "I_L");
        mod.AddItemCandidate(52f, -256f, ItemEffectType.DirectionLock, -1);

        // Central carved temple bounce column W_MID
        mod.AddBounceWall(320f, -288f, 26f, 140f, labelTag: "W_MID");

        mod.AddPlatform(206f, -212f, 92f, 16f, registerRespawn: true, labelTag: "S2_L");
        mod.AddPlatform(434f, -212f, 92f, 16f, registerRespawn: true, labelTag: "S2_R");

        // 3. Central Sanctuary resting & splitting platform R
        mod.AddPlatform(320f, -310f, 132f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "R");
        mod.AddItemCandidate(320f, -334f, ItemEffectType.KineticNullifier);

        // 4. UPPER SUMMIT ARENA — 100% framed inside Roof Cap (Y_local in [-720..-360])
        mod.AddPlatform(122f, -410f, 120f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F_L");
        mod.AddPlatform(518f, -410f, 120f, 16f, registerRespawn: true, isRecoveryLedge: true, labelTag: "F_R");
        mod.AddItemCandidate(558f, -432f, ItemEffectType.Recovery);

        mod.AddBounceWall(52f, -608f, 20f, 148f, labelTag: "W_L");
        mod.AddBounceWall(588f, -608f, 20f, 148f, labelTag: "W_R");

        mod.AddPlatform(232f, -474f, 84f, 16f, registerRespawn: true, labelTag: "S3_L");
        mod.AddPlatform(408f, -474f, 84f, 16f, registerRespawn: true, labelTag: "S3_R");

        // Temple Trap T (Collapsing Platform) on outer-left fast flank (NEVER blocks both wings into GoalZone!)
        mod.AddCollapsingPlatform(78f, -492f, 44f, 14f);

        // Central ceiling block C forcing flanking wings
        mod.AddBounceWall(320f, -524f, 96f, 20f, labelTag: "C");

        // Upper glacier-polished stone ledges S4_L & S4_R (Surface Modifier L)
        mod.AddPlatform(140f, -534f, 92f, 16f, registerRespawn: true, surface: PlatformSurfaceType.LowFrictionL, labelTag: "S4_L");
        mod.AddPlatform(500f, -534f, 92f, 16f, registerRespawn: true, surface: PlatformSurfaceType.LowFrictionL, labelTag: "S4_R");

        // Final GoalZone Pedestal G (open on both sides for knock-offs; below 42px Top HUD!)
        mod.AddPlatform(320f, -594f, 156f, 18f, registerRespawn: false, labelTag: "G");
        mod.SetGoalPedestalLocal(new Vector2(320f, -594f));

        // Roof Cap Ceiling Beam & Camera Top Limit
        mod.AddBounceWall(320f, -676f, 576f, 14f, labelTag: "ROOF_CAP");
        mod.SetRoofCapLocal(-SectorModule.SectorHeight);

        // 5. Directed Bot Navigation Graph for Temple (full climb + both symmetric recovery return wings)
        mod.AddNavNode("ENTRY", 320f, -18f, 184f, NavNodeKind.Entry);
        mod.AddNavNode("S1_L", 114f, -114f, 112f, NavNodeKind.Climb);
        mod.AddNavNode("S1_R", 526f, -114f, 112f, NavNodeKind.Climb);
        mod.AddNavNode("S2_L", 206f, -212f, 92f, NavNodeKind.Climb);
        mod.AddNavNode("S2_R", 434f, -212f, 92f, NavNodeKind.Climb);
        mod.AddNavNode("R", 320f, -310f, 132f, NavNodeKind.Rest);
        mod.AddNavNode("F_L", 122f, -410f, 120f, NavNodeKind.RecoveryF);
        mod.AddNavNode("F_R", 518f, -410f, 120f, NavNodeKind.RecoveryF);
        mod.AddNavNode("S3_L", 232f, -474f, 84f, NavNodeKind.Climb);
        mod.AddNavNode("S3_R", 408f, -474f, 84f, NavNodeKind.Climb);
        mod.AddNavNode("S4_L", 140f, -534f, 92f, NavNodeKind.Climb);
        mod.AddNavNode("S4_R", 500f, -534f, 92f, NavNodeKind.Climb);
        mod.AddNavNode("GOAL", 320f, -594f, 156f, NavNodeKind.Goal);

        mod.AddNavEdge("ENTRY", "S1_L", NavEdgeAction.Jump, -1, 0.83f, 1.0f, -52f);
        mod.AddNavEdge("ENTRY", "S1_R", NavEdgeAction.Jump, 1, 0.83f, 1.0f, 52f);

        mod.AddNavEdge("S1_L", "S2_L", NavEdgeAction.Jump, 1, 0.87f, 1.0f, -38f);
        mod.AddNavEdge("S1_R", "S2_R", NavEdgeAction.Jump, -1, 0.87f, 1.0f, 38f);

        mod.AddNavEdge("S2_L", "R", NavEdgeAction.Jump, 1, 0.87f, 1.0f, -32f);
        mod.AddNavEdge("S2_R", "R", NavEdgeAction.Jump, -1, 0.87f, 1.0f, 32f);

        mod.AddNavEdge("R", "F_L", NavEdgeAction.Jump, -1, 0.86f, 1.0f, -42f);
        mod.AddNavEdge("R", "F_R", NavEdgeAction.Jump, 1, 0.86f, 1.0f, 42f);

        mod.AddNavEdge("F_L", "S3_L", NavEdgeAction.RecoveryReturn, 1, 0.62f, 0.9f, 14f);
        mod.AddNavEdge("F_R", "S3_R", NavEdgeAction.RecoveryReturn, -1, 0.62f, 0.9f, -14f);

        mod.AddNavEdge("S3_L", "S4_L", NavEdgeAction.Jump, -1, 0.65f, 1.0f, 28f);
        mod.AddNavEdge("S3_R", "S4_R", NavEdgeAction.Jump, 1, 0.65f, 1.0f, -28f);

        mod.AddNavEdge("S4_L", "GOAL", NavEdgeAction.Jump, 1, 0.74f, 0.8f, 30f);
        mod.AddNavEdge("S4_R", "GOAL", NavEdgeAction.Jump, -1, 0.74f, 0.8f, -30f);
    }
}
