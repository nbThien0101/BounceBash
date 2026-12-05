using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Renders one explorer from a <see cref="PlayerSnapshot"/> using native 32×32 Male/Female pixel art,
/// P1–P4 accent shader, continuous Idle↔Move walking toggle animation, Ghost ring, Nullifier shield,
/// Direction Lock L/R badge, and cyclic charge / trajectory UI. Holds no simulation state.
/// </summary>
public partial class PlayerView : Node2D
{
    /// <summary>Player colours P1–P4 (red, blue, green, yellow) per GDD §1.5.4.</summary>
    public static readonly Color[] Palette =
    {
        new("e63946"),
        new("3a86ff"),
        new("2a9d8f"),
        new("ffbe0b"),
    };

    private const float WalkAnimHalfPeriod = 0.14f;

    private Tuning _t = Tuning.GddPreset();
    private PlayerSnapshot _s;
    private Color _color;
    private string _tag = "";
    private bool _showTrajectory;
    private bool _attractMode;
    private bool _holdingVictoryElixir;
    private float _victoryAnimClock;
    private float _walkAnimTimer;
    private CharacterGender _loadedGender = (CharacterGender)255;

    public bool IsAttractMode => _attractMode;
    public bool IsHoldingVictoryElixir => _holdingVictoryElixir;

    private Sprite2D _sprite = null!;
    private Texture2D? _texIdleSouth, _texIdleEast, _texIdleWest;
    private Texture2D? _texMoveEast, _texMoveWest;
    private Texture2D? _texChargeSouth, _texChargeEast, _texChargeWest;
    private Texture2D? _texElixir;

    public bool HasAccentShader => _sprite?.Material is ShaderMaterial m && m.Shader is not null;
    public int LoadedTextureCount =>
        (_texIdleSouth is not null ? 1 : 0) + (_texIdleEast is not null ? 1 : 0) + (_texIdleWest is not null ? 1 : 0)
        + (_texMoveEast is not null ? 1 : 0) + (_texMoveWest is not null ? 1 : 0)
        + (_texChargeSouth is not null ? 1 : 0) + (_texChargeEast is not null ? 1 : 0) + (_texChargeWest is not null ? 1 : 0);
    public Texture2D? CurrentSpriteTexture => _sprite?.Texture;

    /// <summary>Configure collider scale, palette colour, badge label and initial gender.</summary>
    public void Setup(Tuning tuning, int index, string tag, CharacterGender gender, bool showTrajectory)
    {
        _t = tuning;
        _color = Palette[index % Palette.Length];
        _tag = tag;
        _showTrajectory = showTrajectory;

        _sprite = new Sprite2D
        {
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Position = new Vector2(0f, -15f),
        };

        if (ResourceLoader.Exists("res://assets/shaders/player_accent.gdshader"))
        {
            var shader = GD.Load<Shader>("res://assets/shaders/player_accent.gdshader");
            if (shader is not null)
            {
                var mat = new ShaderMaterial { Shader = shader };
                mat.SetShaderParameter("accent_color", _color);
                _sprite.Material = mat;
            }
        }
        AddChild(_sprite);
        _texElixir = LoadSprite("res://assets/sprites/props/elixir.png");
        EnsureTexturesLoaded(gender);
    }

    public void SetShowTrajectory(bool show) => _showTrajectory = show;

    public void SetVictoryCelebration(bool holdingElixir, float animClock)
    {
        _holdingVictoryElixir = holdingElixir;
        _victoryAnimClock = animClock;
        Visible = true;
        float hop = holdingElixir ? Mathf.Abs(Mathf.Sin(animClock * 5.5f)) * 5f : 0f;
        if (_sprite is not null)
        {
            _sprite.Position = new Vector2(0f, -15f - hop);
            if (holdingElixir && _texIdleSouth is not null)
                _sprite.Texture = _texIdleSouth;
            _sprite.Modulate = Colors.White;
        }
        QueueRedraw();
    }

    /// <summary>Hide all in-world HUD chrome (name badge, charge bar, jump-direction arrows, trajectory arc) for menu attract mode.</summary>
    public void SetAttractMode(bool enabled)
    {
        _attractMode = enabled;
        if (enabled) _showTrajectory = false;
        QueueRedraw();
    }

    /// <summary>Apply authoritative snapshot and advance sprite animation.</summary>
    public void Apply(in PlayerSnapshot s, float dt)
    {
        if (_holdingVictoryElixir) return;
        _s = s;
        Position = new Vector2(s.X, s.Y);
        Visible = s.Status == PlayerStatus.Active;

        EnsureTexturesLoaded(s.Gender);

        if (s.Walking && s.Grounded && s.ChargeQ <= 0f)
            _walkAnimTimer += dt;
        else
            _walkAnimTimer = 0f;

        UpdatePose();

        if (_sprite is not null)
        {
            _sprite.Position = new Vector2(0f, -15f);
            _sprite.Modulate = new Color(1f, 1f, 1f, s.Ghost ? 0.45f : 1f);
        }

        QueueRedraw();
    }

    private void EnsureTexturesLoaded(CharacterGender gender)
    {
        if (gender == _loadedGender) return;
        _loadedGender = gender;
        string prefix = gender == CharacterGender.Female ? "female" : "male";
        _texIdleSouth = LoadSprite($"res://assets/sprites/characters/{prefix}_idle_south.png");
        _texIdleEast = LoadSprite($"res://assets/sprites/characters/{prefix}_idle_east.png");
        _texIdleWest = LoadSprite($"res://assets/sprites/characters/{prefix}_idle_west.png");
        _texMoveEast = LoadSprite($"res://assets/sprites/characters/{prefix}_move_east.png");
        _texMoveWest = LoadSprite($"res://assets/sprites/characters/{prefix}_move_west.png");
        _texChargeSouth = LoadSprite($"res://assets/sprites/characters/{prefix}_charge_south.png");
        _texChargeEast = LoadSprite($"res://assets/sprites/characters/{prefix}_charge_east.png");
        _texChargeWest = LoadSprite($"res://assets/sprites/characters/{prefix}_charge_west.png");
        UpdatePose();
    }

    private static Texture2D? LoadSprite(string path) => ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    private void UpdatePose()
    {
        if (_sprite is null) return;
        bool faceRight = _s.Facing >= 0;

        if (_s.ChargeQ > 0f)
        {
            if (_s.HeldDirection == 0 && _texChargeSouth is not null) _sprite.Texture = _texChargeSouth;
            else _sprite.Texture = faceRight ? (_texChargeEast ?? _texIdleEast) : (_texChargeWest ?? _texIdleWest);
            return;
        }

        if (_s.Walking && _s.Grounded)
        {
            bool useMove = ((int)(_walkAnimTimer / WalkAnimHalfPeriod)) % 2 == 0;
            _sprite.Texture = useMove
                ? (faceRight ? (_texMoveEast ?? _texIdleEast) : (_texMoveWest ?? _texIdleWest ?? _texIdleSouth))
                : (faceRight ? _texIdleEast : (_texIdleWest ?? _texIdleSouth));
            return;
        }

        _sprite.Texture = faceRight ? _texIdleEast : (_texIdleWest ?? _texIdleSouth);
    }

    public override void _Draw()
    {
        if (_holdingVictoryElixir)
        {
            float hop = Mathf.Abs(Mathf.Sin(_victoryAnimClock * 5.5f)) * 5f;
            float vBadgeW = _tag.Contains("BOT") ? 36f : 22f;
            var vBadgePos = new Vector2(-vBadgeW * 0.5f, -62f - hop);
            DrawRect(new Rect2(vBadgePos, new Vector2(vBadgeW, 11f)), new Color(0.04f, 0.06f, 0.11f, 0.90f), true);
            DrawRect(new Rect2(vBadgePos, new Vector2(vBadgeW, 11f)), _color, false, 1.2f);
            if (ThemeDB.FallbackFont is not null)
                DrawString(ThemeDB.FallbackFont, new Vector2(vBadgePos.X, vBadgePos.Y + 9f), _tag, HorizontalAlignment.Center, vBadgeW, 8, _color.Lightened(0.25f));

            var elixirPos = new Vector2(0f, -36f - hop);
            float pulse = 0.5f + 0.5f * Mathf.Sin(_victoryAnimClock * 8f);
            DrawCircle(elixirPos, 15f + 2f * pulse, new Color("ffd166") with { A = 0.22f });
            DrawCircle(elixirPos, 11f, new Color(0.35f, 0.96f, 0.72f, 0.36f));
            for (int i = 0; i < 4; i++)
            {
                float a = _victoryAnimClock * 3.2f + i * Mathf.Pi * 0.5f;
                var sp = elixirPos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 13f;
                DrawRect(new Rect2(sp - new Vector2(1f, 1f), new Vector2(2f, 2f)), new Color("ffd166"), true);
            }

            if (_texElixir is not null)
                DrawTextureRect(_texElixir, new Rect2(elixirPos - new Vector2(11f, 11f), new Vector2(22f, 22f)), false);
            else
                DrawRect(new Rect2(elixirPos - new Vector2(5f, 7f), new Vector2(10f, 14f)), new Color(0.3f, 0.95f, 0.55f), true);
            return;
        }

        if (_s.Status != PlayerStatus.Active || _attractMode) return;

        // 1. Tag badge above head (never covers feet)
        float badgeW = _tag.Contains("BOT") ? 36f : 22f;
        var badgePos = new Vector2(-badgeW * 0.5f, -44f);
        DrawRect(new Rect2(badgePos, new Vector2(badgeW, 11f)), new Color(0.04f, 0.06f, 0.11f, 0.90f), true);
        DrawRect(new Rect2(badgePos, new Vector2(badgeW, 11f)), _color, false, 1.2f);
        if (ThemeDB.FallbackFont is not null)
            DrawString(ThemeDB.FallbackFont, new Vector2(badgePos.X, badgePos.Y + 9f), _tag, HorizontalAlignment.Center, badgeW, 8, _color.Lightened(0.25f));

        // 2. Cyclic charge bar + direction indicator (NO straight-up jump UI per UI-01)
        if (_s.ChargeQ > 0f)
        {
            bool locked = _s.DirectionLockLeft > 0f && _s.HeldDirection != 0 && _s.HeldDirection == _s.LockedDirection;
            bool blocked = _s.HeldDirection == 0 || locked;

            var barPos = new Vector2(-14f, -31f);
            DrawRect(new Rect2(barPos, new Vector2(28f, 5f)), new Color(0.03f, 0.04f, 0.08f, 0.92f), true);
            Color fill = blocked
                ? new Color("6c757d")
                : (_s.ChargeRising
                    ? new Color("ffd166").Lerp(new Color("ff595e"), _s.ChargeQ)
                    : new Color("4cc9f0").Lerp(new Color("ff595e"), _s.ChargeQ));
            DrawRect(new Rect2(barPos + new Vector2(1f, 1f), new Vector2(26f * _s.ChargeQ, 3f)), fill, true);
            DrawRect(new Rect2(barPos, new Vector2(28f, 5f)), new Color(1f, 1f, 1f, 0.35f), false, 0.8f);

            if (ThemeDB.FallbackFont is not null)
            {
                string dirSym = blocked
                    ? (_s.HeldDirection == 0 ? "GIỮ A/D" : "BỊ KHÓA")
                    : (_s.HeldDirection < 0 ? (_s.ChargeRising ? "◄▲" : "◄▼") : (_s.ChargeRising ? "▲►" : "▼►"));
                DrawString(ThemeDB.FallbackFont, new Vector2(-24f, -33f), dirSym, HorizontalAlignment.Center, 48f, 7,
                    blocked ? new Color("ff6b6b") : new Color("fff3b0"));
            }

            if (_showTrajectory && !blocked)
                DrawTrajectoryPreview(fill);
        }

        // 3. Ghost ring & Nullifier aura & Direction Lock L/R badge
        if (_s.Ghost)
            DrawArc(new Vector2(0f, -13f), 14f, 0f, Mathf.Tau, 20, new Color(0.9f, 0.96f, 1f, 0.55f), 1.2f);
        if (_s.NullifierLeft > 0f)
            DrawArc(new Vector2(0f, -13f), 16f, 0f, Mathf.Tau, 24, new Color(0.25f, 0.88f, 1f, 0.9f), 1.8f);
        if (_s.DirectionLockLeft > 0f && ThemeDB.FallbackFont is not null)
        {
            string sym = _s.LockedDirection < 0 ? "✕←" : "✕→";
            DrawString(ThemeDB.FallbackFont, new Vector2(-12f, -47f), sym, HorizontalAlignment.Center, 24f, 8, new Color("ff4d6d"));
        }
    }

    private void DrawTrajectoryPreview(Color color)
    {
        int dir = _s.HeldDirection;
        if (dir == 0) return;
        float vy = Mathf.Lerp(_t.JumpVerticalMin, _t.JumpVerticalMax, _s.ChargeQ);
        var simVel = new Vector2(dir * _t.JumpHorizontalSpeed, -vy);
        var simPos = new Vector2(0f, -13f);
        const float stepDt = 1f / 30f;

        for (int i = 1; i <= 14; i++)
        {
            simPos += simVel * stepDt;
            simVel.Y = Mathf.Min(_t.MaxFallSpeed, simVel.Y + _t.Gravity * stepDt);
            if (i % 2 == 0)
                DrawCircle(simPos, 1.5f, new Color(color.R, color.G, color.B, 0.72f));
        }
    }
}
