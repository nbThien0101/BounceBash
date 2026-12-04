using System.Collections.Generic;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// In-match HUD (GDD v1.0.1 §1.6.3): one row per player with colour, name,
/// lives as icons (no HP bar) and, in Versus, the GoalZone hold timer; a status
/// line, the control hint and the result panel. Driven only by snapshots.
/// </summary>
public partial class Hud : CanvasLayer
{
    private readonly List<Label> _rows = new();
    private IReadOnlyList<PlayerSlot> _roster = new List<PlayerSlot>();
    private int _local = -1;
    private int _maxHp = 3;
    private float _hold = 10f;
    private bool _versus;
    private Label _status = null!;
    private Label _hint = null!;
    private Label _result = null!;
    private ColorRect _resultBack = null!;

    /// <summary>Configure before adding to the tree.</summary>
    public void Setup(IReadOnlyList<PlayerSlot> roster, int localIndex, Tuning tuning, bool versus, string hint)
    {
        _roster = roster;
        _local = localIndex;
        _maxHp = tuning.MaxHp;
        _hold = tuning.GoalHoldTime;
        _versus = versus;
        _hintText = hint;
    }

    private string _hintText = "";

    /// <inheritdoc />
    public override void _Ready()
    {
        var small = new LabelSettings { FontSize = 10, OutlineSize = 3, OutlineColor = Colors.Black };
        var big = new LabelSettings { FontSize = 20, OutlineSize = 5, OutlineColor = Colors.Black, FontColor = new Color(1f, 0.9f, 0.4f) };

        for (int i = 0; i < _roster.Count; i++)
        {
            var row = new Label
            {
                Position = new Vector2(8, 6 + i * 13),
                LabelSettings = new LabelSettings { FontSize = 10, OutlineSize = 3, OutlineColor = Colors.Black, FontColor = PlayerView.Palette[i].Lightened(0.25f) },
            };
            _rows.Add(row);
            AddChild(row);
        }
        _status = new Label { Position = new Vector2(8, 8 + _roster.Count * 13), LabelSettings = small };
        _hint = new Label { Position = new Vector2(8, 340), LabelSettings = small, Text = _hintText };
        _resultBack = new ColorRect { Size = new Vector2(640, 360), Color = new Color(0, 0, 0, 0.55f), Visible = false };
        _result = new Label
        {
            Size = new Vector2(640, 360),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            LabelSettings = big,
            Visible = false,
        };
        AddChild(_status);
        AddChild(_hint);
        AddChild(_resultBack);
        AddChild(_result);
    }

    /// <summary>Refresh every row from a snapshot.</summary>
    public void Apply(MatchSnapshot s)
    {
        for (int i = 0; i < _rows.Count && i < s.Players.Length; i++)
        {
            var p = s.Players[i];
            var slot = _roster[i];
            string you = i == _local ? " (BẠN)" : "";
            string bot = slot.IsBot ? " [BOT]" : "";
            string hearts = new string('♥', p.Lives) + new string('♡', System.Math.Max(0, _maxHp - p.Lives));
            string state = p.Status switch
            {
                PlayerStatus.Eliminated => "  LOẠI",
                PlayerStatus.Pending => "  chờ hồi sinh",
                _ => "",
            };
            string timer = _versus && p.GoalTime > 0f ? $"  đích {p.GoalTime:0.0}/{_hold:0}s" : "";
            _rows[i].Text = $"{slot.Name}{bot}{you}  {hearts}{timer}{state}";
        }
        if (_versus && s.Contested) _status.Text = "VÙNG ĐÍCH BỊ TRANH CHẤP — đồng hồ dừng";
    }

    /// <summary>Show a short status line.</summary>
    public void SetStatus(string text) => _status.Text = text;

    /// <summary>Show the end-of-match panel.</summary>
    public void ShowResult(string text)
    {
        _result.Text = text;
        _result.Visible = true;
        _resultBack.Visible = true;
    }
}
