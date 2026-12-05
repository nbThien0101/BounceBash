using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

public enum NetRole
{
    Offline,
    Host,
    Client,
}

public sealed record MatchSetup(
    MatchMode Mode,
    PlayerSlot[] Roster,
    long[] PeerIds,
    int LocalIndex,
    NetRole Role,
    bool LocalAutopilot,
    int Seed,
    MapCombination Combination = MapCombination.CombinationA,
    bool StartInTempleQa = false,
    string GreyboxChunkId = "",
    int LocalP2Index = -1,
    BotDifficulty BotDifficulty = BotDifficulty.Medium);

/// <summary>
/// Runs one match scene: renders <see cref="LevelBuilder"/> visuals, feeds keyboard/bot inputs to
/// canonical <see cref="Core.Match"/> (host/offline), broadcasts snapshots + reliable <see cref="CoreEvent"/>s
/// over <see cref="NetSession"/>, and drives <see cref="AudioManager"/> &amp; <see cref="Hud"/>.
/// Clients never simulate gameplay.
/// </summary>
public partial class MatchRunner : Node2D
{
    private static readonly ConcurrentDictionary<(string LevelId, int BlockCount, Tuning Tuning, float Dt), Lazy<(NavGraph Graph, HashSet<int> Reachable)>> NavCache = new();

    public static (NavGraph Graph, HashSet<int> Reachable) GetOrBuildNav(LevelData level, Tuning tuning, float dt)
    {
        var key = (level.Id, level.Platforms.Count, tuning, dt);
        return NavCache.GetOrAdd(key, _ => new Lazy<(NavGraph, HashSet<int>)>(() =>
        {
            var navTerrain = Terrain.FromLevel(level);
            var graph = NavGraph.Build(navTerrain, tuning, dt);
            float ts = level.TileSize;
            var goalRect = (level.Goal.X * ts, level.Goal.Y * ts, (level.Goal.X + level.Goal.W) * ts, (level.Goal.Y + level.Goal.H) * ts);
            var reachable = graph.ReachableTo(b => graph.IsGoalBlock(b, goalRect));
            return (graph, reachable);
        })).Value;
    }

    private MatchSetup _setup = null!;
    private LevelData _level = null!;
    private Tuning _t = null!;
    private NetSession? _net;
    private AudioManager _audio = null!;
    private GameSettings _settings = null!;

    private Core.Match? _match;
    private BotBrain?[] _brains = Array.Empty<BotBrain?>();
    private InputFrame[] _inputs = Array.Empty<InputFrame>();
    private LevelBuilder.LevelVisuals _visuals = null!;
    private PlayerView[] _views = Array.Empty<PlayerView>();
    private Camera2D _camera = null!;
    private Hud _hud = null!;
    private const float ChestOpenEnd = 0.85f;
    private const float ElixirFlyEnd = 1.25f;
    private const float VictoryPopupDelay = 2.40f;

    private MatchSnapshot? _latest;

    // Client-side snapshot interpolation: render slightly in the past and blend between the two
    // snapshots that bracket the render time, so uneven packet arrival (Wi-Fi jitter, bursts when the
    // host drops a frame) does not show up as remote players stuttering/teleporting.
    private readonly List<MatchSnapshot> _snapBuffer = new();
    private double _renderTick = -1;
    private const double InterpDelayTicks = 3.0;   // ~50 ms at 60 Hz
    private const int MaxSnapBuffer = 32;
    private const float TeleportThresholdPx = 48f; // respawn / warp: snap instead of sliding

    private MatchSnapshot? _victorySnap;
    private bool _resultShown;
    private bool _hostMatchEndedSent;
    private float _victoryTimer;
    private Vector2 _winnerStartPos;
    private Vector2 _winnerTargetPos;
    private Vector2 _camStartPos;
    private int _scriptTick;
    private int _lastAppliedEventTick = -1;
    private float _viewHeight;
    private float _chargePulseTimer;

    public bool IsVictorySequenceActive => _victorySnap is not null && !_resultShown;
    public bool IsResultOverlayVisible => _hud?.IsResultVisible == true;
    public bool IsWinnerHoldingElixir =>
        _victorySnap is { Winner: >= 0 } vs
        && vs.Winner < _views.Length
        && _views[vs.Winner].IsHoldingVictoryElixir;

    public void BeginWinSequenceForVerify(int winnerIndex)
    {
        if (_match is null) return;
        var winSnap = _match.Capture() with
        {
            Outcome = OutcomeKind.Win,
            Winner = (sbyte)Math.Clamp(winnerIndex, 0, Math.Max(0, _setup.Roster.Length - 1)),
            Reason = OutcomeReason.GoalHold,
        };
        StartVictorySequence(winSnap);
    }

    public void AdvanceVictorySequenceForVerify(float dt) => StepVictorySequence(dt);

    public event Action? RestartRequested;
    public event Action? ExitRequested;
    public event Action? ReturnToLobbyRequested;

    public bool IsNoticeOpen => _hud is not null && _hud.IsNoticeVisible;

    public void ShowPeerLeftPopup(string title, string detail) => _hud?.ShowNoticePopup(title, detail);

    public void Setup(
        MatchSetup setup,
        LevelData level,
        Tuning tuning,
        NetSession? net,
        AudioManager audio,
        GameSettings settings)
    {
        _setup = setup;
        _level = level;
        _t = tuning;
        _net = net;
        _audio = audio;
        _settings = settings;
    }

    public override void _Ready()
    {
        InputSetup.ResetOrderTracking();
        _viewHeight = (int)ProjectSettings.GetSetting("display/window/size/viewport_height");
        bool versus = _setup.Mode == MatchMode.Versus;
        _visuals = LevelBuilder.Build(this, _level, versus, _t.CollapseTriggerDelay);

        int n = _setup.Roster.Length;
        _views = new PlayerView[n];
        for (int i = 0; i < n; i++)
        {
            var view = new PlayerView { ZIndex = 5 };
            string badge = _setup.Roster[i].IsBot ? $"BOT{i + 1}" : _setup.Roster[i].Name;
            view.Setup(_t, i, badge, _setup.Roster[i].Gender, _settings.ShowTrajectoryPreview);
            _views[i] = view;
            AddChild(view);
        }

        _camera = new Camera2D { Position = new Vector2(_level.WidthPx / 2f, _level.HeightPx - _viewHeight / 2f) };
        _camera.AddChild(new DangerBottomStrip(640f, _viewHeight));
        AddChild(_camera);
        _camera.MakeCurrent();

        _hud = new Hud();
        _hud.Setup(_setup.Roster, _setup.LocalIndex, _t, versus, _setup.Combination, _settings.Brightness, _setup.Role != NetRole.Client, _setup.LocalP2Index,
            string.IsNullOrEmpty(_setup.GreyboxChunkId) ? null : _level);
        _hud.RetryRequested += () => RestartRequested?.Invoke();
        _hud.MenuRequested += () => ExitRequested?.Invoke();
        _hud.NoticeConfirmed += () => ReturnToLobbyRequested?.Invoke();
        AddChild(_hud);

        _audio.SetMapMusic(_level, _camera.Position.Y, false, true);

        if (_setup.Role == NetRole.Client)
        {
            _net!.SnapshotReceived += OnSnapshot;
            _net!.EventsReceived += OnEventsReceived;
            _hud.PushToast("Đã vào trận — đang đồng bộ từ Chủ phòng...", new Color("8ecae6"));
            return;
        }

        float dt = (float)(1.0 / Engine.PhysicsTicksPerSecond);
        var (graph, reachable) = GetOrBuildNav(_level, _t, dt);
        Func<int, bool>? canClimb = reachable.Count > 0 ? reachable.Contains : null;

        _match = new Core.Match(_level, _t, _setup.Mode, _setup.Roster, _viewHeight, _setup.Seed, canClimb);
        _inputs = new InputFrame[n];
        _brains = new BotBrain?[n];
        bool needBrains = _setup.Roster.Any(s => s.IsBot) || _setup.LocalAutopilot;
        if (needBrains)
        {
            for (int i = 0; i < n; i++)
                if (_setup.Roster[i].IsBot || (_setup.LocalAutopilot && i == _setup.LocalIndex))
                    _brains[i] = new BotBrain(graph, _match, i, new Random(_setup.Seed * 31 + i), _setup.BotDifficulty);
        }

        if (_setup.StartInTempleQa)
            WarpToTempleSummit();

        if (_net is not null) _net.PeerLeft += OnPeerLeft;
        var initial = _match.Capture();
        Render(initial, 0f);
        if (_setup.Role == NetRole.Host) _net!.SendSnapshot(initial.Serialize());
    }

    public override void _ExitTree()
    {
        _audio?.StopChargeCue();
        if (_net is null) return;
        _net.SnapshotReceived -= OnSnapshot;
        _net.EventsReceived -= OnEventsReceived;
        _net.PeerLeft -= OnPeerLeft;
    }

    public override void _Input(InputEvent @event)
    {
        InputSetup.ObserveEvent(@event);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsNoticeOpen)
        {
            if (Input.IsActionJustPressed("ui_accept") || Input.IsActionJustPressed("ui_cancel"))
                _hud.ConfirmNotice();
            return;
        }
        if (Input.IsActionJustPressed("ui_cancel")) { ExitRequested?.Invoke(); return; }
        float dt = (float)delta;

        if (_setup.Role != NetRole.Client && Input.IsActionJustPressed(InputSetup.QaTempleJump) && _match is { IsOver: false })
            WarpToTempleSummit();

        if (_setup.Role == NetRole.Client)
        {
            var keys = _setup.LocalAutopilot ? ScriptedClimb() : InputSetup.ReadLocal();
            _net!.SendInput(keys.Pack());
            if (_victorySnap is not null)
            {
                StepVictorySequence(dt);
            }
            else if (_latest is not null)
            {
                if (_latest.Outcome == OutcomeKind.None) PumpLocalChargeAudio(_latest, dt);
                Render(SampleInterpolated(dt), dt);
            }
            return;
        }

        var match = _match!;
        if (match.IsOver)
        {
            if (_victorySnap is not null)
                StepVictorySequence(dt);
            if (Input.IsActionJustPressed(InputSetup.Restart)) RestartRequested?.Invoke();
            return;
        }

        for (int i = 0; i < _inputs.Length; i++)
        {
            if (_brains[i] is BotBrain brain) _inputs[i] = brain.Think(dt);
            else if (_setup.LocalP2Index >= 0 && i == _setup.LocalIndex) _inputs[i] = InputSetup.ReadLocalP1();
            else if (_setup.LocalP2Index >= 0 && i == _setup.LocalP2Index) _inputs[i] = InputSetup.ReadLocalP2();
            else if (i == _setup.LocalIndex) _inputs[i] = InputSetup.ReadLocal();
            else _inputs[i] = InputFrame.Unpack(_net?.InputOf(_setup.PeerIds[i]) ?? 0);
        }

        match.Tick(_inputs, dt);

        if (match.EventsThisTick.Count > 0)
        {
            var arr = match.EventsThisTick.ToArray();
            OnEventsReceived(match.TickCount, arr);
            if (_setup.Role == NetRole.Host) _net!.SendEvents(MatchSnapshot.SerializeEvents(arr, match.TickCount));
        }

        var snap = match.Capture();
        PumpLocalChargeAudio(snap, dt);
        if (_setup.Role == NetRole.Host) _net!.SendSnapshot(snap.Serialize());
        Render(snap, dt);
    }

    private void PumpLocalChargeAudio(MatchSnapshot s, float dt)
    {
        bool anyCharging = false;
        foreach (int idx in new[] { _setup.LocalIndex, _setup.LocalP2Index })
        {
            if (idx < 0 || idx >= s.Players.Length) continue;
            var lp = s.Players[idx];
            if (lp.ChargeQ > 0f && lp.Status == PlayerStatus.Active)
            {
                anyCharging = true;
                _chargePulseTimer += dt;
                if (_chargePulseTimer >= 0.26f)
                {
                    _chargePulseTimer = 0f;
                    _audio.PlayChargePulse(lp.ChargeQ, lp.ChargeRising, false);
                }
                break;
            }
        }
        if (!anyCharging) _chargePulseTimer = 0f;
    }

    private void WarpToTempleSummit()
    {
        if (_match is null) return;
        float[] xs = { 280f, 360f, 120f, 520f };
        for (int i = 0; i < _match.Players.Count; i++)
        {
            var p = _match.Players[i];
            if (p.Status != PlayerStatus.Active) continue;
            p.Body.Respawn(new System.Numerics.Vector2(xs[i % xs.Length], i < 2 ? 400f : 304f));
            p.Body.Velocity = System.Numerics.Vector2.Zero;
        }
        _match.Camera.Tick(1f / 60f, 200f);
        _hud.PushToast("QA ĐỀN0: Di chuyển tới đỉnh tranh GoalZone (Roof Cap)", new Color("ffd166"));
    }

    private void OnSnapshot(byte[] data)
    {
        MatchSnapshot snap;
        try { snap = MatchSnapshot.Deserialize(data); }
        catch (Exception e) when (e is System.IO.EndOfStreamException or System.IO.InvalidDataException) { return; }

        if (_latest is not null && snap.Tick <= _latest.Tick)
        {
            // Older/duplicate packet. A much smaller tick means the host restarted the match: reset.
            if (snap.Tick + 120 >= _latest.Tick) return;
            _snapBuffer.Clear();
            _renderTick = -1;
        }

        _latest = snap;
        _snapBuffer.Add(snap);
        if (_snapBuffer.Count > MaxSnapBuffer) _snapBuffer.RemoveAt(0);
    }

    /// <summary>
    /// Returns the snapshot to draw this frame on a client: a blend of the two buffered snapshots around
    /// <c>newestTick - InterpDelayTicks</c>. Falls back to the newest snapshot when the buffer is too thin
    /// or the match has ended (victory/result flow must see the exact authoritative state).
    /// </summary>
    private MatchSnapshot SampleInterpolated(float dt)
    {
        var newest = _latest!;
        double target = newest.Tick - InterpDelayTicks;
        if (newest.Outcome != OutcomeKind.None || _snapBuffer.Count < 2)
        {
            _renderTick = target;
            return newest;
        }

        if (_renderTick < 0 || Math.Abs(target - _renderTick) > 15)
        {
            _renderTick = target; // first frame or big hitch: resync hard
        }
        else
        {
            // Advance at real time, nudged toward the target so the buffer neither drains nor grows.
            double err = target - _renderTick;
            double rate = 1.0 + Math.Clamp(err * 0.1, -0.25, 0.25);
            _renderTick += dt * Engine.PhysicsTicksPerSecond * rate;
        }

        // Drop snapshots that are fully behind the render time (keep one before it for blending).
        while (_snapBuffer.Count > 2 && _snapBuffer[1].Tick <= _renderTick) _snapBuffer.RemoveAt(0);

        var a = _snapBuffer[0];
        if (_renderTick <= a.Tick) return a;
        for (int i = 0; i < _snapBuffer.Count - 1; i++)
        {
            var b = _snapBuffer[i + 1];
            if (b.Tick < _renderTick) continue;
            a = _snapBuffer[i];
            float t = (float)((_renderTick - a.Tick) / Math.Max(1, b.Tick - a.Tick));
            return Blend(a, b, t);
        }
        return _snapBuffer[^1]; // render time ran past newest data: hold last state, never extrapolate
    }

    private static MatchSnapshot Blend(MatchSnapshot a, MatchSnapshot b, float t)
    {
        var baseSnap = t < 0.5f ? a : b; // discrete state (status, flags, traps, HUD) from nearest snapshot

        var players = new PlayerSnapshot[b.Players.Length];
        for (int i = 0; i < players.Length; i++)
        {
            var pb = b.Players[i];
            var discrete = i < baseSnap.Players.Length ? baseSnap.Players[i] : pb;
            if (i >= a.Players.Length) { players[i] = pb; continue; }
            var pa = a.Players[i];
            bool teleported = pa.Status != pb.Status
                || Math.Abs(pb.X - pa.X) > TeleportThresholdPx
                || Math.Abs(pb.Y - pa.Y) > TeleportThresholdPx;
            players[i] = teleported
                ? pb
                : discrete with
                {
                    X = pa.X + (pb.X - pa.X) * t,
                    Y = pa.Y + (pb.Y - pa.Y) * t,
                    ChargeQ = pa.ChargeQ + (pb.ChargeQ - pa.ChargeQ) * t,
                };
        }

        var items = new ItemSnapshot[baseSnap.Items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var it = baseSnap.Items[i];
            ItemSnapshot? ia = null, ib = null;
            foreach (var x in a.Items) if (x.Id == it.Id) { ia = x; break; }
            foreach (var x in b.Items) if (x.Id == it.Id) { ib = x; break; }
            items[i] = ia is { } ra && ib is { } rb
                ? it with { X = ra.X + (rb.X - ra.X) * t, Y = ra.Y + (rb.Y - ra.Y) * t }
                : it;
        }

        return baseSnap with
        {
            CameraTop = a.CameraTop + (b.CameraTop - a.CameraTop) * t,
            Players = players,
            Items = items,
        };
    }

    private void OnEventsReceived(int tick, CoreEvent[] events)
    {
        if (tick > 0 && tick <= _lastAppliedEventTick) return;
        if (tick > 0) _lastAppliedEventTick = tick;
        foreach (var ev in events)
        {
            _audio.HandleCoreEvent(in ev, _setup.Roster);
            string? toast = FormatToast(ev, out Color color);
            if (!string.IsNullOrEmpty(toast)) _hud.PushToast(toast, color);
        }
    }

    private string? FormatToast(in CoreEvent ev, out Color color)
    {
        color = Colors.White;
        string NameOf(int idx) => idx >= 0 && idx < _setup.Roster.Length ? _setup.Roster[idx].Name : "?";
        switch (ev.Kind)
        {
            case CoreEventKind.FellOff:
                color = ev.Value != 0 ? new Color("e63946") : new Color("ffd166");
                return ev.Value != 0 ? $"{NameOf(ev.PlayerIndex)} kiệt sức — Bị loại!" : $"{NameOf(ev.PlayerIndex)} rơi mất 1 lượt [Ghost 1s]";
            case CoreEventKind.Respawned:
                color = new Color("8ecae6");
                return $"{NameOf(ev.PlayerIndex)} hồi sinh ({((RespawnCase)ev.Value == RespawnCase.SelfFall ? "tự rơi" : "bị bỏ lại")})";
            case CoreEventKind.ItemCollected:
                if ((ItemEffectType)ev.Value == ItemEffectType.Recovery)
                {
                    color = new Color("80ed99");
                    return $"{NameOf(ev.PlayerIndex)} nhặt Recovery (+1 lượt)!";
                }
                if ((ItemEffectType)ev.Value == ItemEffectType.KineticNullifier)
                {
                    color = new Color("5fcde4");
                    return $"{NameOf(ev.PlayerIndex)} bật Kinetic Nullifier (8s)!";
                }
                return null;
            case CoreEventKind.ThemeLifeGranted:
                color = new Color("ffd166");
                return $"{NameOf(ev.PlayerIndex)} sang chặng mới (+1 mạng)!";
            case CoreEventKind.DirectionLocked:
                color = new Color("ff595e");
                return $"{NameOf(ev.PlayerIndex)} khóa nhảy {(ev.Value < 0 ? "TRÁI" : "PHẢI")} của {NameOf(ev.TargetIndex)}!";
            case CoreEventKind.GoalReset:
                color = new Color("f4a261");
                return $"{NameOf(ev.PlayerIndex)} rời Đích — đặt lại 10s!";
            default:
                return null;
        }
    }

    private void OnPeerLeft(long peerId)
    {
        int i = Array.IndexOf(_setup.PeerIds, peerId);
        if (i < 0 || _match is null) return;
        if (!_match.IsOver)
        {
            _match.Eliminate(i);
            _hud.PushToast($"{_setup.Roster[i].Name} mất kết nối — Bị loại", new Color("ff6b6b"));
        }
        else
        {
            _hud.PushToast($"{_setup.Roster[i].Name} đã rời phòng LAN", new Color("ff6b6b"));
        }
    }

    private void Render(MatchSnapshot s, float dt)
    {
        if (_victorySnap is not null)
        {
            StepVictorySequence(dt);
            return;
        }

        for (int i = 0; i < _views.Length && i < s.Players.Length; i++) _views[i].Apply(s.Players[i], dt);
        _visuals.Traps.Apply(s.Traps, dt);
        _visuals.Items.Apply(s.Items, dt);
        _visuals.Goal.Apply(s, dt);

        _camera.Position = new Vector2(_level.WidthPx / 2f, s.CameraTop + _viewHeight / 2f);

        bool peak = s.Contested || s.GoalHolder >= 0;
        _audio.SetMapMusic(_level, _camera.Position.Y, peak, s.Outcome == OutcomeKind.None);

        _hud.Apply(s, dt);
        if (s.Outcome == OutcomeKind.None || _resultShown) return;

        if (s.Outcome == OutcomeKind.Win && s.Winner >= 0 && s.Winner < _setup.Roster.Length && s.Winner < _views.Length)
        {
            StartVictorySequence(s);
            return;
        }

        ShowFinalResultPopup(s);
    }

    private void StartVictorySequence(MatchSnapshot s)
    {
        _victorySnap = s;
        _victoryTimer = 0f;
        _camStartPos = _camera.Position;
        var chestBase = _visuals.Goal.ChestAnchorWorld;
        var winnerView = _views[s.Winner];
        _winnerStartPos = winnerView.Position;

        bool nearPedestal = MathF.Abs(winnerView.Position.Y - chestBase.Y) < 32f
                         && MathF.Abs(winnerView.Position.X - chestBase.X) < 60f;
        float targetX = nearPedestal
            ? (winnerView.Position.X < chestBase.X ? chestBase.X - 18f : chestBase.X + 18f)
            : chestBase.X + 18f;
        _winnerTargetPos = new Vector2(targetX, chestBase.Y);

        if (_setup.Role == NetRole.Host && !_hostMatchEndedSent)
        {
            _hostMatchEndedSent = true;
            _net!.EndMatch();
        }
        StepVictorySequence(0f);
    }

    private void StepVictorySequence(float dt)
    {
        if (_victorySnap is null || _victorySnap.Winner < 0 || _victorySnap.Winner >= _views.Length) return;
        _victoryTimer += dt;
        if (dt > 0f) _hud.Apply(_victorySnap, dt);

        int winner = _victorySnap.Winner;
        var chestBase = _visuals.Goal.ChestAnchorWorld;

        float minCamY = _viewHeight * 0.5f;
        float targetCamY = Mathf.Clamp(_visuals.Goal.CenterWorld.Y + 24f, minCamY, Mathf.Max(minCamY, _level.HeightPx - minCamY));
        float camT = Mathf.Clamp(_victoryTimer / 0.5f, 0f, 1f);
        float camEase = camT * camT * (3f - 2f * camT);
        _camera.Position = _camStartPos.Lerp(new Vector2(_level.WidthPx / 2f, targetCamY), camEase);

        float moveT = Mathf.Clamp(_victoryTimer / 0.45f, 0f, 1f);
        float moveEase = moveT * moveT * (3f - 2f * moveT);
        _views[winner].Position = _winnerStartPos.Lerp(_winnerTargetPos, moveEase);

        float openProgress = Mathf.Clamp(_victoryTimer / 0.75f, 0f, 1f);
        if (_victoryTimer < ChestOpenEnd)
        {
            _visuals.Goal.SetVictorySequence(openProgress, elixirWorldOverride: null, hideElixirInChest: false);
            _views[winner].SetVictoryCelebration(holdingElixir: false, _victoryTimer);
        }
        else if (_victoryTimer < ElixirFlyEnd)
        {
            float flyT = (_victoryTimer - ChestOpenEnd) / (ElixirFlyEnd - ChestOpenEnd);
            float ease = flyT * flyT * (3f - 2f * flyT);
            var startElixir = chestBase + new Vector2(0f, -28f);
            var endElixir = _views[winner].Position + new Vector2(0f, -36f);
            var arcPos = startElixir.Lerp(endElixir, ease) + new Vector2(0f, -16f * Mathf.Sin(flyT * Mathf.Pi));
            _visuals.Goal.SetVictorySequence(1f, elixirWorldOverride: arcPos, hideElixirInChest: false);
            _views[winner].SetVictoryCelebration(holdingElixir: false, _victoryTimer);
        }
        else
        {
            _visuals.Goal.SetVictorySequence(1f, elixirWorldOverride: null, hideElixirInChest: true);
            _views[winner].SetVictoryCelebration(holdingElixir: true, _victoryTimer - ElixirFlyEnd);
        }

        if (_victoryTimer >= VictoryPopupDelay && !_resultShown)
            ShowFinalResultPopup(_victorySnap);
    }

    private void ShowFinalResultPopup(MatchSnapshot s)
    {
        if (_resultShown) return;
        _resultShown = true;
        BuildResult(s, out string title, out string detail, out Color col);
        bool showChest = s.Outcome == OutcomeKind.Win && s.Winner >= 0 && s.Winner < _setup.Roster.Length;
        var winnerGender = showChest ? _setup.Roster[s.Winner].Gender : CharacterGender.Male;
        _hud.ShowResult(title, detail, col, showChest, s.Winner, winnerGender);
        if (_setup.Role == NetRole.Host && !_hostMatchEndedSent)
        {
            _hostMatchEndedSent = true;
            _net!.EndMatch();
        }
    }

    private void BuildResult(MatchSnapshot s, out string title, out string detail, out Color col)
    {
        string tail = _setup.Role == NetRole.Client ? "\nChờ Chủ phòng chơi lại · Esc: Rời phòng" : "\nR / Chơi lại · Esc: Về Menu";
        if (_setup.Mode == MatchMode.Solo)
        {
            bool win = s.Outcome == OutcomeKind.Win;
            title = win ? "CHIẾN THẮNG!" : "THẤT BẠI";
            col = win ? new Color("ffd166") : new Color("e63946");
            detail = (win ? "Bạn đã chạm Lọ Thuốc Trường Sinh tại đỉnh Đền!" : "Bạn đã hết lượt sống.") + tail;
            return;
        }
        if (s.Outcome == OutcomeKind.Draw)
        {
            title = "HÒA!";
            col = new Color("8ecae6");
            detail = "Tất cả nhà thám hiểm cùng bị loại trong một physics tick." + tail;
            return;
        }

        bool isLocalWin = _setup.LocalP2Index < 0 && s.Winner == _setup.LocalIndex;
        title = isLocalWin ? "CHIẾN THẮNG!" : $"{_setup.Roster[s.Winner].Name} THẮNG!";
        col = isLocalWin ? new Color("ffd166") : PlayerView.Palette[s.Winner % PlayerView.Palette.Length];
        string why = s.Reason == OutcomeReason.GoalHold
            ? $"Giữ vững GoalZone đủ {_t.GoalHoldTime:0} giây"
            : "Người thám hiểm trụ lại cuối cùng";
        detail = $"{_setup.Roster[s.Winner].Name} giành Lọ Thuốc Trường Sinh!\n{why}.{tail}";
    }

    private InputFrame ScriptedClimb()
    {
        int phase = (_scriptTick++ / 45) % 4;
        return new InputFrame(phase is 2 or 3, phase is 0 or 1, (_scriptTick % 45) < 35);
    }

    private partial class DangerBottomStrip : Node2D
    {
        private readonly float _w, _h;
        public DangerBottomStrip(float w, float h) { _w = w; _h = h; ZIndex = 15; }
        public override void _Draw() => DrawRect(new Rect2(-_w * 0.5f, _h * 0.5f - 3f, _w, 3f), new Color(0.95f, 0.22f, 0.28f, 0.72f), true);
    }
}
