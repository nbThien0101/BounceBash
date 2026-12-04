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
        AllNavEdges.Add(new SectorNavEdge("S0_EXIT", "S1_ENTRY", NavEdgeAction.Jump, 1, 0.45f, 1.0f, -18f));
        AllNavEdges.Add(new SectorNavEdge("S0_EXIT", "S1_ENTRY", NavEdgeAction.Jump, -1, 0.45f, 1.0f, 18f));
        AllNavEdges.Add(new SectorNavEdge("S1_EXIT", "S2_ENTRY", NavEdgeAction.Jump, 1, 0.45f, 1.0f, -18f));
        AllNavEdges.Add(new SectorNavEdge("S1_EXIT", "S2_ENTRY", NavEdgeAction.Jump, -1, 0.45f, 1.0f, 18f));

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
    /// A1 · Rừng - Lối rễ (Nhập môn) — GDD Figure 1.4-02 Left.
    /// </summary>
    private static void BuildJungleTier0(SectorModule mod)
    {
        mod.DisplayTitle = "A1 · Rừng - Lối rễ (Nhập môn)";
        mod.Theme = SectorTheme.Jungle;
        mod.DifficultyTier = 0;

        mod.AddPlatform(320f, -32f, 340f, 24f);
        mod.AddPlatform(165f, -125f, 140f, 16f);
        mod.AddPlatform(475f, -155f, 140f, 16f);
        mod.AddPlatform(310f, -250f, 130f, 16f);
        mod.AddBounceWall(560f, -390f, 24f, 150f);
        mod.AddPlatform(175f, -350f, 145f, 16f);
        mod.AddPlatform(455f, -435f, 120f, 16f);
        mod.AddItemCandidate(465f, -460f, ItemEffectType.KineticNullifier);
        mod.AddPlatform(205f, -535f, 135f, 16f);
        mod.AddItemCandidate(170f, -560f, ItemEffectType.Recovery);
        mod.AddPlatform(430f, -620f, 125f, 16f);
        mod.AddPlatform(320f, -700f, 150f, 16f);

        // Navigation graph for Bot AI
        mod.AddNavNode("ENTRY", 320f, -32f, 340f, NavNodeKind.Entry);
        mod.AddNavNode("P1L", 165f, -125f, 140f, NavNodeKind.Climb);
        mod.AddNavNode("P1R", 475f, -155f, 140f, NavNodeKind.Climb);
        mod.AddNavNode("P2C", 310f, -250f, 130f, NavNodeKind.Rest);
        mod.AddNavNode("P3L", 175f, -350f, 145f, NavNodeKind.Climb);
        mod.AddNavNode("P3R", 455f, -435f, 120f, NavNodeKind.Item);
        mod.AddNavNode("P4L", 205f, -535f, 135f, NavNodeKind.Climb);
        mod.AddNavNode("P5R", 430f, -620f, 125f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 320f, -700f, 150f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "P1L", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -60f);
        mod.AddNavEdge("ENTRY", "P1R", NavEdgeAction.Jump, 1, 0.90f, 1.2f, 60f);
        mod.AddNavEdge("P1L", "P2C", NavEdgeAction.Jump, 1, 0.85f, 1.0f, 25f);
        mod.AddNavEdge("P1R", "P2C", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -25f);
        mod.AddNavEdge("P2C", "P3L", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -25f);
        mod.AddNavEdge("P3L", "P3R", NavEdgeAction.Jump, 1, 0.78f, 1.2f, 35f);
        mod.AddNavEdge("P3R", "P4L", NavEdgeAction.Jump, -1, 0.82f, 1.0f, -30f);
        mod.AddNavEdge("P4L", "P5R", NavEdgeAction.Jump, 1, 0.82f, 1.0f, 30f);
        mod.AddNavEdge("P5R", "EXIT", NavEdgeAction.Jump, -1, 0.72f, 1.0f, -20f);
    }

    /// <summary>
    /// A2 · Rừng - Vòm tán (Thử thách) — GDD Figure 1.4-02 Right.
    /// </summary>
    private static void BuildJungleTier1(SectorModule mod)
    {
        mod.DisplayTitle = "A2 · Rừng - Vòm tán (Thử thách)";
        mod.Theme = SectorTheme.Jungle;
        mod.DifficultyTier = 1;

        mod.AddPlatform(320f, -32f, 160f, 16f);
        mod.AddBounceWall(320f, -310f, 28f, 210f);
        mod.AddPlatform(485f, -125f, 120f, 16f);
        mod.AddPlatform(155f, -150f, 120f, 16f);
        mod.AddPlatform(460f, -235f, 110f, 16f);
        mod.AddPlatform(310f, -330f, 115f, 16f);
        mod.AddPlatform(125f, -385f, 100f, 16f);
        mod.AddItemCandidate(125f, -410f, ItemEffectType.KineticNullifier);
        mod.AddPlatform(485f, -430f, 115f, 16f);
        mod.AddItemCandidate(510f, -455f, ItemEffectType.Recovery);
        mod.AddPlatform(200f, -520f, 115f, 16f);
        mod.AddItemCandidate(200f, -545f, ItemEffectType.DirectionLock, -1);
        mod.AddPlatform(440f, -610f, 115f, 16f);
        mod.AddPlatform(320f, -700f, 150f, 16f);

        mod.AddNavNode("ENTRY", 320f, -32f, 160f, NavNodeKind.Entry);
        mod.AddNavNode("P1R", 485f, -125f, 120f, NavNodeKind.Climb);
        mod.AddNavNode("P1L", 155f, -150f, 120f, NavNodeKind.Climb);
        mod.AddNavNode("P2R", 460f, -235f, 110f, NavNodeKind.Climb);
        mod.AddNavNode("P3C", 310f, -330f, 115f, NavNodeKind.Rest);
        mod.AddNavNode("P4L", 125f, -385f, 100f, NavNodeKind.Item);
        mod.AddNavNode("P4R", 485f, -430f, 115f, NavNodeKind.Climb);
        mod.AddNavNode("P5L", 200f, -520f, 115f, NavNodeKind.Climb);
        mod.AddNavNode("P6R", 440f, -610f, 115f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 320f, -700f, 150f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "P1R", NavEdgeAction.Jump, 1, 0.82f, 1.0f, 40f);
        mod.AddNavEdge("ENTRY", "P1L", NavEdgeAction.Jump, -1, 0.88f, 1.2f, -40f);
        mod.AddNavEdge("P1R", "P2R", NavEdgeAction.Jump, -1, 0.80f, 1.0f, 20f);
        mod.AddNavEdge("P2R", "P3C", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -20f);
        mod.AddNavEdge("P3C", "P4R", NavEdgeAction.Jump, 1, 0.82f, 1.0f, 25f);
        mod.AddNavEdge("P3C", "P4L", NavEdgeAction.Jump, -1, 0.65f, 1.3f, -25f);
        mod.AddNavEdge("P4L", "P5L", NavEdgeAction.Jump, 1, 0.92f, 1.2f, 20f);
        mod.AddNavEdge("P4R", "P5L", NavEdgeAction.Jump, -1, 0.85f, 1.0f, -35f);
        mod.AddNavEdge("P5L", "P6R", NavEdgeAction.Jump, 1, 0.82f, 1.0f, 30f);
        mod.AddNavEdge("P6R", "EXIT", NavEdgeAction.Jump, -1, 0.78f, 1.0f, -20f);
    }

    /// <summary>
    /// B1 · Đá cổ - Hành lang vọng (Nhập môn) — GDD Figure 1.4-03 Left.
    /// </summary>
    private static void BuildRockTier0(SectorModule mod)
    {
        mod.DisplayTitle = "B1 · Đá cổ - Hành lang vọng (Nhập môn)";
        mod.Theme = SectorTheme.Rock;
        mod.DifficultyTier = 0;

        mod.AddPlatform(320f, -32f, 340f, 24f);
        mod.AddPlatform(155f, -130f, 135f, 16f);
        mod.AddPlatform(485f, -130f, 135f, 16f);
        mod.AddBounceWall(260f, -255f, 130f, 24f);
        mod.AddPlatform(320f, -230f, 135f, 16f);
        mod.AddPlatform(150f, -335f, 125f, 16f);
        mod.AddPlatform(475f, -360f, 125f, 16f);
        mod.AddItemCandidate(475f, -385f, ItemEffectType.KineticNullifier);
        mod.AddBounceWall(105f, -540f, 24f, 150f);
        mod.AddPlatform(275f, -465f, 125f, 16f);
        mod.AddPlatform(460f, -565f, 125f, 16f);
        mod.AddItemCandidate(485f, -590f, ItemEffectType.Recovery);
        mod.AddPlatform(220f, -625f, 120f, 16f);
        mod.AddPlatform(320f, -700f, 150f, 16f);

        mod.AddNavNode("ENTRY", 320f, -32f, 340f, NavNodeKind.Entry);
        mod.AddNavNode("P1L", 155f, -130f, 135f, NavNodeKind.Climb);
        mod.AddNavNode("P1R", 485f, -130f, 135f, NavNodeKind.Climb);
        mod.AddNavNode("P2C", 320f, -230f, 135f, NavNodeKind.Rest);
        mod.AddNavNode("P3L", 150f, -335f, 125f, NavNodeKind.Climb);
        mod.AddNavNode("P3R", 475f, -360f, 125f, NavNodeKind.Item);
        mod.AddNavNode("P4C", 275f, -465f, 125f, NavNodeKind.Climb);
        mod.AddNavNode("P5R", 460f, -565f, 125f, NavNodeKind.Climb);
        mod.AddNavNode("P6L", 220f, -625f, 120f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 320f, -700f, 150f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "P1R", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 65f);
        mod.AddNavEdge("ENTRY", "P1L", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -65f);
        mod.AddNavEdge("P1R", "P2C", NavEdgeAction.Jump, -1, 0.80f, 1.0f, -25f);
        mod.AddNavEdge("P1L", "P2C", NavEdgeAction.Jump, 1, 0.80f, 1.1f, 25f);
        mod.AddNavEdge("P2C", "P3R", NavEdgeAction.Jump, 1, 0.88f, 1.0f, 35f);
        mod.AddNavEdge("P2C", "P3L", NavEdgeAction.Jump, -1, 0.82f, 1.1f, -35f);
        mod.AddNavEdge("P3L", "P4C", NavEdgeAction.Jump, 1, 0.88f, 1.0f, 20f);
        mod.AddNavEdge("P3R", "P4C", NavEdgeAction.Jump, -1, 0.82f, 1.0f, -30f);
        mod.AddNavEdge("P4C", "P5R", NavEdgeAction.Jump, 1, 0.82f, 1.0f, 30f);
        mod.AddNavEdge("P5R", "P6L", NavEdgeAction.Jump, -1, 0.72f, 1.0f, -35f);
        mod.AddNavEdge("P6L", "EXIT", NavEdgeAction.Jump, 1, 0.70f, 1.0f, 20f);
    }

    /// <summary>
    /// B2 · Đá cổ - Giếng đôi (Thử thách) — GDD Figure 1.4-03 Right.
    /// </summary>
    private static void BuildRockTier1(SectorModule mod)
    {
        mod.DisplayTitle = "B2 · Đá cổ - Giếng đôi (Thử thách)";
        mod.Theme = SectorTheme.Rock;
        mod.DifficultyTier = 1;

        mod.AddPlatform(320f, -32f, 160f, 16f);
        mod.AddBounceWall(215f, -360f, 24f, 240f);
        mod.AddBounceWall(435f, -360f, 24f, 240f);
        mod.AddPlatform(355f, -125f, 105f, 16f);
        mod.AddPlatform(285f, -225f, 105f, 16f);
        mod.AddPlatform(355f, -325f, 105f, 16f);
        mod.AddPlatform(115f, -280f, 95f, 16f);
        mod.AddItemCandidate(115f, -305f, ItemEffectType.DirectionLock, 1);
        mod.AddPlatform(275f, -430f, 115f, 16f);
        mod.AddPlatform(485f, -515f, 115f, 16f);
        mod.AddItemCandidate(485f, -540f, ItemEffectType.KineticNullifier);
        mod.AddPlatform(195f, -605f, 115f, 16f);
        mod.AddItemCandidate(170f, -630f, ItemEffectType.Recovery);
        mod.AddPlatform(320f, -700f, 150f, 16f);

        mod.AddNavNode("ENTRY", 320f, -32f, 160f, NavNodeKind.Entry);
        mod.AddNavNode("W1", 355f, -125f, 105f, NavNodeKind.Climb);
        mod.AddNavNode("W2", 285f, -225f, 105f, NavNodeKind.Climb);
        mod.AddNavNode("W3", 355f, -325f, 105f, NavNodeKind.Climb);
        mod.AddNavNode("P4C", 275f, -430f, 115f, NavNodeKind.Rest);
        mod.AddNavNode("P5R", 485f, -515f, 115f, NavNodeKind.Item);
        mod.AddNavNode("P6L", 195f, -605f, 115f, NavNodeKind.Climb);
        mod.AddNavNode("EXIT", 320f, -700f, 150f, NavNodeKind.Exit);

        mod.AddNavEdge("ENTRY", "W1", NavEdgeAction.Jump, 1, 0.78f, 1.0f, -10f);
        mod.AddNavEdge("W1", "W2", NavEdgeAction.Jump, -1, 0.80f, 1.0f, 10f);
        mod.AddNavEdge("W2", "W3", NavEdgeAction.Jump, 1, 0.80f, 1.0f, -10f);
        mod.AddNavEdge("W3", "P4C", NavEdgeAction.Jump, -1, 0.82f, 1.0f, 10f);
        mod.AddNavEdge("P4C", "P5R", NavEdgeAction.Jump, 1, 0.82f, 1.0f, 25f);
        mod.AddNavEdge("P5R", "P6L", NavEdgeAction.Jump, -1, 0.88f, 1.0f, -35f);
        mod.AddNavEdge("P6L", "EXIT", NavEdgeAction.Jump, 1, 0.80f, 1.0f, 20f);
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
