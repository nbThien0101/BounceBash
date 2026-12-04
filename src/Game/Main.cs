using System;
using System.Linq;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Root of the game (res://src/Scenes/Main.tscn, node name "Main"). Loads data,
/// owns the <see cref="NetSession"/> and swaps between the menu and a match.
///
/// Debug args (after "--"), for smoke runs and screenshots:
/// <c>--mode=solo|pve|host|join</c>, <c>--bots=N</c>, <c>--ip=ADDR</c>,
/// <c>--autostart=N</c> (host starts once N humans are in), <c>--autopilot</c>
/// (local slot plays itself).
/// </summary>
public partial class Main : Node
{
    private const string TuningPath = "res://assets/data/tuning_default.tres";
    private const string LevelPath = "res://assets/data/level_greybox_solo.json";

    private Tuning _t = Tuning.GddPreset();
    private LevelData _level = null!;
    private NetSession _net = null!;
    private Node? _screen;
    private MatchSetup? _lastOffline;
    private int _seed = 1;

    private string _argMode = "";
    private int _argBots = -1;
    private string _argIp = "127.0.0.1";
    private int _argAutostart;
    private bool _argAutopilot;

    /// <inheritdoc />
    public override void _Ready()
    {
        InputSetup.EnsureActions();
        if (ResourceLoader.Exists(TuningPath) && GD.Load<TuningConfig>(TuningPath) is { } cfg) _t = cfg.ToCore();
        else GD.PushWarning($"Tuning resource missing at {TuningPath}; using GDD preset.");
        _level = LevelData.Parse(FileAccess.GetFileAsString(LevelPath));

        _net = new NetSession { Name = "NetSession" };
        AddChild(_net);
        _net.MatchStarted += OnNetMatchStarted;
        _net.Failed += msg => ShowMenu(msg);
        _net.HostLost += () => ShowMenu("Host đã thoát hoặc mất kết nối.");
        _net.LobbyChanged += TryAutostart;

        if (DebugCapture.Requested) AddChild(new DebugCapture { Name = "DebugCapture" });

        ParseArgs();
        switch (_argMode)
        {
            case "solo": StartOffline(MatchMode.Solo, 0); break;
            case "pve": StartOffline(MatchMode.Versus, _argBots < 0 ? 3 : _argBots); break;
            case "host": DoHost(); for (int i = 0; i < Math.Max(0, _argBots); i++) _net.AddBot(); break;
            case "join": DoJoin(_argIp); break;
            default: ShowMenu(""); break;
        }
    }

    private void ParseArgs()
    {
        foreach (string a in OS.GetCmdlineUserArgs())
        {
            string v = a.Contains('=') ? a[(a.IndexOf('=') + 1)..] : "";
            if (a.StartsWith("--mode=")) _argMode = v;
            else if (a.StartsWith("--bots=")) _argBots = int.Parse(v);
            else if (a.StartsWith("--ip=")) _argIp = v;
            else if (a.StartsWith("--autostart=")) _argAutostart = int.Parse(v);
            else if (a == "--autopilot") _argAutopilot = true;
        }
    }

    private void ShowMenu(string message)
    {
        var menu = new MainMenu();
        menu.Setup(_net, message, _t.LanPort);
        menu.SoloPressed += () => StartOffline(MatchMode.Solo, 0);
        menu.PvePressed += bots => StartOffline(MatchMode.Versus, bots);
        menu.HostPressed += DoHost;
        menu.JoinPressed += DoJoin;
        menu.LeavePressed += () => { _net.Leave(); ShowMenu(""); };
        Swap(menu);
        DisplayServer.WindowSetTitle("Bounce Bash");
    }

    private void DoHost()
    {
        Error err = _net.Host(_t.LanPort);
        if (err != Error.Ok) { ShowMenu($"Không mở được phòng (cổng {_t.LanPort}): {err}"); return; }
        if (_screen is not MainMenu) ShowMenu("");
        ((MainMenu)_screen!).ShowLobby();
        DisplayServer.WindowSetTitle("Bounce Bash — HOST");
    }

    private void DoJoin(string ip)
    {
        Error err = _net.Join(ip, _t.LanPort);
        if (err != Error.Ok) { ShowMenu($"Không kết nối được {ip}: {err}"); return; }
        if (_screen is not MainMenu) ShowMenu("");
        ((MainMenu)_screen!).ShowLobby();
        DisplayServer.WindowSetTitle("Bounce Bash — CLIENT");
    }

    private void TryAutostart()
    {
        if (_argAutostart <= 0 || !_net.IsHost || _screen is MatchRunner) return;
        if (_net.Slots.Count(id => id != 0) >= _argAutostart) _net.StartMatch();
    }

    private void StartOffline(MatchMode mode, int bots)
    {
        var roster = new PlayerSlot[1 + bots];
        roster[0] = new PlayerSlot("P1", false);
        for (int i = 1; i < roster.Length; i++) roster[i] = new PlayerSlot($"BOT {i + 1}", true);
        var setup = new MatchSetup(mode, roster, new long[roster.Length], 0, NetRole.Offline, _argAutopilot, _seed++);
        _lastOffline = setup;
        StartRunner(setup);
    }

    private void OnNetMatchStarted(long[] slots)
    {
        var roster = slots.Select((id, i) => new PlayerSlot(id == 0 ? $"BOT {i + 1}" : $"P{i + 1}", id == 0)).ToArray();
        int local = Array.IndexOf(slots, _net.LocalId);
        var role = _net.IsHost ? NetRole.Host : NetRole.Client;
        StartRunner(new MatchSetup(MatchMode.Versus, roster, slots, local, role, _argAutopilot, _seed++));
    }

    private void StartRunner(MatchSetup setup)
    {
        var runner = new MatchRunner();
        runner.Setup(setup, _level, _t, setup.Role == NetRole.Offline ? null : _net);
        runner.RestartRequested += () =>
        {
            if (setup.Role == NetRole.Host) _net.StartMatch();
            else if (_lastOffline is not null) StartRunner(_lastOffline with { Seed = _seed++ });
        };
        runner.ExitRequested += () => { _net.Leave(); ShowMenu(""); };
        Swap(runner);
    }

    private void Swap(Node next)
    {
        if (_screen is not null) { RemoveChild(_screen); _screen.QueueFree(); }
        _screen = next;
        AddChild(next);
    }
}
