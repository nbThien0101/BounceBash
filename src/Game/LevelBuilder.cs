using System;
using System.Collections.Generic;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Presentation-only OPP Visual Renderer (GDD v1.0.1 &amp; Revision 3 Thiên baseline a09b22b):
/// - Crisp 2× nearest-neighbor biome backgrounds (320×360 -> 640×720 tiled &amp; crossfaded across 640×1280 sectors)
/// - 12-band seamless biome transition crossfades + Unified Gateways (Tent, Stone Arch, Temple Portal + keystones)
/// - Decorative CC0 OPP props (rope bridge, ferns, blue cave crystals, temple ivy, golden lanterns) behind gameplay
/// - Authentic 3-slice OPP Platform &amp; Wall atlases (opp_platform_kits.png, opp_wall_kits.png)
/// - OPP Cracked Sandstone TrapLayer driven strictly by host <see cref="MatchSnapshot.Traps"/>
/// - ItemLayer &amp; GoalLayer (Elixir + GoalZone shimmer). Contains ZERO collision bodies or duplicate physics.
/// </summary>
public static partial class LevelBuilder
{
    public static LevelVisuals Build(Node2D parent, LevelData level, bool versus, float trapTriggerDelay = 1.5f)
    {
        var tex = new OppTextureSet(
            LoadTex("res://assets/sprites/backgrounds/bg_jungle.png"),
            LoadTex("res://assets/sprites/backgrounds/bg_mountain.png"),
            LoadTex("res://assets/sprites/backgrounds/bg_temple.png"),
            LoadTex("res://assets/sprites/tilesets/opp_platform_kits.png"),
            LoadTex("res://assets/sprites/tilesets/opp_wall_kits.png"),
            LoadTex("res://assets/sprites/props/opp/tile_jungle_plants_objects.png"),
            LoadTex("res://assets/sprites/tilesets/opp/tile_jungle_bridge.png"),
            LoadTex("res://assets/sprites/props/opp/tile_cave_bg_crystal.png"),
            LoadTex("res://assets/sprites/tilesets/opp/tile_temple.png"),
            LoadTex("res://assets/sprites/tilesets/opp/tile_castle_grey.png"),
            LoadTex("res://assets/sprites/props/opp/tile_jungle_tree_dark.png"));

        var worldCanvas = new WorldLayer(level, tex) { ZIndex = -5 };
        parent.AddChild(worldCanvas);

        var trapLayer = new TrapLayer(level, tex.PlatformKits, trapTriggerDelay) { ZIndex = 0 };
        parent.AddChild(trapLayer);

        var itemLayer = new ItemLayer(
            LoadTex("res://assets/sprites/icons/icon_kinetic_nullifier.png"),
            LoadTex("res://assets/sprites/icons/icon_recovery.png"),
            LoadTex("res://assets/sprites/icons/icon_direction_lock_left.png"),
            LoadTex("res://assets/sprites/icons/icon_direction_lock_right.png")) { ZIndex = 3 };
        parent.AddChild(itemLayer);

        var goalLayer = new GoalLayer(level, versus, LoadTex("res://assets/sprites/props/elixir.png")) { ZIndex = 2 };
        parent.AddChild(goalLayer);

        return new LevelVisuals(trapLayer, itemLayer, goalLayer, tex.LoadedCount);
    }

    private static Texture2D? LoadTex(string path) => ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    public sealed record LevelVisuals(TrapLayer Traps, ItemLayer Items, GoalLayer Goal, int LoadedOppTextureCount = 0);

    public sealed record OppTextureSet(
        Texture2D? BgForest,
        Texture2D? BgMountain,
        Texture2D? BgTemple,
        Texture2D? PlatformKits,
        Texture2D? WallKits,
        Texture2D? JungleProps,
        Texture2D? JungleBridge,
        Texture2D? CaveCrystals,
        Texture2D? TempleSheet,
        Texture2D? CastleGrey,
        Texture2D? JungleTreeDark)
    {
        public int LoadedCount =>
            (BgForest is not null ? 1 : 0) + (BgMountain is not null ? 1 : 0) + (BgTemple is not null ? 1 : 0)
            + (PlatformKits is not null ? 1 : 0) + (WallKits is not null ? 1 : 0)
            + (JungleProps is not null ? 1 : 0) + (JungleBridge is not null ? 1 : 0)
            + (CaveCrystals is not null ? 1 : 0) + (TempleSheet is not null ? 1 : 0)
            + (CastleGrey is not null ? 1 : 0) + (JungleTreeDark is not null ? 1 : 0);
    }

    private partial class WorldLayer : Node2D
    {
        private readonly LevelData _level;
        private readonly OppTextureSet _tex;

        public WorldLayer(LevelData level, OppTextureSet tex)
        {
            _level = level;
            _tex = tex;
            TextureFilter = TextureFilterEnum.Nearest;
        }

        private static Color GetSeamAtmosphereColor(SectorTheme theme) => theme switch
        {
            SectorTheme.Forest => new Color("0e1e18"),
            SectorTheme.Mountain => new Color("151b2b"),
            _ => new Color("1c1219"),
        };

        public override void _Draw()
        {
            float ts = _level.TileSize;
            if (_level.Sectors.Count == 0)
            {
                DrawRect(new Rect2(0, 0, _level.WidthPx, _level.HeightPx), new Color("161925"), true);
            }
            else
            {
                foreach (var s in _level.Sectors)
                {
                    float y0 = s.TopTileY * ts;
                    float h = s.HeightTiles * ts;
                    DrawSectorBackground(s, y0, h);
                    DrawSeamlessBiomeTransitions(s, y0, h);
                }
                if (!_level.Id.StartsWith("greybox_", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var s in _level.Sectors)
                        DrawEntryGatewayAndCampProps(s, s.TopTileY * ts, s.HeightTiles * ts);
                }
            }

            DrawDesignIntentBackdropCues(ts);

            // Subtle 640x320 chunk boundary guidelines
            for (float y = 320f; y < _level.HeightPx; y += 320f)
                DrawLine(new Vector2(0f, y), new Vector2(_level.WidthPx, y), new Color(1f, 1f, 1f, 0.04f), 1f);

            // 1. Background decorative props per platform (strictly behind geometry & characters)
            foreach (var p in _level.Platforms)
            {
                if (p.Kind.Equals("T", StringComparison.OrdinalIgnoreCase)) continue;
                var rect = new Rect2(p.X * ts, p.Y * ts, p.W * ts, p.H * ts);
                bool isWallOrCeil = p.Kind.Equals("W", StringComparison.OrdinalIgnoreCase)
                                 || p.Kind.Equals("C", StringComparison.OrdinalIgnoreCase);
                bool isRest = p.Kind.Equals("R", StringComparison.OrdinalIgnoreCase) && p.Tag != "E" && p.Tag != "G";
                DrawPlatformDecorProps(rect, isWallOrCeil, isRest, p.Surface, p.Tag, ThemeAtTileY(p.Y));
            }

            // 2. Authentic CC0 OPP 3-slice platforms & walls
            foreach (var p in _level.Platforms)
            {
                if (p.Kind.Equals("T", StringComparison.OrdinalIgnoreCase)) continue;
                var rect = new Rect2(p.X * ts, p.Y * ts, p.W * ts, p.H * ts);
                var theme = ThemeAtTileY(p.Y);
                bool isWallOrCeil = p.Kind.Equals("W", StringComparison.OrdinalIgnoreCase)
                                 || p.Kind.Equals("C", StringComparison.OrdinalIgnoreCase);

                if (isWallOrCeil)
                {
                    DrawOppBounceWall(rect, theme, p.Tag);
                }
                else
                {
                    bool isRec = p.Kind.Equals("F", StringComparison.OrdinalIgnoreCase);
                    DrawOppPlatform(rect, theme, p.Surface, isRec, p.Tag);
                }
            }

            DrawMountainBounceFace(ts);

            // 3. Outer wall carved stone keystones at unified sector seams
            foreach (var s in _level.Sectors)
            {
                if (s.SectorIndex > 0)
                    DrawOuterWallSeamKeystones(s.Theme, (s.TopTileY + s.HeightTiles) * ts);
            }
        }

        private void DrawSectorBackground(SectorMetaData s, float y0, float h)
        {
            Texture2D? bg = s.Theme switch
            {
                SectorTheme.Forest => _tex.BgForest,
                SectorTheme.Mountain => _tex.BgMountain,
                _ => _tex.BgTemple,
            };

            if (bg is null)
            {
                DrawRect(new Rect2(0f, y0, _level.WidthPx, h), GetSeamAtmosphereColor(s.Theme), true);
                return;
            }

            // Preserve exact 2x pixel proportion (320x360 -> 640x720) inside 640x1280 sector:
            // Lower backdrop anchors to sector bottom (y0 + 560 .. y0 + 1280, deeper ambient tint);
            // Upper hero backdrop covers y0 .. y0 + 560 solid then crossfades smoothly across y0 + 560 .. y0 + 720.
            float lowerTop = y0 + h - 720f;
            if (h <= 725f)
            {
                DrawTextureRect(bg, new Rect2(0f, y0, _level.WidthPx, h), false);
                return;
            }

            DrawTextureRect(bg, new Rect2(0f, lowerTop, _level.WidthPx, 720f), false, new Color(0.84f, 0.86f, 0.90f, 1f));
            DrawTextureRectRegion(bg, new Rect2(0f, y0, _level.WidthPx, 560f), new Rect2(0f, 0f, 320f, 280f));

            const int fadeBands = 16;
            const float dstBandH = 10f; // 16 * 10 = 160 px overlap
            const float srcBandH = 5f;  // 16 * 5  = 80 px (280..360 in 320x360 source)
            for (int i = 0; i < fadeBands; i++)
            {
                float alpha = 1f - ((i + 0.5f) / fadeBands);
                DrawTextureRectRegion(
                    bg,
                    new Rect2(0f, y0 + 560f + i * dstBandH, _level.WidthPx, dstBandH),
                    new Rect2(0f, 280f + i * srcBandH, 320f, srcBandH),
                    new Color(1f, 1f, 1f, alpha));
            }

            if (s.Theme == SectorTheme.Forest && _tex.JungleTreeDark is not null)
            {
                DrawTextureRectRegion(
                    _tex.JungleTreeDark,
                    new Rect2(44f, lowerTop + 140f, 128f, 240f),
                    new Rect2(0f, 0f, 160f, 300f),
                    new Color(0.75f, 0.85f, 0.80f, 0.16f));
            }
        }

        private void DrawSeamlessBiomeTransitions(SectorMetaData s, float y0, float h)
        {
            const int bands = 12;
            const float bandH = 6f;

            // Blend bottom edge of sector from PreviousTheme into current sector
            if (s.PreviousTheme is { } prev)
            {
                Color seamBlend = GetSeamAtmosphereColor(prev).Lerp(GetSeamAtmosphereColor(s.Theme), 0.5f);
                float yBot = y0 + h;
                for (int i = 0; i < bands; i++)
                {
                    float t = 1f - (i / (float)bands);
                    DrawRect(new Rect2(0f, yBot - (i + 1) * bandH, _level.WidthPx, bandH), seamBlend with { A = t * t * 0.88f }, true);
                }
            }

            // Blend top edge of sector toward NextTheme
            if (s.NextTheme is { } next)
            {
                Color seamBlend = GetSeamAtmosphereColor(s.Theme).Lerp(GetSeamAtmosphereColor(next), 0.5f);
                for (int i = 0; i < bands; i++)
                {
                    float t = 1f - (i / (float)bands);
                    DrawRect(new Rect2(0f, y0 + i * bandH, _level.WidthPx, bandH), seamBlend with { A = t * t * 0.88f }, true);
                }
            }
        }

        private void DrawEntryGatewayAndCampProps(SectorMetaData s, float y0, float h)
        {
            float yBot = y0 + h;

            if (s.SectorIndex == 0)
            {
                if (_tex.JungleProps is not null)
                {
                    // Explorer Camp Tent flush on Starting Camp floor E (yBot - 24), cropped cleanly at x=102 to exclude neighbor flag sprite
                    DrawTextureRectRegion(_tex.JungleProps, new Rect2(166f, yBot - 70f, 54f, 46f), new Rect2(8f, 329f, 94f, 86f), new Color(0.92f, 0.90f, 0.88f, 0.92f));
                    DrawTextureRectRegion(_tex.JungleProps, new Rect2(442f, yBot - 62f, 12f, 38f), new Rect2(165f, 325f, 17f, 59f));
                    DrawCircle(new Vector2(448f, yBot - 52f), 16f, new Color(1.0f, 0.78f, 0.28f, 0.16f));
                }
                DrawGatePlaque(s.Theme, new Vector2(320f, yBot - 82f), $"CHẶNG 1 · {s.DisplayTitle.ToUpperInvariant()}");
                return;
            }

            if (s.Theme == SectorTheme.Temple && _tex.TempleSheet is not null)
            {
                // Temple Grand Portal Archway resting on Gate E (yBot - 18)
                DrawTextureRectRegion(_tex.TempleSheet, new Rect2(320f - 42f, yBot - 114f, 84f, 96f), new Rect2(0f, 120f, 108f, 136f), new Color(0.95f, 0.90f, 0.82f, 0.95f));
                DrawCircle(new Vector2(268f, yBot - 44f), 14f, new Color(1.0f, 0.68f, 0.22f, 0.24f));
                DrawCircle(new Vector2(372f, yBot - 44f), 14f, new Color(1.0f, 0.68f, 0.22f, 0.24f));
                if (_tex.JungleProps is not null)
                {
                    DrawTextureRectRegion(_tex.JungleProps, new Rect2(262f, yBot - 56f, 11f, 38f), new Rect2(165f, 325f, 17f, 59f));
                    DrawTextureRectRegion(_tex.JungleProps, new Rect2(367f, yBot - 56f, 11f, 38f), new Rect2(165f, 325f, 17f, 59f));
                }
                DrawGatePlaque(s.Theme, new Vector2(320f, yBot - 124f), "CHẶNG 3 · ĐỀN CỔ — ĐỈNH TRANH BẢO VẬT");
            }
            else
            {
                if (_tex.CastleGrey is not null)
                    DrawTextureRectRegion(_tex.CastleGrey, new Rect2(320f - 32f, yBot - 88f, 64f, 70f), new Rect2(292f, 380f, 62f, 74f), new Color(0.85f, 0.88f, 0.95f, 0.88f));
                if (_tex.JungleProps is not null)
                {
                    DrawTextureRectRegion(_tex.JungleProps, new Rect2(270f, yBot - 54f, 11f, 36f), new Rect2(165f, 325f, 17f, 59f));
                    DrawTextureRectRegion(_tex.JungleProps, new Rect2(359f, yBot - 54f, 11f, 36f), new Rect2(165f, 325f, 17f, 59f));
                    DrawCircle(new Vector2(275f, yBot - 44f), 14f, new Color(0.98f, 0.82f, 0.35f, 0.18f));
                    DrawCircle(new Vector2(364f, yBot - 44f), 14f, new Color(0.98f, 0.82f, 0.35f, 0.18f));
                }
                DrawGatePlaque(s.Theme, new Vector2(320f, yBot - 98f), $"CHẶNG {s.SectorIndex + 1} · {s.DisplayTitle.ToUpperInvariant()}");
            }
        }

        private void DrawGatePlaque(SectorTheme theme, Vector2 centerPos, string title)
        {
            if (ThemeDB.FallbackFont is null) return;
            Color borderCol = theme switch
            {
                SectorTheme.Forest => new Color("99e550"),
                SectorTheme.Mountain => new Color("639bff"),
                _ => new Color("ffd166"),
            };
            Rect2 plaque = new(centerPos.X - 118f, centerPos.Y - 9f, 236f, 16f);
            DrawRect(plaque, new Color(0.04f, 0.06f, 0.10f, 0.78f), true);
            DrawRect(plaque, borderCol with { A = 0.75f }, false, 1.0f);
            DrawString(ThemeDB.FallbackFont, new Vector2(plaque.Position.X, plaque.Position.Y + 11f), title, HorizontalAlignment.Center, plaque.Size.X, 8, borderCol);
        }

        private void DrawDesignIntentBackdropCues(float ts)
        {
            foreach (var s in _level.Sectors)
            {
                float yMin = s.TopTileY;
                float yMax = s.TopTileY + s.HeightTiles;

                if (s.ModuleId.Equals("Forest0", StringComparison.OrdinalIgnoreCase))
                {
                    PlatformData? c1e = null, c1s = null, c1r = null, b1Item = null;
                    foreach (var p in _level.Platforms)
                    {
                        if (p.Y < yMin || p.Y >= yMax) continue;
                        if (p.Tag == "C1_E") c1e = p;
                        else if (p.Tag == "C1_S") c1s = p;
                        else if (p.Tag == "C1_R") c1r = p;
                        else if (p.Tag == "B1_ITEM") b1Item = p;
                    }
                    if (c1e is not null && c1s is not null && c1r is not null && b1Item is not null)
                    {
                        var pE = new Vector2((c1e.X + 2.5f) * ts, c1e.Y * ts);
                        var pS = new Vector2((c1s.X + c1s.W * 0.65f) * ts, c1s.Y * ts);
                        var pR = new Vector2((c1r.X + c1r.W * 0.45f) * ts, c1r.Y * ts);
                        DrawLine(pE, pS, new Color(0.08f, 0.14f, 0.10f, 0.55f), 20f);
                        DrawLine(pS, pR, new Color(0.08f, 0.14f, 0.10f, 0.50f), 16f);

                        var iCenter = new Vector2((b1Item.X + b1Item.W * 0.5f) * ts, (b1Item.Y - 1.5f) * ts);
                        DrawCircle(iCenter, 44f, new Color(0.82f, 0.94f, 0.52f, 0.10f));
                        DrawCircle(iCenter, 24f, new Color(0.95f, 0.96f, 0.62f, 0.14f));
                    }
                }
            }
        }

        private void DrawMountainBounceFace(float ts)
        {
            foreach (var s in _level.Sectors)
            {
                float yMin = s.TopTileY;
                float yMax = yMin + s.HeightTiles;
                if (s.ModuleId.Equals("Mountain0", StringComparison.OrdinalIgnoreCase))
                {
                    PlatformData? c1a = null, c1r = null;
                    foreach (var p in _level.Platforms)
                    {
                        if (p.Y < yMin || p.Y >= yMax) continue;
                        if (p.Tag == "C1_A") c1a = p;
                        else if (p.Tag == "C1_R") c1r = p;
                    }
                    if (c1a is not null && c1r is not null)
                    {
                        float topY = c1r.Y * ts + 6f;
                        float botY = c1a.Y * ts - 8f;
                        if (botY > topY + 12f)
                        {
                            float face = 2f * ts;
                            DrawRect(new Rect2(face - 7f, topY, 7f, botY - topY), new Color("405463"));
                            DrawRect(new Rect2(face - 3f, topY, 3f, botY - topY), new Color("d8edf2"));
                            for (float y = topY + 7f; y < botY - 3f; y += 14f)
                                DrawLine(new Vector2(face - 8f, y + 3f), new Vector2(face - 2f, y), new Color("a9c7d2"), 2f);
                        }
                    }
                }
            }
        }

        private void DrawPlatformDecorProps(Rect2 rect, bool isWallOrCeil, bool isRest, SurfaceKind surface, string? tag, SectorTheme theme)
        {
            if (isWallOrCeil)
            {
                if (theme == SectorTheme.Temple && _tex.TempleSheet is not null && (tag is "W_L" or "W_R" or "W_MID" or "W_MID2"))
                    DrawTextureRectRegion(_tex.TempleSheet, new Rect2(rect.Position.X - 4f, rect.Position.Y + 12f, 24f, 40f), new Rect2(401f, 148f, 47f, 76f), new Color(0.88f, 0.92f, 0.82f, 0.85f));
                return;
            }

            if (theme == SectorTheme.Forest)
            {
                if (isRest && _tex.JungleBridge is not null)
                    DrawTextureRectRegion(_tex.JungleBridge, new Rect2(rect.Position.X + 4f, rect.Position.Y - 22f, rect.Size.X - 8f, 26f), new Rect2(2f, 24f, 183f, 49f), new Color(0.95f, 0.92f, 0.86f, 0.85f));
                else if (_tex.JungleProps is not null && rect.Size.X >= 100f && tag != "E")
                    DrawTextureRectRegion(_tex.JungleProps, new Rect2(rect.Position.X + 6f, rect.Position.Y - 16f, 22f, 18f), new Rect2(66f, 68f, 58f, 52f), new Color(0.85f, 0.92f, 0.82f, 0.72f));
            }
            else if (theme == SectorTheme.Mountain)
            {
                if (surface == SurfaceKind.Slick && _tex.CaveCrystals is not null)
                {
                    if (rect.Size.X < 76f)
                    {
                        DrawTextureRectRegion(_tex.CaveCrystals, new Rect2(rect.Position.X + 2f, rect.Position.Y - 12f, 14f, 14f), new Rect2(0f, 0f, 82f, 64f), new Color(0.90f, 0.98f, 1.0f, 0.82f));
                        DrawTextureRectRegion(_tex.CaveCrystals, new Rect2(rect.End.X - 16f, rect.Position.Y - 12f, 14f, 14f), new Rect2(106f, 0f, 64f, 64f), new Color(0.90f, 0.98f, 1.0f, 0.82f));
                    }
                    else
                    {
                        DrawTextureRectRegion(_tex.CaveCrystals, new Rect2(rect.Position.X + 4f, rect.Position.Y - 18f, 22f, 20f), new Rect2(0f, 0f, 82f, 64f), new Color(0.90f, 0.98f, 1.0f, 0.82f));
                        DrawTextureRectRegion(_tex.CaveCrystals, new Rect2(rect.End.X - 24f, rect.Position.Y - 16f, 20f, 18f), new Rect2(106f, 0f, 64f, 64f), new Color(0.90f, 0.98f, 1.0f, 0.82f));
                    }
                }
                else if (isRest && _tex.JungleProps is not null)
                {
                    DrawTextureRectRegion(_tex.JungleProps, new Rect2(rect.Position.X + 8f, rect.Position.Y - 16f, 24f, 18f), new Rect2(196f, 372f, 58f, 43f), new Color(0.88f, 0.95f, 1.0f, 0.78f));
                }
            }
            else if (theme == SectorTheme.Temple && (tag == "G" || isRest) && _tex.JungleProps is not null)
            {
                DrawTextureRectRegion(_tex.JungleProps, new Rect2(rect.Position.X + 2f, rect.Position.Y - 26f, 9f, 26f), new Rect2(165f, 325f, 17f, 59f), new Color(1f, 0.92f, 0.72f, 0.85f));
                DrawTextureRectRegion(_tex.JungleProps, new Rect2(rect.End.X - 11f, rect.Position.Y - 26f, 9f, 26f), new Rect2(165f, 325f, 17f, 59f), new Color(1f, 0.92f, 0.72f, 0.85f));
                DrawCircle(new Vector2(rect.Position.X + 6f, rect.Position.Y - 20f), 11f, new Color(1.0f, 0.78f, 0.25f, 0.16f));
                DrawCircle(new Vector2(rect.End.X - 6f, rect.Position.Y - 20f), 11f, new Color(1.0f, 0.78f, 0.25f, 0.16f));
            }
        }

        private void DrawOppPlatform(Rect2 rect, SectorTheme theme, SurfaceKind surface, bool isRecoveryF, string? tag)
        {
            if (_tex.PlatformKits is not null)
            {
                int rowIdx = surface == SurfaceKind.Slick && tag != "G"
                    ? 3
                    : theme switch
                    {
                        SectorTheme.Forest => 0,
                        SectorTheme.Mountain => 1,
                        _ => 2,
                    };
                float srcY = rowIdx * 38.0f;
                float srcH = rowIdx == 2 ? 24.0f : (rowIdx == 0 ? 38.0f : 36.0f);
                float visualH = rowIdx == 2 ? Mathf.Max(rect.Size.Y + 2f, 18f) : Mathf.Max(rect.Size.Y + 7f, 23f);

                DrawRect(new Rect2(rect.Position.X + 3f, rect.Position.Y + 4f, rect.Size.X - 6f, visualH - 2f), new Color(0f, 0f, 0f, 0.30f), true);

                float capW = Mathf.Min(20f, rect.Size.X * 0.32f);
                float midStart = rect.Position.X + capW;
                float midEnd = rect.End.X - capW;

                DrawTextureRectRegion(_tex.PlatformKits, new Rect2(rect.Position.X, rect.Position.Y - 1f, capW, visualH), new Rect2(0f, srcY, 32f, srcH));

                const float tileW = 24f;
                float curX = midStart;
                while (curX < midEnd - 0.5f)
                {
                    float segW = Mathf.Min(tileW, midEnd - curX);
                    float srcSegW = 32f * (segW / tileW);
                    DrawTextureRectRegion(_tex.PlatformKits, new Rect2(curX, rect.Position.Y - 1f, segW, visualH), new Rect2(32f, srcY, srcSegW, srcH));
                    curX += segW;
                }

                DrawTextureRectRegion(_tex.PlatformKits, new Rect2(midEnd, rect.Position.Y - 1f, capW, visualH), new Rect2(64f, srcY, 32f, srcH));
            }
            else
            {
                DrawRect(rect, new Color("4a5568"), true);
            }

            if (surface == SurfaceKind.Slick && tag != "G")
            {
                DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("e0fbfc"), 2.0f);
            }
            else if (tag == "C1_H")
            {
                DrawLine(rect.Position, new Vector2(rect.Position.X, rect.End.Y), new Color("ffd166"), 2.2f);
                DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("e9c46a"), 1.6f);
            }
            else if (tag == "P1_AMBUSH")
            {
                // Forked amber wood at the outer tip of J; keep the landing surface visible.
                var root = new Vector2(rect.End.X - 20f, rect.Position.Y + 7f);
                var joint = root + new Vector2(9f, -5f);
                var tip = root + new Vector2(18f, -11f);
                DrawLine(root, tip, new Color("5b351f"), 5f);
                DrawLine(root, tip, new Color("efaa52"), 2f);
                DrawLine(joint, joint + new Vector2(2f, -8f), new Color("e9bd79"), 3f);
            }
            else if (tag == "P2_AMBUSH")
            {
                DrawRect(new Rect2(rect.End.X - 6f, rect.Position.Y - 2f, 6f, 3f), new Color("ff9f1c"), true);
            }
            else if (tag == "G")
            {
                DrawRect(rect, new Color("ffd166") with { A = 0.22f }, true);
                DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("ffd166"), 2.4f);
                DrawRect(new Rect2(rect.Position.X, rect.End.Y - 3f, rect.Size.X, 3f), new Color("f4a261"), true);
            }
            else if (tag == "G_HIGH_L" || tag == "G_HIGH_R")
            {
                DrawLine(rect.Position + new Vector2(2f, 0f), new Vector2(rect.End.X - 2f, rect.Position.Y), new Color("f4a261"), 1.8f);
                float tipX = tag == "G_HIGH_L" ? rect.End.X - 5f : rect.Position.X + 3f;
                DrawRect(new Rect2(tipX, rect.Position.Y + 2f, 2f, 4f), new Color("ffd166"), true);
            }
            else if (isRecoveryF)
            {
                DrawLine(rect.Position + new Vector2(4f, 0f), new Vector2(rect.End.X - 4f, rect.Position.Y), new Color(0.55f, 0.95f, 0.68f, 0.70f), 1.4f);
            }
        }

        private void DrawOppBounceWall(Rect2 rect, SectorTheme theme, string? tag)
        {
            if (_tex.WallKits is not null)
            {
                int colIdx = theme switch
                {
                    SectorTheme.Forest => 0,
                    SectorTheme.Mountain => 1,
                    _ => 2,
                };
                float srcX = colIdx * 32.0f;

                if (rect.Size.X > rect.Size.Y * 1.5f)
                {
                    const float segW = 32f;
                    for (float x = rect.Position.X; x < rect.End.X - 0.5f; x += segW)
                    {
                        float w = Mathf.Min(segW, rect.End.X - x);
                        DrawTextureRectRegion(_tex.WallKits, new Rect2(x, rect.Position.Y, w, rect.Size.Y), new Rect2(srcX, 0f, 32f * (w / segW), Mathf.Min(64f, rect.Size.Y * 2f)));
                    }
                }
                else
                {
                    const float segH = 48f;
                    for (float y = rect.Position.Y; y < rect.End.Y - 0.5f; y += segH)
                    {
                        float h = Mathf.Min(segH, rect.End.Y - y);
                        DrawTextureRectRegion(_tex.WallKits, new Rect2(rect.Position.X, y, rect.Size.X, h), new Rect2(srcX, 0f, 32f, 64f * (h / segH)));
                    }
                }
            }
            else
            {
                DrawRect(rect, new Color("3a4252"), true);
            }

            Color edgeCol = theme switch
            {
                SectorTheme.Forest => new Color(0.88f, 0.66f, 0.42f, 0.65f),
                SectorTheme.Mountain => new Color(0.42f, 0.65f, 1.0f, 0.72f),
                _ => new Color(0.98f, 0.76f, 0.35f, 0.78f),
            };
            if (!string.IsNullOrEmpty(tag))
                DrawRect(rect, edgeCol, false, 1.4f);
        }

        private void DrawOuterWallSeamKeystones(SectorTheme theme, float seamY)
        {
            Color stoneFill = theme == SectorTheme.Temple ? new Color("8f563b") : new Color("4a5568");
            Color stoneTrim = theme == SectorTheme.Temple ? new Color("ffd166") : new Color("8ecae6");

            var leftCap = new Rect2(0f, seamY - 14f, 38f, 24f);
            var rightCap = new Rect2(_level.WidthPx - 38f, seamY - 14f, 38f, 24f);
            DrawRect(leftCap, stoneFill, true);
            DrawRect(leftCap, stoneTrim, false, 1.5f);
            DrawRect(rightCap, stoneFill, true);
            DrawRect(rightCap, stoneTrim, false, 1.5f);
        }

        private SectorTheme ThemeAtTileY(float tileY)
        {
            foreach (var s in _level.Sectors)
                if (tileY >= s.TopTileY && tileY < s.TopTileY + s.HeightTiles)
                    return s.Theme;
            return SectorTheme.Mountain;
        }
    }

    public partial class TrapLayer : Node2D
    {
        private readonly LevelData _level;
        private readonly Texture2D? _platformKits;
        private readonly float _triggerDelay;
        private TrapSnapshot[] _traps = Array.Empty<TrapSnapshot>();
        private float _clock;

        public TrapLayer(LevelData level, Texture2D? platformKits, float triggerDelay)
        {
            _level = level;
            _platformKits = platformKits;
            _triggerDelay = MathF.Max(0.1f, triggerDelay);
            TextureFilter = TextureFilterEnum.Nearest;
        }

        public void Apply(TrapSnapshot[] traps, float dt)
        {
            _traps = traps;
            _clock += dt;
            QueueRedraw();
        }

        private void DrawOppSlab(Rect2 targetRect, Color modulate)
        {
            if (_platformKits is not null)
            {
                float halfW = targetRect.Size.X * 0.5f;
                var dstL = new Rect2(targetRect.Position.X, targetRect.Position.Y, halfW, targetRect.Size.Y + 4f);
                var dstR = new Rect2(targetRect.Position.X + halfW, targetRect.Position.Y, halfW, targetRect.Size.Y + 4f);
                DrawTextureRectRegion(_platformKits, dstL, new Rect2(0f, 152f, 32f, 24f), modulate);
                DrawTextureRectRegion(_platformKits, dstR, new Rect2(64f, 152f, 32f, 24f), modulate);
            }
            else
            {
                DrawRect(targetRect, new Color("7a3628") * modulate, true);
                DrawRect(targetRect, new Color("ff9f1c") * modulate, false, 1.5f);
            }
        }

        public override void _Draw()
        {
            float ts = _level.TileSize;
            foreach (var tr in _traps)
            {
                if (tr.BlockIndex < 0 || tr.BlockIndex >= _level.Platforms.Count) continue;
                var p = _level.Platforms[tr.BlockIndex];
                var rect = new Rect2(p.X * ts, p.Y * ts, p.W * ts, p.H * ts);

                switch (tr.State)
                {
                    case TrapState.Ready:
                        DrawOppSlab(rect, Colors.White);
                        DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("ff9f1c"), 1.6f);
                        break;

                    case TrapState.Triggered:
                        float progress = 1f - Mathf.Clamp(tr.Timer / _triggerDelay, 0f, 1f);
                        float shakeX = Mathf.Sin(_clock * 52f) * (1.2f + progress * 2.4f);
                        float shakeY = Mathf.Cos(_clock * 44f) * (0.6f + progress * 1.1f);
                        var shRect = new Rect2(rect.Position + new Vector2(shakeX, shakeY), rect.Size);
                        Color flashMod = Colors.White.Lerp(new Color("ff595e"), 0.35f + 0.45f * Mathf.Abs(Mathf.Sin(_clock * 20f)));
                        DrawOppSlab(shRect, flashMod);
                        DrawRect(new Rect2(shRect.Position.X, shRect.Position.Y - 3f, shRect.Size.X * (1f - progress), 2f), new Color("ffd166"), true);
                        break;

                    case TrapState.Collapsed:
                        DrawOppSlab(rect, new Color(1f, 0.7f, 0.6f, 0.18f));
                        DrawRect(rect, new Color(0.95f, 0.60f, 0.45f, 0.35f), false, 1.0f);
                        break;

                    case TrapState.Restoring:
                        float pulse = 0.45f + 0.45f * Mathf.Abs(Mathf.Sin(_clock * 24f));
                        DrawOppSlab(rect, new Color(1.0f, 0.92f, 0.55f, pulse));
                        DrawRect(rect, new Color(0.98f, 0.92f, 0.42f, pulse), false, 1.6f);
                        break;
                }
            }
        }
    }

    public partial class ItemLayer : Node2D
    {
        private readonly Texture2D? _nullifier, _recovery, _lockLeft, _lockRight;
        private ItemSnapshot[] _items = Array.Empty<ItemSnapshot>();
        private float _clock;

        public ItemLayer(Texture2D? n, Texture2D? r, Texture2D? ll, Texture2D? lr)
        {
            _nullifier = n;
            _recovery = r;
            _lockLeft = ll;
            _lockRight = lr;
            TextureFilter = TextureFilterEnum.Nearest;
        }

        public void Apply(ItemSnapshot[] items, float dt)
        {
            _items = items;
            _clock += dt;
            QueueRedraw();
        }

        public override void _Draw()
        {
            float bob = Mathf.Sin(_clock * 3.8f) * 2f;
            foreach (var it in _items)
            {
                var pos = new Vector2(it.X, it.Y + bob);
                Color halo = it.Type switch
                {
                    ItemEffectType.KineticNullifier => new Color(0.37f, 0.80f, 0.89f, 0.25f),
                    ItemEffectType.Recovery => new Color(0.50f, 0.93f, 0.60f, 0.25f),
                    _ => new Color(0.95f, 0.35f, 0.45f, 0.25f),
                };
                DrawCircle(pos, 13f, halo);
                Texture2D? tex = it.Type switch
                {
                    ItemEffectType.KineticNullifier => _nullifier,
                    ItemEffectType.Recovery => _recovery,
                    _ => _lockLeft ?? _lockRight,
                };
                if (tex is not null) DrawTextureRect(tex, new Rect2(pos - new Vector2(11f, 11f), new Vector2(22f, 22f)), false);
                else DrawCircle(pos, 8f, halo with { A = 1f });
            }
        }
    }

    public partial class GoalLayer : Node2D
    {
        private readonly Rect2 _rect;
        private readonly bool _versus;
        private readonly Texture2D? _elixir;
        private float _clock;
        private float _openAnim;
        private bool _won;
        private bool _sequenceDriven;
        private bool _hideElixirInChest;
        private Vector2? _elixirWorldOverride;
        private Color _stateColor = new("ffd166");
        private bool _contested;

        public Vector2 ChestAnchorWorld => new(_rect.Position.X + _rect.Size.X * 0.5f, _rect.End.Y - 2f);
        public Vector2 CenterWorld => _rect.GetCenter();

        public GoalLayer(LevelData level, bool versus, Texture2D? elixir)
        {
            float ts = level.TileSize;
            _rect = new Rect2(level.Goal.X * ts, level.Goal.Y * ts, level.Goal.W * ts, level.Goal.H * ts);
            _versus = versus;
            _elixir = elixir;
            TextureFilter = TextureFilterEnum.Nearest;
        }

        public void Apply(MatchSnapshot s, float dt)
        {
            _clock += dt;
            _contested = s.Contested;
            _won = s.Outcome == OutcomeKind.Win;
            if (!_won)
            {
                _sequenceDriven = false;
                _hideElixirInChest = false;
                _elixirWorldOverride = null;
                _openAnim = 0f;
            }

            if (_won && s.Winner >= 0)
                _stateColor = PlayerView.Palette[s.Winner % PlayerView.Palette.Length];
            else if (!s.Contested && s.GoalHolder >= 0)
                _stateColor = PlayerView.Palette[s.GoalHolder % PlayerView.Palette.Length];
            else if (s.Contested)
                _stateColor = new Color("ff595e");
            else
                _stateColor = new Color("ffd166");
            QueueRedraw();
        }

        public void SetVictorySequence(float openProgress, Vector2? elixirWorldOverride, bool hideElixirInChest)
        {
            _sequenceDriven = true;
            _won = true;
            _openAnim = Mathf.Clamp(openProgress, 0f, 1f);
            _elixirWorldOverride = elixirWorldOverride;
            _hideElixirInChest = hideElixirInChest;
            QueueRedraw();
        }

        public override void _Process(double delta)
        {
            if (_won && !_sequenceDriven && _openAnim < 1f)
            {
                _openAnim = Mathf.Min(1f, _openAnim + (float)delta * 1.8f);
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_clock * (_contested ? 10f : 3.5f));
            DrawRect(_rect, _stateColor with { A = _versus ? (0.14f + 0.12f * pulse) : 0.12f }, true);
            DrawRect(_rect, _stateColor with { A = 0.85f }, false, 1.5f);

            // Pixel-art Treasure Chest centered on pedestal G (keeps Elixir inside until OutcomeKind.Win).
            float cx = _rect.Position.X + _rect.Size.X * 0.5f;
            float baseBottom = _rect.End.Y - 2f;
            float chestW = 24f;
            float bodyH = 11f;
            float lidH = 7f;
            float chestLeft = cx - chestW * 0.5f;
            float rattle = _contested ? Mathf.Sin(_clock * 28f) * 0.8f : 0f;

            var outline = new Color("1b1410");
            var woodDark = new Color("5c341d");
            var woodMid = new Color("8b512e");
            var gold = new Color("ffd166");
            var goldDark = new Color("b88628");
            var interior = new Color("1c120d");

            // Chest base
            var bodyRect = new Rect2(chestLeft + rattle, baseBottom - bodyH, chestW, bodyH);
            DrawRect(new Rect2(bodyRect.Position - Vector2.One, bodyRect.Size + new Vector2(2f, 2f)), outline, true);
            DrawRect(bodyRect, woodMid, true);
            DrawRect(new Rect2(bodyRect.Position.X, bodyRect.End.Y - 3f, chestW, 3f), woodDark, true);
            // Gold trim bands
            DrawRect(new Rect2(bodyRect.Position.X + 2f, bodyRect.Position.Y, 2f, bodyH), goldDark, true);
            DrawRect(new Rect2(bodyRect.End.X - 4f, bodyRect.Position.Y, 2f, bodyH), goldDark, true);
            DrawRect(new Rect2(bodyRect.Position.X, bodyRect.Position.Y, chestW, 2f), gold, true);

            // Interior opening & emerging Elixir on Win
            if (_openAnim > 0.02f)
            {
                float openEase = 1f - Mathf.Pow(1f - _openAnim, 3f);
                DrawRect(new Rect2(bodyRect.Position.X + 2f, bodyRect.Position.Y - 2f, chestW - 4f, 4f), interior, true);
                DrawCircle(new Vector2(cx, bodyRect.Position.Y - 8f * openEase), 14f * openEase,
                    new Color(0.35f, 0.96f, 0.72f, 0.28f * openEase));

                if (!_hideElixirInChest)
                {
                    float lift = openEase * 17f + (_openAnim >= 0.99f ? Mathf.Sin(_clock * 3.5f) * 1.5f : 0f);
                    var elixirCenter = _elixirWorldOverride is Vector2 worldPos
                        ? ToLocal(worldPos)
                        : new Vector2(cx, bodyRect.Position.Y - lift);
                    if (_elixirWorldOverride is not null)
                        DrawCircle(elixirCenter, 13f, new Color(0.35f, 0.96f, 0.72f, 0.34f));
                    if (_elixir is not null)
                    {
                        DrawTextureRect(_elixir, new Rect2(elixirCenter - new Vector2(10f, 10f), new Vector2(20f, 20f)), false);
                    }
                    else
                    {
                        DrawRect(new Rect2(elixirCenter - new Vector2(4f, 6f), new Vector2(8f, 12f)), new Color(0.3f, 0.95f, 0.55f), true);
                    }
                }
            }

            // Chest lid (hinges upward as _openAnim -> 1)
            float lidLift = _openAnim * 9f;
            float lidHeightScale = Mathf.Lerp(1f, 0.55f, _openAnim);
            float curLidH = lidH * lidHeightScale;
            var lidRect = new Rect2(chestLeft + rattle, baseBottom - bodyH - curLidH - lidLift, chestW, curLidH);
            DrawRect(new Rect2(lidRect.Position - Vector2.One, lidRect.Size + new Vector2(2f, 2f)), outline, true);
            DrawRect(lidRect, woodMid, true);
            DrawRect(new Rect2(lidRect.Position.X, lidRect.Position.Y, chestW, Mathf.Max(1.5f, curLidH * 0.3f)), woodDark, true);
            DrawRect(new Rect2(lidRect.Position.X + 2f, lidRect.Position.Y, 2f, curLidH), gold, true);
            DrawRect(new Rect2(lidRect.End.X - 4f, lidRect.Position.Y, 2f, curLidH), gold, true);

            // Center clasp lock
            float lockY = _openAnim > 0.1f ? lidRect.End.Y - 2f : bodyRect.Position.Y - 2f;
            DrawRect(new Rect2(cx + rattle - 2.5f, lockY, 5f, 5f), gold, true);
            DrawRect(new Rect2(cx + rattle - 1f, lockY + 1.5f, 2f, 2f), outline, true);

            if (_versus && ThemeDB.FallbackFont is not null)
                DrawString(ThemeDB.FallbackFont, new Vector2(_rect.Position.X, _rect.Position.Y - 5f),
                    "VÙNG ĐÍCH", HorizontalAlignment.Center, _rect.Size.X, 8, new Color("ffd166"));
        }
    }
}
