using System;
using System.Collections.Generic;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Builds rich presentation visuals from canonical <see cref="LevelData"/>:
/// - Theme backdrops + atmospheric silhouettes (Forest trees/vines, Mountain crags, Temple altar/columns)
/// - DB32 8-tile <c>sector_tileset.png</c> platform rendering (Normal, BounceWall, Low-Friction L, Recovery F)
/// - Dynamic <see cref="TrapLayer"/> rendering collapsing platforms (T) from host <see cref="MatchSnapshot.Traps"/>
/// - Dynamic <see cref="ItemLayer"/> rendering collectible items from host <see cref="MatchSnapshot.Items"/>
/// - Dynamic <see cref="GoalLayer"/> rendering GoalZone beacon &amp; Elixir potion.
/// Contains ZERO duplicate physics or StaticBody2D colliders; Core owns collision.
/// </summary>
public static partial class LevelBuilder
{
    public static LevelVisuals Build(Node2D parent, LevelData level, bool versus)
    {
        var texTileset = LoadTex("res://assets/sprites/tilesets/sector_tileset.png");
        var worldCanvas = new WorldLayer(level, texTileset) { ZIndex = -5 };
        parent.AddChild(worldCanvas);

        var trapLayer = new TrapLayer(level, texTileset) { ZIndex = 0 };
        parent.AddChild(trapLayer);

        var itemLayer = new ItemLayer(
            LoadTex("res://assets/sprites/icons/icon_kinetic_nullifier.png"),
            LoadTex("res://assets/sprites/icons/icon_recovery.png"),
            LoadTex("res://assets/sprites/icons/icon_direction_lock_left.png"),
            LoadTex("res://assets/sprites/icons/icon_direction_lock_right.png")) { ZIndex = 3 };
        parent.AddChild(itemLayer);

        var goalLayer = new GoalLayer(level, versus, LoadTex("res://assets/sprites/props/elixir.png")) { ZIndex = 2 };
        parent.AddChild(goalLayer);

        return new LevelVisuals(trapLayer, itemLayer, goalLayer);
    }

    private static Texture2D? LoadTex(string path) => ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    public sealed record LevelVisuals(TrapLayer Traps, ItemLayer Items, GoalLayer Goal);

    private partial class WorldLayer : Node2D
    {
        private readonly LevelData _level;
        private readonly Texture2D? _tileset;

        public WorldLayer(LevelData level, Texture2D? tileset)
        {
            _level = level;
            _tileset = tileset;
        }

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
                    Color bg = s.Theme switch
                    {
                        SectorTheme.Forest => new Color("112318"),
                        SectorTheme.Mountain => new Color("161925"),
                        _ => new Color("1e131a"),
                    };
                    DrawRect(new Rect2(0f, y0, _level.WidthPx, h), bg, true);
                    DrawThemeSilhouettes(s.Theme, y0, h);

                    if (ThemeDB.FallbackFont is not null)
                        DrawString(ThemeDB.FallbackFont, new Vector2(40f, y0 + 20f),
                            $"SECTOR {s.SectorIndex + 1}: {s.DisplayTitle.ToUpperInvariant()}",
                            HorizontalAlignment.Left, -1f, 9, new Color(0.88f, 0.90f, 0.94f, 0.36f));
                }
            }

            // Subtle 640x320 chunk boundary guidelines
            for (float y = 320f; y < _level.HeightPx; y += 320f)
                DrawLine(new Vector2(0f, y), new Vector2(_level.WidthPx, y), new Color(1f, 1f, 1f, 0.05f), 1f);

            foreach (var p in _level.Platforms)
            {
                if (p.Kind.Equals("T", StringComparison.OrdinalIgnoreCase)) continue; // drawn dynamically by TrapLayer

                var rect = new Rect2(p.X * ts, p.Y * ts, p.W * ts, p.H * ts);
                var theme = ThemeAtTileY(p.Y);
                bool isWallOrCeil = p.Kind.Equals("W", StringComparison.OrdinalIgnoreCase)
                                 || p.Kind.Equals("C", StringComparison.OrdinalIgnoreCase);

                if (_tileset is not null)
                {
                    int colBase = theme switch
                    {
                        SectorTheme.Forest => 0,
                        SectorTheme.Mountain => 2,
                        _ => 4,
                    };
                    int col = (!isWallOrCeil && p.Surface == SurfaceKind.Slick) ? 6 : colBase + (isWallOrCeil ? 1 : 0);
                    var src = new Rect2(col * 16f, 0f, 16f, 16f);
                    for (int ty = 0; ty < p.H; ty++)
                    for (int tx = 0; tx < p.W; tx++)
                        DrawTextureRectRegion(_tileset, new Rect2((p.X + tx) * ts, (p.Y + ty) * ts, ts, ts), src);
                }
                else
                {
                    DrawRect(rect, isWallOrCeil ? new Color(0.32f, 0.34f, 0.42f) : new Color(0.50f, 0.50f, 0.52f), true);
                }

                if (isWallOrCeil)
                {
                    Color border = theme switch
                    {
                        SectorTheme.Forest => new Color("d9a066"),
                        SectorTheme.Mountain => new Color("639bff"),
                        _ => new Color("f4a261"),
                    };
                    DrawRect(rect, border with { A = 0.65f }, false, 1f);
                }
                else if (p.Surface == SurfaceKind.Slick)
                {
                    DrawRect(new Rect2(rect.Position.X, rect.Position.Y, rect.Size.X, 3.5f), new Color("72efdd"), true);
                    DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("e0fbfc"), 1.5f);
                    for (float sx = rect.Position.X + 8f; sx < rect.End.X - 8f; sx += 16f)
                        DrawLine(new Vector2(sx, rect.Position.Y + 4f), new Vector2(sx + 5f, rect.Position.Y + 1f), Colors.White, 1f);
                }
                else
                {
                    Color topTrim = p.Kind.Equals("F", StringComparison.OrdinalIgnoreCase)
                        ? new Color("80ed99")
                        : theme switch
                        {
                            SectorTheme.Forest => new Color("99e550"),
                            SectorTheme.Mountain => new Color("cbdbfc"),
                            _ => new Color("fbf236"),
                        };
                    DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), topTrim, 1.8f);
                }
            }
        }

        private SectorTheme ThemeAtTileY(int tileY)
        {
            foreach (var s in _level.Sectors)
                if (tileY >= s.TopTileY && tileY < s.TopTileY + s.HeightTiles) return s.Theme;
            return SectorTheme.Mountain;
        }

        private void DrawThemeSilhouettes(SectorTheme theme, float y0, float h)
        {
            if (theme == SectorTheme.Forest)
            {
                var trunk = new Color(0.10f, 0.20f, 0.13f, 0.58f);
                var vine = new Color(0.16f, 0.34f, 0.20f, 0.42f);
                foreach (float tx in new[] { 78f, 224f, 386f, 526f })
                {
                    DrawRect(new Rect2(tx, y0 + 32f, 28f, h - 64f), trunk, true);
                    DrawRect(new Rect2(tx - 10f, y0 + 32f, 48f, 16f), new Color(0.24f, 0.46f, 0.22f, 0.22f), true);
                }
                foreach (float vx in new[] { 152f, 304f, 462f })
                    DrawLine(new Vector2(vx, y0 + 48f), new Vector2(vx, y0 + h * 0.45f), vine, 2f);
            }
            else if (theme == SectorTheme.Mountain)
            {
                var crag = new Color(0.13f, 0.16f, 0.24f, 0.62f);
                DrawPolygon(
                    new[] { new Vector2(32, y0 + h - 40), new Vector2(160, y0 + h * 0.55f), new Vector2(310, y0 + h * 0.72f), new Vector2(470, y0 + h * 0.38f), new Vector2(608, y0 + h * 0.62f), new Vector2(608, y0 + h - 40) },
                    new[] { crag });
                foreach (float rx in new[] { 116f, 272f, 434f, 548f })
                    DrawLine(new Vector2(rx, y0 + 40f), new Vector2(rx, y0 + h - 48f), new Color(0.45f, 0.56f, 0.72f, 0.16f), 1.5f);
            }
            else
            {
                var colDark = new Color(0.24f, 0.14f, 0.19f, 0.55f);
                var colGold = new Color(0.85f, 0.68f, 0.28f, 0.20f);
                foreach (float px in new[] { 94f, 246f, 366f, 518f })
                {
                    DrawRect(new Rect2(px, y0 + 48f, 28f, h - 80f), colDark, true);
                    DrawLine(new Vector2(px + 6f, y0 + 56f), new Vector2(px + 6f, y0 + h - 48f), colGold, 1f);
                }
                // Summit altar frame behind GoalZone G
                DrawRect(new Rect2(204f, y0 + 72f, 232f, 220f), new Color(0.27f, 0.16f, 0.21f, 0.28f), true);
                DrawRect(new Rect2(204f, y0 + 72f, 232f, 220f), colGold, false, 1.5f);
            }
        }
    }

    public partial class TrapLayer : Node2D
    {
        private readonly LevelData _level;
        private readonly Texture2D? _tileset;
        private TrapSnapshot[] _traps = System.Array.Empty<TrapSnapshot>();
        private float _clock;

        public TrapLayer(LevelData level, Texture2D? tileset)
        {
            _level = level;
            _tileset = tileset;
        }

        public void Apply(TrapSnapshot[] traps, float dt)
        {
            _traps = traps;
            _clock += dt;
            QueueRedraw();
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
                        if (_tileset is not null && _tileset.GetWidth() >= 128)
                            for (int tx = 0; tx < p.W; tx++)
                                DrawTextureRectRegion(_tileset, new Rect2((p.X + tx) * ts, p.Y * ts, ts, ts), new Rect2(112f, 0f, 16f, 16f));
                        else
                            DrawRect(rect, new Color("5a3629"), true);
                        DrawRect(rect, new Color("d9a066"), false, 1.5f);
                        DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("ff9f1c"), 2f);
                        break;

                    case TrapState.Triggered:
                        var shake = new Vector2(Mathf.Sin(_clock * 52f) * 2.2f, Mathf.Cos(_clock * 44f) * 1.1f);
                        var shRect = new Rect2(rect.Position + shake, rect.Size);
                        DrawRect(shRect, new Color("e63946").Lerp(new Color("ffd166"), 0.35f + 0.35f * Mathf.Abs(Mathf.Sin(_clock * 18f))), true);
                        DrawRect(shRect, new Color("ffd166"), false, 1.8f);
                        break;

                    case TrapState.Collapsed:
                        DrawRect(rect, new Color(0.55f, 0.35f, 0.32f, 0.14f), true);
                        DrawRect(rect, new Color(0.85f, 0.55f, 0.45f, 0.32f), false, 1f);
                        break;

                    case TrapState.Restoring:
                        float pulse = 0.45f + 0.45f * Mathf.Abs(Mathf.Sin(_clock * 24f));
                        DrawRect(rect, new Color(0.98f, 0.85f, 0.35f, pulse * 0.45f), true);
                        DrawRect(rect, new Color(0.98f, 0.92f, 0.42f, pulse), false, 1.8f);
                        break;
                }
            }
        }
    }

    public partial class ItemLayer : Node2D
    {
        private readonly Texture2D? _nullifier, _recovery, _lockLeft, _lockRight;
        private ItemSnapshot[] _items = System.Array.Empty<ItemSnapshot>();
        private float _clock;

        public ItemLayer(Texture2D? n, Texture2D? r, Texture2D? ll, Texture2D? lr)
        {
            _nullifier = n;
            _recovery = r;
            _lockLeft = ll;
            _lockRight = lr;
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
        private Color _stateColor = new("ffd166");
        private bool _contested;

        public GoalLayer(LevelData level, bool versus, Texture2D? elixir)
        {
            float ts = level.TileSize;
            _rect = new Rect2(level.Goal.X * ts, level.Goal.Y * ts, level.Goal.W * ts, level.Goal.H * ts);
            _versus = versus;
            _elixir = elixir;
        }

        public void Apply(MatchSnapshot s, float dt)
        {
            _clock += dt;
            _contested = s.Contested;
            _stateColor = s.Contested ? new Color("ff595e") : new Color("ffd166");
            if (!s.Contested)
            {
                for (int i = 0; i < s.Players.Length; i++)
                {
                    if (s.Players[i].GoalTime > 0f)
                    {
                        _stateColor = PlayerView.Palette[i % PlayerView.Palette.Length];
                        break;
                    }
                }
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_clock * (_contested ? 10f : 3.5f));
            DrawRect(_rect, _stateColor with { A = _versus ? (0.14f + 0.12f * pulse) : 0.12f }, true);
            DrawRect(_rect, _stateColor with { A = 0.85f }, false, 1.5f);

            var center = new Vector2(_rect.Position.X + _rect.Size.X * 0.5f, _rect.End.Y - 18f + Mathf.Sin(_clock * 3f) * 2.5f);
            if (_elixir is not null)
            {
                DrawCircle(center, 14f, new Color(0.35f, 0.96f, 0.72f, 0.22f));
                DrawTextureRect(_elixir, new Rect2(center - new Vector2(12f, 12f), new Vector2(24f, 24f)), false);
            }
            else
            {
                DrawRect(new Rect2(center - new Vector2(4, 6), new Vector2(8, 12)), new Color(0.3f, 0.95f, 0.55f), true);
            }

            if (_versus && ThemeDB.FallbackFont is not null)
                DrawString(ThemeDB.FallbackFont, new Vector2(_rect.Position.X, _rect.Position.Y - 5f),
                    "VÙNG ĐÍCH", HorizontalAlignment.Center, _rect.Size.X, 8, new Color("ffd166"));
        }
    }
}
