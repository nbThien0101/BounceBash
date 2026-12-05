using System;
using System.Linq;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Root of the game (res://src/Scenes/Main.tscn, node "Main"). Owns <see cref="NetSession"/>,
/// <see cref="AudioManager"/>, <see cref="GameSettings"/>, and swaps cleanly between Menu and Match.
/// </summary>
public partial class Main : Node
{
    private const string TuningPath = "res://assets/data/tuning_default.tres";

    private Tuning _t = Tuning.GddPreset();
    private readonly GameSettings _settings = new();
    private NetSession _net = null!;
    private AudioManager _audio = null!;
    private Node? _screen;
    private MatchSetup? _lastOffline;
    private int _seed = 2026;

    private string _argMode = "";
    private string _argChunk = "Forest0";
    private int _argBots = -1;
    private string _argIp = "127.0.0.1";
    private int _argAutostart;
    private bool _argAutopilot;

    public override void _Ready()
    {
        InputSetup.EnsureActions();
        if (ResourceLoader.Exists(TuningPath) && GD.Load<TuningConfig>(TuningPath) is { } cfg) _t = cfg.ToCore();
        else GD.PushWarning($"Tuning resource missing at {TuningPath}; using GDD preset.");

        _audio = new AudioManager { Name = "AudioManager" };
        AddChild(_audio);
        _settings.Audio = _audio;
        _audio.SyncBusVolumes(_settings.MusicVolume, _settings.SfxVolume);

        _net = new NetSession { Name = "NetSession" };
        AddChild(_net);
        _net.MatchStarted += OnNetMatchStarted;
        _net.Failed += msg => ShowMenu(msg);
        _net.HostLost += () => ShowMenu("Host đã thoát hoặc đóng phòng.");
        _net.ReturnedToLobby += OnNetReturnedToLobby;
        _net.LobbyChanged += TryAutostart;

        if (DebugCapture.Requested) AddChild(new DebugCapture { Name = "DebugCapture" });

        ParseArgs();
        if (string.IsNullOrEmpty(_argMode))
        {
            float dt = (float)(1.0 / Engine.PhysicsTicksPerSecond);
            System.Threading.Tasks.Task.Run(() =>
            {
                var lvlA = ModuleCatalog.BuildTower(MapCombination.CombinationA, 2026, out _);
                MatchRunner.GetOrBuildNav(lvlA, _t, dt);
                var lvlB = ModuleCatalog.BuildTower(MapCombination.CombinationB, 2026, out _);
                MatchRunner.GetOrBuildNav(lvlB, _t, dt);
            });
        }
        switch (_argMode)
        {
            case "solo": StartOffline(MatchMode.Solo, 0); break;
            case "pve": StartOffline(MatchMode.Versus, _argBots < 0 ? 1 : _argBots); break;
            case "local2p": StartLocal2P(_argBots < 0 ? 0 : _argBots); break;
            case "qa_temple": StartTempleQa(); break;
            case "greybox": StartGreybox(_argChunk, _argBots < 0 ? 0 : _argBots); break;
            case "host":
                DoHost();
                for (int i = 0; i < Math.Max(0, _argBots); i++) _net.AddBot();
                break;
            case "join": DoJoin(_argIp, _t.LanPort); break;
            case "verify_godot": RunGodotVerify(); break;
            default: ShowMenu(""); break;
        }
    }

    private void ParseArgs()
    {
        foreach (string a in OS.GetCmdlineUserArgs())
        {
            string v = a.Contains('=') ? a[(a.IndexOf('=') + 1)..] : "";
            if (a.StartsWith("--mode=")) _argMode = v;
            else if (a.StartsWith("--chunk=")) _argChunk = v;
            else if (a.StartsWith("--bots=")) _argBots = int.Parse(v);
            else if (a.StartsWith("--ip=")) _argIp = v;
            else if (a.StartsWith("--autostart=")) _argAutostart = int.Parse(v);
            else if (a == "--autopilot") _argAutopilot = true;
            else if (a == "--combo=A") _settings.SelectedCombination = MapCombination.CombinationA;
            else if (a == "--combo=B") _settings.SelectedCombination = MapCombination.CombinationB;
            else if (a.StartsWith("--bot-diff="))
            {
                _settings.SelectedBotDifficulty = v.ToLowerInvariant() switch
                {
                    "easy" => BotDifficulty.Easy,
                    "hard" => BotDifficulty.Hard,
                    _ => BotDifficulty.Medium,
                };
            }
        }
    }

    private void ShowMenu(string message)
    {
        _audio.SetMusicForSector(0, false, false);
        var menu = new MainMenu();
        menu.Setup(_net, _settings, message, _t.LanPort, _t, enableAttractBackdrop: true);
        menu.SoloPressed += () => StartOffline(MatchMode.Solo, 0);
        menu.PvePressed += bots => StartOffline(MatchMode.Versus, bots);
        menu.Local2PPressed += StartLocal2P;
        menu.TempleQaPressed += StartTempleQa;
        menu.HostPressed += DoHost;
        menu.ResetRoomPressed += DoResetHostRoom;
        menu.JoinPressed += DoJoin;
        menu.LeavePressed += () => { _net.Leave(); ShowMenu(""); };
        Swap(menu);
        DisplayServer.WindowSetTitle("Bounce Bash — v1.0.1");
    }

    private void DoHost()
    {
        Error err = _net.Host(_t.LanPort, _settings.LocalGender, _settings.SelectedCombination, _settings.SelectedBotDifficulty);
        if (err != Error.Ok) { ShowMenu($"Không mở được phòng (cổng {_t.LanPort}): {err}"); return; }
        if (_screen is not MainMenu) ShowMenu("");
        ((MainMenu)_screen!).ShowLobby();
        DisplayServer.WindowSetTitle("Bounce Bash — HOST");
    }

    private void DoResetHostRoom()
    {
        if (!_net.IsHost) return;
        _net.Leave();
        DoHost();
    }

    private void DoJoin(string ip, int port)
    {
        Error err = _net.Join(ip, port, _settings.LocalGender);
        if (err != Error.Ok)
        {
            if (_screen is MainMenu mm) mm.ShowJoinError($"Không kết nối được {ip}:{port} ({err}).");
            else ShowMenu($"Không kết nối được {ip}:{port}.");
            return;
        }
        if (_screen is not MainMenu) ShowMenu("");
        ((MainMenu)_screen!).ShowLobby();
        DisplayServer.WindowSetTitle("Bounce Bash — CLIENT");
    }

    private void OnNetReturnedToLobby()
    {
        if (_screen is MatchRunner) ShowLobbyScreen();
    }

    private void ShowLobbyScreen()
    {
        ShowMenu("");
        if (_screen is MainMenu mm) mm.ShowLobby();
        DisplayServer.WindowSetTitle(_net.IsHost ? "Bounce Bash — HOST" : "Bounce Bash — CLIENT");
    }

    private void TryAutostart()
    {
        if (_argAutostart <= 0 || !_net.IsHost || _screen is MatchRunner) return;
        if (_net.Slots.Count(id => id != 0) >= _argAutostart) _net.StartMatch(_seed++);
    }

    private void StartOffline(MatchMode mode, int bots)
    {
        var roster = new PlayerSlot[1 + bots];
        roster[0] = new PlayerSlot("P1", false, _settings.LocalGender);
        for (int i = 1; i < roster.Length; i++)
        {
            var g = i % 2 == 1 ? CharacterGender.Female : CharacterGender.Male;
            roster[i] = new PlayerSlot($"P{i + 1}", true, g);
        }
        var setup = new MatchSetup(mode, roster, new long[roster.Length], 0, NetRole.Offline, _argAutopilot, _seed++, _settings.SelectedCombination, BotDifficulty: _settings.SelectedBotDifficulty);
        _lastOffline = setup;
        StartRunner(setup);
    }

    private void StartLocal2P(int extraBots)
    {
        int bots = Math.Clamp(extraBots, 0, 2);
        var roster = new PlayerSlot[2 + bots];
        roster[0] = new PlayerSlot("P1", false, _settings.LocalGender);
        roster[1] = new PlayerSlot("P2", false, _settings.LocalGender == CharacterGender.Male ? CharacterGender.Female : CharacterGender.Male);
        for (int i = 2; i < roster.Length; i++)
        {
            var g = i % 2 == 1 ? CharacterGender.Female : CharacterGender.Male;
            roster[i] = new PlayerSlot($"P{i + 1}", true, g);
        }
        var setup = new MatchSetup(MatchMode.Versus, roster, new long[roster.Length], 0, NetRole.Offline, _argAutopilot, _seed++, _settings.SelectedCombination, LocalP2Index: 1, BotDifficulty: _settings.SelectedBotDifficulty);
        _lastOffline = setup;
        StartRunner(setup);
        DisplayServer.WindowSetTitle("Bounce Bash — 2 NGƯỜI 1 MÁY");
    }

    private void StartTempleQa()
    {
        var roster = new[]
        {
            new PlayerSlot("P1", false, _settings.LocalGender),
            new PlayerSlot("P2", true, CharacterGender.Female),
            new PlayerSlot("P3", true, CharacterGender.Male),
        };
        var setup = new MatchSetup(MatchMode.Versus, roster, new long[3], 0, NetRole.Offline, _argAutopilot, _seed++, _settings.SelectedCombination, StartInTempleQa: true, BotDifficulty: _settings.SelectedBotDifficulty);
        _lastOffline = setup;
        StartRunner(setup);
    }

    private void StartGreybox(string chunkId, int bots)
    {
        var level = ModuleCatalog.BuildGreyboxChunk(chunkId);
        int clampedBots = Math.Clamp(bots, 0, 3);
        var mode = clampedBots > 0 ? MatchMode.Versus : MatchMode.Solo;
        var roster = new PlayerSlot[1 + clampedBots];
        roster[0] = new PlayerSlot("P1", false, _settings.LocalGender);
        for (int i = 1; i < roster.Length; i++)
        {
            var g = i % 2 == 1 ? CharacterGender.Female : CharacterGender.Male;
            roster[i] = new PlayerSlot($"P{i + 1}", true, g);
        }
        var setup = new MatchSetup(mode, roster, new long[roster.Length], 0, NetRole.Offline, _argAutopilot, _seed++, MapCombination.CombinationA, GreyboxChunkId: chunkId, BotDifficulty: _settings.SelectedBotDifficulty);
        _lastOffline = setup;
        StartRunner(setup, level);
        DisplayServer.WindowSetTitle($"Bounce Bash — GREYBOX ({chunkId})");
    }

    private void OnNetMatchStarted(long[] slots, CharacterGender[] genders, MapCombination combo, BotDifficulty botDifficulty, int seed)
    {
        var roster = slots.Select((id, i) => new PlayerSlot(
            $"P{i + 1}",
            id == 0,
            i < genders.Length ? genders[i] : CharacterGender.Male)).ToArray();
        int local = Array.IndexOf(slots, _net.LocalId);
        var role = _net.IsHost ? NetRole.Host : NetRole.Client;
        StartRunner(new MatchSetup(MatchMode.Versus, roster, slots, local, role, _argAutopilot, seed, combo, BotDifficulty: botDifficulty));
    }

    private void StartRunner(MatchSetup setup, LevelData? overrideLevel = null)
    {
        LevelData level;
        MatchSetup resolvedSetup;
        if (overrideLevel is not null)
        {
            level = overrideLevel;
            resolvedSetup = setup;
        }
        else
        {
            level = ModuleCatalog.BuildTower(setup.Combination, setup.Seed, out var resolvedCombo);
            resolvedSetup = setup with { Combination = resolvedCombo };
        }

        var runner = new MatchRunner();
        runner.Setup(resolvedSetup, level, _t, setup.Role == NetRole.Offline ? null : _net, _audio, _settings);
        runner.RestartRequested += () =>
        {
            if (setup.Role == NetRole.Host)
            {
                if (_net.HasPeerLeftSinceMatchStart || !_net.CanStartMatch)
                {
                    string detail = _net.CanStartMatch
                        ? "Một số người chơi khác đã thoát phòng LAN.\nBấm OK để quay về phòng chờ LAN cập nhật danh sách."
                        : "Các người chơi khác đã thoát phòng LAN.\nBấm OK để quay về phòng chờ LAN (Chủ phòng).";
                    runner.ShowPeerLeftPopup("NGƯỜI CHƠI KHÁC ĐÃ THOÁT PHÒNG", detail);
                }
                else
                {
                    _net.StartMatch(_seed++);
                }
            }
            else if (setup.Role == NetRole.Offline && _lastOffline is not null)
            {
                var nextLevel = _lastOffline.GreyboxChunkId is { Length: > 0 } gid ? ModuleCatalog.BuildGreyboxChunk(gid) : null;
                StartRunner(_lastOffline with { Seed = _seed++ }, nextLevel);
            }
        };
        runner.ReturnToLobbyRequested += () =>
        {
            if (_net.IsHost) _net.ReturnToLobby();
            else ShowLobbyScreen();
        };
        runner.ExitRequested += () => { _net.Leave(); ShowMenu(""); };
        Swap(runner);
    }

    private void RunGodotVerify()
    {
        bool ok = true;
        void Check(bool cond, string msg)
        {
            if (!cond) { ok = false; GD.PushError("[VERIFY_GODOT FAIL] " + msg); }
            else GD.Print("[VERIFY_GODOT OK] " + msg);
        }

        Check(_audio.LoadedStreamCount == 31, $"AudioManager loaded all 31 audio streams (actual={_audio.LoadedStreamCount})");
        Check(AudioServer.GetBusIndex(AudioManager.BusMusic) >= 0
           && AudioServer.GetBusIndex(AudioManager.BusSfx) >= 0
           && AudioServer.GetBusIndex(AudioManager.BusVoice) >= 0, "Audio buses Music/SFX/Voice registered");

        _audio.SetMusicForSector(0, false, true); Check(_audio.ActiveBgmTrack == BgmTrack.Sector1Forest, "BGM Sector 1 Forest");
        _audio.SetMusicForSector(1, false, true); Check(_audio.ActiveBgmTrack == BgmTrack.Sector2Mountain, "BGM Sector 2 Mountain");
        _audio.SetMusicForSector(2, false, true); Check(_audio.ActiveBgmTrack == BgmTrack.Sector3Temple, "BGM Sector 3 Temple");
        _audio.SetMusicForSector(2, true, true);  Check(_audio.ActiveBgmTrack == BgmTrack.TemplePeak, "BGM Temple Peak");
        bool playlistsShuffled = _audio.IsPlaylistShuffled(0) && _audio.IsPlaylistShuffled(1) && _audio.IsPlaylistShuffled(2);
        Check(_audio.PlaylistTrackCount(0) == 3 && _audio.PlaylistTrackCount(1) == 3 && _audio.PlaylistTrackCount(2) == 3 && _audio.PlaylistTrackCount(3) == 1 && playlistsShuffled,
            $"Audio playlists populated & shuffled (F={_audio.PlaylistTrackCount(0)}, M={_audio.PlaylistTrackCount(1)}, T={_audio.PlaylistTrackCount(2)}, Peak={_audio.PlaylistTrackCount(3)}, shuffle={playlistsShuffled})");
        _audio.PlayChargePulse(0.5f, true, false);
        _audio.PlayChargePulse(0.6f, true, false);
        Check(_audio.SuppressedSpamCount >= 1, $"Audio cooldown anti-spam active (suppressed={_audio.SuppressedSpamCount})");
        _audio.StopChargeCue();

        Check(!InputMap.HasAction("cancel"), "Obsolete D-09 cancel InputAction absent");

        var pv = new PlayerView();
        pv.Setup(_t, 0, "P1", CharacterGender.Male, true);
        AddChild(pv);
        Check(pv.HasAccentShader, "player_accent.gdshader loaded on PlayerView");
        Check(pv.LoadedTextureCount == 8, $"Male sprites 8/8 loaded (actual={pv.LoadedTextureCount})");
        var snapWalk = new PlayerSnapshot(100, 100, 1, 0, true, PlayerStatus.Active, 3, 0, false, true, true, CharacterGender.Female, 0, 0, 0, 1);
        pv.Apply(snapWalk, 0f);
        Check(pv.LoadedTextureCount == 8, $"Female sprites 8/8 loaded (actual={pv.LoadedTextureCount})");
        var texA = pv.CurrentSpriteTexture;
        pv.Apply(snapWalk, 0.16f);
        var texB = pv.CurrentSpriteTexture;
        Check(texA is not null && texB is not null && texA != texB, "Continuous Idle<->Move walk toggle alternates sprite frames");
        pv.QueueFree();

        var lvlA = ModuleCatalog.BuildTower(MapCombination.CombinationA, 2026, out _);
        var lvlB = ModuleCatalog.BuildTower(MapCombination.CombinationB, 2026, out _);
        Check(lvlA.HeightPx == 3840f && lvlB.HeightPx == 3840f, "Combination A & B build 3840px towers");
        _audio.SetMapMusic(lvlA, 2560f, false, true);
        Check(_audio.TargetMixOf(0) > 0f && _audio.TargetMixOf(1) > 0f,
            $"Theme music crossfade active at Forest->Mountain seam (F={_audio.TargetMixOf(0):0.00}, M={_audio.TargetMixOf(1):0.00})");

        var worldProbe = new Node2D { Visible = false };
        AddChild(worldProbe);
        var visuals = LevelBuilder.Build(worldProbe, lvlA, true, _t.CollapseTriggerDelay);
        Check(visuals.LoadedOppTextureCount == 11, $"OPP visual atlases/bgs/props 11/11 loaded (actual={visuals.LoadedOppTextureCount})");
        RemoveChild(worldProbe);
        worldProbe.QueueFree();

        // T10.1: Audit all 6 Menu screens for OOB, size drift, overlap & text overflow
        var menu = new MainMenu();
        menu.Setup(_net, _settings, "", _t.LanPort, _t, enableAttractBackdrop: false);
        AddChild(menu);
        var uiIssues = new System.Collections.Generic.List<string>();
        int menuBtnChecks = 0;
        foreach (string key in new[] { "main", "single", "multi", "lobby", "join", "settings" })
        {
            if (key == "lobby")
            {
                _net.Host(_t.LanPort + 11, _settings.LocalGender, MapCombination.Random);
                _net.AddBot();
                foreach (var combo in new[] { MapCombination.Random, MapCombination.CombinationA, MapCombination.CombinationB })
                {
                    _net.SetCombination(combo);
                    foreach (var diff in new[] { BotDifficulty.Easy, BotDifficulty.Medium, BotDifficulty.Hard })
                    {
                        _net.SetBotDifficulty(diff);
                        menu.ShowScreenByKey(key);
                        AuditVisibleMenuControls(menu, $"{key}:{combo}:{diff}", uiIssues, ref menuBtnChecks);
                    }
                }
                _net.Leave();
            }
            else
            {
                menu.ShowScreenByKey(key);
                AuditVisibleMenuControls(menu, key, uiIssues, ref menuBtnChecks);
            }
        }
        RemoveChild(menu);
        menu.QueueFree();
        Check(uiIssues.Count == 0 && menuBtnChecks > 0, $"T10.1 6 Menu screens ({menuBtnChecks} button checks) clean: {(uiIssues.Count == 0 ? "0 issues" : string.Join(" | ", uiIssues.Take(5)))}");

        // T10.2: Audit HUD Result Overlay (Retry + Menu + Victory Chest Showcase) + DirectionLock 5s
        var hud = new Hud();
        hud.Setup(new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", true) }, 0, _t, true, MapCombination.CombinationA, 1f, canRetry: true);
        AddChild(hud);
        hud.ShowResult("VICTORY!", "P1 chiến thắng Đền Cổ!", new Color("ffd166"), showVictoryChest: true, winnerIndex: 0, winnerGender: CharacterGender.Female);
        bool showcaseShown = hud.IsVictoryShowcaseVisible;
        var hudIssues = new System.Collections.Generic.List<string>();
        int hudBtnChecks = 0;
        AuditVisibleMenuControls(hud, "result_overlay", hudIssues, ref hudBtnChecks);
        RemoveChild(hud);
        hud.QueueFree();
        Check(hudIssues.Count == 0 && hudBtnChecks == 2 && showcaseShown && MathF.Abs(_t.DirectionLockDuration - 5f) < 0.01f,
            $"T10.2 HUD Result Overlay ({hudBtnChecks} buttons, victoryChest={showcaseShown}, dirLock={_t.DirectionLockDuration}s) clean: {(hudIssues.Count == 0 ? "0 issues" : string.Join(" | ", hudIssues.Take(5)))}");

        // T10.3: Audit HUD Notice Popup (Peer Left -> Confirm -> Return to Lobby)
        var noticeHud = new Hud();
        noticeHud.Setup(new[] { new PlayerSlot("P1", false), new PlayerSlot("P2", false) }, 0, _t, true, MapCombination.CombinationA, 1f, canRetry: true);
        AddChild(noticeHud);
        bool noticeConfirmed = false;
        noticeHud.NoticeConfirmed += () => noticeConfirmed = true;
        noticeHud.ShowNoticePopup("NGƯỜI CHƠI KHÁC ĐÃ THOÁT PHÒNG", "Các người chơi khác đã thoát phòng LAN.\nBấm OK để quay về phòng chờ LAN (Chủ phòng).");
        var noticeIssues = new System.Collections.Generic.List<string>();
        int noticeBtnChecks = 0;
        AuditVisibleMenuControls(noticeHud, "notice_popup", noticeIssues, ref noticeBtnChecks);
        noticeHud.ConfirmNotice();
        bool noticeClosed = !noticeHud.IsNoticeVisible;
        RemoveChild(noticeHud);
        noticeHud.QueueFree();
        Check(noticeIssues.Count == 0 && noticeBtnChecks == 1 && noticeConfirmed && noticeClosed,
            $"T10.3 HUD Notice Popup ({noticeBtnChecks} button, confirmed={noticeConfirmed}, closed={noticeClosed}) clean: {(noticeIssues.Count == 0 ? "0 issues" : string.Join(" | ", noticeIssues.Take(5)))}");

        // T10.4: LAN Host tracks peer departure & returns cleanly to waiting lobby
        Error hostErr = _net.Host(_t.LanPort + 13, _settings.LocalGender, MapCombination.CombinationA);
        Check(hostErr == Error.Ok, $"T10.4 LAN Host created for disconnect verification ({hostErr})");
        _net.Slots.Add(9999);
        _net.Genders.Add(CharacterGender.Female);
        _net.SimulateMatchActiveForVerify();
        _net.HandlePeerDisconnected(9999);
        bool detectedLeft = _net.HasPeerLeftSinceMatchStart && _net.Slots.Count == 1 && !_net.CanStartMatch;
        bool returnedLobby = false;
        void OnVerifyReturned() => returnedLobby = true;
        _net.ReturnedToLobby += OnVerifyReturned;
        _net.ReturnToLobby();
        _net.ReturnedToLobby -= OnVerifyReturned;
        bool lobbyReadyAfterReturn = returnedLobby && !_net.HasPeerLeftSinceMatchStart && _net.IsHost && _net.IsOnline;
        _net.Leave();
        Check(detectedLeft && lobbyReadyAfterReturn, $"T10.4 LAN Host peer-left detected ({detectedLeft}) & returned to waiting lobby ({lobbyReadyAfterReturn})");

        // T10.5: Split-keyboard 2-player local input actions & MatchRunner mounting
        bool hasSplitActions = InputMap.HasAction(InputSetup.P1MoveLeft)
                            && InputMap.HasAction(InputSetup.P1MoveRight)
                            && InputMap.HasAction(InputSetup.P1Jump)
                            && InputMap.HasAction(InputSetup.P2MoveLeft)
                            && InputMap.HasAction(InputSetup.P2MoveRight)
                            && InputMap.HasAction(InputSetup.P2Jump)
                            && !InputMap.HasAction("cancel");
        StartLocal2P(0);
        bool mounted2P = _screen is MatchRunner;
        Check(hasSplitActions && mounted2P, $"T10.5 Split-keyboard 2P local actions registered ({hasSplitActions}) & MatchRunner mounts ({mounted2P})");

        // T10.6: Live Menu attract backdrop cycles Forest -> Mountain -> Temple with jump guides hidden
        var attract = new MenuAttractBackdrop();
        attract.Setup(_t);
        AddChild(attract);
        bool initForest = attract.CurrentTheme == SectorTheme.Forest;
        int botCount = attract.BotViewCount;
        bool botsNoGuide = botCount == 3 && attract.AllViewsHideJumpGuide;
        attract.AdvanceThemeImmediateForVerify();
        bool nextMountain = attract.CurrentTheme == SectorTheme.Mountain;
        attract.AdvanceThemeImmediateForVerify();
        bool nextTemple = attract.CurrentTheme == SectorTheme.Temple;
        RemoveChild(attract);
        attract.QueueFree();
        Check(initForest && botsNoGuide && nextMountain && nextTemple,
            $"T10.6 MenuAttractBackdrop cycles themes (Forest->Mountain->Temple) & hides jump guides (bots={botCount}, hidden={botsNoGuide})");

        StartOffline(MatchMode.Versus, 3);
        Check(_screen is MatchRunner, "MatchRunner mounts PvE Versus 4-player match cleanly");

        // T10.7: Victory sequence opens chest first -> winner holds Elixir -> then shows result popup alert
        if (_screen is MatchRunner verifyRunner)
        {
            verifyRunner.BeginWinSequenceForVerify(0);
            verifyRunner.AdvanceVictorySequenceForVerify(0.3f);
            bool stage1OpenOnly = verifyRunner.IsVictorySequenceActive && !verifyRunner.IsWinnerHoldingElixir && !verifyRunner.IsResultOverlayVisible;
            verifyRunner.AdvanceVictorySequenceForVerify(1.2f);
            bool stage2HoldBeforePopup = verifyRunner.IsVictorySequenceActive && verifyRunner.IsWinnerHoldingElixir && !verifyRunner.IsResultOverlayVisible;
            verifyRunner.AdvanceVictorySequenceForVerify(1.1f);
            bool stage3PopupAfterHold = !verifyRunner.IsVictorySequenceActive && verifyRunner.IsWinnerHoldingElixir && verifyRunner.IsResultOverlayVisible;
            Check(stage1OpenOnly && stage2HoldBeforePopup && stage3PopupAfterHold,
                $"T10.7 Victory sequence staged cleanly (openChest={stage1OpenOnly}, holdElixir={stage2HoldBeforePopup}, showPopup={stage3PopupAfterHold})");
        }

        CallDeferred(nameof(FinishGodotVerify), ok);
    }

    private static void AuditVisibleMenuControls(Node root, string screenLabel, System.Collections.Generic.List<string> issues, ref int checkedButtons)
    {
        var interactive = new System.Collections.Generic.List<(Control Ctrl, Rect2 Rect)>();
        CollectVisibleInteractive(root, interactive);

        var safeViewport = new Rect2(10f, 8f, 620f, 344f);
        for (int i = 0; i < interactive.Count; i++)
        {
            var (ctrl, rect) = interactive[i];
            if (!safeViewport.Encloses(rect))
                issues.Add($"{screenLabel}:OOB({ctrl.GetType().Name} rect={rect})");

            if (ctrl is Button btn)
            {
                checkedButtons++;
                if (Mathf.Abs(btn.Size.X - btn.CustomMinimumSize.X) > 1.0f || Mathf.Abs(btn.Size.Y - btn.CustomMinimumSize.Y) > 1.0f)
                    issues.Add($"{screenLabel}:SIZE_DRIFT('{btn.Text.Split('\n')[0]}' actual={btn.Size} expected={btn.CustomMinimumSize})");

                Font? font = btn.GetThemeFont("font") ?? ThemeDB.FallbackFont;
                int fsize = btn.GetThemeFontSize("font_size");
                if (fsize <= 0) fsize = 9;
                if (font is not null)
                {
                    var style = btn.GetThemeStylebox("normal");
                    float padX = style is not null ? style.GetMargin(Side.Left) + style.GetMargin(Side.Right) : 18f;
                    float availW = rect.Size.X - padX;
                    foreach (string line in btn.Text.Split('\n'))
                    {
                        Vector2 textSize = font.GetStringSize(line, HorizontalAlignment.Left, -1f, fsize);
                        if (textSize.X > availW + 1.0f)
                            issues.Add($"{screenLabel}:TEXT_OVERFLOW('{line}' {textSize.X:0.0} > {availW:0.0})");
                    }
                }
            }

            for (int j = i + 1; j < interactive.Count; j++)
            {
                var (other, otherRect) = interactive[j];
                if (rect.Intersects(otherRect))
                    issues.Add($"{screenLabel}:OVERLAP({ctrl.GetType().Name} {rect} vs {other.GetType().Name} {otherRect})");
            }
        }

        var labels = new System.Collections.Generic.List<Label>();
        CollectVisibleLabels(root, labels);
        foreach (var lbl in labels)
        {
            if (lbl.AutowrapMode != TextServer.AutowrapMode.Off || string.IsNullOrEmpty(lbl.Text) || lbl.Size.X <= 1f) continue;
            Font? font = lbl.GetThemeFont("font") ?? ThemeDB.FallbackFont;
            int fsize = lbl.GetThemeFontSize("font_size");
            if (font is not null && fsize > 0)
            {
                Vector2 sz = font.GetStringSize(lbl.Text, HorizontalAlignment.Left, -1f, fsize);
                if (sz.X > lbl.Size.X + 1.0f)
                    issues.Add($"{screenLabel}:LABEL_OVERFLOW('{lbl.Text}' {sz.X:0.0} > {lbl.Size.X:0.0})");
            }
        }
    }

    private static void CollectVisibleInteractive(Node node, System.Collections.Generic.List<(Control, Rect2)> results)
    {
        if (node is Control ctrl)
        {
            if (!ctrl.Visible) return;
            if (ctrl is Button or LineEdit or HSlider)
            {
                // Skip internal LineEdit child of SpinBox (SpinBox handled cleanly via outer bounds)
                if (!(ctrl is LineEdit && ctrl.GetParent() is SpinBox))
                    results.Add((ctrl, ctrl.GetRect()));
            }
        }
        foreach (Node child in node.GetChildren()) CollectVisibleInteractive(child, results);
    }

    private static void CollectVisibleLabels(Node node, System.Collections.Generic.List<Label> results)
    {
        if (node is Control ctrl)
        {
            if (!ctrl.Visible) return;
            if (ctrl is Label lbl) results.Add(lbl);
        }
        foreach (Node child in node.GetChildren()) CollectVisibleLabels(child, results);
    }

    private void FinishGodotVerify(bool ok)
    {
        GD.Print(ok ? "[VERIFY_GODOT] ALL CHECKS PASSED" : "[VERIFY_GODOT] FAILED");
        GetTree().Quit(ok ? 0 : 1);
    }

    private void Swap(Node next)
    {
        if (_screen is not null) { RemoveChild(_screen); _screen.QueueFree(); }
        _screen = next;
        AddChild(next);
    }
}
