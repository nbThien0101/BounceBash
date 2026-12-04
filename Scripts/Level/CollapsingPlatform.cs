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
/// Never deducts HP directly and is never registered as a Main/Aux respawn platform.
/// </summary>
public partial class CollapsingPlatform : Node2D
{
    public CollapsingPlatformState State { get; private set; } = CollapsingPlatformState.Ready;
    public float StateTimer { get; private set; }
    public Vector2 PlatformSize { get; private set; } = new(64f, 14f);
    public Rect2 LocalRect => new(-PlatformSize.X * 0.5f, -PlatformSize.Y * 0.5f, PlatformSize.X, PlatformSize.Y);

    private StaticBody2D _body = null!;
    private CollisionShape2D _collisionShape = null!;
    private float _visualClock;

    private TuningConfig Tuning => GameSession.Instance.Tuning;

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
                    GameSession.Instance.PlaySfx("sfx_bounce", 0.65f, 0.45f);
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
                    GameSession.Instance.PlaySfx("sfx_fall", 1.35f, 0.35f);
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
                    // GDD v1.0.1 1.2.3: Defer restoring collider while any player overlaps!
                    if (!IsAnyPlayerOverlapping(players))
                    {
                        State = CollapsingPlatformState.Ready;
                        StateTimer = 0f;
                        _collisionShape.Disabled = false;
                        GameSession.Instance.PlaySfx("sfx_charge", 1.25f, 0.25f);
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

            // Player foot baseline is at p.GlobalPosition.Y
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

    public override void _Draw()
    {
        Rect2 rect = LocalRect;

        switch (State)
        {
            case CollapsingPlatformState.Ready:
                DrawRect(rect, new Color("5a3629"), true);
                DrawRect(rect, new Color("d9a066"), false, 1.5f);
                // Cracked stone glyph hinting it is a collapsible temple slab
                DrawLine(new Vector2(-12f, rect.Position.Y), new Vector2(-4f, 0f), new Color("2b1815"), 1.5f);
                DrawLine(new Vector2(-4f, 0f), new Vector2(6f, rect.End.Y), new Color("2b1815"), 1.5f);
                DrawLine(new Vector2(10f, rect.Position.Y), new Vector2(14f, rect.End.Y), new Color("2b1815"), 1.2f);
                DrawLine(rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Color("ff9f1c"), 2.0f);
                break;

            case CollapsingPlatformState.Triggered:
                float progress = 1f - Mathf.Clamp(StateTimer / Mathf.Max(0.1f, Tuning.CollapseTriggerDelay), 0f, 1f);
                float shakeX = Mathf.Sin(_visualClock * 52f) * (1.2f + progress * 2.2f);
                float shakeY = Mathf.Cos(_visualClock * 44f) * (0.6f + progress * 1.0f);
                Rect2 shaken = new(rect.Position + new Vector2(shakeX, shakeY), rect.Size);
                Color warnFill = new Color("7a2e22").Lerp(new Color("e63946"), 0.35f + 0.45f * Mathf.Abs(Mathf.Sin(_visualClock * 18f)));
                DrawRect(shaken, warnFill, true);
                DrawRect(shaken, new Color("ffd166"), false, 1.8f);
                // Prominent fracture lines
                DrawLine(shaken.Position + new Vector2(shaken.Size.X * 0.25f, 0f), shaken.Position + new Vector2(shaken.Size.X * 0.4f, shaken.Size.Y), new Color("141013"), 2.0f);
                DrawLine(shaken.Position + new Vector2(shaken.Size.X * 0.65f, 0f), shaken.Position + new Vector2(shaken.Size.X * 0.55f, shaken.Size.Y), new Color("141013"), 2.0f);
                // Countdown progress strip on top edge
                DrawRect(new Rect2(shaken.Position.X, shaken.Position.Y - 3f, shaken.Size.X * (1f - progress), 2f), new Color("ffd166"), true);
                break;

            case CollapsingPlatformState.Collapsed:
                // Ghost dashed outline showing where slab will return
                DrawRect(rect, new Color(0.55f, 0.35f, 0.32f, 0.14f), true);
                DrawRect(rect, new Color(0.85f, 0.55f, 0.45f, 0.32f), false, 1.0f);
                break;

            case CollapsingPlatformState.Restoring:
                float pulse = 0.45f + 0.45f * Mathf.Abs(Mathf.Sin(_visualClock * 24f));
                DrawRect(rect, new Color(0.98f, 0.85f, 0.35f, pulse * 0.45f), true);
                DrawRect(rect, new Color(0.98f, 0.92f, 0.42f, pulse), false, 1.8f);
                break;
        }
    }
}
