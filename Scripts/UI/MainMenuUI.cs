using System;
using BounceBash.Core;
using BounceBash.Net;
using Godot;

namespace BounceBash.UI;

/// <summary>
/// Full Menu Navigation UI matching GDD v1.0.1 Section 1.6.3 Wireframes (Figures 1.6-02 to 1.6-09) & ASS2 Section 5/8:
/// - 01 / MENU CHÍNH (Một Người, Nhiều Người, Cài Đặt)
/// - 01B / MỘT NGƯỜI (Solo, PvE vs Bot, Local 2P QA, Temple/GoalZone M-T-QA)
/// - 02 / NHIỀU NGƯỜI (Tạo Phòng, Vào Phòng, Quay Lại)
/// - 03 / PHÒNG LAN (P1-P4 Lobby slots, Human vs AI BOT, Bot Fill +/- controls, Male/Female toggle, Map A/B, IP/Port, Start)
/// - 04 / VÀO PHÒNG LAN (IP + Optional Port dialog with error feedback)
/// - 05 / CÀI ĐẶT (Nhạc nền, Hiệu ứng, Độ sáng sliders, Quỹ đạo nhảy, Nhân vật mặc định, Điều khiển)
/// </summary>
public partial class MainMenuUI : CanvasLayer
{
    public event Action? StartSinglePlayerRequested;
    public event Action? StartPvEBotRequested;
    public event Action? StartLocalTwoPlayerRequested;
    public event Action? StartTempleQaRequested;
    public event Action? HostStartLanMatchRequested;
    public event Action<float>? BrightnessChanged;

    private Control _root = null!;
    private Control _panelMain = null!;
    private Control _panelSingleSubmenu = null!;
    private Control _panelMultiplayerChoice = null!;
    private Control _panelLanLobby = null!;
    private Control _panelJoinDialog = null!;
    private Control _panelSettings = null!;

    // Lobby UI elements
    private readonly Label[] _slotLabels = new Label[4];
    private readonly Label[] _slotKindBadges = new Label[4];
    private Label _lobbyInfoLabel = null!;
    private Label _joinErrorLabel = null!;
    private Button _btnStartLanMatch = null!;
    private Button _btnComboToggle = null!;
    private Button _btnAddBot = null!;
    private Button _btnRemoveBot = null!;
    private LineEdit _ipInput = null!;
    private LineEdit _portInput = null!;

    // Settings UI elements
    private HSlider _musicSlider = null!;
    private HSlider _sfxSlider = null!;
    private HSlider _brightnessSlider = null!;
    private Label _musicValueLabel = null!;
    private Label _sfxValueLabel = null!;
    private Label _brightnessValueLabel = null!;
    private Button _btnTrajectory = null!;
    private Button _btnSelectGender = null!;

    public override void _Ready()
    {
        Layer = 10;
        BuildUiHierarchy();
        ShowScreen(_panelMain);

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LobbyUpdated += RefreshLobbyUi;
            NetworkManager.Instance.ConnectionErrorOccurred += OnNetworkConnectionError;
        }
    }

    public override void _ExitTree()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LobbyUpdated -= RefreshLobbyUi;
            NetworkManager.Instance.ConnectionErrorOccurred -= OnNetworkConnectionError;
        }
    }

    private void OnNetworkConnectionError(string message)
    {
        if (_joinErrorLabel != null)
        {
            _joinErrorLabel.Text = message;
            _joinErrorLabel.Visible = true;
        }
        if (_panelLanLobby != null && _panelLanLobby.Visible && !NetworkManager.Instance.IsLanActive)
        {
            ShowScreen(_panelJoinDialog);
        }
    }

    public void ShowMainScreen()
    {
        ShowScreen(_panelMain);
    }

    private void ShowScreen(Control targetPanel)
    {
        _panelMain.Visible = targetPanel == _panelMain;
        _panelSingleSubmenu.Visible = targetPanel == _panelSingleSubmenu;
        _panelMultiplayerChoice.Visible = targetPanel == _panelMultiplayerChoice;
        _panelLanLobby.Visible = targetPanel == _panelLanLobby;
        _panelJoinDialog.Visible = targetPanel == _panelJoinDialog;
        _panelSettings.Visible = targetPanel == _panelSettings;
        RefreshSettingsUi();
        RefreshLobbyUi();
    }

    public void ShowScreenByKey(string key)
    {
        switch (key)
        {
            case "main": ShowScreen(_panelMain); break;
            case "single": ShowScreen(_panelSingleSubmenu); break;
            case "multi": ShowScreen(_panelMultiplayerChoice); break;
            case "lobby": ShowScreen(_panelLanLobby); break;
            case "join": ShowScreen(_panelJoinDialog); break;
            case "settings": ShowScreen(_panelSettings); break;
        }
    }

    private void BuildUiHierarchy()
    {
        _root = new Control
        {
            Size = new Vector2(640f, 360f)
        };
        AddChild(_root);

        // Stylized night sky + mountain + pine + Forbidden Temple silhouette (matching GDD Fig 1.6-02..06)
        var backdrop = new MenuBackdropCanvas
        {
            Size = new Vector2(640f, 360f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _root.AddChild(backdrop);

        // Header Title
        var titleLbl = new Label
        {
            Text = "BOUNCE BASH",
            Position = new Vector2(42f, 36f),
            Modulate = new Color("ffd166")
        };
        titleLbl.AddThemeFontSizeOverride("font_size", 22);
        _root.AddChild(titleLbl);

        var subTitleLbl = new Label
        {
            Text = "THE ADVENTURE TO THE FORBIDDEN TEMPLE  ·  v1.0.1",
            Position = new Vector2(42f, 62f),
            Modulate = new Color("8ecae6")
        };
        subTitleLbl.AddThemeFontSizeOverride("font_size", 8);
        _root.AddChild(subTitleLbl);

        // Create and attach all 6 screen panels to the live SceneTree FIRST so every child Button/Label
        // resolves its exact theme font_size & stylebox metrics immediately (never defaulting to font_size 16!).
        _panelMain = new Control { Size = new Vector2(640f, 360f) };
        _panelSingleSubmenu = new Control { Size = new Vector2(640f, 360f) };
        _panelMultiplayerChoice = new Control { Size = new Vector2(640f, 360f) };
        _panelLanLobby = new Control { Size = new Vector2(640f, 360f) };
        _panelJoinDialog = new Control { Size = new Vector2(640f, 360f) };
        _panelSettings = new Control { Size = new Vector2(640f, 360f) };

        _root.AddChild(_panelMain);
        _root.AddChild(_panelSingleSubmenu);
        _root.AddChild(_panelMultiplayerChoice);
        _root.AddChild(_panelLanLobby);
        _root.AddChild(_panelJoinDialog);
        _root.AddChild(_panelSettings);

        BuildMainPanel(_panelMain);
        BuildSingleSubmenuPanel(_panelSingleSubmenu);
        BuildMultiplayerChoicePanel(_panelMultiplayerChoice);
        BuildLanLobbyPanel(_panelLanLobby);
        BuildJoinDialogPanel(_panelJoinDialog);
        BuildSettingsPanel(_panelSettings);
    }

    private void BuildMainPanel(Control panel)
    {
        AddBadge(panel, "01 / MENU CHÍNH");

        var btnSingle = CreateMenuButton(
            panel,
            "MỘT NGƯỜI\nSolo vượt đền · PvE đấu AI Bot",
            new Vector2(42f, 102f),
            new Vector2(340f, 46f),
            true,
            fontSize: 8);
        btnSingle.Pressed += () => ShowScreen(_panelSingleSubmenu);

        var btnMulti = CreateMenuButton(
            panel,
            "NHIỀU NGƯỜI\nChơi qua mạng LAN (2–4 người + Bot Fill)",
            new Vector2(42f, 158f),
            new Vector2(340f, 46f),
            false,
            fontSize: 8);
        btnMulti.Pressed += () => ShowScreen(_panelMultiplayerChoice);

        var btnSettings = CreateMenuButton(
            panel,
            "CÀI ĐẶT\nÂm thanh, độ sáng, nhân vật & điều khiển",
            new Vector2(42f, 214f),
            new Vector2(340f, 46f),
            false,
            fontSize: 8);
        btnSettings.Pressed += () => ShowScreen(_panelSettings);

        // Concise footer control reminder
        var footerBg = new ColorRect
        {
            Color = new Color(0.04f, 0.07f, 0.12f, 0.80f),
            Position = new Vector2(42f, 322f),
            Size = new Vector2(556f, 22f)
        };
        panel.AddChild(footerBg);

        var hint = new Label
        {
            Text = "A/D: Đi & Hướng  |  Giữ SPACE/W: Tích lực Min–Max–Min  |  Nhả khi giữ A/D: Nhảy  |  Nhả A/D trước: Hủy",
            Position = new Vector2(42f, 327f),
            Size = new Vector2(556f, 16f),
            HorizontalAlignment = HorizontalAlignment.Center,
            ClipText = true,
            Modulate = new Color("cbd5e1")
        };
        hint.AddThemeFontSizeOverride("font_size", 8);
        panel.AddChild(hint);
    }

    private void BuildSingleSubmenuPanel(Control panel)
    {
        AddBadge(panel, "01B / MỘT NGƯỜI");

        var btnSolo = CreateMenuButton(
            panel,
            "SOLO — VƯỢT ĐỀN MỘT MÌNH\nCamera cuộn tới Roof Cap · Chạm Lọ Thuốc thắng",
            new Vector2(42f, 96f),
            new Vector2(348f, 44f),
            true,
            fontSize: 8);
        btnSolo.Pressed += () => StartSinglePlayerRequested?.Invoke();

        var btnPvE = CreateMenuButton(
            panel,
            "PVE VS BOT — ĐẤU VỚI AI CỤC BỘ\n1 Người vs 1 AI Bot · Giữ Đích 10s (Tranh chấp dừng)",
            new Vector2(42f, 148f),
            new Vector2(348f, 44f),
            true,
            fontSize: 8);
        btnPvE.Pressed += () => StartPvEBotRequested?.Invoke();

        var btnLocal2P = CreateMenuButton(
            panel,
            "THỬ 2 NGƯỜI TRÊN 1 MÁY (QA)\nP1: A/D/Space  |  P2: J/L/I",
            new Vector2(42f, 200f),
            new Vector2(348f, 38f),
            false,
            fontSize: 8);
        btnLocal2P.Pressed += () => StartLocalTwoPlayerRequested?.Invoke();

        var btnTempleQa = CreateMenuButton(
            panel,
            "QA ĐỀN0 & GOALZONE (3 NHÂN VẬT)\nNhảy thẳng tới Đền0 test GoalZone 10s & Roof Cap",
            new Vector2(42f, 246f),
            new Vector2(348f, 38f),
            false,
            fontSize: 8);
        btnTempleQa.Pressed += () => StartTempleQaRequested?.Invoke();

        var btnBack = CreateMenuButton(panel, "← QUAY LẠI MENU CHÍNH", new Vector2(42f, 298f), new Vector2(204f, 30f), false, fontSize: 8);
        btnBack.Pressed += () => ShowScreen(_panelMain);
    }

    private void BuildMultiplayerChoicePanel(Control panel)
    {
        AddBadge(panel, "02 / NHIỀU NGƯỜI");

        var btnHost = CreateMenuButton(
            panel,
            "TẠO PHÒNG LAN\nLàm Chủ Phòng (P1) · Hỗ trợ Bot Fill tới 4 vị trí",
            new Vector2(42f, 114f),
            new Vector2(348f, 48f),
            true,
            fontSize: 8);
        btnHost.Pressed += () =>
        {
            NetworkManager.Instance.HostLanRoom(NetworkManager.DefaultLanPort);
            GameSession.Instance.CurrentMode = GameMode.PvPDefault;
            ShowScreen(_panelLanLobby);
        };

        var btnJoin = CreateMenuButton(
            panel,
            "VÀO PHÒNG LAN\nKết nối tới địa chỉ IP mạng nội bộ của Chủ Phòng",
            new Vector2(42f, 174f),
            new Vector2(348f, 48f),
            false,
            fontSize: 8);
        btnJoin.Pressed += () =>
        {
            _joinErrorLabel.Visible = false;
            ShowScreen(_panelJoinDialog);
        };

        var btnBack = CreateMenuButton(panel, "← QUAY LẠI MENU CHÍNH", new Vector2(42f, 260f), new Vector2(204f, 32f), false, fontSize: 8);
        btnBack.Pressed += () => ShowScreen(_panelMain);
    }

    private void BuildLanLobbyPanel(Control panel)
    {
        AddBadge(panel, "03 / PHÒNG LAN");

        // Left: P1-P4 Lobby Slots card (matching Fig 1.6-04)
        var slotsBox = new ColorRect
        {
            Color = new Color(0.07f, 0.11f, 0.17f, 0.90f),
            Position = new Vector2(38f, 86f),
            Size = new Vector2(340f, 162f)
        };
        panel.AddChild(slotsBox);

        for (int i = 0; i < 4; i++)
        {
            float rowY = 94f + i * 37f;
            var rowBg = new ColorRect
            {
                Color = new Color("152333"),
                Position = new Vector2(44f, rowY),
                Size = new Vector2(328f, 31f)
            };
            panel.AddChild(rowBg);

            var colorTag = new ColorRect
            {
                Color = GameSession.PlayerPalette[i],
                Position = new Vector2(48f, rowY + 4f),
                Size = new Vector2(26f, 23f)
            };
            panel.AddChild(colorTag);

            var pTag = new Label
            {
                Text = $"P{i + 1}",
                Position = new Vector2(48f, rowY + 8f),
                Size = new Vector2(26f, 16f),
                HorizontalAlignment = HorizontalAlignment.Center,
                Modulate = new Color("0b0f19")
            };
            pTag.AddThemeFontSizeOverride("font_size", 9);
            panel.AddChild(pTag);

            var slotLbl = new Label
            {
                Text = i == 0 ? "CHỦ PHÒNG · [Nam]" : "CHỜ NGƯỜI CHƠI...",
                Position = new Vector2(82f, rowY + 8f),
                Size = new Vector2(210f, 16f),
                ClipText = true,
                Modulate = new Color("e9ecef")
            };
            slotLbl.AddThemeFontSizeOverride("font_size", 8);
            panel.AddChild(slotLbl);
            _slotLabels[i] = slotLbl;

            var kindBadge = new Label
            {
                Text = i == 0 ? "[HUMAN]" : "",
                Position = new Vector2(298f, rowY + 8f),
                Size = new Vector2(68f, 16f),
                HorizontalAlignment = HorizontalAlignment.Right,
                Modulate = new Color("8ecae6")
            };
            kindBadge.AddThemeFontSizeOverride("font_size", 8);
            panel.AddChild(kindBadge);
            _slotKindBadges[i] = kindBadge;
        }

        // Right: Room Info Card (matching Fig 1.6-04)
        var infoCard = new ColorRect
        {
            Color = new Color(0.08f, 0.13f, 0.20f, 0.92f),
            Position = new Vector2(390f, 86f),
            Size = new Vector2(212f, 118f)
        };
        panel.AddChild(infoCard);

        _lobbyInfoLabel = new Label
        {
            Text = "THÔNG TIN PHÒNG LAN",
            Position = new Vector2(398f, 92f),
            Size = new Vector2(198f, 108f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ClipText = true,
            Modulate = new Color("d8f3dc")
        };
        _lobbyInfoLabel.AddThemeFontSizeOverride("font_size", 8);
        panel.AddChild(_lobbyInfoLabel);

        // Host Bot Fill controls (GDD v1.0.1 1.2.5 & Fig 1.6-04)
        _btnAddBot = CreateMenuButton(panel, "+ THÊM BOT", new Vector2(390f, 212f), new Vector2(102f, 28f), false, fontSize: 8);
        _btnAddBot.Pressed += () => NetworkManager.Instance.HostAddBot();

        _btnRemoveBot = CreateMenuButton(panel, "- XÓA BOT", new Vector2(500f, 212f), new Vector2(102f, 28f), false, fontSize: 8);
        _btnRemoveBot.Pressed += () => NetworkManager.Instance.HostRemoveLastBot();

        var btnGender = CreateMenuButton(panel, "ĐỔI NHÂN VẬT (NAM/NỮ)", new Vector2(38f, 256f), new Vector2(166f, 28f), false, fontSize: 8);
        btnGender.Pressed += () => NetworkManager.Instance.RequestToggleLocalGender();

        _btnComboToggle = CreateMenuButton(panel, "MAP: NGẪU NHIÊN (A/B)", new Vector2(212f, 256f), new Vector2(166f, 28f), false, fontSize: 8);
        _btnComboToggle.Pressed += () =>
        {
            GameSession.Instance.SelectedCombination = GameSession.Instance.SelectedCombination switch
            {
                MapCombination.Random => MapCombination.CombinationA_JungleThenRock,
                MapCombination.CombinationA_JungleThenRock => MapCombination.CombinationB_RockThenJungle,
                _ => MapCombination.Random
            };
            RefreshLobbyUi();
        };

        _btnStartLanMatch = CreateMenuButton(panel, "BẮT ĐẦU VÁN ĐẤU", new Vector2(390f, 252f), new Vector2(212f, 38f), true, fontSize: 9);
        _btnStartLanMatch.Pressed += () => HostStartLanMatchRequested?.Invoke();

        var btnLeave = CreateMenuButton(panel, "← RỜI PHÒNG", new Vector2(38f, 294f), new Vector2(166f, 28f), false, fontSize: 8);
        btnLeave.Pressed += () =>
        {
            NetworkManager.Instance.CloseLanSession();
            ShowScreen(_panelMultiplayerChoice);
        };
    }

    private void BuildJoinDialogPanel(Control panel)
    {
        AddBadge(panel, "04 / VÀO PHÒNG LAN");

        var border = new ColorRect
        {
            Color = new Color("ffd166"),
            Position = new Vector2(128f, 90f),
            Size = new Vector2(384f, 224f)
        };
        panel.AddChild(border);

        var box = new ColorRect
        {
            Color = new Color("132030"),
            Position = new Vector2(130f, 92f),
            Size = new Vector2(380f, 220f)
        };
        panel.AddChild(box);

        var modalTitle = new Label
        {
            Text = "KẾT NỐI PHÒNG LAN",
            Position = new Vector2(150f, 102f),
            Size = new Vector2(340f, 20f),
            Modulate = new Color("ffd166")
        };
        modalTitle.AddThemeFontSizeOverride("font_size", 12);
        panel.AddChild(modalTitle);

        var lblIp = new Label
        {
            Text = "ĐỊA CHỈ IP MẠNG NỘI BỘ (BẮT BUỘC):",
            Position = new Vector2(150f, 126f),
            Size = new Vector2(340f, 16f),
            Modulate = new Color("a8dadc")
        };
        lblIp.AddThemeFontSizeOverride("font_size", 9);
        panel.AddChild(lblIp);

        _ipInput = new LineEdit
        {
            Text = "127.0.0.1",
            PlaceholderText = "VD: 192.168.1.10",
            Position = new Vector2(150f, 144f),
            Size = new Vector2(340f, 26f)
        };
        panel.AddChild(_ipInput);

        var lblPort = new Label
        {
            Text = "CỔNG (KHÔNG BẮT BUỘC — Mặc định 7777):",
            Position = new Vector2(150f, 178f),
            Size = new Vector2(340f, 16f),
            Modulate = new Color("a8dadc")
        };
        lblPort.AddThemeFontSizeOverride("font_size", 9);
        panel.AddChild(lblPort);

        _portInput = new LineEdit
        {
            Text = "",
            PlaceholderText = "Để trống nếu dùng cổng mặc định (7777)",
            Position = new Vector2(150f, 196f),
            Size = new Vector2(340f, 26f)
        };
        panel.AddChild(_portInput);

        _joinErrorLabel = new Label
        {
            Text = "",
            Position = new Vector2(150f, 226f),
            Size = new Vector2(340f, 20f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ClipText = true,
            Modulate = new Color("ff6b6b"),
            Visible = false
        };
        _joinErrorLabel.AddThemeFontSizeOverride("font_size", 8);
        panel.AddChild(_joinErrorLabel);

        var btnConnect = CreateMenuButton(panel, "KẾT NỐI", new Vector2(150f, 254f), new Vector2(162f, 36f), true, fontSize: 9);
        btnConnect.Pressed += () =>
        {
            _joinErrorLabel.Visible = false;
            int port = NetworkManager.DefaultLanPort;
            if (!string.IsNullOrWhiteSpace(_portInput.Text) && int.TryParse(_portInput.Text.Trim(), out int parsed))
            {
                port = parsed;
            }
            if (NetworkManager.Instance.JoinLanRoom(_ipInput.Text, port))
            {
                ShowScreen(_panelLanLobby);
            }
            else
            {
                _joinErrorLabel.Text = NetworkManager.Instance.StatusMessage;
                _joinErrorLabel.Visible = true;
            }
        };

        var btnCancel = CreateMenuButton(panel, "HỦY", new Vector2(328f, 254f), new Vector2(162f, 36f), false, fontSize: 9);
        btnCancel.Pressed += () => ShowScreen(_panelMultiplayerChoice);
    }

    private void BuildSettingsPanel(Control panel)
    {
        AddBadge(panel, "05 / CÀI ĐẶT");

        var card = new ColorRect
        {
            Color = new Color(0.08f, 0.13f, 0.20f, 0.90f),
            Position = new Vector2(42f, 92f),
            Size = new Vector2(348f, 226f)
        };
        panel.AddChild(card);

        // Music Volume Slider (matching Fig 1.6-06)
        AddSliderRow(panel, "NHẠC NỀN", 106f, GameSession.Instance.MusicVolume, out _musicSlider, out _musicValueLabel, val =>
        {
            GameSession.Instance.MusicVolume = val;
            _musicValueLabel.Text = $"{Mathf.RoundToInt(val * 100f)}%";
        });

        // SFX Volume Slider
        AddSliderRow(panel, "HIỆU ỨNG", 142f, GameSession.Instance.SfxVolume, out _sfxSlider, out _sfxValueLabel, val =>
        {
            GameSession.Instance.SfxVolume = val;
            _sfxValueLabel.Text = $"{Mathf.RoundToInt(val * 100f)}%";
        });

        // Brightness Slider (range 0.65 .. 1.30)
        AddSliderRow(panel, "ĐỘ SÁNG", 178f, Mathf.Clamp((GameSession.Instance.Brightness - 0.65f) / 0.65f, 0f, 1f), out _brightnessSlider, out _brightnessValueLabel, val =>
        {
            float bright = Mathf.Lerp(0.65f, 1.30f, val);
            GameSession.Instance.Brightness = bright;
            _brightnessValueLabel.Text = $"{Mathf.RoundToInt(bright * 100f)}%";
            BrightnessChanged?.Invoke(bright);
        });
        _brightnessValueLabel.Text = $"{Mathf.RoundToInt(GameSession.Instance.Brightness * 100f)}%";

        // Symmetric equal-width toggle buttons cleanly inset 12px inside the left card (x=54..378, width=324)
        _btnTrajectory = CreateMenuButton(
            panel,
            "",
            new Vector2(54f, 214f),
            new Vector2(324f, 28f),
            false,
            fontSize: 8);
        _btnTrajectory.Pressed += () =>
        {
            GameSession.Instance.ShowTrajectoryPreview = !GameSession.Instance.ShowTrajectoryPreview;
            RefreshSettingsUi();
        };

        _btnSelectGender = CreateMenuButton(
            panel,
            "",
            new Vector2(54f, 248f),
            new Vector2(324f, 28f),
            false,
            fontSize: 8);
        _btnSelectGender.Pressed += () =>
        {
            var slot0 = GameSession.Instance.Slots[0];
            slot0.Gender = slot0.Gender == CharacterGender.Male ? CharacterGender.Female : CharacterGender.Male;
            RefreshSettingsUi();
        };

        var controlsLbl = new Label
        {
            Text = "ĐIỀU KHIỂN: A / D (Đi & Hướng) · SPACE/W (Tích lực) · Nhả A/D trước: Hủy",
            Position = new Vector2(54f, 286f),
            Size = new Vector2(324f, 24f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color("a8dadc")
        };
        controlsLbl.AddThemeFontSizeOverride("font_size", 8);
        panel.AddChild(controlsLbl);

        // Right-side Apply & Back buttons cleanly separated by 24px gap from card right edge (x=390 -> 414..594)
        var btnApply = CreateMenuButton(panel, "ÁP DỤNG", new Vector2(414f, 224f), new Vector2(180f, 38f), true, fontSize: 9);
        btnApply.Pressed += () =>
        {
            GameSession.Instance.PlaySfx("sfx_item", 1.1f, 0.5f);
            ShowScreen(_panelMain);
        };

        var btnBack = CreateMenuButton(panel, "QUAY LẠI", new Vector2(414f, 272f), new Vector2(180f, 38f), false, fontSize: 9);
        btnBack.Pressed += () => ShowScreen(_panelMain);

        RefreshSettingsUi();
    }

    private void RefreshSettingsUi()
    {
        if (_btnTrajectory != null)
        {
            _btnTrajectory.Text = GameSession.Instance.ShowTrajectoryPreview
                ? "QUỸ ĐẠO DỰ ĐOÁN NHẢY: BẬT"
                : "QUỸ ĐẠO DỰ ĐOÁN NHẢY: TẮT";
        }
        if (_btnSelectGender != null)
        {
            var gender = GameSession.Instance.Slots[0].Gender;
            _btnSelectGender.Text = gender == CharacterGender.Male
                ? "NHÂN VẬT MẶC ĐỊNH: NAM (EXPLORER)"
                : "NHÂN VẬT MẶC ĐỊNH: NỮ (EXPLORER)";
        }
    }

    private static void AddSliderRow(
        Control panel,
        string labelText,
        float y,
        float initialVal,
        out HSlider slider,
        out Label valueLabel,
        Action<float> onChanged)
    {
        var lbl = new Label
        {
            Text = labelText,
            Position = new Vector2(54f, y),
            Size = new Vector2(88f, 20f),
            Modulate = new Color("f1faee")
        };
        lbl.AddThemeFontSizeOverride("font_size", 9);
        panel.AddChild(lbl);

        slider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = initialVal,
            Position = new Vector2(146f, y + 2f),
            Size = new Vector2(182f, 16f)
        };
        slider.ValueChanged += v => onChanged((float)v);
        panel.AddChild(slider);

        valueLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            ClipText = true,
            Modulate = new Color("ffd166")
        };
        panel.AddChild(valueLabel);
        valueLabel.AddThemeFontSizeOverride("font_size", 9);
        valueLabel.Text = $"{Mathf.RoundToInt(initialVal * 100f)}%";
        valueLabel.Position = new Vector2(334f, y);
        valueLabel.Size = new Vector2(44f, 20f);
    }

    public void RefreshLobbyUi()
    {
        if (_lobbyInfoLabel == null)
        {
            return;
        }

        int botCount = 0;
        int occupiedCount = 0;

        for (int i = 0; i < 4; i++)
        {
            var slot = GameSession.Instance.Slots[i];
            if (slot.IsOccupied)
            {
                occupiedCount++;
                if (slot.IsBot)
                {
                    botCount++;
                }
            }

            if (_slotLabels[i] != null)
            {
                string genderStr = slot.Gender == CharacterGender.Female ? "Nữ" : "Nam";
                if (slot.IsOccupied)
                {
                    string role = slot.IsBot
                        ? "AI BOT"
                        : (i == 0 ? "CHỦ PHÒNG" : $"NGƯỜI CHƠI ({slot.PeerId})");
                    _slotLabels[i].Text = $"{role} · [{genderStr}]";
                    _slotLabels[i].Modulate = slot.IsBot ? new Color("90e0ef") : new Color("f8f9fa");
                }
                else
                {
                    _slotLabels[i].Text = "CHỜ NGƯỜI CHƠI...";
                    _slotLabels[i].Modulate = new Color("6c757d");
                }
            }

            if (_slotKindBadges[i] != null)
            {
                _slotKindBadges[i].Text = !slot.IsOccupied ? "" : (slot.IsBot ? "[AI/BOT]" : "[HUMAN]");
                _slotKindBadges[i].Modulate = slot.IsBot ? new Color("ffd166") : new Color("80ed99");
            }
        }

        string comboText = GameSession.Instance.SelectedCombination switch
        {
            MapCombination.CombinationA_JungleThenRock => "MAP: A (RỪNG→NÚI→ĐỀN)",
            MapCombination.CombinationB_RockThenJungle => "MAP: B (NÚI→RỪNG→ĐỀN)",
            _ => "MAP: NGẪU NHIÊN (A/B)"
        };
        _btnComboToggle.Text = comboText;

        string ipLines = NetworkManager.Instance.GetAllLocalIpsDisplay();
        int port = NetworkManager.Instance.ActivePort;
        _lobbyInfoLabel.Text =
            $"THÔNG TIN PHÒNG LAN\n" +
            $"{ipLines}\n" +
            $"Cổng: {port} (Mặc định 7777)\n" +
            $"Luật: Default (Giữ Đích 10s)\n" +
            $"Sĩ số: {occupiedCount}/4 (Bot: {botCount})\n" +
            $"Trạng thái: {NetworkManager.Instance.StatusMessage}";

        bool isHost = NetworkManager.Instance.IsHost;
        _btnAddBot.Disabled = !isHost || occupiedCount >= 4;
        _btnRemoveBot.Disabled = !isHost || botCount <= 0;
        _btnStartLanMatch.Disabled = !isHost;
    }

    private static void AddBadge(Control parent, string text)
    {
        var rect = new ColorRect
        {
            Color = new Color("162638"),
            Position = new Vector2(42f, 12f),
            Size = new Vector2(156f, 20f)
        };
        parent.AddChild(rect);

        var bar = new ColorRect
        {
            Color = new Color("56cfe1"),
            Position = new Vector2(42f, 12f),
            Size = new Vector2(3f, 20f)
        };
        parent.AddChild(bar);

        var lbl = new Label
        {
            Text = text,
            Position = new Vector2(50f, 15f),
            Modulate = new Color("8ecae6")
        };
        lbl.AddThemeFontSizeOverride("font_size", 9);
        parent.AddChild(lbl);
    }

    private static Button CreateMenuButton(Control parent, string text, Vector2 pos, Vector2 size, bool highlightGold, int fontSize = 9)
    {
        // Attach to live SceneTree FIRST, then apply font_size/stylebox/ClipText BEFORE Text & Size!
        // Prevents Godot from latching onto default font_size=16 minimum bounds and stretching buttons.
        var btn = new Button
        {
            Alignment = HorizontalAlignment.Left,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            CustomMinimumSize = size
        };
        parent.AddChild(btn);

        btn.AddThemeFontSizeOverride("font_size", fontSize);
        btn.AddThemeColorOverride("font_color", highlightGold ? new Color("fff3b0") : new Color("e0fbfc"));
        btn.AddThemeColorOverride("font_hover_color", Colors.White);

        Color borderCol = highlightGold ? new Color("ffd166") : new Color("56cfe1");
        var normalStyle = BuildButtonStyle(new Color("132336"), borderCol, 4);
        var hoverStyle = BuildButtonStyle(new Color("1d3550"), borderCol.Lightened(0.2f), 5);
        var pressedStyle = BuildButtonStyle(new Color("0d1826"), borderCol, 4);
        var disabledStyle = BuildButtonStyle(new Color("101822"), new Color("3c4c5c"), 2);

        btn.AddThemeStyleboxOverride("normal", normalStyle);
        btn.AddThemeStyleboxOverride("hover", hoverStyle);
        btn.AddThemeStyleboxOverride("pressed", pressedStyle);
        btn.AddThemeStyleboxOverride("disabled", disabledStyle);
        btn.AddThemeStyleboxOverride("focus", hoverStyle);

        btn.Text = text;
        btn.Position = pos;
        btn.Size = size;
        return btn;
    }

    private static StyleBoxFlat BuildButtonStyle(Color bg, Color border, int leftAccentWidth)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = leftAccentWidth,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            ContentMarginLeft = 10,
            ContentMarginRight = 8,
            ContentMarginTop = 4,
            ContentMarginBottom = 4
        };
    }

    /// <summary>
    /// Stylized Forbidden Temple night backdrop matching GDD Figures 1.6-02..06.
    /// </summary>
    private partial class MenuBackdropCanvas : Control
    {
        // Kept strictly clear of top-left header badge/title/subtitle region (x=36..270, y=10..80)
        private static readonly Vector2[] StarCoords =
        [
            new(284, 24), new(328, 46), new(372, 26), new(420, 30),
            new(560, 44), new(605, 82), new(356, 74), new(582, 24), new(404, 84)
        ];

        public override void _Draw()
        {
            // Sky gradient bands
            DrawRect(new Rect2(0, 0, 640, 360), new Color("0c1624"), true);
            DrawRect(new Rect2(0, 120, 640, 120), new Color("112033"), true);
            DrawRect(new Rect2(0, 240, 640, 120), new Color("14273b"), true);

            // Pixel stars
            foreach (var s in StarCoords)
            {
                DrawRect(new Rect2(s, new Vector2(2, 2)), new Color(0.95f, 0.96f, 1.0f, 0.65f), true);
            }

            // Moon glow + disc on top-right
            DrawCircle(new Vector2(495, 62), 40f, new Color(0.97f, 0.82f, 0.42f, 0.12f));
            DrawCircle(new Vector2(495, 62), 27f, new Color("f7d06b"));

            // Distant mountain silhouette
            DrawPolygon(
                [new Vector2(0, 270), new Vector2(110, 200), new Vector2(240, 250), new Vector2(370, 185), new Vector2(520, 240), new Vector2(640, 195), new Vector2(640, 360), new Vector2(0, 360)],
                [new Color("162638")]);

            // Forbidden Temple pagoda silhouette on right side
            DrawPolygon(
                [new Vector2(412, 134), new Vector2(495, 96), new Vector2(578, 134)],
                [new Color("2c3e52")]);
            DrawRect(new Rect2(422, 134, 146, 12), new Color("364b62"), true);
            DrawRect(new Rect2(432, 146, 126, 214), new Color("1b2a3c"), true);
            // Temple columns
            for (int c = 0; c < 4; c++)
            {
                DrawRect(new Rect2(442 + c * 28, 154, 14, 150), new Color("25374c"), true);
            }
            // Subtle warm shrine glow inside temple entrance
            DrawRect(new Rect2(485, 224, 20, 42), new Color(0.98f, 0.80f, 0.30f, 0.28f), true);

            // Foreground pine silhouette along bottom
            Color pine = new("122a2a");
            float[] pineXs = [28, 72, 130, 210, 315, 385, 445, 540, 598];
            foreach (float px in pineXs)
            {
                DrawPolygon([new Vector2(px - 22, 360), new Vector2(px, 294), new Vector2(px + 22, 360)], [pine]);
            }

            // Outer frame hairline matching GDD wireframes
            DrawRect(new Rect2(10, 8, 620, 344), new Color(0.34f, 0.81f, 0.88f, 0.22f), false, 1.0f);
        }
    }
}
