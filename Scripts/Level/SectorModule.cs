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
    int JumpDirection,
    float RecommendedCharge,
    float Cost,
    float TakeoffOffsetX = 0f);

/// <summary>
/// Represents one vertical Sector module in the 3-sector match structure (GDD v1.0.1 Section 1.4.1-1.4.5).
/// Renders distinct biome art using authentic CC0 Open Pixel Project (OPP) tilesets & props
/// paired with atmospheric pixel-art vertical backgrounds and seamless inter-sector transition gates.
/// </summary>
public partial class SectorModule : Node2D
{
    public const float SectorWidth = 640.0f;
    public const float SectorHeight = 720.0f;
    public const float OuterWallThickness = 32.0f;

    public string ModuleId { get; set; } = "Jungle_Tier0";
    public string DisplayTitle { get; set; } = "Rừng0 · Lối rễ (Nhập môn)";
    public SectorTheme Theme { get; set; } = SectorTheme.Jungle;
    public SectorTheme? PreviousSectorTheme { get; set; }
    public SectorTheme? NextSectorTheme { get; set; }
    public int DifficultyTier { get; set; }
    public int SectorIndex { get; set; }

    public Vector2 EntryLocal => new(SectorWidth * 0.5f, -18.0f);
    public Vector2 ExitLocal => new(SectorWidth * 0.5f, -SectorHeight);

    public List<PlatformCandidate> RespawnPlatforms { get; } = [];
    public List<ItemAnchorCandidate> ItemAnchors { get; } = [];
    public List<CollapsingPlatform> CollapsingPlatforms { get; } = [];
    public List<SectorNavNode> NavNodes { get; } = [];
    public List<SectorNavEdge> NavEdges { get; } = [];
    public Vector2 GoalPedestalGlobal { get; private set; }
    public bool HasRoofCap { get; private set; }
    public float RoofCapTopGlobalY { get; private set; }

    private readonly List<(Rect2 Rect, bool IsBounceWall, PlatformSurfaceType Surface, bool IsRecoveryF, string? Tag)> _geometryBlocks = [];

    private Texture2D? _bgTexture;
    private Texture2D? _platformKitAtlas;
    private Texture2D? _wallKitAtlas;
    private Texture2D? _oppJungleProps;
    private Texture2D? _oppJungleBridge;
    private Texture2D? _oppCaveCrystals;
    private Texture2D? _oppTempleSheet;
    private Texture2D? _oppCastleGrey;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;

        string bgPath = Theme switch
        {
            SectorTheme.Jungle => "res://Assets/Sprites/Backgrounds/bg_jungle.png",
            SectorTheme.Rock => "res://Assets/Sprites/Backgrounds/bg_mountain.png",
            _ => "res://Assets/Sprites/Backgrounds/bg_temple.png"
        };
        _bgTexture = LoadTex(bgPath);
        _platformKitAtlas = LoadTex("res://Assets/Sprites/Tilesets/opp_platform_kits.png");
        _wallKitAtlas = LoadTex("res://Assets/Sprites/Tilesets/opp_wall_kits.png");
        _oppJungleProps = LoadTex("res://Assets/Sprites/Props/OPP/tile_jungle_plants_objects.png");
        _oppJungleBridge = LoadTex("res://Assets/Sprites/Tilesets/OPP/tile_jungle_bridge.png");
        _oppCaveCrystals = LoadTex("res://Assets/Sprites/Props/OPP/tile_cave_bg_crystal.png");
        _oppTempleSheet = LoadTex("res://Assets/Sprites/Tilesets/OPP/tile_temple.png");
        _oppCastleGrey = LoadTex("res://Assets/Sprites/Tilesets/OPP/tile_castle_grey.png");
        QueueRedraw();
    }

    private static Texture2D? LoadTex(string path)
    {
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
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

    private static Color GetSeamAtmosphereColor(SectorTheme theme) => theme switch
    {
        SectorTheme.Jungle => new Color("0e1e18"),
        SectorTheme.Rock => new Color("151b2b"),
        SectorTheme.Temple => new Color("1c1219"),
        _ => new Color("111926")
    };

    public override void _Draw()
    {
        // 1. Rich Pixel-Art Vertical Biome Background (320x360 scaled 2x crisp nearest-neighbor -> 640x720)
        Rect2 fullSectorRect = new(0f, -SectorHeight, SectorWidth, SectorHeight);
        if (_bgTexture != null)
        {
            DrawTextureRect(_bgTexture, fullSectorRect, false);
        }
        else
        {
            DrawRect(fullSectorRect, GetSeamAtmosphereColor(Theme), true);
        }

        // 2. Seamless Atmospheric Crossfade Bands at Top & Bottom Sector Seams (eliminates harsh color cuts!)
        DrawSeamlessBiomeTransitions();

        // 3. Biome Entry Gateway / Starting Camp Architecture (strictly behind platforms & players!)
        DrawEntryGatewayAndCampProps();

        // 4. Biome-specific Background Platform Props (Bridge railings, Crystals, Ferns, Temple Ivy)
        DrawPlatformDecorProps();

        // 5. Render All Platforms & Bounce Walls using authentic CC0 OPP 3-Slice Kits!
        foreach (var (rect, isBounceWall, surface, isRecoveryF, tag) in _geometryBlocks)
        {
            if (isBounceWall)
            {
                DrawOppBounceWall(rect, tag);
            }
            else
            {
                DrawOppPlatform(rect, surface, isRecoveryF, tag);
            }
        }

        // 6. Clean Carved Seam Stone Keystone Cap on outer walls at y = 0 for Sector 2 & Sector 3
        if (SectorIndex > 0)
        {
            DrawOuterWallSeamKeystones();
        }
    }

    private void DrawSeamlessBiomeTransitions()
    {
        // Blend bottom edge (y = -72..0) from PreviousSectorTheme into this sector
        if (PreviousSectorTheme.HasValue)
        {
            Color seamBlend = GetSeamAtmosphereColor(PreviousSectorTheme.Value)
                .Lerp(GetSeamAtmosphereColor(Theme), 0.5f);
            const int bands = 12;
            const float bandH = 6.0f;
            for (int i = 0; i < bands; i++)
            {
                float t = 1.0f - (i / (float)bands);
                float alpha = t * t * 0.88f;
                DrawRect(new Rect2(0f, -(i + 1) * bandH, SectorWidth, bandH), seamBlend with { A = alpha }, true);
            }
        }

        // Blend top edge (y = -720..-648) toward NextSectorTheme so both sides meet cleanly at the seam
        if (NextSectorTheme.HasValue)
        {
            Color seamBlend = GetSeamAtmosphereColor(Theme)
                .Lerp(GetSeamAtmosphereColor(NextSectorTheme.Value), 0.5f);
            const int bands = 12;
            const float bandH = 6.0f;
            for (int i = 0; i < bands; i++)
            {
                float t = 1.0f - (i / (float)bands);
                float alpha = t * t * 0.88f;
                DrawRect(new Rect2(0f, -SectorHeight + i * bandH, SectorWidth, bandH), seamBlend with { A = alpha }, true);
            }
        }
    }

    private void DrawEntryGatewayAndCampProps()
    {
        // Starting Camp Props in Sector 1 (y = -24 floor): Authentic OPP Explorer Tent & Glowing Lantern!
        if (SectorIndex == 0)
        {
            if (_oppJungleProps != null)
            {
                // Explorer Camp Tent (8,329, 120x86 -> draw 64x46 resting flush on Starting Camp floor y=-24)
                DrawTextureRectRegion(
                    _oppJungleProps,
                    new Rect2(162f, -70f, 64f, 46f),
                    new Rect2(8f, 329f, 120f, 86f),
                    new Color(0.92f, 0.90f, 0.88f, 0.92f));
                // Glowing Expedition Lantern Post (165,325, 17x59 -> draw 12x38 at right side of camp)
                DrawTextureRectRegion(
                    _oppJungleProps,
                    new Rect2(442f, -62f, 12f, 38f),
                    new Rect2(165f, 325f, 17f, 59f));
                // Warm lantern halo
                DrawCircle(new Vector2(448f, -52f), 16f, new Color(1.0f, 0.78f, 0.28f, 0.16f));
            }
            DrawGatePlaque(new Vector2(320f, -82f), $"CHẶNG 1 · {DisplayTitle.ToUpperInvariant()}");
            return;
        }

        // Sector 2 & Sector 3 Grand Biome Transition Gateways centered right behind unified Seam Platform E (320, -18)!
        if (Theme == SectorTheme.Temple && _oppTempleSheet != null)
        {
            // Authentic OPP Ancient Temple Portal Archway (0,120, 108x136 -> draw 84x96 resting on Gate E y=-18)
            DrawTextureRectRegion(
                _oppTempleSheet,
                new Rect2(320f - 42f, -114f, 84f, 96f),
                new Rect2(0f, 120f, 108f, 136f),
                new Color(0.95f, 0.90f, 0.82f, 0.95f));
            // Warm twin brazier glows flanking the Forbidden Temple Portal
            DrawCircle(new Vector2(268f, -44f), 14f, new Color(1.0f, 0.68f, 0.22f, 0.24f));
            DrawCircle(new Vector2(372f, -44f), 14f, new Color(1.0f, 0.68f, 0.22f, 0.24f));
            if (_oppJungleProps != null)
            {
                DrawTextureRectRegion(_oppJungleProps, new Rect2(262f, -56f, 11f, 38f), new Rect2(165f, 325f, 17f, 59f));
                DrawTextureRectRegion(_oppJungleProps, new Rect2(367f, -56f, 11f, 38f), new Rect2(165f, 325f, 17f, 59f));
            }
            DrawGatePlaque(new Vector2(320f, -124f), "CHẶNG 3 · ĐỀN CỔ — ĐỈNH TRANH BẢO VẬT");
        }
        else
        {
            // Sector 2 Stone Gateway Archway (OPP Castle Grey Stone Archway at 292,380, 62x74)
            if (_oppCastleGrey != null)
            {
                DrawTextureRectRegion(
                    _oppCastleGrey,
                    new Rect2(320f - 32f, -88f, 64f, 70f),
                    new Rect2(292f, 380f, 62f, 74f),
                    new Color(0.85f, 0.88f, 0.95f, 0.88f));
            }
            if (_oppJungleProps != null)
            {
                DrawTextureRectRegion(_oppJungleProps, new Rect2(270f, -54f, 11f, 36f), new Rect2(165f, 325f, 17f, 59f));
                DrawTextureRectRegion(_oppJungleProps, new Rect2(359f, -54f, 11f, 36f), new Rect2(165f, 325f, 17f, 59f));
                DrawCircle(new Vector2(275f, -44f), 14f, new Color(0.98f, 0.82f, 0.35f, 0.18f));
                DrawCircle(new Vector2(364f, -44f), 14f, new Color(0.98f, 0.82f, 0.35f, 0.18f));
            }
            DrawGatePlaque(new Vector2(320f, -98f), $"CHẶNG {SectorIndex + 1} · {DisplayTitle.ToUpperInvariant()}");
        }
    }

    private void DrawGatePlaque(Vector2 centerPos, string title)
    {
        if (ThemeDB.FallbackFont == null)
        {
            return;
        }
        Color borderCol = Theme switch
        {
            SectorTheme.Jungle => new Color("99e550"),
            SectorTheme.Rock => new Color("639bff"),
            _ => new Color("ffd166")
        };
        Rect2 plaque = new(centerPos.X - 118f, centerPos.Y - 9f, 236f, 16f);
        DrawRect(plaque, new Color(0.04f, 0.06f, 0.10f, 0.78f), true);
        DrawRect(plaque, borderCol with { A = 0.75f }, false, 1.0f);
        DrawString(ThemeDB.FallbackFont, new Vector2(plaque.Position.X, plaque.Position.Y + 11f), title, HorizontalAlignment.Center, plaque.Size.X, 8, borderCol);
    }

    private void DrawPlatformDecorProps()
    {
        foreach (var (rect, isBounceWall, surface, _, tag) in _geometryBlocks)
        {
            if (isBounceWall)
            {
                // Hanging OPP Temple Ivy along Temple bounce columns (never obscuring bounce face edges)
                if (Theme == SectorTheme.Temple && _oppTempleSheet != null && (tag == "W_L" || tag == "W_R" || tag == "W_MID"))
                {
                    DrawTextureRectRegion(
                        _oppTempleSheet,
                        new Rect2(rect.Position.X - 4f, rect.Position.Y + 12f, 24f, 40f),
                        new Rect2(401f, 148f, 47f, 76f),
                        new Color(0.88f, 0.92f, 0.82f, 0.85f));
                }
                continue;
            }

            // Jungle: Authentic OPP Rope Bridge rails on Rest bough R + tropical ferns on wide ledges (behind feet!)
            if (Theme == SectorTheme.Jungle)
            {
                if (tag == "R" && _oppJungleBridge != null)
                {
                    DrawTextureRectRegion(
                        _oppJungleBridge,
                        new Rect2(rect.Position.X + 4f, rect.Position.Y - 22f, rect.Size.X - 8f, 26f),
                        new Rect2(2f, 24f, 183f, 49f),
                        new Color(0.95f, 0.92f, 0.86f, 0.85f));
                }
                else if (_oppJungleProps != null && rect.Size.X >= 100f && tag != "E")
                {
                    // Lush OPP tropical fern sprig tucked near left back edge
                    DrawTextureRectRegion(
                        _oppJungleProps,
                        new Rect2(rect.Position.X + 6f, rect.Position.Y - 16f, 22f, 18f),
                        new Rect2(66f, 68f, 58f, 52f),
                        new Color(0.85f, 0.92f, 0.82f, 0.72f));
                }
            }
            // Mountain: OPP Glowing Blue Crystal Clusters flanking Low-Friction L & rest rocks!
            else if (Theme == SectorTheme.Rock)
            {
                if (surface == PlatformSurfaceType.LowFrictionL && _oppCaveCrystals != null)
                {
                    DrawTextureRectRegion(
                        _oppCaveCrystals,
                        new Rect2(rect.Position.X + 4f, rect.Position.Y - 18f, 22f, 20f),
                        new Rect2(0f, 0f, 82f, 64f),
                        new Color(0.90f, 0.98f, 1.0f, 0.82f));
                    DrawTextureRectRegion(
                        _oppCaveCrystals,
                        new Rect2(rect.End.X - 24f, rect.Position.Y - 16f, 20f, 18f),
                        new Rect2(106f, 0f, 64f, 64f),
                        new Color(0.90f, 0.98f, 1.0f, 0.82f));
                }
                else if (tag == "R" && _oppJungleProps != null)
                {
                    DrawTextureRectRegion(
                        _oppJungleProps,
                        new Rect2(rect.Position.X + 8f, rect.Position.Y - 16f, 24f, 18f),
                        new Rect2(196f, 372f, 58f, 43f),
                        new Color(0.88f, 0.95f, 1.0f, 0.78f));
                }
            }
            // Temple: Golden Sanctuary Shrine Pillars flanking GoalZone Pedestal G & Sanctuary R!
            else if (Theme == SectorTheme.Temple && (tag == "G" || tag == "R") && _oppJungleProps != null)
            {
                // Subtle warm glowing temple lanterns on outer corners of R / G (strictly behind players!)
                DrawTextureRectRegion(_oppJungleProps, new Rect2(rect.Position.X + 2f, rect.Position.Y - 26f, 9f, 26f), new Rect2(165f, 325f, 17f, 59f), new Color(1f, 0.92f, 0.72f, 0.85f));
                DrawTextureRectRegion(_oppJungleProps, new Rect2(rect.End.X - 11f, rect.Position.Y - 26f, 9f, 26f), new Rect2(165f, 325f, 17f, 59f), new Color(1f, 0.92f, 0.72f, 0.85f));
                DrawCircle(new Vector2(rect.Position.X + 6f, rect.Position.Y - 20f), 11f, new Color(1.0f, 0.78f, 0.25f, 0.16f));
                DrawCircle(new Vector2(rect.End.X - 6f, rect.Position.Y - 20f), 11f, new Color(1.0f, 0.78f, 0.25f, 0.16f));
            }
        }
    }

    private void DrawOppPlatform(Rect2 rect, PlatformSurfaceType surface, bool isRecoveryF, string? tag)
    {
        if (_platformKitAtlas != null)
        {
            int rowIdx = surface == PlatformSurfaceType.LowFrictionL
                ? 3
                : Theme switch
                {
                    SectorTheme.Jungle => 0,
                    SectorTheme.Rock => 1,
                    _ => 2
                };

            float srcY = rowIdx * 38.0f;
            float srcH = rowIdx == 2 ? 24.0f : (rowIdx == 0 ? 38.0f : 36.0f);
            // Draw slightly taller than 16px collider so sculpted mossy/rocky underside looks rich & organic,
            // while keeping the TOP walkable surface 100% flush with rect.Position.Y!
            float visualH = rowIdx == 2
                ? Mathf.Max(rect.Size.Y + 2f, 18f)
                : Mathf.Max(rect.Size.Y + 7f, 23f);

            // Subtle drop shadow directly underneath platform for crisp figure-ground pop
            DrawRect(new Rect2(rect.Position.X + 3f, rect.Position.Y + 4f, rect.Size.X - 6f, visualH - 2f), new Color(0f, 0f, 0f, 0.30f), true);

            float capW = Mathf.Min(20f, rect.Size.X * 0.32f);
            float midStart = rect.Position.X + capW;
            float midEnd = rect.End.X - capW;

            // Left end-cap (0..32)
            DrawTextureRectRegion(
                _platformKitAtlas,
                new Rect2(rect.Position.X, rect.Position.Y - 1f, capW, visualH),
                new Rect2(0f, srcY, 32f, srcH));

            // Seamless repeating middle tiles (32..64)
            float tileW = 24f;
            float curX = midStart;
            while (curX < midEnd - 0.5f)
            {
                float segW = Mathf.Min(tileW, midEnd - curX);
                float srcSegW = 32f * (segW / tileW);
                DrawTextureRectRegion(
                    _platformKitAtlas,
                    new Rect2(curX, rect.Position.Y - 1f, segW, visualH),
                    new Rect2(32f, srcY, srcSegW, srcH));
                curX += segW;
            }

            // Right end-cap (64..96)
            DrawTextureRectRegion(
                _platformKitAtlas,
                new Rect2(midEnd, rect.Position.Y - 1f, capW, visualH),
                new Rect2(64f, srcY, 32f, srcH));
        }
        else
        {
            DrawRect(rect, new Color("4a5568"), true);
        }

        // Crisp functional surface cue along top landing edge (100% readable at 640x360!)
        if (surface == PlatformSurfaceType.LowFrictionL)
        {
            DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("e0fbfc"), 2.0f);
        }
        else if (tag == "G")
        {
            // Golden royal trim for GoalZone Altar Pedestal
            DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("ffd166"), 2.4f);
            DrawRect(new Rect2(rect.Position.X, rect.End.Y - 3f, rect.Size.X, 3f), new Color("f4a261"), true);
        }
        else if (isRecoveryF)
        {
            DrawLine(rect.Position + new Vector2(4f, 0f), new Vector2(rect.End.X - 4f, rect.Position.Y), new Color(0.55f, 0.95f, 0.68f, 0.70f), 1.4f);
        }
    }

    private void DrawOppBounceWall(Rect2 rect, string? tag)
    {
        if (_wallKitAtlas != null)
        {
            int colIdx = Theme switch
            {
                SectorTheme.Jungle => 0,
                SectorTheme.Rock => 1,
                _ => 2
            };
            float srcX = colIdx * 32.0f;

            // Tile vertically for tall walls/pillars, or horizontally for wide ceiling blocks (C / ROOF_CAP)
            if (rect.Size.X > rect.Size.Y * 1.5f)
            {
                float segW = 32f;
                for (float x = rect.Position.X; x < rect.End.X - 0.5f; x += segW)
                {
                    float w = Mathf.Min(segW, rect.End.X - x);
                    DrawTextureRectRegion(
                        _wallKitAtlas,
                        new Rect2(x, rect.Position.Y, w, rect.Size.Y),
                        new Rect2(srcX, 0f, 32f * (w / segW), Mathf.Min(64f, rect.Size.Y * 2f)));
                }
            }
            else
            {
                float segH = 48f;
                for (float y = rect.Position.Y; y < rect.End.Y - 0.5f; y += segH)
                {
                    float h = Mathf.Min(segH, rect.End.Y - y);
                    DrawTextureRectRegion(
                        _wallKitAtlas,
                        new Rect2(rect.Position.X, y, rect.Size.X, h),
                        new Rect2(srcX, 0f, 32f, 64f * (h / segH)));
                }
            }
        }
        else
        {
            DrawRect(rect, new Color("3a4252"), true);
        }

        // Crisp readable bounce-face edge highlight so players immediately distinguish bounceable walls/ceilings!
        Color edgeCol = Theme switch
        {
            SectorTheme.Jungle => new Color(0.88f, 0.66f, 0.42f, 0.65f),
            SectorTheme.Rock => new Color(0.42f, 0.65f, 1.0f, 0.72f),
            _ => new Color(0.98f, 0.76f, 0.35f, 0.78f)
        };
        if (tag == "ROOF_CAP" || tag == "C" || tag == "W" || tag == "W_L" || tag == "W_R" || tag == "W_MID")
        {
            DrawRect(rect, edgeCol, false, 1.4f);
        }
    }

    private void DrawOuterWallSeamKeystones()
    {
        // Carved architectural lintel stones capping the Left & Right outer walls right at the Sector Seam (y = 0)
        Color stoneFill = Theme == SectorTheme.Temple ? new Color("8f563b") : new Color("4a5568");
        Color stoneTrim = Theme == SectorTheme.Temple ? new Color("ffd166") : new Color("8ecae6");

        Rect2 leftCap = new(0f, -14f, 38f, 24f);
        Rect2 rightCap = new(SectorWidth - 38f, -14f, 38f, 24f);
        DrawRect(leftCap, stoneFill, true);
        DrawRect(leftCap, stoneTrim, false, 1.5f);
        DrawRect(rightCap, stoneFill, true);
        DrawRect(rightCap, stoneTrim, false, 1.5f);
    }
}
