using System.Collections.Generic;
using BounceBash.Core;
using BounceBash.Player;
using Godot;

namespace BounceBash.Level;

public readonly record struct PlatformCandidate(
    Vector2 TopCenterGlobal,
    float Width,
    int SectorIndex,
    string ModuleId,
    bool IsRecoveryLedge = false,
    PlatformSurfaceType SurfaceType = PlatformSurfaceType.Normal);

public readonly record struct ItemAnchorCandidate(
    Vector2 GlobalPos,
    ItemEffectType PreferredType,
    int LockedDirectionVariant,
    string ModuleId);

/// <summary>
/// Directed Navigation Graph Node for Bot AI (GDD v1.0.1 Section 1.2.6 & ASS2 Section 8).
/// Every node represents a valid landing platform anchor on the sector; bots navigate
/// using only legal PlayerController inputs (walk/jump/wall-bounce), never teleporting.
/// </summary>
public readonly record struct SectorNavNode(
    string NodeId,
    Vector2 GlobalPos,
    float PlatformWidth,
    NavNodeKind Kind,
    int SectorIndex,
    string ModuleId);

/// <summary>
/// Directed Navigation Graph Edge connecting two valid landing nodes.
/// </summary>
public readonly record struct SectorNavEdge(
    string FromNodeId,
    string ToNodeId,
    NavEdgeAction Action,
    int JumpDirection,      // -1 = Left, +1 = Right (never 0 per GDD v1.0.1 D-08)
    float RecommendedCharge,// 0.15 .. 1.0 target charge ratio
    float Cost,
    float TakeoffOffsetX = 0f);

/// <summary>
/// Represents one vertical Sector module in the 3-sector match structure (GDD Section 1.4.1-1.4.5).
/// Standardized dimensions: 640px wide x 720px tall (2 viewport heights per sector).
/// Standardized Entry (bottom X = 320) and Exit (top X = 320) so modules can be swapped
/// in Combination A (Jungle0 -> Rock1 -> Temple) or Combination B (Rock0 -> Jungle1 -> Temple).
/// </summary>
public partial class SectorModule : Node2D
{
    public const float SectorWidth = 640.0f;
    public const float SectorHeight = 720.0f;
    public const float OuterWallThickness = 32.0f;

    public string ModuleId { get; set; } = "Jungle_Tier0";
    public string DisplayTitle { get; set; } = "A1 · Rừng - Lối rễ (Nhập môn)";
    public SectorTheme Theme { get; set; } = SectorTheme.Jungle;
    public int DifficultyTier { get; set; } // 0 = Sector 1, 1 = Sector 2, 2 = Sector 3 (Temple)
    public int SectorIndex { get; set; }

    public Vector2 EntryLocal => new(SectorWidth * 0.5f, -24.0f);
    public Vector2 ExitLocal => new(SectorWidth * 0.5f, -SectorHeight + 24.0f);

    public List<PlatformCandidate> RespawnPlatforms { get; } = [];
    public List<ItemAnchorCandidate> ItemAnchors { get; } = [];
    public List<CollapsingPlatform> CollapsingPlatforms { get; } = [];
    public List<SectorNavNode> NavNodes { get; } = [];
    public List<SectorNavEdge> NavEdges { get; } = [];
    public Vector2 GoalPedestalGlobal { get; private set; }
    public bool HasRoofCap { get; private set; }
    public float RoofCapTopGlobalY { get; private set; }

    private readonly List<(Rect2 Rect, bool IsBounceWall, PlatformSurfaceType Surface, bool IsRecoveryF, string? Tag)> _geometryBlocks = [];
    private Texture2D? _tilesetTexture;

    public override void _Ready()
    {
        if (ResourceLoader.Exists("res://Assets/Sprites/Tilesets/sector_tileset.png"))
        {
            _tilesetTexture = GD.Load<Texture2D>("res://Assets/Sprites/Tilesets/sector_tileset.png");
        }
    }

    public void AddPlatform(
        float centerX,
        float topY,
        float width,
        float height = 16.0f,
        bool registerRespawn = true,
        PlatformSurfaceType surface = PlatformSurfaceType.Normal,
        bool isRecoveryLedge = false,
        string? labelTag = null)
    {
        var body = new StaticBody2D
        {
            Position = new Vector2(centerX, topY + height * 0.5f)
        };
        body.AddToGroup("StablePlatform");
        if (surface == PlatformSurfaceType.LowFrictionL)
        {
            body.AddToGroup("LowFrictionL");
        }

        var shape = new CollisionShape2D
        {
            Shape = new RectangleShape2D { Size = new Vector2(width, height) }
        };
        body.AddChild(shape);
        AddChild(body);

        var rect = new Rect2(centerX - width * 0.5f, topY, width, height);
        _geometryBlocks.Add((rect, false, surface, isRecoveryLedge, labelTag));

        if (registerRespawn && width >= 48.0f)
        {
            RespawnPlatforms.Add(new PlatformCandidate(
                GlobalPosition + new Vector2(centerX, topY),
                width,
                SectorIndex,
                ModuleId,
                isRecoveryLedge,
                surface));
        }

        QueueRedraw();
    }

    public void AddBounceWall(float centerX, float topY, float width, float height, string? labelTag = null)
    {
        var body = new StaticBody2D
        {
            Position = new Vector2(centerX, topY + height * 0.5f)
        };
        body.AddToGroup("BounceWall");

        var shape = new CollisionShape2D
        {
            Shape = new RectangleShape2D { Size = new Vector2(width, height) }
        };
        body.AddChild(shape);
        AddChild(body);

        var rect = new Rect2(centerX - width * 0.5f, topY, width, height);
        _geometryBlocks.Add((rect, true, PlatformSurfaceType.Normal, false, labelTag));
        QueueRedraw();
    }

    public CollapsingPlatform AddCollapsingPlatform(float centerX, float topY, float width, float height = 14.0f)
    {
        var trap = new CollapsingPlatform
        {
            Name = $"CollapseTrap_{CollapsingPlatforms.Count + 1}"
        };
        trap.Configure(new Vector2(centerX, topY), width, height);
        AddChild(trap);
        CollapsingPlatforms.Add(trap);
        return trap;
    }

    public void StepTraps(float dt, IReadOnlyList<PlayerController> players)
    {
        foreach (var trap in CollapsingPlatforms)
        {
            trap.Step(dt, players);
        }
    }

    public void AddItemCandidate(float x, float y, ItemEffectType type, int lockedDir = 0)
    {
        ItemAnchors.Add(new ItemAnchorCandidate(
            GlobalPosition + new Vector2(x, y),
            type,
            lockedDir,
            ModuleId));
    }

    public void SetGoalPedestalLocal(Vector2 localPos)
    {
        GoalPedestalGlobal = GlobalPosition + localPos;
    }

    public void SetRoofCapLocal(float topLocalY)
    {
        HasRoofCap = true;
        RoofCapTopGlobalY = GlobalPosition.Y + topLocalY;
    }

    public void AddNavNode(string localId, float centerX, float topY, float width, NavNodeKind kind)
    {
        string fullId = $"S{SectorIndex}_{localId}";
        NavNodes.Add(new SectorNavNode(
            fullId,
            GlobalPosition + new Vector2(centerX, topY),
            width,
            kind,
            SectorIndex,
            ModuleId));
    }

    public void AddNavEdge(
        string fromLocalId,
        string toLocalId,
        NavEdgeAction action,
        int jumpDir,
        float recommendedCharge,
        float cost = 1.0f,
        float takeoffOffsetX = 0f)
    {
        NavEdges.Add(new SectorNavEdge(
            $"S{SectorIndex}_{fromLocalId}",
            $"S{SectorIndex}_{toLocalId}",
            action,
            jumpDir,
            recommendedCharge,
            cost,
            takeoffOffsetX));
    }

    public override void _Draw()
    {
        // 1. Atmospheric background band for this sector (DB32 dark palette so 32x32 characters & P1-P4 tags pop - GDD 1.4.4 / UI-02)
        Color bgColor = Theme switch
        {
            SectorTheme.Jungle => new Color("112318"),
            SectorTheme.Rock => new Color("161925"),
            SectorTheme.Temple => new Color("1e131a"),
            _ => new Color("111926")
        };
        DrawRect(new Rect2(0f, -SectorHeight, SectorWidth, SectorHeight), bgColor, true);

        // Subtle decorative background pillars / temple sanctuary arches (strictly behind geometry, never occluding feet/edges)
        if (Theme == SectorTheme.Temple)
        {
            DrawTempleBackgroundSilhouettes();
        }
        else
        {
            Color silhouetteCol = Theme == SectorTheme.Jungle
                ? new Color(0.12f, 0.22f, 0.16f, 0.45f)
                : new Color(0.15f, 0.18f, 0.26f, 0.45f);
            for (int i = 0; i < 4; i++)
            {
                float bx = 90f + i * 145f;
                DrawRect(new Rect2(bx, -SectorHeight + 40f, 28f, SectorHeight - 80f), silhouetteCol, true);
            }
        }

        // Sector header watermark
        if (ThemeDB.FallbackFont != null)
        {
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(44f, -SectorHeight + 24f),
                $"SECTOR {SectorIndex + 1}: {DisplayTitle.ToUpperInvariant()}",
                HorizontalAlignment.Left,
                -1f,
                10,
                new Color(0.88f, 0.90f, 0.94f, 0.42f));
        }

        // 2. Draw all platforms and bounce walls using DB32 16x16 tileset + crisp readability trims
        int themeBaseCol = Theme switch
        {
            SectorTheme.Jungle => 0,
            SectorTheme.Rock => 2,
            SectorTheme.Temple => 4,
            _ => 0
        };

        foreach (var (rect, isBounceWall, surface, isRecoveryF, _) in _geometryBlocks)
        {
            if (_tilesetTexture != null)
            {
                int colIdx = themeBaseCol + (isBounceWall ? 1 : 0);
                Rect2 srcRect = new(colIdx * 16, 0, 16, 16);

                int tilesX = Mathf.Max(1, Mathf.RoundToInt(rect.Size.X / 16f));
                int tilesY = Mathf.Max(1, Mathf.RoundToInt(rect.Size.Y / 16f));
                for (int ty = 0; ty < tilesY; ty++)
                {
                    for (int tx = 0; tx < tilesX; tx++)
                    {
                        Rect2 dst = new(
                            rect.Position.X + tx * 16f,
                            rect.Position.Y + ty * 16f,
                            Mathf.Min(16f, rect.End.X - (rect.Position.X + tx * 16f)),
                            Mathf.Min(16f, rect.End.Y - (rect.Position.Y + ty * 16f)));
                        DrawTextureRectRegion(_tilesetTexture, dst, srcRect);
                    }
                }
            }

            if (!isBounceWall)
            {
                if (surface == PlatformSurfaceType.LowFrictionL)
                {
                    // GDD v1.0.1 1.3.1: Distinct visual cue for low-friction polished surface (L)
                    DrawRect(new Rect2(rect.Position.X, rect.Position.Y, rect.Size.X, 4.0f), new Color("72efdd"), true);
                    DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("e0fbfc"), 2.0f);
                    // Diagonal specular glint ticks
                    for (float sx = rect.Position.X + 8f; sx < rect.End.X - 8f; sx += 18f)
                    {
                        DrawLine(new Vector2(sx, rect.Position.Y + 4f), new Vector2(sx + 6f, rect.Position.Y + 1f), new Color("ffffff"), 1.0f);
                    }
                }
                else
                {
                    Color topEdge = isRecoveryF
                        ? new Color("80ed99") // subtle emerald-gold recovery ledge trim
                        : Theme switch
                        {
                            SectorTheme.Jungle => new Color("99e550"),
                            SectorTheme.Rock => new Color("cbdbfc"),
                            _ => new Color("fbf236")
                        };
                    DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), topEdge, 2.0f);
                }
            }
            else
            {
                Color bounceEdge = Theme switch
                {
                    SectorTheme.Jungle => new Color("d9a066"),
                    SectorTheme.Rock => new Color("639bff"),
                    _ => new Color("f4a261")
                };
                DrawRect(rect, bounceEdge, false, 1.5f);
            }
        }
    }

    private void DrawTempleBackgroundSilhouettes()
    {
        Color colDark = new(0.24f, 0.14f, 0.19f, 0.55f);
        Color colMid = new(0.32f, 0.19f, 0.23f, 0.40f);
        Color colGoldTrim = new(0.85f, 0.68f, 0.28f, 0.20f);

        // Grand background sanctuary columns flanking the symmetric temple wings
        float[] pillarXs = [94f, 246f, 366f, 518f];
        foreach (float px in pillarXs)
        {
            DrawRect(new Rect2(px, -SectorHeight + 44f, 28f, SectorHeight - 76f), colDark, true);
            DrawRect(new Rect2(px - 4f, -SectorHeight + 44f, 36f, 10f), colMid, true);
            DrawRect(new Rect2(px - 4f, -44f, 36f, 12f), colMid, true);
            DrawLine(new Vector2(px + 6f, -SectorHeight + 58f), new Vector2(px + 6f, -48f), colGoldTrim, 1.0f);
            DrawLine(new Vector2(px + 22f, -SectorHeight + 58f), new Vector2(px + 22f, -48f), colGoldTrim, 1.0f);
        }

        // Upper Sanctuary Altar backdrop behind GoalZone (G) to frame the summit cleanly
        DrawRect(new Rect2(204f, -662f, 232f, 240f), new Color(0.27f, 0.16f, 0.21f, 0.32f), true);
        DrawRect(new Rect2(204f, -662f, 232f, 240f), colGoldTrim, false, 1.5f);

        // Subtle stepped shrine pediment silhouette behind Elixir
        DrawRect(new Rect2(246f, -654f, 148f, 8f), new Color(0.95f, 0.80f, 0.30f, 0.16f), true);
        DrawRect(new Rect2(266f, -662f, 108f, 8f), new Color(0.95f, 0.80f, 0.30f, 0.20f), true);
    }
}
