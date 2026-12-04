using System;
using System.Collections.Generic;
using BounceBash.Core;
using BounceBash.Gameplay;
using BounceBash.Level;
using BounceBash.Player;
using Godot;

namespace BounceBash.UI;

/// <summary>
/// In-game HUD, Micro-Feedback Toasts, Transitions & Match Result Overlay
/// (GDD v1.0.1 Section 1.5.5, 1.6.3, ASS2 Section 5 UI-01..04 & Section 8 TV3):
/// - Compact P1-P4 cards strictly along top edge (y=4..40, never blocking character feet, ledges, or Roof Cap GoalZone)
/// - Clear Human vs AI/BOT badges, 3-heart lives (no HP bar), cyclic charge phase indicator (no straight jump),
///   10s GoalZone countdown / Contested banner, and crisp status icons (Kinetic Nullifier / Direction Lock L-R)
/// - Non-intrusive micro-feedback toast feed (fall/lost life, respawn/Ghost, item pickup, GoalZone, sector entry)
/// - Spectator banner when local human is eliminated while match continues
/// - Clean fade transition & stylized Victory / Defeat / Draw Result Overlay
/// </summary>
public partial class GameHud : CanvasLayer
{
    public event Action? RetryMatchRequested;
    public event Action? ReturnToMenuRequested;

    private sealed class ToastMessage
    {
        public string Text = "";
        public Color AccentColor = Colors.White;
        public float TimeRemaining;
        public float MaxDuration = 2.6f;
    }

    private TopHudCanvas _hudRoot = null!;
    private Control _resultOverlay = null!;
    private Label _resultTitleLabel = null!;
    private Label _resultDetailLabel = null!;
    private ColorRect _resultAccentBar = null!;
    private ColorRect _fadeOverlay = null!;
    private ColorRect _brightnessOverlay = null!;

    private IReadOnlyList<PlayerController> _players = [];
    private GoalZone? _goalZone;
    private ItemSystem? _itemSystem;
    private MapAssembler? _mapAssembler;
    private int _currentSectorIndex;
    private int _localHumanSlotIndex;
    private float _fadeAlpha;
    private float _hudClock;
    private readonly List<ToastMessage> _toasts = [];

    public override void _Ready()
    {
        Layer = 5;

        _hudRoot = new TopHudCanvas(this)
        {
            Size = new Vector2(640f, 360f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(_hudRoot);

        BuildResultOverlay();

        // Subtle brightness adjustment layer driven by 05 / CÀI ĐẶT
        _brightnessOverlay = new ColorRect
        {
            Size = new Vector2(640f, 360f),
            Color = new Color(0f, 0f, 0f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(_brightnessOverlay);

        // Smooth transition fade overlay (UI-03)
        _fadeOverlay = new ColorRect
        {
            Size = new Vector2(640f, 360f),
            Color = new Color(0.03f, 0.05f, 0.09f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(_fadeOverlay);
    }

    public void ApplyBrightness(float brightness)
    {
        if (_brightnessOverlay == null)
        {
            return;
        }
        if (brightness < 1.0f)
        {
            float darken = Mathf.Clamp((1.0f - brightness) * 0.85f, 0f, 0.45f);
            _brightnessOverlay.Color = new Color(0f, 0f, 0f, darken);
        }
        else
        {
            float brighten = Mathf.Clamp((brightness - 1.0f) * 0.35f, 0f, 0.15f);
            _brightnessOverlay.Color = new Color(1f, 1f, 1f, brighten);
        }
    }

    public void TriggerFadeIn()
    {
        _fadeAlpha = 1.0f;
        if (_fadeOverlay != null)
        {
            _fadeOverlay.Color = new Color(0.03f, 0.05f, 0.09f, _fadeAlpha);
        }
    }

    public void PushToast(string text, Color accentColor, float duration = 2.6f)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }
        _toasts.Insert(0, new ToastMessage
        {
            Text = text,
            AccentColor = accentColor,
            TimeRemaining = duration,
            MaxDuration = duration
        });
        while (_toasts.Count > 2)
        {
            _toasts.RemoveAt(_toasts.Count - 1);
        }
        _hudRoot?.QueueRedraw();
    }

    public void ClearToasts()
    {
        _toasts.Clear();
        _hudRoot?.QueueRedraw();
    }

    private void BuildResultOverlay()
    {
        _resultOverlay = new Control
        {
            Size = new Vector2(640f, 360f),
            Visible = false
        };
        AddChild(_resultOverlay);

        var dimmer = new ColorRect
        {
            Color = new Color(0.03f, 0.05f, 0.09f, 0.84f),
            Size = new Vector2(640f, 360f)
        };
        _resultOverlay.AddChild(dimmer);

        var outerBorder = new ColorRect
        {
            Color = new Color("ffd166"),
            Position = new Vector2(128f, 62f),
            Size = new Vector2(384f, 236f)
        };
        _resultOverlay.AddChild(outerBorder);

        var card = new ColorRect
        {
            Color = new Color("121f2f"),
            Position = new Vector2(130f, 64f),
            Size = new Vector2(380f, 232f)
        };
        _resultOverlay.AddChild(card);

        _resultAccentBar = new ColorRect
        {
            Color = new Color("ffd166"),
            Position = new Vector2(130f, 64f),
            Size = new Vector2(380f, 5f)
        };
        _resultOverlay.AddChild(_resultAccentBar);

        _resultTitleLabel = new Label
        {
            Text = "VICTORY!",
            Position = new Vector2(142f, 80f),
            Size = new Vector2(356f, 28f),
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color("ffd166")
        };
        _resultTitleLabel.AddThemeFontSizeOverride("font_size", 16);
        _resultOverlay.AddChild(_resultTitleLabel);

        _resultDetailLabel = new Label
        {
            Text = "",
            Position = new Vector2(146f, 114f),
            Size = new Vector2(348f, 114f),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color("e9ecef")
        };
        _resultDetailLabel.AddThemeFontSizeOverride("font_size", 9);
        _resultOverlay.AddChild(_resultDetailLabel);

        var btnRetry = CreateResultButton(_resultOverlay, "CHƠI LẠI (RETRY)", new Vector2(154f, 240f), new Vector2(158f, 38f), true);
        btnRetry.Pressed += () => RetryMatchRequested?.Invoke();

        var btnMenu = CreateResultButton(_resultOverlay, "VỀ MENU CHÍNH", new Vector2(328f, 240f), new Vector2(158f, 38f), false);
        btnMenu.Pressed += () => ReturnToMenuRequested?.Invoke();
    }

    private static Button CreateResultButton(Control parent, string text, Vector2 pos, Vector2 size, bool highlightGold)
    {
        var btn = new Button
        {
            CustomMinimumSize = size,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        parent.AddChild(btn);
        btn.AddThemeFontSizeOverride("font_size", 9);
        Color borderCol = highlightGold ? new Color("ffd166") : new Color("56cfe1");
        var normal = new StyleBoxFlat
        {
            BgColor = new Color("162638"),
            BorderColor = borderCol,
            BorderWidthLeft = 4,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1
        };
        var hover = new StyleBoxFlat
        {
            BgColor = new Color("203852"),
            BorderColor = borderCol.Lightened(0.2f),
            BorderWidthLeft = 4,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1
        };
        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", normal);
        btn.AddThemeColorOverride("font_color", highlightGold ? new Color("fff3b0") : new Color("e0fbfc"));
        btn.Text = text;
        btn.Position = pos;
        btn.Size = size;
        return btn;
    }

    public void BindMatchState(
        IReadOnlyList<PlayerController> players,
        GoalZone goalZone,
        ItemSystem itemSystem,
        MapAssembler mapAssembler,
        int localHumanSlotIndex = 0)
    {
        _players = players;
        _goalZone = goalZone;
        _itemSystem = itemSystem;
        _mapAssembler = mapAssembler;
        _localHumanSlotIndex = localHumanSlotIndex;
        _currentSectorIndex = 0;
        _resultOverlay.Visible = false;
        ClearToasts();
        TriggerFadeIn();
        _hudRoot.QueueRedraw();
    }

    public void RefreshHud(float dt, int currentSectorIndex)
    {
        _hudClock += dt;
        _currentSectorIndex = currentSectorIndex;

        if (_fadeAlpha > 0f)
        {
            _fadeAlpha = Mathf.Max(0f, _fadeAlpha - dt * 4.2f);
            _fadeOverlay.Color = new Color(0.03f, 0.05f, 0.09f, _fadeAlpha);
        }

        for (int i = _toasts.Count - 1; i >= 0; i--)
        {
            _toasts[i].TimeRemaining -= dt;
            if (_toasts[i].TimeRemaining <= 0f)
            {
                _toasts.RemoveAt(i);
            }
        }

        _hudRoot.QueueRedraw();
    }

    public void ShowMatchResult(string title, string detail, Color titleColor)
    {
        _resultTitleLabel.Text = title;
        _resultTitleLabel.Modulate = titleColor;
        _resultAccentBar.Color = titleColor;
        _resultDetailLabel.Text = detail;
        _resultOverlay.Visible = true;
    }

    public void HideMatchResult()
    {
        _resultOverlay.Visible = false;
    }

    private partial class TopHudCanvas : Control
    {
        private readonly GameHud _owner;

        public TopHudCanvas(GameHud owner)
        {
            _owner = owner;
        }

        public override void _Draw()
        {
            var players = _owner._players;
            if (players == null || players.Count == 0 || ThemeDB.FallbackFont == null)
            {
                return;
            }

            Font font = ThemeDB.FallbackFont;
            var mode = GameSession.Instance.CurrentMode;

            // 1. Compact P1..P4 HUD Cards strictly inside top band (y=4..40 -> 36px high, never occluding ledges/feet!)
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                float x0 = 6f + i * 116f;
                float y0 = 4f;
                Rect2 cardRect = new(x0, y0, 112f, 36f);

                Color bgCol = p.IsEliminated
                    ? new Color(0.05f, 0.06f, 0.09f, 0.72f)
                    : new Color(0.04f, 0.07f, 0.12f, 0.90f);
                DrawRect(cardRect, bgCol, true);
                DrawRect(cardRect, p.IsEliminated ? new Color("495057") : p.TagColor, false, 1.2f);
                // Crisp left color stripe for instant peripheral identification on all 3 themes (UI-02)
                DrawRect(new Rect2(x0, y0, 3f, 36f), p.IsEliminated ? new Color("495057") : p.TagColor, true);

                // Row 1: Tag (+ AI badge) + 3-heart lives (NO HP bar per GDD 1.6.3)
                string tagText = p.IsBot ? $"{p.PlayerTag}·AI" : p.PlayerTag;
                DrawString(font, new Vector2(x0 + 6f, y0 + 11f), tagText, HorizontalAlignment.Left, -1f, 8, p.IsEliminated ? new Color("adb5bd") : p.TagColor);

                string livesText = p.IsEliminated
                    ? "LOẠI"
                    : new string('♥', p.RemainingLives) + new string('·', Mathf.Max(0, GameSession.Instance.Tuning.InitialLives - p.RemainingLives));
                Color livesCol = p.IsEliminated
                    ? new Color("e63946")
                    : (p.RemainingLives == 1 ? new Color("ff595e") : new Color("ff8fa3"));
                DrawString(font, new Vector2(x0 + 38f, y0 + 11f), livesText, HorizontalAlignment.Left, -1f, 8, livesCol);

                // Row 2: Goal Timer (PvP/PvE) or Altitude (Solo) + Ghost indicator
                if (p.IsGhostActive && !p.IsEliminated)
                {
                    DrawString(font, new Vector2(x0 + 6f, y0 + 22f), $"GHOST {p.GhostRemaining:0.0}s", HorizontalAlignment.Left, -1f, 7, new Color("e0fbfc"));
                }
                else if (mode != GameMode.SinglePlayer)
                {
                    Color timerCol = _owner._goalZone?.CurrentHolder == p ? new Color("ffd166") : new Color("e2e8f0");
                    DrawString(font, new Vector2(x0 + 6f, y0 + 22f), $"Đích: {p.PersonalGoalTimer:0.0}s", HorizontalAlignment.Left, -1f, 8, timerCol);
                }
                else
                {
                    int altitudeMeters = Mathf.Max(0, Mathf.RoundToInt(-p.GlobalPosition.Y / 16f));
                    DrawString(font, new Vector2(x0 + 6f, y0 + 22f), $"Độ cao: {altitudeMeters}m", HorizontalAlignment.Left, -1f, 8, new Color("e2e8f0"));
                }

                // Row 3: Cyclic Charge Bar + Phase/Direction indicator (never straight-up!)
                Rect2 barBg = new(x0 + 6f, y0 + 27f, 66f, 5f);
                DrawRect(barBg, new Color(0.12f, 0.15f, 0.20f, 1f), true);
                if (p.CurrentState == PlayerState.Charging && p.ChargeRatio > 0f)
                {
                    bool blocked = p.IntendedJumpDirection == 0 || (p.HasDirectionLock && p.IntendedJumpDirection == p.LockedJumpDirection);
                    Color fill = blocked
                        ? new Color("6c757d")
                        : (p.ChargePhaseIncreasing ? new Color("ffd166") : new Color("4cc9f0"));
                    DrawRect(new Rect2(x0 + 7f, y0 + 28f, 64f * p.ChargeRatio, 3f), fill, true);

                    string phaseMark = blocked ? "✕" : (p.IntendedJumpDirection < 0 ? "◄" : "►") + (p.ChargePhaseIncreasing ? "▲" : "▼");
                    DrawString(font, new Vector2(x0 + 75f, y0 + 32f), phaseMark, HorizontalAlignment.Left, -1f, 7, fill);
                }

                // Active Status Effect Icons (Kinetic Nullifier & Direction Lock L/R) with remaining seconds
                if (_owner._itemSystem != null && !p.IsEliminated)
                {
                    if (p.HasKineticNullifier)
                    {
                        var icon = _owner._itemSystem.GetKineticNullifierIcon();
                        if (icon != null)
                        {
                            DrawTextureRect(icon, new Rect2(x0 + 75f, y0 + 4f, 15f, 15f), false);
                        }
                        DrawString(font, new Vector2(x0 + 75f, y0 + 26f), $"{Mathf.CeilToInt(p.KineticNullifierRemaining)}s", HorizontalAlignment.Left, -1f, 7, new Color("5fcde4"));
                    }

                    if (p.HasDirectionLock)
                    {
                        var icon = _owner._itemSystem.GetDirectionLockIcon(p.LockedJumpDirection);
                        if (icon != null)
                        {
                            DrawTextureRect(icon, new Rect2(x0 + 93f, y0 + 4f, 15f, 15f), false);
                        }
                        DrawString(font, new Vector2(x0 + 93f, y0 + 26f), $"{Mathf.CeilToInt(p.DirectionLockRemaining)}s", HorizontalAlignment.Left, -1f, 7, new Color("ff595e"));
                    }
                }
            }

            // 2. Right-side Match Info Badge (Combination, Sector, Mode, Hotkeys)
            Rect2 rightRect = new(474f, 4f, 160f, 36f);
            DrawRect(rightRect, new Color(0.04f, 0.07f, 0.12f, 0.90f), true);
            DrawRect(rightRect, new Color(0.34f, 0.81f, 0.88f, 0.65f), false, 1.0f);

            string comboShort = _owner._mapAssembler?.ActiveCombination == MapCombination.CombinationA_JungleThenRock
                ? "A: Rừng→Núi→Đền"
                : "B: Núi→Rừng→Đền";
            string sectorBadge = _owner._currentSectorIndex switch
            {
                2 => "S3·ĐỀN",
                1 => "S2",
                _ => "S1"
            };
            DrawString(font, new Vector2(480f, 15f), $"{comboShort} [{sectorBadge}]", HorizontalAlignment.Left, -1f, 7, new Color("8ecae6"));

            string modeTag = mode switch
            {
                GameMode.SinglePlayer => "SOLO",
                GameMode.PvEBot => "PVE BOT",
                GameMode.LocalTwoPlayerTest => "QA 2P",
                _ => "PVP LAN"
            };
            DrawString(font, new Vector2(480f, 26f), $"{modeTag}  ·  [R] Lại  ·  [ESC] Menu", HorizontalAlignment.Left, -1f, 7, new Color("ffd166"));
            DrawString(font, new Vector2(480f, 36f), "[F9] Test Đền0 / GoalZone", HorizontalAlignment.Left, -1f, 7, new Color("adb5bd"));

            // 3. GoalZone Active / Contested Banner (centered just below top strip, ONLY when active in PvP/PvE)
            float toastStartY = 44f;
            var gz = _owner._goalZone;
            if (gz != null && mode != GameMode.SinglePlayer && (gz.IsContested || gz.CurrentHolder != null))
            {
                Rect2 gzRect = new(205f, 44f, 230f, 18f);
                toastStartY = 66f;

                if (gz.IsContested)
                {
                    float flash = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(_owner._hudClock * 8f));
                    DrawRect(gzRect, new Color(0.32f, 0.06f, 0.10f, 0.92f), true);
                    DrawRect(gzRect, new Color(1.0f, 0.35f, 0.40f, flash), false, 1.5f);
                    DrawString(font, new Vector2(205f, 56f), $"TRANH CHẤP ĐÍCH ({gz.ActiveOccupantCount}) — TẠM DỪNG!", HorizontalAlignment.Center, 230f, 8, new Color("ffd166"));
                }
                else if (gz.CurrentHolder != null)
                {
                    var h = gz.CurrentHolder;
                    float holdTotal = Mathf.Max(0.1f, GameSession.Instance.Tuning.GoalHoldTimeSeconds);
                    float progress = Mathf.Clamp(1.0f - h.PersonalGoalTimer / holdTotal, 0f, 1f);
                    DrawRect(gzRect, new Color(0.05f, 0.08f, 0.14f, 0.92f), true);
                    DrawRect(new Rect2(gzRect.Position.X + 2f, gzRect.End.Y - 4f, (gzRect.Size.X - 4f) * progress, 2.5f), h.TagColor, true);
                    DrawRect(gzRect, h.TagColor, false, 1.2f);
                    string hLabel = h.IsBot ? $"{h.PlayerTag}·AI" : h.PlayerTag;
                    DrawString(font, new Vector2(205f, 54f), $"{hLabel} GIỮ ĐÍCH: {h.PersonalGoalTimer:0.0}s / {holdTotal:0}s", HorizontalAlignment.Center, 230f, 8, h.TagColor);
                }
            }

            // 4. Micro-Feedback Toast Feed (UI-03: compact auto-fading pills, never blocking feet/ledges)
            for (int i = 0; i < _owner._toasts.Count; i++)
            {
                var toast = _owner._toasts[i];
                float alpha = Mathf.Clamp(toast.TimeRemaining / 0.45f, 0f, 1f);
                float ty = toastStartY + i * 18f;
                Rect2 tRect = new(180f, ty, 280f, 15f);
                DrawRect(tRect, new Color(0.04f, 0.07f, 0.12f, 0.84f * alpha), true);
                DrawRect(new Rect2(tRect.Position, new Vector2(3f, tRect.Size.Y)), toast.AccentColor with { A = alpha }, true);
                DrawString(font, new Vector2(186f, ty + 11f), toast.Text, HorizontalAlignment.Center, 268f, 8, toast.AccentColor with { A = alpha });
            }

            // 5. Spectator Mode Indicator (if local human player is eliminated while match is still running)
            if (mode != GameMode.SinglePlayer &&
                _owner._localHumanSlotIndex >= 0 &&
                _owner._localHumanSlotIndex < players.Count &&
                players[_owner._localHumanSlotIndex].IsEliminated &&
                !_owner._resultOverlay.Visible)
            {
                Rect2 specRect = new(182f, 336f, 276f, 18f);
                DrawRect(specRect, new Color(0.05f, 0.07f, 0.12f, 0.88f), true);
                DrawRect(specRect, new Color("adb5bd"), false, 1.0f);
                DrawString(font, new Vector2(182f, 348f), "BẠN ĐÃ KIỆT SỨC — ĐANG QUAN SÁT TRẬN ĐẤU (SPECTATOR)", HorizontalAlignment.Center, 276f, 8, new Color("e9ecef"));
            }
        }
    }
}
