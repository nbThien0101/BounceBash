using System;
using System.Linq;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>Who runs the simulation on this machine.</summary>
public enum NetRole
{
    /// <summary>Solo / PvE: local simulation, no network.</summary>
    Offline,
    /// <summary>LAN host: simulates and broadcasts snapshots.</summary>
    Host,
    /// <summary>LAN client: sends keys, draws host snapshots.</summary>
    Client,
}

/// <summary>Everything a match needs to start.</summary>
/// <param name="Mode">Solo or Versus.</param>
/// <param name="Roster">Players in order.</param>
/// <param name="PeerIds">Per slot: network peer id (1 = host), 0 = bot.</param>
/// <param name="LocalIndex">Slot controlled by this machine's keyboard.</param>
/// <param name="Role">Network role.</param>
/// <param name="LocalAutopilot">Debug: drive the local slot automatically (screenshots, smoke runs).</param>
/// <param name="Seed">Seed for bot randomness.</param>
public sealed record MatchSetup(
    MatchMode Mode, PlayerSlot[] Roster, long[] PeerIds, int LocalIndex, NetRole Role, bool LocalAutopilot, int Seed);

/// <summary>
/// Runs one match scene: level visuals, player views, camera and HUD, and — on
/// the host or offline — the <see cref="Match"/> simulation plus bot brains.
/// Clients never simulate; they draw what the host sends.
/// Camera rule (team note 03/12/2026): follows the leader, rises only.
/// </summary>
public partial class MatchRunner : Node2D
{
    private MatchSetup _setup = null!;
    private LevelData _level = null!;
    private Tuning _t = null!;
    private NetSession? _net;

    private Core.Match? _match;
    private BotBrain?[] _brains = Array.Empty<BotBrain?>();
    private InputFrame[] _inputs = Array.Empty<InputFrame>();
    private PlayerView[] _views = Array.Empty<PlayerView>();
    private Camera2D _camera = null!;
    private Hud _hud = null!;
    private MatchSnapshot? _latest;
    private bool _resultShown;
    private int _scriptTick;
    private float _viewHeight;

    /// <summary>Restart pressed after the match ended (offline / host).</summary>
    public event Action? RestartRequested;

    /// <summary>Esc pressed: leave to the menu.</summary>
    public event Action? ExitRequested;

    /// <summary>Configure before adding to the tree.</summary>
    public void Setup(MatchSetup setup, LevelData level, Tuning tuning, NetSession? net)
    {
        _setup = setup;
        _level = level;
        _t = tuning;
        _net = net;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        _viewHeight = (int)ProjectSettings.GetSetting("display/window/size/viewport_height");
        bool versus = _setup.Mode == MatchMode.Versus;
        LevelBuilder.Build(this, _level, versus);

        int n = _setup.Roster.Length;
        _views = new PlayerView[n];
        for (int i = 0; i < n; i++)
        {
            var view = new PlayerView { ZIndex = 5 };
            view.Setup(_t, i, _setup.Roster[i].IsBot ? "BOT" : _setup.Roster[i].Name);
            _views[i] = view;
            AddChild(view);
        }

        _camera = new Camera2D { Position = new Vector2(_level.WidthPx / 2f, _level.HeightPx - _viewHeight / 2f) };
        AddChild(_camera);
        _camera.MakeCurrent();

        string hint = _setup.Role == NetRole.Client
            ? "A/D đi • giữ Space tích lực • thả khi giữ A/D để nhảy • S hủy • Esc rời phòng"
            : "A/D đi • giữ Space tích lực • thả khi giữ A/D để nhảy • S hủy • R chơi lại • Esc menu";
        _hud = new Hud();
        _hud.Setup(_setup.Roster, _setup.LocalIndex, _t, versus, hint);
        AddChild(_hud);

        if (_setup.Role == NetRole.Client)
        {
            _net!.SnapshotReceived += OnSnapshot;
            _hud.SetStatus("Đã vào trận — chờ dữ liệu từ host…");
            return;
        }

        _match = new Core.Match(_level, _t, _setup.Mode, _setup.Roster, _viewHeight);
        _inputs = new InputFrame[n];
        _brains = new BotBrain?[n];
        bool needBrains = _setup.Roster.Any(s => s.IsBot) || _setup.LocalAutopilot;
        if (needBrains)
        {
            var graph = NavGraph.Build(_match.Terrain, _t, (float)(1.0 / Engine.PhysicsTicksPerSecond));
            for (int i = 0; i < n; i++)
                if (_setup.Roster[i].IsBot || (_setup.LocalAutopilot && i == _setup.LocalIndex))
                    _brains[i] = new BotBrain(graph, _match, i, new Random(_setup.Seed * 31 + i));
        }
        _match.FellOff += (i, out_) => _hud.SetStatus(out_ ? $"{_setup.Roster[i].Name} bị loại!" : $"{_setup.Roster[i].Name} rơi khỏi khung hình (-1 mạng)");
        _match.Respawned += (i, c) => _hud.SetStatus($"{_setup.Roster[i].Name} hồi sinh: {(c == RespawnCase.SelfFall ? "tự rơi" : "bị bỏ lại")}");
        if (_net is not null) _net.PeerLeft += OnPeerLeft;
        Render(_match.Capture());
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_net is null) return;
        _net.SnapshotReceived -= OnSnapshot;
        _net.PeerLeft -= OnPeerLeft;
    }

    /// <inheritdoc />
    public override void _PhysicsProcess(double delta)
    {
        if (Input.IsActionJustPressed("ui_cancel")) { ExitRequested?.Invoke(); return; }
        float dt = (float)delta;

        if (_setup.Role == NetRole.Client)
        {
            var keys = _setup.LocalAutopilot ? ScriptedClimb() : InputSetup.ReadLocal();
            _net!.SendInput(keys.Pack());
            if (_latest is not null) Render(_latest);
            return;
        }

        var match = _match!;
        if (match.IsOver)
        {
            if (Input.IsActionJustPressed(InputSetup.Restart)) RestartRequested?.Invoke();
            return;
        }

        for (int i = 0; i < _inputs.Length; i++)
        {
            if (_brains[i] is BotBrain brain) _inputs[i] = brain.Think(dt);
            else if (i == _setup.LocalIndex) _inputs[i] = InputSetup.ReadLocal();
            else _inputs[i] = InputFrame.Unpack(_net?.InputOf(_setup.PeerIds[i]) ?? 0);
        }
        match.Tick(_inputs, dt);

        var snap = match.Capture();
        if (_setup.Role == NetRole.Host) _net!.SendSnapshot(snap.Serialize());
        Render(snap);
    }

    private void OnSnapshot(byte[] data)
    {
        try
        {
            if (_latest is null) _hud.SetStatus("");
            _latest = MatchSnapshot.Deserialize(data);
        }
        catch (Exception e) when (e is System.IO.EndOfStreamException or System.IO.InvalidDataException) { /* drop bad packet */ }
    }

    private void OnPeerLeft(long peerId)
    {
        int i = Array.IndexOf(_setup.PeerIds, peerId);
        if (i < 0 || _match is null) return;
        _match.Eliminate(i);
        _hud.SetStatus($"{_setup.Roster[i].Name} mất kết nối — bị loại");
    }

    private void Render(MatchSnapshot s)
    {
        for (int i = 0; i < _views.Length && i < s.Players.Length; i++) _views[i].Apply(s.Players[i]);
        _camera.Position = new Vector2(_level.WidthPx / 2f, s.CameraTop + _viewHeight / 2f);
        _hud.Apply(s);
        if (s.Outcome == OutcomeKind.None || _resultShown) return;
        _resultShown = true;
        _hud.ShowResult(ResultText(s));
        if (_setup.Role == NetRole.Host) _net!.EndMatch();
    }

    private string ResultText(MatchSnapshot s)
    {
        string tail = _setup.Role == NetRole.Client ? "\n\nChờ host chơi lại • Esc rời phòng" : "\n\nR: chơi lại • Esc: menu";
        if (_setup.Mode == MatchMode.Solo)
            return (s.Outcome == OutcomeKind.Win ? "LẤY ĐƯỢC LỌ THUỐC!" : "HẾT MẠNG") + tail;
        if (s.Outcome == OutcomeKind.Draw) return "HÒA — tất cả bị loại cùng lúc" + tail;
        string who = _setup.Roster[s.Winner].Name + (s.Winner == _setup.LocalIndex ? " (BẠN)" : "");
        string why = s.Reason == OutcomeReason.GoalHold ? $"giữ vùng đích {_t.GoalHoldTime:0}s" : "trụ lại cuối cùng";
        return $"{who} THẮNG!\n{why}" + tail;
    }

    // Debug client autopilot: alternate full-ish charged jumps left/right (no local simulation on clients).
    private InputFrame ScriptedClimb()
    {
        int t = _scriptTick++ % 160;
        bool right = (_scriptTick / 160) % 2 == 0;
        bool charge = t is >= 20 and < 50;
        bool release = t == 50;
        return new InputFrame(!right && (charge || release), right && (charge || release), charge, false);
    }
}
