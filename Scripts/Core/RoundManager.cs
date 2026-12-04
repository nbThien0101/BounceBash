using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BounceBash.AI;
using BounceBash.Camera;
using BounceBash.Gameplay;
using BounceBash.Level;
using BounceBash.Net;
using BounceBash.Player;
using BounceBash.UI;
using Godot;

namespace BounceBash.Core;

/// <summary>
/// Central RoundManager / GameFlow controller (GDD v1.0.1 Section 1.7.2 & Fig 1.6-09):
/// Coordinates Menu -> MapAssembler -> Player/Bot Spawning -> Authoritative Simulation
/// (Physics, CollapsingPlatforms, CameraRig + Roof Cap, LivesRespawn Main/Aux1/Aux2, ItemSystem, GoalZone 10s)
/// -> Micro-Feedback Toasts -> Match Result & Retry.
/// </summary>
public partial class RoundManager : Node2D
{
    private MapAssembler _mapAssembler = null!;
    private Node2D _playersContainer = null!;
    private ItemSystem _itemSystem = null!;
    private GoalZone _goalZone = null!;
    private CameraRig _cameraRig = null!;
    private MainMenuUI _mainMenu = null!;
    private GameHud _gameHud = null!;

    private readonly List<PlayerController> _activePlayers = [];
    private readonly List<BotController> _activeBots = [];
    private bool _isMatchRunning;
    private bool _spawnInTempleQa;
    private int _highestSectorAnnounced;

    public override void _Ready()
    {
        _mapAssembler = new MapAssembler { Name = "MapAssembler" };
        AddChild(_mapAssembler);

        _itemSystem = new ItemSystem { Name = "ItemSystem" };
        _itemSystem.FeedbackEmitted += OnHudFeedback;
        AddChild(_itemSystem);

        _goalZone = new GoalZone { Name = "GoalZone" };
        _goalZone.FeedbackEmitted += OnHudFeedback;
        AddChild(_goalZone);

        _playersContainer = new Node2D { Name = "PlayersContainer" };
        AddChild(_playersContainer);

        _cameraRig = new CameraRig { Name = "CameraRig" };
        AddChild(_cameraRig);

        _gameHud = new GameHud { Name = "GameHud", Visible = false };
        _gameHud.RetryMatchRequested += OnRetryMatchRequested;
        _gameHud.ReturnToMenuRequested += ReturnToMainMenu;
        AddChild(_gameHud);

        _mainMenu = new MainMenuUI { Name = "MainMenuUI" };
        _mainMenu.StartSinglePlayerRequested += StartSinglePlayerMatch;
        _mainMenu.StartPvEBotRequested += StartPvEBotMatch;
        _mainMenu.StartLocalTwoPlayerRequested += StartLocalTwoPlayerMatch;
        _mainMenu.StartTempleQaRequested += StartTempleQaMatch;
        _mainMenu.HostStartLanMatchRequested += HostStartLanMatch;
        _mainMenu.BrightnessChanged += b => _gameHud.ApplyBrightness(b);
        AddChild(_mainMenu);

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.MatchStartRequested += OnNetworkMatchStartRequested;
            NetworkManager.Instance.ClientInputReceived += OnClientInputReceived;
            NetworkManager.Instance.AuthoritativeStateReceived += OnAuthoritativeStateReceived;
            NetworkManager.Instance.ConnectionErrorOccurred += OnLanDisconnectedDuringMatch;
        }

        GameSession.Instance.Audio?.SetMusicForSector(0, false, isInMatch: false);
    }

    private void OnHudFeedback(string message, Color color)
    {
        if (_isMatchRunning)
        {
            _gameHud.PushToast(message, color);
        }
    }

    private void OnLanDisconnectedDuringMatch(string message)
    {
        if (_isMatchRunning)
        {
            ReturnToMainMenu();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            if (keyEvent.Keycode == Key.Escape && _isMatchRunning)
            {
                ReturnToMainMenu();
            }
            else if (keyEvent.Keycode == Key.R && _isMatchRunning && (!NetworkManager.Instance.IsLanActive || NetworkManager.Instance.IsHost))
            {
                OnRetryMatchRequested();
            }
            else if (keyEvent.Keycode == Key.F9 && _isMatchRunning && !NetworkManager.Instance.IsLanActive)
            {
                WarpMatchToTempleQa();
            }
        }
    }

    private void StartSinglePlayerMatch()
    {
        _spawnInTempleQa = false;
        NetworkManager.Instance.CloseLanSession();
        var defaultGender = GameSession.Instance.Slots[0].Gender;
        GameSession.Instance.ResetSlotsForSinglePlayer(defaultGender);
        GameSession.Instance.CurrentMode = GameMode.SinglePlayer;
        int seed = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
        BeginRound(seed, GameMode.SinglePlayer, GameSession.Instance.SelectedCombination);
    }

    private void StartPvEBotMatch()
    {
        _spawnInTempleQa = false;
        NetworkManager.Instance.CloseLanSession();
        var defaultGender = GameSession.Instance.Slots[0].Gender;
        GameSession.Instance.SetupSlotsForPvEBot(defaultGender);
        GameSession.Instance.CurrentMode = GameMode.PvEBot;
        int seed = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
        BeginRound(seed, GameMode.PvEBot, GameSession.Instance.SelectedCombination);
    }

    private void StartLocalTwoPlayerMatch()
    {
        _spawnInTempleQa = false;
        NetworkManager.Instance.CloseLanSession();
        var p1Gender = GameSession.Instance.Slots[0].Gender;
        var p2Gender = p1Gender == CharacterGender.Male ? CharacterGender.Female : CharacterGender.Male;
        GameSession.Instance.SetupSlotsForLocalTwoPlayer(p1Gender, p2Gender);
        GameSession.Instance.CurrentMode = GameMode.LocalTwoPlayerTest;
        int seed = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
        BeginRound(seed, GameMode.LocalTwoPlayerTest, GameSession.Instance.SelectedCombination);
    }

    private void StartTempleQaMatch()
    {
        _spawnInTempleQa = true;
        NetworkManager.Instance.CloseLanSession();
        var p1Gender = GameSession.Instance.Slots[0].Gender;
        GameSession.Instance.SetupSlotsForTempleQa(3, p1Gender);
        GameSession.Instance.CurrentMode = GameMode.PvEBot;
        int seed = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
        BeginRound(seed, GameMode.PvEBot, MapCombination.CombinationA_JungleThenRock);
    }

    private void HostStartLanMatch()
    {
        if (!NetworkManager.Instance.IsHost)
        {
            return;
        }

        _spawnInTempleQa = false;
        GameSession.Instance.CurrentMode = GameMode.PvPDefault;
        int seed = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
        NetworkManager.Instance.HostBroadcastStartMatch(
            seed,
            GameMode.PvPDefault,
            GameSession.Instance.SelectedCombination);
    }

    private void OnNetworkMatchStartRequested(int seed, int modeInt, int combinationInt)
    {
        _spawnInTempleQa = false;
        BeginRound(seed, (GameMode)modeInt, (MapCombination)combinationInt);
    }

    private void OnRetryMatchRequested()
    {
        int newSeed = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
        if (NetworkManager.Instance.IsLanActive)
        {
            if (NetworkManager.Instance.IsHost)
            {
                NetworkManager.Instance.HostBroadcastStartMatch(
                    newSeed,
                    GameSession.Instance.CurrentMode,
                    GameSession.Instance.SelectedCombination);
            }
        }
        else
        {
            BeginRound(newSeed, GameSession.Instance.CurrentMode, GameSession.Instance.SelectedCombination);
        }
    }

    private void ReturnToMainMenu()
    {
        _isMatchRunning = false;
        _spawnInTempleQa = false;
        _gameHud.HideMatchResult();
        _gameHud.Visible = false;
        _mainMenu.Visible = true;
        _mainMenu.ShowMainScreen();
        GameSession.Instance.Audio?.SetMusicForSector(0, false, isInMatch: false);
    }

    public void BeginRound(int seed, GameMode mode, MapCombination combination)
    {
        GameSession.Instance.CurrentMapSeed = seed;
        GameSession.Instance.CurrentMode = mode;

        _mainMenu.Visible = false;
        _gameHud.Visible = true;
        _gameHud.HideMatchResult();

        // 1. Assemble 3-Sector Modular Map (Jungle / Rock / Temple)
        _mapAssembler.BuildTower(seed, combination);

        // 2. Initialize Buff/Debuff/Recovery Item System & Temple GoalZone (10s Default / Instant Solo)
        _itemSystem.InitializeItemsFromAnchors(_mapAssembler.AllItemAnchors, mode);
        _goalZone.ConfigureGoalPedestal(_mapAssembler.GoalZonePosition);

        // 3. Spawn Active Players & Bots (P1..P4)
        foreach (Node child in _playersContainer.GetChildren())
        {
            _playersContainer.RemoveChild(child);
            child.QueueFree();
        }
        _activePlayers.Clear();
        _activeBots.Clear();

        int localPeerId = NetworkManager.Instance.IsLanActive ? Multiplayer.GetUniqueId() : 1;
        int localHumanSlotIdx = 0;

        foreach (var slot in GameSession.Instance.Slots)
        {
            if (!slot.IsOccupied)
            {
                continue;
            }

            Vector2 spawnPos = _spawnInTempleQa
                ? _mapAssembler.TempleQaSpawnPositions[slot.SlotIndex % _mapAssembler.TempleQaSpawnPositions.Length]
                : _mapAssembler.SpawnPositions[slot.SlotIndex];

            var player = new PlayerController
            {
                Name = $"Player_{slot.DisplayName}",
                SlotIndex = slot.SlotIndex,
                PeerId = slot.PeerId,
                PlayerTag = slot.DisplayName,
                TagColor = slot.TagColor,
                Gender = slot.Gender,
                IsBot = slot.IsBot,
                IsLocalSecondaryKeyboard = mode == GameMode.LocalTwoPlayerTest && slot.SlotIndex == 1,
                GlobalPosition = spawnPos
            };
            _playersContainer.AddChild(player);
            _activePlayers.Add(player);

            if (!slot.IsBot && slot.PeerId == localPeerId)
            {
                localHumanSlotIdx = _activePlayers.Count - 1;
            }

            if (slot.IsBot)
            {
                _activeBots.Add(new BotController(player, _mapAssembler, _goalZone, seed));
            }
        }

        // 4. Reset CameraRig (with Roof Cap clamping to TowerTopY)
        if (_spawnInTempleQa)
        {
            _cameraRig.ResetCamera(_mapAssembler.TempleBaseY - 300f, _mapAssembler.TowerTopY);
            _highestSectorAnnounced = 2;
        }
        else
        {
            _cameraRig.ResetCamera(0f, _mapAssembler.TowerTopY);
            _highestSectorAnnounced = 0;
        }

        _gameHud.BindMatchState(_activePlayers, _goalZone, _itemSystem, _mapAssembler, localHumanSlotIdx);
        _gameHud.ApplyBrightness(GameSession.Instance.Brightness);

        string startBanner = _spawnInTempleQa
            ? "QA ĐỀN0: Kiểm thử GoalZone 10s, Bệ sập T & Roof Cap!"
            : mode switch
            {
                GameMode.SinglePlayer => "SOLO: Leo tới đỉnh Đền chạm Lọ Thuốc!",
                GameMode.PvEBot => "PVE VS BOT: Giữ Đích 10s hoặc trụ lại cuối cùng!",
                _ => "PVP DEFAULT: Giữ Đích 10s (Tranh chấp tạm dừng)!"
            };
        _gameHud.PushToast(startBanner, new Color("ffd166"), 3.0f);

        _isMatchRunning = true;
    }

    private void WarpMatchToTempleQa()
    {
        for (int i = 0; i < _activePlayers.Count; i++)
        {
            var p = _activePlayers[i];
            if (p.IsEliminated)
            {
                continue;
            }
            p.RespawnAt(_mapAssembler.TempleQaSpawnPositions[i % _mapAssembler.TempleQaSpawnPositions.Length]);
            p.GhostRemaining = 0.5f;
        }
        _cameraRig.JumpCameraToY(_mapAssembler.TempleBaseY - 300f);
        _highestSectorAnnounced = 2;
        _gameHud.PushToast("QA [F9]: Dịch chuyển tới Đền0 (Sảnh R / F)!", new Color("8ecae6"), 2.5f);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_isMatchRunning || _activePlayers.Count == 0)
        {
            return;
        }

        float dt = (float)delta;
        bool isAuthoritative = !NetworkManager.Instance.IsLanActive || NetworkManager.Instance.IsHost;

        // 1. Sample Local Human Input
        int localPeerId = NetworkManager.Instance.IsLanActive ? Multiplayer.GetUniqueId() : 1;
        foreach (var player in _activePlayers)
        {
            if (player.IsBot)
            {
                continue;
            }

            if (GameSession.Instance.CurrentMode == GameMode.LocalTwoPlayerTest || player.PeerId == localPeerId)
            {
                player.SampleLocalInput();
                if (NetworkManager.Instance.IsLanActive && !NetworkManager.Instance.IsHost)
                {
                    NetworkManager.Instance.SendClientInputToHost(
                        player.NetMoveInput,
                        player.NetJumpHeld,
                        player.NetJumpReleasedBuffer);
                    player.NetJumpReleasedBuffer = false;
                }
            }
        }

        // 2. Step Authoritative Local AI Bots (PvE & LAN Bot Fill)
        if (isAuthoritative)
        {
            foreach (var bot in _activeBots)
            {
                bot.StepBot(dt, _activePlayers);
            }
        }

        // 3. Simulate Players
        foreach (var player in _activePlayers)
        {
            player.SimulateTick(dt, isAuthoritative, _activePlayers);
        }

        int currentSectorIdx = _mapAssembler.GetSectorIndexForY(_cameraRig.GlobalPosition.Y);

        if (!isAuthoritative)
        {
            _gameHud.RefreshHud(dt, currentSectorIdx);
            return;
        }

        // 4. Authoritative Host updates Temple Traps (T), CameraRig, Lives/Respawn (Main/Aux1/Aux2), Items, and GoalZone
        foreach (var module in _mapAssembler.ActiveModules)
        {
            module.StepTraps(dt, _activePlayers);
        }

        bool isCompetitive = GameSession.Instance.CurrentMode != GameMode.SinglePlayer;
        _cameraRig.UpdateCamera(dt, _activePlayers, GameSession.Instance.CurrentMode);

        currentSectorIdx = _mapAssembler.GetSectorIndexForY(_cameraRig.GlobalPosition.Y);
        if (currentSectorIdx > _highestSectorAnnounced)
        {
            _highestSectorAnnounced = currentSectorIdx;
            string sectorTitle = currentSectorIdx < _mapAssembler.ActiveModules.Count
                ? _mapAssembler.ActiveModules[currentSectorIdx].DisplayTitle
                : $"Sector {currentSectorIdx + 1}";
            _gameHud.PushToast($"TIẾN VÀO SECTOR {currentSectorIdx + 1}: {sectorTitle}", new Color("8ecae6"), 2.8f);
        }

        LivesRespawnSystem.UpdateMainAuxAndCheckFalls(
            _activePlayers,
            _mapAssembler.AllRespawnPlatforms,
            _cameraRig,
            GameSession.Instance.Tuning,
            isCompetitive,
            OnHudFeedback);

        _itemSystem.UpdateItems(dt, _activePlayers, _cameraRig, GameSession.Instance.CurrentMode);
        _goalZone.EvaluateGoalZone(dt, _activePlayers, GameSession.Instance.CurrentMode);

        // Dynamic Sector BGM (Sector 1 -> Sector 2 -> Sector 3 Temple -> Temple Peak during GoalZone battle - TV2 SFX-03)
        bool isTemplePeak = currentSectorIdx >= 2 && (_goalZone.IsContested || _goalZone.CurrentHolder != null);
        GameSession.Instance.Audio?.SetMusicForSector(currentSectorIdx, isTemplePeak, isInMatch: true);

        _gameHud.RefreshHud(dt, currentSectorIdx);

        // 5. Broadcast authoritative snapshot if LAN is active
        if (NetworkManager.Instance.IsLanActive && NetworkManager.Instance.IsHost)
        {
            BroadcastHostSnapshot();
        }

        // 6. Evaluate Match Completion Rules (GDD v1.0.1 Section 1.2.2 & 1.2.5)
        CheckMatchEndConditions();
    }

    private void CheckMatchEndConditions()
    {
        var mode = GameSession.Instance.CurrentMode;

        // Case 1: GoalZone winner (Solo touched Elixir, or PvP/PvE personal 10s timer reached 0)
        if (_goalZone.Winner != null)
        {
            var w = _goalZone.Winner;
            _isMatchRunning = false;
            string winnerLabel = w.IsBot ? $"{w.PlayerTag} (AI BOT)" : w.PlayerTag;
            string reason = mode == GameMode.SinglePlayer
                ? "Bạn đã chinh phục đỉnh Đền Cổ và chạm tay vào Lọ Thuốc Trường Sinh!"
                : $"{winnerLabel} đã giữ vững Đài Bảo Vật đủ {GameSession.Instance.Tuning.GoalHoldTimeSeconds:0} giây!";

            _gameHud.ShowMatchResult(
                $"VICTORY — {winnerLabel} CHIẾN THẮNG!",
                BuildResultSummary(reason),
                w.TagColor);
            return;
        }

        // Case 2: Solo lost all 3 lives
        if (mode == GameMode.SinglePlayer)
        {
            if (_activePlayers[0].IsEliminated)
            {
                _isMatchRunning = false;
                _gameHud.ShowMatchResult(
                    "THẤT BẠI — KIỆT SỨC!",
                    BuildResultSummary("Nhà thám hiểm đã rơi khỏi khung hình 3 lần (HP = 0).\nNhấn Chơi Lại để thử thách lại tuyến leo!"),
                    new Color("e63946"));
            }
            return;
        }

        // Case 3: PvP / PvE Elimination survival (last non-eliminated character wins)
        var survivors = _activePlayers.Where(p => !p.IsEliminated).ToList();
        if (_activePlayers.Count >= 2 && survivors.Count == 1)
        {
            var w = survivors[0];
            _isMatchRunning = false;
            GameSession.Instance.PlaySfx("sfx_victory", 1.0f, 0.9f);
            string winnerLabel = w.IsBot ? $"{w.PlayerTag} (AI BOT)" : w.PlayerTag;
            _gameHud.ShowMatchResult(
                $"VICTORY — {winnerLabel} CHIẾN THẮNG!",
                BuildResultSummary($"Tất cả đối thủ đã kiệt sức (0/3 lượt)!\n{winnerLabel} là nhà thám hiểm cuối cùng trụ lại."),
                w.TagColor);
            return;
        }

        // Case 4: All players eliminated on the same physics tick -> Draw (GDD v1.0.1 1.2.2)
        if (survivors.Count == 0)
        {
            _isMatchRunning = false;
            _gameHud.ShowMatchResult(
                "HÒA — CÙNG KIỆT SỨC!",
                BuildResultSummary("Tất cả nhà thám hiểm đã mất lượt cuối trong cùng một tích tắc vật lý!"),
                new Color("ffd166"));
        }
    }

    private string BuildResultSummary(string headline)
    {
        var sb = new StringBuilder();
        sb.AppendLine(headline);
        sb.AppendLine();

        string combo = _mapAssembler.ActiveCombination == MapCombination.CombinationA_JungleThenRock
            ? "Tổ hợp A (Rừng→Núi→Đền)"
            : "Tổ hợp B (Núi→Rừng→Đền)";
        sb.AppendLine($"Bản đồ: {combo}");

        foreach (var p in _activePlayers)
        {
            string kind = p.IsBot ? "AI BOT" : "HUMAN";
            string hpStr = p.IsEliminated ? "LOẠI (0/3)" : $"{p.RemainingLives}/3 lượt";
            sb.AppendLine($"• {p.PlayerTag} [{kind}] — {hpStr}");
        }
        return sb.ToString().TrimEnd();
    }

    private void OnClientInputReceived(int peerId, float moveInput, bool jumpHeld, bool jumpReleased)
    {
        var player = _activePlayers.FirstOrDefault(p => !p.IsBot && p.PeerId == peerId);
        if (player != null)
        {
            player.NetMoveInput = moveInput;
            player.NetJumpHeld = jumpHeld;
            if (jumpReleased)
            {
                player.NetJumpReleasedBuffer = true;
            }
        }
    }

    private void BroadcastHostSnapshot()
    {
        var dict = new Godot.Collections.Dictionary
        {
            ["cam_y"] = _cameraRig.GlobalPosition.Y
        };

        var pList = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (var p in _activePlayers)
        {
            pList.Add(new Godot.Collections.Dictionary
            {
                ["slot"] = p.SlotIndex,
                ["x"] = p.GlobalPosition.X,
                ["y"] = p.GlobalPosition.Y,
                ["vx"] = p.Velocity.X,
                ["vy"] = p.Velocity.Y,
                ["lives"] = p.RemainingLives,
                ["elim"] = p.IsEliminated,
                ["goal_t"] = p.PersonalGoalTimer,
                ["ghost"] = p.GhostRemaining,
                ["null_t"] = p.KineticNullifierRemaining,
                ["lock_t"] = p.DirectionLockRemaining,
                ["lock_d"] = p.LockedJumpDirection
            });
        }
        dict["players"] = pList;

        NetworkManager.Instance.BroadcastAuthoritativeSnapshot(dict);
    }

    private void OnAuthoritativeStateReceived(Godot.Collections.Dictionary snapshot)
    {
        if (NetworkManager.Instance.IsHost)
        {
            return;
        }

        if (snapshot.TryGetValue("cam_y", out var camYVar))
        {
            _cameraRig.ApplyAuthoritativeCameraY((float)camYVar.AsDouble());
        }
        if (snapshot.TryGetValue("players", out var pArrVar))
        {
            var arr = pArrVar.AsGodotArray<Godot.Collections.Dictionary>();
            foreach (var pDict in arr)
            {
                int slot = pDict["slot"].AsInt32();
                var player = _activePlayers.FirstOrDefault(p => p.SlotIndex == slot);
                if (player != null)
                {
                    player.GlobalPosition = new Vector2((float)pDict["x"].AsDouble(), (float)pDict["y"].AsDouble());
                    player.Velocity = new Vector2((float)pDict["vx"].AsDouble(), (float)pDict["vy"].AsDouble());
                    player.RemainingLives = pDict["lives"].AsInt32();
                    player.IsEliminated = pDict["elim"].AsBool();
                    player.PersonalGoalTimer = (float)pDict["goal_t"].AsDouble();
                    if (pDict.TryGetValue("ghost", out var gVar))
                    {
                        player.GhostRemaining = (float)gVar.AsDouble();
                    }
                    if (pDict.TryGetValue("null_t", out var nVar))
                    {
                        player.KineticNullifierRemaining = (float)nVar.AsDouble();
                    }
                    if (pDict.TryGetValue("lock_t", out var lVar))
                    {
                        player.DirectionLockRemaining = (float)lVar.AsDouble();
                    }
                    if (pDict.TryGetValue("lock_d", out var ldVar))
                    {
                        player.LockedJumpDirection = ldVar.AsInt32();
                    }
                }
            }
        }
    }
}
