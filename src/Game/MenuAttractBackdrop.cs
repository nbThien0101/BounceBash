using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Animated Main Menu background showing silent AI bots climbing through Bounce Bash biomes,
/// cycling across themes every 30 seconds with all jump-direction indicators hidden.
/// </summary>
public partial class MenuAttractBackdrop : Control
{
    public const float ThemeCycleSeconds = 30f;
    private const float FadeDuration = 0.65f;
    private static readonly string[] CycleModules = ["Forest0", "Mountain1", "Temple0", "Mountain0", "Forest1", "Temple0"];

    private Tuning _t = Tuning.GddPreset();
    private Node2D _worldContainer = null!;
    private ScrimOverlay _scrim = null!;
    private ColorRect _fadeRect = null!;

    private int _cycleIdx;
    private int _stageGen;
    private int _seed = 700;
    private float _cycleElapsed;
    private float _postWinHold;
    private float _fadeAlpha;
    private bool _transitioningOut;

    private LevelData? _level;
    private Core.Match? _match;
    private LevelBuilder.LevelVisuals? _visuals;
    private PlayerView[] _views = Array.Empty<PlayerView>();
    private BotBrain[] _brains = Array.Empty<BotBrain>();
    private InputFrame[] _inputs = Array.Empty<InputFrame>();
    private Task<(int Gen, NavGraph Graph, HashSet<int> Reachable)>? _navTask;

    public string CurrentModuleId { get; private set; } = CycleModules[0];
    public SectorTheme CurrentTheme { get; private set; } = SectorTheme.Forest;
    public int BotViewCount => _views.Length;
    public bool AllViewsHideJumpGuide => _views.Length > 0 && _views.All(v => v.IsAttractMode);

    public void Setup(Tuning tuning) => _t = tuning;

    public override void _Ready()
    {
        Size = new Vector2(640f, 360f);
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        // Keep entire attract world + scrim strictly below ZIndex=0 MainMenu controls/buttons
        ZIndex = -20;

        _worldContainer = new Node2D { Name = "AttractWorld" };
        AddChild(_worldContainer);

        _scrim = new ScrimOverlay { Size = new Vector2(640f, 360f), MouseFilter = MouseFilterEnum.Ignore, ZIndex = 10 };
        AddChild(_scrim);

        _fadeRect = new ColorRect
        {
            Size = new Vector2(640f, 360f),
            Color = new Color(0.03f, 0.05f, 0.09f, 0f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 11,
        };
        AddChild(_fadeRect);

        LoadStage(0);
    }

    public override void _ExitTree()
    {
        _stageGen++;
        _navTask = null;
        _match = null;
        _brains = Array.Empty<BotBrain>();
        _views = Array.Empty<PlayerView>();
    }

    public void AdvanceThemeImmediateForVerify()
    {
        LoadStage(_cycleIdx + 1);
        _transitioningOut = false;
        _fadeAlpha = 0f;
        if (_fadeRect is not null) _fadeRect.Color = new Color(0.03f, 0.05f, 0.09f, 0f);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_match is null) return;

        // Materialize BotBrains on main thread once async NavGraph build completes
        if (_brains.Length == 0 && _navTask is { IsCompletedSuccessfully: true } doneTask)
        {
            var res = doneTask.Result;
            if (res.Gen == _stageGen)
            {
                _navTask = null;
                int count = _match.Players.Count;
                _brains = new BotBrain[count];
                for (int i = 0; i < count; i++)
                    _brains[i] = new BotBrain(res.Graph, _match, i, new Random(_seed * 31 + i));
            }
        }

        _cycleElapsed += dt;

        if (!_match.IsOver)
        {
            if (_brains.Length == _inputs.Length && _brains.Length > 0)
            {
                for (int i = 0; i < _brains.Length; i++)
                    _inputs[i] = _brains[i].Think(dt);
                _match.Tick(_inputs, dt);
            }
            else
            {
                Array.Clear(_inputs, 0, _inputs.Length);
                _match.Tick(_inputs, dt);
            }

            var snap = _match.Capture();
            ApplySnapshot(snap, dt);
        }
        else
        {
            _postWinHold += dt;
        }

        if (!_transitioningOut && (_cycleElapsed >= ThemeCycleSeconds - FadeDuration || _postWinHold >= 1.5f))
        {
            _transitioningOut = true;
        }

        if (_transitioningOut)
        {
            _fadeAlpha = Mathf.Min(1f, _fadeAlpha + dt / FadeDuration);
            _fadeRect.Color = new Color(0.03f, 0.05f, 0.09f, _fadeAlpha);
            if (_fadeAlpha >= 1f)
            {
                _transitioningOut = false;
                LoadStage(_cycleIdx + 1);
            }
        }
        else if (_fadeAlpha > 0f)
        {
            _fadeAlpha = Mathf.Max(0f, _fadeAlpha - dt / FadeDuration);
            _fadeRect.Color = new Color(0.03f, 0.05f, 0.09f, _fadeAlpha);
        }
    }

    private void LoadStage(int cycleIndex)
    {
        _cycleIdx = ((cycleIndex % CycleModules.Length) + CycleModules.Length) % CycleModules.Length;
        string moduleId = CycleModules[_cycleIdx];
        CurrentModuleId = moduleId;

        int gen = ++_stageGen;
        _cycleElapsed = 0f;
        _postWinHold = 0f;
        _navTask = null;
        _brains = Array.Empty<BotBrain>();

        foreach (Node child in _worldContainer.GetChildren())
        {
            _worldContainer.RemoveChild(child);
            child.QueueFree();
        }

        var level = ModuleCatalog.BuildSingleModule(moduleId);
        _level = level;
        CurrentTheme = level.Sectors.Count > 0 ? level.Sectors[0].Theme : SectorTheme.Forest;

        _visuals = LevelBuilder.Build(_worldContainer, level, versus: true, _t.CollapseTriggerDelay);

        var roster = new[]
        {
            new PlayerSlot("BOT1", true, CharacterGender.Male),
            new PlayerSlot("BOT2", true, CharacterGender.Female),
            new PlayerSlot("BOT3", true, CharacterGender.Male),
        };
        _views = new PlayerView[roster.Length];
        for (int i = 0; i < roster.Length; i++)
        {
            var pv = new PlayerView { ZIndex = 5 };
            pv.Setup(_t, i, roster[i].Name, roster[i].Gender, showTrajectory: false);
            pv.SetAttractMode(true);
            _views[i] = pv;
            _worldContainer.AddChild(pv);
        }

        _seed++;
        _inputs = new InputFrame[roster.Length];
        _match = new Core.Match(level, _t, MatchMode.Versus, roster, 360f, _seed);

        var initial = _match.Capture();
        ApplySnapshot(initial, 0f);

        float dt = (float)(1.0 / Engine.PhysicsTicksPerSecond);
        _navTask = Task.Run(() =>
        {
            var (graph, reachable) = MatchRunner.GetOrBuildNav(level, _t, dt);
            return (gen, graph, reachable);
        });
    }

    private void ApplySnapshot(MatchSnapshot snap, float dt)
    {
        if (_visuals is null) return;
        for (int i = 0; i < _views.Length && i < snap.Players.Length; i++)
            _views[i].Apply(snap.Players[i], dt);
        _visuals.Traps.Apply(snap.Traps, dt);
        _visuals.Items.Apply(snap.Items, dt);
        _visuals.Goal.Apply(snap, dt);
        _worldContainer.Position = new Vector2(0f, -MathF.Round(snap.CameraTop));
    }

    private partial class ScrimOverlay : Control
    {
        public override void _Draw()
        {
            // Smooth horizontal readability gradient (darker behind left menu controls, clearer on right showcase)
            const int strips = 16;
            const float stripW = 640f / strips; // exact 40 px non-overlapping strips (no alpha seam lines)
            for (int i = 0; i < strips; i++)
            {
                float t = i / (float)(strips - 1);
                float alpha = Mathf.Lerp(0.56f, 0.22f, Mathf.SmoothStep(0.35f, 0.85f, t));
                DrawRect(new Rect2(i * stripW, 0f, stripW, 360f), new Color(0.03f, 0.06f, 0.11f, alpha), true);
            }
            DrawRect(new Rect2(10f, 8f, 620f, 344f), new Color(0.34f, 0.81f, 0.88f, 0.25f), false, 1f);
        }
    }
}
