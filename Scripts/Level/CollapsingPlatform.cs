using System.Collections.Generic;
using BounceBash.Config;
using BounceBash.Core;
using BounceBash.Player;
using Godot;

namespace BounceBash.Level;

public enum CollapsingPlatformState
{
    Ready = 0,
    Triggered = 1,
    Collapsed = 2,
    Restoring = 3
}

/// <summary>
/// Temple Trap (T): Collapsing Platform implementing GDD v1.0.1 Section 1.2.3 & 1.3.2:
/// Ready -> Triggered (1.5s shake/crack/warning, shared timer even if player leaves)
/// -> Collapsed (4.0s collider disabled)
/// -> Restoring (0.5s warning; defers re-enabling collider if a player overlaps)
/// -> Ready.
/// Uses Row 4 of the authentic OPP 3-slice platform kit atlas (cracked temple sandstone).
/// </summary>
public partial class CollapsingPlatform : Node2D
{
    public CollapsingPlatformState State { get; private set; } = CollapsingPlatformState.Ready;
    public float StateTimer { get; private set; }
    public Vector2 PlatformSize { get; private set; } = new(56f, 14f);
    public Rect2 LocalRect => new(-PlatformSize.X * 0.5f, -PlatformSize.Y * 0.5f, PlatformSize.X, PlatformSize.Y);

    private StaticBody2D _body = null!;
    private CollisionShape2D _collisionShape = null!;
    private Texture2D? _platformKitAtlas;
    private float _visualClock;

    private TuningConfig Tuning => GameSession.Instance.Tuning;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        if (ResourceLoader.Exists("res://Assets/Sprites/Tilesets/opp_platform_kits.png"))
        {
            _platformKitAtlas = GD.Load<Texture2D>("res://Assets/Sprites/Tilesets/opp_platform_kits.png");
        }
    }

    public void Configure(Vector2 topCenterLocal, float width, float height = 14.0f)
    {
        PlatformSize = new Vector2(width, height);
        Position = new Vector2(topCenterLocal.X, topCenterLocal.Y + height * 0.5f);
        State = CollapsingPlatformState.Ready;
        StateTimer = 0f;

        if (_body == null)
        {
            _body = new StaticBody2D { Name = "CollapsingBody" };
            _body.AddToGroup("CollapsingPlatform");

            _collisionShape = new CollisionShape2D
            {
                Shape = new RectangleShape2D { Size = PlatformSize }
            };
            _body.AddChild(_collisionShape);
            AddChild(_body);
        }
        else
        {
            _collisionShape.Shape = new RectangleShape2D { Size = PlatformSize };
            _collisionShape.Disabled = false;
        }

        QueueRedraw();
    }

    public bool IsSolid => State == CollapsingPlatformState.Ready || State == CollapsingPlatformState.Triggered;

    public void Step(float dt, IReadOnlyList<PlayerController> players)
    {
        _visualClock += dt;

        switch (State)
        {
            case CollapsingPlatformState.Ready:
                _collisionShape.Disabled = false;
                if (IsAnyPlayerStandingOnTop(players))
                {
                    State = CollapsingPlatformState.Triggered;
                    StateTimer = Tuning.CollapseTriggerDelay;
                    GameSession.Instance.Audio?.PlayTrapCue("warn");
                }
                break;

            case CollapsingPlatformState.Triggered:
                _collisionShape.Disabled = false;
                StateTimer -= dt;
                if (StateTimer <= 0f)
                {
                    State = CollapsingPlatformState.Collapsed;
                    StateTimer = Tuning.CollapseInactiveDuration;
                    _collisionShape.Disabled = true;
                    GameSession.Instance.Audio?.PlayTrapCue("break");
                }
                break;

            case CollapsingPlatformState.Collapsed:
                _collisionShape.Disabled = true;
                StateTimer -= dt;
                if (StateTimer <= 0f)
                {
                    State = CollapsingPlatformState.Restoring;
                    StateTimer = Tuning.CollapseRestoreWarning;
                }
                break;

            case CollapsingPlatformState.Restoring:
                _collisionShape.Disabled = true;
                StateTimer -= dt;
                if (StateTimer <= 0f)
                {
                    if (!IsAnyPlayerOverlapping(players))
                    {
                        State = CollapsingPlatformState.Ready;
                        StateTimer = 0f;
                        _collisionShape.Disabled = false;
                        GameSession.Instance.Audio?.PlayTrapCue("restore");
                    }
                }
                break;
        }

        QueueRedraw();
    }

    private bool IsAnyPlayerStandingOnTop(IReadOnlyList<PlayerController> players)
    {
        Vector2 topCenter = GlobalPosition + new Vector2(0f, -PlatformSize.Y * 0.5f);
        float halfW = PlatformSize.X * 0.5f + PlayerController.ColliderWidth * 0.45f;

        foreach (var p in players)
        {
            if (p.IsEliminated)
            {
                continue;
            }

            bool xOverlap = Mathf.Abs(p.GlobalPosition.X - topCenter.X) <= halfW;
            bool yStanding = Mathf.Abs(p.GlobalPosition.Y - topCenter.Y) <= 4.5f && p.Velocity.Y >= -15f;
            if (xOverlap && yStanding)
            {
                return true;
            }
        }
        return false;
    }

    private bool IsAnyPlayerOverlapping(IReadOnlyList<PlayerController> players)
    {
        Rect2 worldRect = new(
            GlobalPosition - PlatformSize * 0.5f - new Vector2(2f, 2f),
            PlatformSize + new Vector2(4f, 4f));

        foreach (var p in players)
        {
            if (p.IsEliminated)
            {
                continue;
            }

            Rect2 playerRect = new(
                p.GlobalPosition.X - PlayerController.ColliderWidth * 0.5f,
                p.GlobalPosition.Y - PlayerController.ColliderHeight,
                PlayerController.ColliderWidth,
                PlayerController.ColliderHeight);

            if (worldRect.Intersects(playerRect))
            {
                return true;
            }
        }
        return false;
    }

    private void DrawOppSlab(Rect2 targetRect, Color modulate)
    {
        if (_platformKitAtlas != null)
        {
            // Row 4 in opp_platform_kits.png (y = 152, h = 24): Left(0..32) + Right(64..96)
            float halfW = targetRect.Size.X * 0.5f;
            Rect2 dstL = new(targetRect.Position.X, targetRect.Position.Y, halfW, targetRect.Size.Y + 4f);
            Rect2 dstR = new(targetRect.Position.X + halfW, targetRect.Position.Y, halfW, targetRect.Size.Y + 4f);
            DrawTextureRectRegion(_platformKitAtlas, dstL, new Rect2(0, 152, 32, 24), modulate);
            DrawTextureRectRegion(_platformKitAtlas, dstR, new Rect2(64, 152, 32, 24), modulate);
        }
        else
        {
            DrawRect(targetRect, new Color("7a3628") * modulate, true);
            DrawRect(targetRect, new Color("ff9f1c") * modulate, false, 1.5f);
        }
    }

    public override void _Draw()
    {
        Rect2 rect = LocalRect;

        switch (State)
        {
            case CollapsingPlatformState.Ready:
                DrawOppSlab(rect, Colors.White);
                DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("ff9f1c"), 1.6f);
                break;

            case CollapsingPlatformState.Triggered:
                float progress = 1f - Mathf.Clamp(StateTimer / Mathf.Max(0.1f, Tuning.CollapseTriggerDelay), 0f, 1f);
                float shakeX = Mathf.Sin(_visualClock * 52f) * (1.2f + progress * 2.4f);
                float shakeY = Mathf.Cos(_visualClock * 44f) * (0.6f + progress * 1.1f);
                Rect2 shaken = new(rect.Position + new Vector2(shakeX, shakeY), rect.Size);
                Color flashMod = Colors.White.Lerp(new Color("ff595e"), 0.35f + 0.45f * Mathf.Abs(Mathf.Sin(_visualClock * 20f)));
                DrawOppSlab(shaken, flashMod);
                DrawRect(new Rect2(shaken.Position.X, shaken.Position.Y - 3f, shaken.Size.X * (1f - progress), 2f), new Color("ffd166"), true);
                break;

            case CollapsingPlatformState.Collapsed:
                DrawOppSlab(rect, new Color(1f, 0.7f, 0.6f, 0.18f));
                DrawRect(rect, new Color(0.95f, 0.60f, 0.45f, 0.35f), false, 1.0f);
                break;

            case CollapsingPlatformState.Restoring:
                float pulse = 0.45f + 0.45f * Mathf.Abs(Mathf.Sin(_visualClock * 24f));
                DrawOppSlab(rect, new Color(1.0f, 0.92f, 0.55f, pulse));
                DrawRect(rect, new Color(0.98f, 0.92f, 0.42f, pulse), false, 1.6f);
                break;
        }
    }
}
