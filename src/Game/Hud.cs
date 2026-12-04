using System;
using System.Collections.Generic;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Compact GDD v1.0.1 §1.6.3 HUD &amp; overlays:
/// - Strict 40 px top strip (y = 4..40) that never hides character feet, ledges, or GoalZone
/// - P1..P4 cards with 3-heart lives (no HP bar), AI/BOT badge, Goal 10s countdown, Ghost state,
///   cyclic charge mini-bar, and Kinetic Nullifier / Direction Lock L-R icons
/// - Centered GoalZone held/contested banner, auto-fading toasts (max 2), Spectator bar,
///   Brightness/Fade layers, and Retry/Menu result overlay.
/// </summary>
public partial class Hud : CanvasLayer
{
    private sealed class ToastMessage
    {
        public string Text = "";
        public Color Color = Colors.White;
        public float Left;
    }

    public event Action? RetryRequested;
    public event Action? MenuRequested;

    private IReadOnlyList<PlayerSlot> _roster = Array.Empty<PlayerSlot>();
    private int _local = -1;
    private int _maxHp = 3;
    private float _hold = 10f;
    private bool _versus;
    private MapCombination _combo;
    private MatchSnapshot? _snap;

    private Texture2D? _iconNullifier, _iconLockLeft, _iconLockRight;
    private TopCanvas _canvas = null!;
    private Control _resultOverlay = null!;
    private Label _resultTitle = null!, _resultDetail = null!;
    private ColorRect _resultAccent = null!, _brightnessRect = null!, _fadeRect = null!;
    private float _fadeAlpha = 1f;
    private float _clock;
    private readonly List<ToastMessage> _toasts = new();

    public void Setup(
        IReadOnlyList<PlayerSlot> roster,
        int localIndex,
        Tuning tuning,
        bool versus,
        MapCombination combo,
        float brightness = 1f,
        bool canRetry = true)
    {
        _roster = roster;
        _local = localIndex;
        _maxHp = tuning.MaxHp;
        _hold = tuning.GoalHoldTime;
        _versus = versus;
        _combo = combo;
        _initialBrightness = brightness;
        _canRetry = canRetry;
    }

    private float _initialBrightness = 1f;
    private bool _canRetry = true;

    public override void _Ready()
    {
        Layer = 5;
        _iconNullifier = LoadTex("res://assets/sprites/icons/icon_kinetic_nullifier.png");
        _iconLockLeft = LoadTex("res://assets/sprites/icons/icon_direction_lock_left.png");
        _iconLockRight = LoadTex("res://assets/sprites/icons/icon_direction_lock_right.png");

        _canvas = new TopCanvas(this) { Size = new Vector2(640f, 360f), MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_canvas);

        BuildResultOverlay();

        _brightnessRect = new ColorRect { Size = new Vector2(640f, 360f), MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_brightnessRect);
        ApplyBrightness(_initialBrightness);

        _fadeRect = new ColorRect { Size = new Vector2(640f, 360f), Color = new Color(0.03f, 0.05f, 0.09f, _fadeAlpha), MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_fadeRect);
    }

    private static Texture2D? LoadTex(string path) => ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    public void ApplyBrightness(float brightness)
    {
        if (_brightnessRect is null) return;
        _brightnessRect.Color = brightness < 1f
            ? new Color(0f, 0f, 0f, Mathf.Clamp((1f - brightness) * 0.85f, 0f, 0.45f))
            : new Color(1f, 1f, 1f, Mathf.Clamp((brightness - 1f) * 0.35f, 0f, 0.15f));
    }

    public void Apply(MatchSnapshot snap, float dt)
    {
        _snap = snap;
        _clock += dt;
        if (_fadeAlpha > 0f && _fadeRect is not null)
        {
            _fadeAlpha = Mathf.Max(0f, _fadeAlpha - dt * 4f);
            _fadeRect.Color = new Color(0.03f, 0.05f, 0.09f, _fadeAlpha);
        }

        for (int i = _toasts.Count - 1; i >= 0; i--)
        {
            _toasts[i].Left -= dt;
            if (_toasts[i].Left <= 0f) _toasts.RemoveAt(i);
        }

        _canvas?.QueueRedraw();
    }

    public void PushToast(string text, Color color, float duration = 2.6f)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        _toasts.Insert(0, new ToastMessage { Text = text, Color = color, Left = duration });
        while (_toasts.Count > 2) _toasts.RemoveAt(_toasts.Count - 1);
        _canvas?.QueueRedraw();
    }

    public void ShowResult(string title, string detail, Color titleColor)
    {
        if (_resultOverlay is null) return;
        _resultTitle.Text = title;
        _resultTitle.Modulate = titleColor;
        _resultAccent.Color = titleColor;
        _resultDetail.Text = detail;
        _resultOverlay.Visible = true;
    }

    private void BuildResultOverlay()
    {
        _resultOverlay = new Control { Size = new Vector2(640f, 360f), Visible = false };
        AddChild(_resultOverlay);
        _resultOverlay.AddChild(new ColorRect { Size = new Vector2(640f, 360f), Color = new Color(0.03f, 0.05f, 0.09f, 0.84f) });
        _resultOverlay.AddChild(new ColorRect { Position = new Vector2(128f, 62f), Size = new Vector2(384f, 236f), Color = new Color("ffd166") });
        _resultOverlay.AddChild(new ColorRect { Position = new Vector2(130f, 64f), Size = new Vector2(380f, 232f), Color = new Color("121f2f") });
        _resultAccent = new ColorRect { Position = new Vector2(130f, 64f), Size = new Vector2(380f, 5f), Color = new Color("ffd166") };
        _resultOverlay.AddChild(_resultAccent);

        _resultTitle = new Label
        {
            Position = new Vector2(142f, 80f),
            Size = new Vector2(356f, 28f),
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color("ffd166"),
        };
        _resultTitle.AddThemeFontSizeOverride("font_size", 16);
        _resultOverlay.AddChild(_resultTitle);

        _resultDetail = new Label
        {
            Position = new Vector2(146f, 114f),
            Size = new Vector2(348f, 114f),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color("e9ecef"),
        };
        _resultDetail.AddThemeFontSizeOverride("font_size", 9);
        _resultOverlay.AddChild(_resultDetail);

        if (_canRetry)
        {
            var retry = MakeButton(_resultOverlay, "CHƠI LẠI [R]", new Vector2(154f, 240f), new Vector2(158f, 38f), true);
            retry.Pressed += () => RetryRequested?.Invoke();

            var menu = MakeButton(_resultOverlay, "VỀ MENU [ESC]", new Vector2(328f, 240f), new Vector2(158f, 38f), false);
            menu.Pressed += () => MenuRequested?.Invoke();
        }
        else
        {
            var menu = MakeButton(_resultOverlay, "VỀ MENU [ESC]", new Vector2(241f, 240f), new Vector2(158f, 38f), false);
            menu.Pressed += () => MenuRequested?.Invoke();
        }
    }

    private static Button MakeButton(Control parent, string text, Vector2 pos, Vector2 size, bool gold)
    {
        var btn = new Button
        {
            CustomMinimumSize = size,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        parent.AddChild(btn);
        btn.AddThemeFontSizeOverride("font_size", 9);
        Color border = gold ? new Color("ffd166") : new Color("56cfe1");
        var normal = new StyleBoxFlat { BgColor = new Color("162638"), BorderColor = border, BorderWidthLeft = 4, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1 };
        var hover = new StyleBoxFlat { BgColor = new Color("203852"), BorderColor = border.Lightened(0.2f), BorderWidthLeft = 4, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1 };
        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", normal);
        btn.AddThemeStyleboxOverride("focus", hover);
        btn.AddThemeColorOverride("font_color", gold ? new Color("fff3b0") : new Color("e0fbfc"));
        btn.Text = text;
        btn.Position = pos;
        btn.Size = size;
        return btn;
    }

    private partial class TopCanvas : Control
    {
        private readonly Hud _h;
        public TopCanvas(Hud h) => _h = h;

        public override void _Draw()
        {
            var s = _h._snap;
            if (s is null || ThemeDB.FallbackFont is null) return;
            var font = ThemeDB.FallbackFont;

            for (int i = 0; i < _h._roster.Count && i < s.Players.Length; i++)
            {
                var p = s.Players[i];
                var slot = _h._roster[i];
                var col = PlayerView.Palette[i % PlayerView.Palette.Length];
                float x0 = 6f + i * 116f;
                const float y0 = 4f;
                var rect = new Rect2(x0, y0, 112f, 36f);
                bool elim = p.Status == PlayerStatus.Eliminated;

                DrawRect(rect, elim ? new Color(0.05f, 0.06f, 0.09f, 0.72f) : new Color(0.04f, 0.07f, 0.12f, 0.90f), true);
                DrawRect(rect, elim ? new Color("495057") : col, false, 1.2f);
                DrawRect(new Rect2(x0, y0, 3f, 36f), elim ? new Color("495057") : col, true);

                string tag = slot.IsBot ? $"{slot.Name}·AI" : (i == _h._local ? $"{slot.Name}★" : slot.Name);
                DrawString(font, new Vector2(x0 + 6f, y0 + 11f), tag, HorizontalAlignment.Left, -1f, 8, elim ? new Color("adb5bd") : col);

                string lives = elim
                    ? "LOẠI"
                    : new string('♥', p.Lives) + new string('·', Math.Max(0, _h._maxHp - p.Lives));
                Color livesCol = elim ? new Color("e63946") : (p.Lives == 1 ? new Color("ff595e") : new Color("ff8fa3"));
                DrawString(font, new Vector2(x0 + 42f, y0 + 11f), lives, HorizontalAlignment.Left, -1f, 8, livesCol);

                if (p.Status == PlayerStatus.Pending)
                    DrawString(font, new Vector2(x0 + 6f, y0 + 22f), "CHỜ HỒI SINH", HorizontalAlignment.Left, -1f, 7, new Color("ffd166"));
                else if (p.Ghost && !elim)
                    DrawString(font, new Vector2(x0 + 6f, y0 + 22f), "GHOST 1s", HorizontalAlignment.Left, -1f, 7, new Color("e0fbfc"));
                else if (_h._versus)
                {
                    float leftSec = Mathf.Max(0f, _h._hold - p.GoalTime);
                    Color timerCol = p.GoalTime > 0f && !s.Contested ? new Color("ffd166") : new Color("cbd5e1");
                    DrawString(font, new Vector2(x0 + 6f, y0 + 22f), $"Đích: {leftSec:0.0}s", HorizontalAlignment.Left, -1f, 8, timerCol);
                }
                else
                {
                    int alt = Math.Max(0, Mathf.RoundToInt((3808f - p.Y) / 16f));
                    DrawString(font, new Vector2(x0 + 6f, y0 + 22f), $"Độ cao: {alt}m", HorizontalAlignment.Left, -1f, 8, new Color("e2e8f0"));
                }

                DrawRect(new Rect2(x0 + 6f, y0 + 27f, 66f, 5f), new Color(0.12f, 0.15f, 0.20f, 1f), true);
                if (p.ChargeQ > 0f)
                {
                    bool locked = p.DirectionLockLeft > 0f && p.HeldDirection != 0 && p.HeldDirection == p.LockedDirection;
                    bool blocked = p.HeldDirection == 0 || locked;
                    Color fill = blocked ? new Color("6c757d") : (p.ChargeRising ? new Color("ffd166") : new Color("4cc9f0"));
                    DrawRect(new Rect2(x0 + 7f, y0 + 28f, 64f * p.ChargeQ, 3f), fill, true);
                    string mark = blocked ? "✕" : (p.HeldDirection < 0 ? "◄" : "►") + (p.ChargeRising ? "▲" : "▼");
                    DrawString(font, new Vector2(x0 + 75f, y0 + 32f), mark, HorizontalAlignment.Left, -1f, 7, fill);
                }

                if (!elim)
                {
                    if (p.NullifierLeft > 0f)
                    {
                        if (_h._iconNullifier is not null) DrawTextureRect(_h._iconNullifier, new Rect2(x0 + 75f, y0 + 4f, 15f, 15f), false);
                        DrawString(font, new Vector2(x0 + 75f, y0 + 26f), $"{Mathf.CeilToInt(p.NullifierLeft)}s", HorizontalAlignment.Left, -1f, 7, new Color("5fcde4"));
                    }
                    if (p.DirectionLockLeft > 0f)
                    {
                        var ic = p.LockedDirection < 0 ? _h._iconLockLeft : _h._iconLockRight;
                        if (ic is not null) DrawTextureRect(ic, new Rect2(x0 + 93f, y0 + 4f, 15f, 15f), false);
                        DrawString(font, new Vector2(x0 + 93f, y0 + 26f), $"{Mathf.CeilToInt(p.DirectionLockLeft)}s", HorizontalAlignment.Left, -1f, 7, new Color("ff595e"));
                    }
                }
            }

            // Top-right match info strip
            var rightRect = new Rect2(474f, 4f, 160f, 36f);
            DrawRect(rightRect, new Color(0.04f, 0.07f, 0.12f, 0.90f), true);
            DrawRect(rightRect, new Color(0.34f, 0.81f, 0.88f, 0.65f), false, 1f);
            string comboStr = _h._combo == MapCombination.CombinationA ? "A: Rừng→Núi→Đền" : "B: Núi→Rừng→Đền";
            string secStr = s.CurrentSector switch { 2 => "S3·ĐỀN", 1 => "S2", _ => "S1" };
            DrawString(font, new Vector2(480f, 15f), $"{comboStr} [{secStr}]", HorizontalAlignment.Left, -1f, 7, new Color("8ecae6"));
            DrawString(font, new Vector2(480f, 26f), "[R] Chơi lại  ·  [ESC] Menu", HorizontalAlignment.Left, -1f, 7, new Color("ffd166"));
            DrawString(font, new Vector2(480f, 36f), "Giữ Space+A/D (thả A/D: Hủy)", HorizontalAlignment.Left, -1f, 7, new Color("cbd5e1"));

            // GoalZone active / contested banner
            float toastY = 44f;
            if (_h._versus)
            {
                int holder = -1;
                if (!s.Contested)
                {
                    for (int i = 0; i < s.Players.Length; i++)
                        if (s.Players[i].GoalTime > 0f) { holder = i; break; }
                }

                if (s.Contested || holder >= 0)
                {
                    var gz = new Rect2(205f, 44f, 230f, 18f);
                    toastY = 66f;
                    if (s.Contested)
                    {
                        float flash = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(_h._clock * 8f));
                        DrawRect(gz, new Color(0.32f, 0.06f, 0.10f, 0.92f), true);
                        DrawRect(gz, new Color(1f, 0.35f, 0.40f, flash), false, 1.5f);
                        DrawString(font, new Vector2(205f, 56f), "TRANH CHẤP ĐÍCH — TẠM DỪNG!", HorizontalAlignment.Center, 230f, 8, new Color("ffd166"));
                    }
                    else
                    {
                        var hp = s.Players[holder];
                        var hc = PlayerView.Palette[holder % PlayerView.Palette.Length];
                        float rem = Mathf.Max(0f, _h._hold - hp.GoalTime);
                        float prog = Mathf.Clamp(hp.GoalTime / Mathf.Max(0.1f, _h._hold), 0f, 1f);
                        DrawRect(gz, new Color(0.05f, 0.08f, 0.14f, 0.92f), true);
                        DrawRect(new Rect2(gz.Position.X + 2f, gz.End.Y - 4f, (gz.Size.X - 4f) * prog, 2.5f), hc, true);
                        DrawRect(gz, hc, false, 1.2f);
                        DrawString(font, new Vector2(205f, 54f), $"{_h._roster[holder].Name} GIỮ ĐÍCH: {rem:0.0}s", HorizontalAlignment.Center, 230f, 8, hc);
                    }
                }
            }

            // Toasts
            for (int i = 0; i < _h._toasts.Count; i++)
            {
                var t = _h._toasts[i];
                float alpha = Mathf.Clamp(t.Left / 0.45f, 0f, 1f);
                float ty = toastY + i * 18f;
                var tr = new Rect2(180f, ty, 280f, 15f);
                DrawRect(tr, new Color(0.04f, 0.07f, 0.12f, 0.84f * alpha), true);
                DrawRect(new Rect2(tr.Position, new Vector2(3f, tr.Size.Y)), t.Color with { A = alpha }, true);
                DrawString(font, new Vector2(186f, ty + 11f), t.Text, HorizontalAlignment.Center, 268f, 8, t.Color with { A = alpha });
            }

            // Spectator strip
            if (_h._versus && _h._local >= 0 && _h._local < s.Players.Length
                && s.Players[_h._local].Status == PlayerStatus.Eliminated
                && !_h._resultOverlay.Visible)
            {
                var sp = new Rect2(182f, 336f, 276f, 18f);
                DrawRect(sp, new Color(0.05f, 0.07f, 0.12f, 0.88f), true);
                DrawRect(sp, new Color("adb5bd"), false, 1f);
                DrawString(font, new Vector2(182f, 348f), "BẠN ĐÃ KIỆT SỨC — ĐANG QUAN SÁT (SPECTATOR)", HorizontalAlignment.Center, 276f, 8, new Color("e9ecef"));
            }
        }
    }
}
