using System;
using System.Linq;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Full Menu Navigation UI (GDD v1.0.1 §1.6.3 Wireframes 01..05, no Quick Match):
/// - 01 / Menu Chính (Một người, Nhiều người, Cài đặt, Thoát)
/// - 01B / Một Người (Solo, PvE vs Bot, QA Đền0)
/// - 02 / Nhiều Người (Tạo phòng LAN, Vào phòng LAN)
/// - 03 / Phòng LAN (P1..P4 cards, +Bot/-Bot, Đổi Nam/Nữ, Map A/B, Làm mới / Rời phòng, Bắt đầu)
/// - 04 / Vào Phòng LAN (IP format placeholder only — never prefilled — + optional Port)
/// - 05 / Cài Đặt (Nhạc nền, Hiệu ứng, Độ sáng, Quỹ đạo nhảy, Nhân vật mặc định, Điều khiển chuẩn D-09).
/// </summary>
public partial class MainMenu : Control
{
    public event Action? SoloPressed;
    public event Action<int>? PvePressed;
    public event Action<int>? Local2PPressed;
    public event Action? TempleQaPressed;
    public event Action? HostPressed;
    public event Action? ResetRoomPressed;
    public event Action<string, int>? JoinPressed;
    public event Action? LeavePressed;

    private NetSession _net = null!;
    private GameSettings _settings = null!;
    private string _message = "";
    private int _port;
    private Tuning _tuning = Tuning.GddPreset();
    private bool _enableAttractBackdrop = true;

    private Control _panelMain = null!, _panelSingle = null!, _panelMulti = null!, _panelLobby = null!, _panelJoin = null!, _panelSettings = null!;
    private readonly Label[] _slotLabels = new Label[4];
    private readonly Label[] _slotBadges = new Label[4];
    private Label _lobbyInfo = null!, _joinError = null!, _mainMsg = null!;
    private Button _btnAddBot = null!, _btnRemoveBot = null!, _btnStart = null!, _btnCombo = null!, _btnReset = null!;
    private Button _btnSingleBotDiff = null!, _btnMultiBotDiff = null!, _btnLobbyBotDiff = null!;
    private SpinBox _bots = null!, _local2pBots = null!;
    private LineEdit _ipInput = null!, _portInput = null!;
    private ColorRect _brightnessOverlay = null!;

    public void Setup(NetSession net, GameSettings settings, string message, int port, Tuning? tuning = null, bool enableAttractBackdrop = true)
    {
        _net = net;
        _settings = settings;
        _message = message;
        _port = port;
        _tuning = tuning ?? Tuning.GddPreset();
        _enableAttractBackdrop = enableAttractBackdrop;
    }

    public override void _Ready()
    {
        Size = new Vector2(640f, 360f);
        if (_enableAttractBackdrop)
        {
            var attract = new MenuAttractBackdrop { Name = "MenuAttractBackdrop" };
            attract.Setup(_tuning);
            AddChild(attract);
        }
        else
        {
            AddChild(new MenuBackdropCanvas { Size = new Vector2(640f, 360f), MouseFilter = Control.MouseFilterEnum.Ignore });
        }

        var title = new Label { Text = "BOUNCE BASH", Position = new Vector2(42f, 34f), Modulate = new Color("ffd166") };
        title.AddThemeFontSizeOverride("font_size", 22);
        AddChild(title);

        var sub = new Label { Text = "THE ADVENTURE TO THE FORBIDDEN TEMPLE  ·  v1.0.1", Position = new Vector2(42f, 60f), Modulate = new Color("8ecae6") };
        sub.AddThemeFontSizeOverride("font_size", 8);
        AddChild(sub);

        // Attach all 6 screen panels to live SceneTree BEFORE populating buttons/labels
        // so theme font_size and StyleBox margins resolve cleanly on every control (a09b22b T10 fix).
        _panelMain = new Control { Size = new Vector2(640f, 360f) };
        _panelSingle = new Control { Size = new Vector2(640f, 360f) };
        _panelMulti = new Control { Size = new Vector2(640f, 360f) };
        _panelLobby = new Control { Size = new Vector2(640f, 360f) };
        _panelJoin = new Control { Size = new Vector2(640f, 360f) };
        _panelSettings = new Control { Size = new Vector2(640f, 360f) };

        AddChild(_panelMain);
        AddChild(_panelSingle);
        AddChild(_panelMulti);
        AddChild(_panelLobby);
        AddChild(_panelJoin);
        AddChild(_panelSettings);

        BuildMainPanel(_panelMain);
        BuildSinglePanel(_panelSingle);
        BuildMultiPanel(_panelMulti);
        BuildLobbyPanel(_panelLobby);
        BuildJoinPanel(_panelJoin);
        BuildSettingsPanel(_panelSettings);

        _mainMsg = new Label
        {
            Text = _message,
            Position = new Vector2(42f, 294f),
            Size = new Vector2(556f, 20f),
            Modulate = new Color("ff8fa3"),
            Visible = _message.Length > 0,
        };
        _mainMsg.AddThemeFontSizeOverride("font_size", 9);
        AddChild(_mainMsg);

        _brightnessOverlay = new ColorRect { Size = new Vector2(640f, 360f), MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_brightnessOverlay);
        ApplyBrightness(_settings.Brightness);

        _net.LobbyChanged += RefreshLobby;
        _net.Failed += OnNetFailed;
        RefreshLocalBotDifficultyButtons();
        ShowPanel(_panelMain);
    }

    public override void _ExitTree()
    {
        _net.LobbyChanged -= RefreshLobby;
        _net.Failed -= OnNetFailed;
    }

    public void ShowLobby()
    {
        _mainMsg.Visible = false;
        ShowPanel(_panelLobby);
        RefreshLobby();
    }

    public void ShowJoinError(string msg)
    {
        ShowPanel(_panelJoin);
        _joinError.Text = msg;
        _joinError.Visible = true;
    }

    private void OnNetFailed(string msg)
    {
        if (_panelJoin.Visible) ShowJoinError(msg);
        else { _mainMsg.Text = msg; _mainMsg.Visible = true; ShowPanel(_panelMulti); }
    }

    public void ShowScreenByKey(string key)
    {
        switch (key)
        {
            case "main": ShowPanel(_panelMain); break;
            case "single": ShowPanel(_panelSingle); break;
            case "multi": ShowPanel(_panelMulti); break;
            case "lobby": ShowPanel(_panelLobby); break;
            case "join": ShowPanel(_panelJoin); break;
            case "settings": ShowPanel(_panelSettings); break;
        }
    }

    private void ShowPanel(Control target)
    {
        _panelMain.Visible = target == _panelMain;
        _panelSingle.Visible = target == _panelSingle;
        _panelMulti.Visible = target == _panelMulti;
        _panelLobby.Visible = target == _panelLobby;
        _panelJoin.Visible = target == _panelJoin;
        _panelSettings.Visible = target == _panelSettings;
        if (target != _panelMain) _mainMsg.Visible = false;
        if (target == _panelLobby) RefreshLobby();
    }

    private void BuildMainPanel(Control p)
    {
        AddBadge(p, "01 / MENU CHÍNH");

        MakeBtn(p, "MỘT NGƯỜI\nSolo vượt đền · PvE đấu AI Bot", new(42f, 96f), new(320f, 44f), true, 8).Pressed += () =>
        {
            _settings.Audio?.PlayUiCue();
            ShowPanel(_panelSingle);
        };
        MakeBtn(p, "NHIỀU NGƯỜI\n2 người 1 máy · Phòng LAN (2–4 người)", new(42f, 148f), new(320f, 44f), false, 8).Pressed += () =>
        {
            _settings.Audio?.PlayUiCue();
            ShowPanel(_panelMulti);
        };
        MakeBtn(p, "CÀI ĐẶT\nÂm thanh, độ sáng, nhân vật & điều khiển", new(42f, 200f), new(320f, 44f), false, 8).Pressed += () =>
        {
            _settings.Audio?.PlayUiCue();
            ShowPanel(_panelSettings);
        };
        MakeBtn(p, "THOÁT TRÒ CHƠI", new(42f, 252f), new(180f, 32f), false, 8).Pressed += () => GetTree().Quit();

        p.AddChild(new ColorRect { Color = new Color(0.04f, 0.07f, 0.12f, 0.80f), Position = new(42f, 322f), Size = new(556f, 22f) });
        var hint = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            ClipText = true,
            Modulate = new Color("cbd5e1"),
        };
        p.AddChild(hint);
        hint.AddThemeFontSizeOverride("font_size", 8);
        hint.Text = "A/D: Đi & Hướng  |  SPACE/W: Tích lực Min-Max-Min  |  Nhả + A/D: Nhảy  |  Nhả A/D: Hủy";
        hint.Position = new(48f, 327f);
        hint.Size = new(544f, 16f);
    }

    private void BuildSinglePanel(Control p)
    {
        AddBadge(p, "01B / MỘT NGƯỜI");

        MakeBtn(p, "SOLO — VƯỢT ĐỀN MỘT MÌNH\nCamera cuộn tới Roof Cap · Chạm Lọ Thuốc thắng", new(42f, 96f), new(348f, 46f), true, 8).Pressed += () => SoloPressed?.Invoke();

        MakeBtn(p, "PVE VS BOT — ĐẤU VỚI AI CỤC BỘ\nGiữ Đích 10s (Tranh chấp tạm dừng · Hết mạng loại)", new(42f, 152f), new(268f, 46f), true, 8).Pressed += () => PvePressed?.Invoke((int)_bots.Value);
        _bots = new SpinBox { MinValue = 1, MaxValue = 3, Value = 1, Prefix = "Bot:", Position = new(316f, 160f), Size = new(76f, 30f) };
        _bots.GetLineEdit().AddThemeFontSizeOverride("font_size", 10);
        p.AddChild(_bots);
        _btnSingleBotDiff = MakeBtn(p, "ĐỘ KHÓ: TRUNG BÌNH", new(400f, 160f), new(176f, 30f), false, 8);
        _btnSingleBotDiff.Pressed += CycleLocalBotDifficulty;

        MakeBtn(p, "[QA] ĐỀN0 & GOALZONE (3 NHÂN VẬT)\nThử ngay Đỉnh Đền: GoalZone 10s, Bệ sập T, Bề mặt trơn L", new(42f, 208f), new(348f, 44f), false, 8).Pressed += () => TempleQaPressed?.Invoke();
        MakeBtn(p, "← QUAY LẠI MENU CHÍNH", new(42f, 294f), new(204f, 32f), false, 8).Pressed += () => ShowPanel(_panelMain);
    }

    private void BuildMultiPanel(Control p)
    {
        AddBadge(p, "02 / NHIỀU NGƯỜI");

        MakeBtn(p, "2 NGƯỜI 1 MÁY (OFFLINE)\nP1: A/D+W/Space · P2: ←/→+↑", new(42f, 92f), new(268f, 48f), true, 8).Pressed += () => Local2PPressed?.Invoke((int)_local2pBots.Value);
        _local2pBots = new SpinBox { MinValue = 0, MaxValue = 2, Value = 0, Prefix = "Bot:", Position = new(316f, 101f), Size = new(76f, 30f) };
        _local2pBots.GetLineEdit().AddThemeFontSizeOverride("font_size", 10);
        p.AddChild(_local2pBots);
        _btnMultiBotDiff = MakeBtn(p, "ĐỘ KHÓ: TRUNG BÌNH", new(400f, 101f), new(176f, 30f), false, 8);
        _btnMultiBotDiff.Pressed += CycleLocalBotDifficulty;

        MakeBtn(p, $"TẠO PHÒNG LAN (CỔNG {_port})\nChủ phòng (P1) · Hỗ trợ Bot Fill tới 4 slot", new(42f, 150f), new(350f, 48f), true, 8).Pressed += () => HostPressed?.Invoke();
        MakeBtn(p, "VÀO PHÒNG LAN\nNhập địa chỉ IP mạng nội bộ của Chủ phòng", new(42f, 208f), new(350f, 48f), false, 8).Pressed += () =>
        {
            _ipInput.Text = ""; // Clear any IP so user sees format placeholder cleanly (v0.1)
            _joinError.Visible = false;
            ShowPanel(_panelJoin);
        };
        MakeBtn(p, "← QUAY LẠI MENU CHÍNH", new(42f, 294f), new(204f, 32f), false, 8).Pressed += () => ShowPanel(_panelMain);
    }

    private void BuildLobbyPanel(Control p)
    {
        AddBadge(p, "03 / PHÒNG CHỜ LAN");

        p.AddChild(new ColorRect { Color = new Color(0.07f, 0.11f, 0.17f, 0.90f), Position = new(38f, 86f), Size = new(340f, 162f) });
        for (int i = 0; i < 4; i++)
        {
            float rowY = 94f + i * 37f;
            p.AddChild(new ColorRect { Color = new Color("152333"), Position = new(44f, rowY), Size = new(328f, 31f) });
            p.AddChild(new ColorRect { Color = PlayerView.Palette[i], Position = new(48f, rowY + 4f), Size = new(26f, 23f) });
            var pt = new Label { Text = $"P{i + 1}", Position = new(48f, rowY + 8f), Size = new(26f, 16f), HorizontalAlignment = HorizontalAlignment.Center, Modulate = new Color("0b0f19") };
            pt.AddThemeFontSizeOverride("font_size", 9);
            p.AddChild(pt);

            var lbl = new Label { Position = new(82f, rowY + 8f), Size = new(208f, 16f), ClipText = true, Modulate = new Color("e9ecef") };
            lbl.AddThemeFontSizeOverride("font_size", 8);
            p.AddChild(lbl);
            _slotLabels[i] = lbl;

            var badge = new Label { Position = new(296f, rowY + 8f), Size = new(70f, 16f), HorizontalAlignment = HorizontalAlignment.Right, ClipText = true };
            badge.AddThemeFontSizeOverride("font_size", 8);
            p.AddChild(badge);
            _slotBadges[i] = badge;
        }

        p.AddChild(new ColorRect { Color = new Color(0.08f, 0.13f, 0.20f, 0.92f), Position = new(390f, 86f), Size = new(212f, 118f) });
        _lobbyInfo = new Label { Position = new(398f, 92f), Size = new(198f, 108f), AutowrapMode = TextServer.AutowrapMode.WordSmart, ClipText = true, Modulate = new Color("d8f3dc") };
        _lobbyInfo.AddThemeFontSizeOverride("font_size", 8);
        p.AddChild(_lobbyInfo);

        _btnAddBot = MakeBtn(p, "+ THÊM BOT", new(390f, 212f), new(102f, 28f), false, 8);
        _btnAddBot.Pressed += () => _net.AddBot();

        _btnRemoveBot = MakeBtn(p, "- XÓA BOT", new(500f, 212f), new(102f, 28f), false, 8);
        _btnRemoveBot.Pressed += () => _net.RemoveBot();

        MakeBtn(p, "ĐỔI NHÂN VẬT (NAM/NỮ)", new(38f, 256f), new(166f, 28f), false, 8).Pressed += () => _net.ToggleLocalGender();

        _btnCombo = MakeBtn(p, "MAP: NGẪU NHIÊN (A/B)", new(212f, 256f), new(166f, 28f), false, 8);
        _btnCombo.Pressed += () =>
        {
            if (!_net.IsHost) return;
            var next = _net.LobbyCombination switch
            {
                MapCombination.Random => MapCombination.CombinationA,
                MapCombination.CombinationA => MapCombination.CombinationB,
                _ => MapCombination.Random,
            };
            _settings.SelectedCombination = next;
            _net.SetCombination(next);
        };

        _btnLobbyBotDiff = MakeBtn(p, "ĐỘ KHÓ BOT: TRUNG BÌNH", new(390f, 246f), new(212f, 28f), false, 8);
        _btnLobbyBotDiff.Pressed += () =>
        {
            if (!_net.IsHost) return;
            var next = NextBotDifficulty(_net.LobbyBotDifficulty);
            _settings.SelectedBotDifficulty = next;
            RefreshLocalBotDifficultyButtons();
            _net.SetBotDifficulty(next);
        };

        _btnStart = MakeBtn(p, "BẮT ĐẦU VÁN ĐẤU", new(390f, 282f), new(212f, 40f), true, 9);
        _btnStart.Pressed += () => _net.StartMatch(System.Environment.TickCount & 0x7FFFFFFF);

        MakeBtn(p, "← RỜI PHÒNG", new(38f, 294f), new(166f, 28f), false, 8).Pressed += () => LeavePressed?.Invoke();

        _btnReset = MakeBtn(p, "LÀM MỚI PHÒNG", new(212f, 294f), new(166f, 28f), false, 8);
        _btnReset.Pressed += () => ResetRoomPressed?.Invoke();
    }

    private void BuildJoinPanel(Control p)
    {
        AddBadge(p, "04 / VÀO PHÒNG LAN");

        p.AddChild(new ColorRect { Color = new Color("ffd166"), Position = new(118f, 90f), Size = new(384f, 224f) });
        p.AddChild(new ColorRect { Color = new Color("132030"), Position = new(120f, 92f), Size = new(380f, 220f) });

        var mt = new Label { Text = "KẾT NỐI PHÒNG LAN", Position = new(140f, 102f), Size = new(340f, 20f), Modulate = new Color("ffd166") };
        mt.AddThemeFontSizeOverride("font_size", 12);
        p.AddChild(mt);

        var lip = new Label { Text = "ĐỊA CHỈ IP CHỦ PHÒNG (BẮT BUỘC):", Position = new(140f, 126f), Size = new(340f, 16f), Modulate = new Color("a8dadc") };
        lip.AddThemeFontSizeOverride("font_size", 9);
        p.AddChild(lip);

        _ipInput = new LineEdit { Text = "", PlaceholderText = "Format: 192.168.1.x / 100.xxx.xxx.xxx", Position = new(140f, 144f), Size = new(340f, 26f) };
        _ipInput.AddThemeFontSizeOverride("font_size", 10);
        p.AddChild(_ipInput);

        var lp = new Label { Text = $"CỔNG (TÙY CHỌN — Mặc định {_port}):", Position = new(140f, 178f), Size = new(340f, 16f), Modulate = new Color("a8dadc") };
        lp.AddThemeFontSizeOverride("font_size", 9);
        p.AddChild(lp);

        _portInput = new LineEdit { Text = "", PlaceholderText = $"Để trống để dùng cổng {_port}", Position = new(140f, 196f), Size = new(340f, 26f) };
        _portInput.AddThemeFontSizeOverride("font_size", 10);
        p.AddChild(_portInput);

        _joinError = new Label { Text = "", Position = new(140f, 226f), Size = new(340f, 18f), ClipText = true, Modulate = new Color("ff6b6b"), Visible = false };
        _joinError.AddThemeFontSizeOverride("font_size", 8);
        p.AddChild(_joinError);

        MakeBtn(p, "KẾT NỐI", new(140f, 250f), new(160f, 36f), true, 9).Pressed += () =>
        {
            string ip = _ipInput.Text.Trim();
            if (string.IsNullOrEmpty(ip)) { ShowJoinError("Vui lòng nhập địa chỉ IP của Chủ phòng."); return; }
            int port = _port;
            if (!string.IsNullOrWhiteSpace(_portInput.Text) && (!int.TryParse(_portInput.Text.Trim(), out port) || port < 1 || port > 65535))
            {
                ShowJoinError("Cổng không hợp lệ (1–65535).");
                return;
            }
            _joinError.Visible = false;
            JoinPressed?.Invoke(ip, port);
        };
        MakeBtn(p, "HỦY", new(320f, 250f), new(160f, 36f), false, 9).Pressed += () => ShowPanel(_panelMulti);
    }

    private void BuildSettingsPanel(Control p)
    {
        AddBadge(p, "05 / CÀI ĐẶT");

        p.AddChild(new ColorRect { Color = new Color(0.08f, 0.13f, 0.20f, 0.90f), Position = new(42f, 92f), Size = new(348f, 224f) });
        Label mLbl = null!, sLbl = null!, bLbl = null!;
        AddSlider(p, "NHẠC NỀN", 106f, _settings.MusicVolume, out mLbl, v => { _settings.MusicVolume = v; mLbl.Text = $"{Mathf.RoundToInt(v * 100f)}%"; });
        AddSlider(p, "HIỆU ỨNG", 142f, _settings.SfxVolume, out sLbl, v => { _settings.SfxVolume = v; sLbl.Text = $"{Mathf.RoundToInt(v * 100f)}%"; });
        AddSlider(p, "ĐỘ SÁNG", 178f, Mathf.Clamp((_settings.Brightness - 0.65f) / 0.65f, 0f, 1f), out bLbl, v =>
        {
            float bright = Mathf.Lerp(0.65f, 1.30f, v);
            _settings.Brightness = bright;
            bLbl.Text = $"{Mathf.RoundToInt(bright * 100f)}%";
            ApplyBrightness(bright);
        });
        bLbl.Text = $"{Mathf.RoundToInt(_settings.Brightness * 100f)}%";

        var btnTraj = MakeBtn(p, _settings.ShowTrajectoryPreview ? "QUỸ ĐẠO DỰ ĐOÁN NHẢY: BẬT" : "QUỸ ĐẠO DỰ ĐOÁN NHẢY: TẮT", new(54f, 214f), new(322f, 28f), false, 8);
        btnTraj.Pressed += () =>
        {
            _settings.ShowTrajectoryPreview = !_settings.ShowTrajectoryPreview;
            btnTraj.Text = _settings.ShowTrajectoryPreview ? "QUỸ ĐẠO DỰ ĐOÁN NHẢY: BẬT" : "QUỸ ĐẠO DỰ ĐOÁN NHẢY: TẮT";
        };

        var btnGender = MakeBtn(p, GenderText(_settings.LocalGender), new(54f, 248f), new(322f, 28f), false, 8);
        btnGender.Pressed += () =>
        {
            _settings.LocalGender = _settings.LocalGender == CharacterGender.Male ? CharacterGender.Female : CharacterGender.Male;
            btnGender.Text = GenderText(_settings.LocalGender);
        };

        var ctl = new Label
        {
            Text = "ĐIỀU KHIỂN: A/D (Đi & Chọn hướng) · SPACE/W (Tích lực) · Nhả A/D trước: Hủy",
            Position = new(54f, 286f),
            Size = new(324f, 20f),
            ClipText = true,
            Modulate = new Color("a8dadc"),
        };
        ctl.AddThemeFontSizeOverride("font_size", 8);
        p.AddChild(ctl);

        MakeBtn(p, "ÁP DỤNG", new(414f, 224f), new(180f, 38f), true, 9).Pressed += () => { _settings.Audio?.PlayUiCue(); ShowPanel(_panelMain); };
        MakeBtn(p, "QUAY LẠI", new(414f, 272f), new(180f, 38f), false, 9).Pressed += () => ShowPanel(_panelMain);
    }

    private static string GenderText(CharacterGender g) =>
        g == CharacterGender.Female ? "NHÂN VẬT MẶC ĐỊNH: NỮ (FEMALE)" : "NHÂN VẬT MẶC ĐỊNH: NAM (MALE)";

    private void ApplyBrightness(float brightness)
    {
        if (_brightnessOverlay is null) return;
        _brightnessOverlay.Color = brightness < 1f
            ? new Color(0f, 0f, 0f, Mathf.Clamp((1f - brightness) * 0.85f, 0f, 0.45f))
            : new Color(1f, 1f, 1f, Mathf.Clamp((brightness - 1f) * 0.35f, 0f, 0.15f));
    }

    private void RefreshLobby()
    {
        if (_lobbyInfo is null || !_panelLobby.Visible) return;
        bool host = _net.IsHost;
        int bots = _net.Slots.Count(id => id == 0);

        for (int i = 0; i < 4; i++)
        {
            if (i < _net.Slots.Count)
            {
                long id = _net.Slots[i];
                var gender = i < _net.Genders.Count ? _net.Genders[i] : CharacterGender.Male;
                string gStr = gender == CharacterGender.Female ? "Nữ" : "Nam";
                string who = id == 0 ? "AI BOT" : (id == 1 ? "CHỦ PHÒNG" : $"NGƯỜI CHƠI #{id % 10000}");
                string you = id == _net.LocalId ? " (BẠN)" : "";
                _slotLabels[i].Text = $"{who}{you} · [{gStr}]";
                _slotLabels[i].Modulate = id == 0 ? new Color("90e0ef") : new Color("f8f9fa");
                _slotBadges[i].Text = id == 0 ? "[AI/BOT]" : "[HUMAN]";
                _slotBadges[i].Modulate = id == 0 ? new Color("ffd166") : new Color("80ed99");
            }
            else
            {
                _slotLabels[i].Text = "CHỜ NGƯỜI CHƠI...";
                _slotLabels[i].Modulate = new Color("6c757d");
                _slotBadges[i].Text = "";
            }
        }

        _btnCombo.Text = _net.LobbyCombination switch
        {
            MapCombination.CombinationA => "MAP: A (RỪNG→NÚI→ĐỀN)",
            MapCombination.CombinationB => "MAP: B (NÚI→RỪNG→ĐỀN)",
            _ => "MAP: NGẪU NHIÊN (A/B)",
        };
        _btnCombo.Disabled = !host;

        _btnLobbyBotDiff.Text = $"ĐỘ KHÓ BOT: {BotDifficultyLabel(_net.LobbyBotDifficulty)}";
        _btnLobbyBotDiff.Disabled = !host;

        _lobbyInfo.Text = host
            ? $"IP LAN: {NetSession.GetLocalIpsText()}\nCổng: {_net.ActivePort}\nLuật: Giữ Đích 10s (D-01)\nSĩ số: {_net.Slots.Count}/4 (Bot: {bots})\nĐộ khó Bot: {BotDifficultyLabel(_net.LobbyBotDifficulty)}"
            : $"Đã kết nối tới phòng LAN\nSĩ số: {_net.Slots.Count}/4 · Bot: {BotDifficultyLabel(_net.LobbyBotDifficulty)}\nĐang chờ Chủ phòng bắt đầu...";

        _btnAddBot.Visible = _btnRemoveBot.Visible = _btnStart.Visible = _btnReset.Visible = host;
        _btnAddBot.Disabled = _net.Slots.Count >= NetSession.MaxPlayers;
        _btnRemoveBot.Disabled = bots == 0;
        _btnStart.Disabled = _net.Slots.Count < 2;
    }

    private void CycleLocalBotDifficulty()
    {
        _settings.Audio?.PlayUiCue();
        _settings.SelectedBotDifficulty = NextBotDifficulty(_settings.SelectedBotDifficulty);
        RefreshLocalBotDifficultyButtons();
    }

    private void RefreshLocalBotDifficultyButtons()
    {
        string text = $"ĐỘ KHÓ: {BotDifficultyLabel(_settings.SelectedBotDifficulty)}";
        if (_btnSingleBotDiff is not null) _btnSingleBotDiff.Text = text;
        if (_btnMultiBotDiff is not null) _btnMultiBotDiff.Text = text;
    }

    private static BotDifficulty NextBotDifficulty(BotDifficulty d) => d switch
    {
        BotDifficulty.Easy => BotDifficulty.Medium,
        BotDifficulty.Medium => BotDifficulty.Hard,
        _ => BotDifficulty.Easy,
    };

    private static string BotDifficultyLabel(BotDifficulty d) => d switch
    {
        BotDifficulty.Easy => "DỄ",
        BotDifficulty.Hard => "KHÓ",
        _ => "TRUNG BÌNH",
    };

    private static void AddSlider(Control p, string label, float y, float init, out Label valLbl, Action<float> onChanged)
    {
        var l = new Label { Text = label, Position = new(54f, y), Size = new(88f, 20f), Modulate = new Color("f1faee") };
        l.AddThemeFontSizeOverride("font_size", 9);
        p.AddChild(l);

        var slider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = init, Position = new(146f, y + 2f), Size = new(182f, 16f) };
        slider.ValueChanged += v => onChanged((float)v);
        p.AddChild(slider);

        var vl = new Label { Text = $"{Mathf.RoundToInt(init * 100f)}%", Position = new(334f, y), Size = new(44f, 20f), HorizontalAlignment = HorizontalAlignment.Right, Modulate = new Color("ffd166") };
        vl.AddThemeFontSizeOverride("font_size", 9);
        p.AddChild(vl);
        valLbl = vl;
    }

    private static void AddBadge(Control p, string text)
    {
        p.AddChild(new ColorRect { Color = new Color("162638"), Position = new(42f, 12f), Size = new(170f, 20f) });
        p.AddChild(new ColorRect { Color = new Color("56cfe1"), Position = new(42f, 12f), Size = new(3f, 20f) });
        var l = new Label { Text = text, Position = new(50f, 15f), Modulate = new Color("8ecae6") };
        l.AddThemeFontSizeOverride("font_size", 9);
        p.AddChild(l);
    }

    private static Button MakeBtn(Control p, string text, Vector2 pos, Vector2 size, bool gold, int fontSize = 9)
    {
        var b = new Button
        {
            Alignment = HorizontalAlignment.Left,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            CustomMinimumSize = size,
        };
        p.AddChild(b);
        b.AddThemeFontSizeOverride("font_size", fontSize);
        b.AddThemeColorOverride("font_color", gold ? new Color("fff3b0") : new Color("e0fbfc"));
        Color border = gold ? new Color("ffd166") : new Color("56cfe1");
        var normal = new StyleBoxFlat { BgColor = new Color("132336"), BorderColor = border, BorderWidthLeft = 4, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1, ContentMarginLeft = 10, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4 };
        var hover = new StyleBoxFlat { BgColor = new Color("1d3550"), BorderColor = border.Lightened(0.2f), BorderWidthLeft = 5, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1, ContentMarginLeft = 10, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4 };
        b.AddThemeStyleboxOverride("normal", normal);
        b.AddThemeStyleboxOverride("hover", hover);
        b.AddThemeStyleboxOverride("pressed", normal);
        b.AddThemeStyleboxOverride("focus", hover);
        b.AddThemeStyleboxOverride("disabled", new StyleBoxFlat { BgColor = new Color("101822"), BorderColor = new Color("3c4c5c"), BorderWidthLeft = 2, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1, ContentMarginLeft = 10 });
        b.Text = text;
        b.Position = pos;
        b.Size = size;
        return b;
    }

    private partial class MenuBackdropCanvas : Control
    {
        private static readonly Vector2[] Stars =
        {
            new(58, 26), new(188, 42), new(284, 24), new(368, 52), new(420, 30),
            new(560, 44), new(605, 82), new(340, 96), new(142, 86), new(246, 68),
        };

        public override void _Draw()
        {
            DrawRect(new Rect2(0, 0, 640, 360), new Color("0c1624"), true);
            DrawRect(new Rect2(0, 120, 640, 120), new Color("112033"), true);
            DrawRect(new Rect2(0, 240, 640, 120), new Color("14273b"), true);
            foreach (var s in Stars) DrawRect(new Rect2(s, new Vector2(2, 2)), new Color(0.95f, 0.96f, 1f, 0.65f), true);

            DrawCircle(new Vector2(495, 62), 40f, new Color(0.97f, 0.82f, 0.42f, 0.12f));
            DrawCircle(new Vector2(495, 62), 27f, new Color("f7d06b"));

            DrawPolygon(new[] { new Vector2(0, 270), new Vector2(110, 200), new Vector2(240, 250), new Vector2(370, 185), new Vector2(520, 240), new Vector2(640, 195), new Vector2(640, 360), new Vector2(0, 360) }, new[] { new Color("162638") });
            DrawPolygon(new[] { new Vector2(412, 134), new Vector2(495, 96), new Vector2(578, 134) }, new[] { new Color("2c3e52") });
            DrawRect(new Rect2(422, 134, 146, 12), new Color("364b62"), true);
            DrawRect(new Rect2(432, 146, 126, 214), new Color("1b2a3c"), true);
            for (int c = 0; c < 4; c++) DrawRect(new Rect2(442 + c * 28, 154, 14, 150), new Color("25374c"), true);
            DrawRect(new Rect2(485, 224, 20, 42), new Color(0.98f, 0.80f, 0.30f, 0.28f), true);

            foreach (float px in new[] { 28f, 72f, 130f, 210f, 315f, 385f, 445f, 540f, 598f })
                DrawPolygon(new[] { new Vector2(px - 22, 360), new Vector2(px, 294), new Vector2(px + 22, 360) }, new[] { new Color("122a2a") });

            DrawRect(new Rect2(10, 8, 620, 344), new Color(0.34f, 0.81f, 0.88f, 0.22f), false, 1f);
        }
    }
}
