using System;
using System.Linq;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Title menu and LAN lobby (GDD v1.0.1 §1.6.1 screen flow, §1.7 lobby with Bot Fill).
/// Raises events; <see cref="Main"/> decides what to start.
/// </summary>
public partial class MainMenu : Control
{
    private NetSession _net = null!;
    private string _message = "";
    private int _port;

    private VBoxContainer _home = null!;
    private VBoxContainer _lobby = null!;
    private Label _lobbyTitle = null!;
    private Label _lobbySlots = null!;
    private Label _lobbyInfo = null!;
    private Button _addBot = null!, _removeBot = null!, _start = null!;
    private SpinBox _bots = null!;
    private LineEdit _ip = null!;

    /// <summary>Solo chosen.</summary>
    public event Action? SoloPressed;
    /// <summary>PvE chosen with this many bots.</summary>
    public event Action<int>? PvePressed;
    /// <summary>Create a LAN room.</summary>
    public event Action? HostPressed;
    /// <summary>Join the LAN room at this address.</summary>
    public event Action<string>? JoinPressed;
    /// <summary>Leave the lobby.</summary>
    public event Action? LeavePressed;

    /// <summary>Configure before adding to the tree.</summary>
    public void Setup(NetSession net, string message, int port)
    {
        _net = net;
        _message = message;
        _port = port;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        Size = GetViewportRect().Size; // parent is a plain Node, so anchors have nothing to fill
        AddChild(new ColorRect { Color = new Color(0.1f, 0.13f, 0.17f), AnchorRight = 1, AnchorBottom = 1 });
        var center = new CenterContainer { AnchorRight = 1, AnchorBottom = 1 };
        AddChild(center);
        var stack = new VBoxContainer();
        stack.AddThemeConstantOverride("separation", 6);
        center.AddChild(stack);

        stack.AddChild(Text("BOUNCE BASH", 26, new Color(1f, 0.85f, 0.35f)));
        stack.AddChild(Text("The Adventure to the Forbidden Temple", 10, new Color(0.8f, 0.8f, 0.8f)));

        _home = new VBoxContainer();
        stack.AddChild(_home);
        _home.AddChild(Btn("Chơi đơn (Solo)", () => SoloPressed?.Invoke()));
        var pve = new HBoxContainer();
        _bots = new SpinBox { MinValue = 1, MaxValue = 3, Value = 3, Prefix = "Bot:" };
        _bots.GetLineEdit().AddThemeFontSizeOverride("font_size", 11);
        pve.AddChild(Btn("Đấu với Bot (PvE)", () => PvePressed?.Invoke((int)_bots.Value)));
        pve.AddChild(_bots);
        _home.AddChild(pve);
        _home.AddChild(Btn($"Tạo phòng LAN (cổng {_port})", () => HostPressed?.Invoke()));
        var join = new HBoxContainer();
        _ip = new LineEdit { Text = "127.0.0.1", CustomMinimumSize = new Vector2(120, 0), PlaceholderText = "IP host" };
        _ip.AddThemeFontSizeOverride("font_size", 11);
        join.AddChild(Btn("Vào phòng LAN", () => JoinPressed?.Invoke(_ip.Text.Trim())));
        join.AddChild(_ip);
        _home.AddChild(join);
        _home.AddChild(Btn("Thoát", () => GetTree().Quit()));

        _lobby = new VBoxContainer { Visible = false };
        stack.AddChild(_lobby);
        _lobbyTitle = Text("", 14, Colors.White);
        _lobbySlots = Text("", 11, Colors.White);
        _lobbyInfo = Text("", 9, new Color(0.75f, 0.85f, 1f));
        _lobby.AddChild(_lobbyTitle);
        _lobby.AddChild(_lobbySlots);
        _lobby.AddChild(_lobbyInfo);
        var row = new HBoxContainer();
        _addBot = Btn("+ Bot", () => _net.AddBot());
        _removeBot = Btn("- Bot", () => _net.RemoveBot());
        _start = Btn("Bắt đầu", () => _net.StartMatch());
        row.AddChild(_addBot);
        row.AddChild(_removeBot);
        row.AddChild(_start);
        _lobby.AddChild(row);
        _lobby.AddChild(Btn("Rời phòng", () => LeavePressed?.Invoke()));

        if (_message.Length > 0) stack.AddChild(Text(_message, 10, new Color(1f, 0.55f, 0.5f)));

        _net.LobbyChanged += Refresh;
        Refresh();
    }

    /// <inheritdoc />
    public override void _ExitTree() => _net.LobbyChanged -= Refresh;

    /// <summary>Switch to the lobby view (after Host/Join).</summary>
    public void ShowLobby()
    {
        _home.Visible = false;
        _lobby.Visible = true;
        Refresh();
    }

    private void Refresh()
    {
        if (!_lobby.Visible) return;
        bool host = _net.IsHost;
        _lobbyTitle.Text = host ? "PHÒNG CỦA BẠN (host)" : (_net.Slots.Count == 0 ? "Đang kết nối…" : "ĐÃ VÀO PHÒNG");
        _lobbySlots.Text = _net.Slots.Count == 0
            ? "—"
            : string.Join("\n", _net.Slots.Select((id, i) =>
                $"P{i + 1}: " + (id == 0 ? "BOT" : id == 1 ? "Host" : $"Người chơi #{id % 10000}") + (id == _net.LocalId ? " (bạn)" : "")));
        _lobbyInfo.Text = host
            ? $"IP LAN của bạn: {string.Join(", ", LocalIps())} • cổng {_port}\nCần 2–4 người (thêm Bot để đủ). Host bấm Bắt đầu."
            : "Chờ host bắt đầu trận…";
        _addBot.Visible = _removeBot.Visible = _start.Visible = host;
        _start.Disabled = _net.Slots.Count < 2;
        _addBot.Disabled = _net.Slots.Count >= NetSession.MaxPlayers;
    }

    private static string[] LocalIps() =>
        IP.GetLocalAddresses().Where(a => a.Contains('.') && !a.StartsWith("127.") && !a.StartsWith("169.254")).ToArray();

    private static Label Text(string text, int size, Color color) => new()
    {
        Text = text,
        HorizontalAlignment = HorizontalAlignment.Center,
        LabelSettings = new LabelSettings { FontSize = size, FontColor = color, OutlineSize = 3, OutlineColor = Colors.Black },
    };

    private static Button Btn(string text, Action onPressed)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(180, 0) };
        b.AddThemeFontSizeOverride("font_size", 11);
        b.Pressed += onPressed;
        return b;
    }
}
