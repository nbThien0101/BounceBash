using System;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>
/// One explorer's body and controller, simulated without the engine so the
/// host, the bot planner and the tests all run the exact same rules.
/// GDD v1.0.1 §1.2.1 (controls), §1.3.1 (bounce, L surface), §1.3.3 (LGH, Ghost).
///
/// Position is the feet: X = centre, Y = bottom of the collider (Y down).
/// Movement is axis-separated (X then Y) against <see cref="Terrain"/> blocks;
/// one tick moves at most MaxFallSpeed·dt (10 px at 60 Hz), below a 16 px tile.
///
/// States: GroundedIdle / GroundedMove / Charging (grounded, <see cref="JumpController.IsCharging"/>)
/// / Airborne. Transitions come from <see cref="JumpController"/> and from collisions.
/// </summary>
public sealed class Climber
{
    private readonly Tuning _t;
    private readonly DirectionResolver _dir = new();
    private float _groundedTime;
    private InputFrame _prev;

    /// <summary>Create a climber standing (not yet grounded) at <paramref name="feet"/>.</summary>
    public Climber(Tuning tuning, Vector2 feet)
    {
        _t = tuning ?? throw new ArgumentNullException(nameof(tuning));
        Jump = new JumpController(tuning);
        Position = feet;
        LastGroundedY = feet.Y;
    }

    /// <summary>Feet position (px).</summary>
    public Vector2 Position { get; set; }

    /// <summary>Velocity (px/s, Y down).</summary>
    public Vector2 Velocity { get; set; }

    /// <summary>Jump state machine.</summary>
    public JumpController Jump { get; }

    /// <summary>True while standing on a block.</summary>
    public bool Grounded { get; private set; }

    /// <summary>Index of the block stood on, −1 when airborne.</summary>
    public int GroundBlock { get; private set; } = -1;

    /// <summary>Surface currently stood on.</summary>
    public SurfaceKind Surface { get; private set; }

    /// <summary>Visual facing −1/+1.</summary>
    public int Facing { get; private set; } = 1;

    /// <summary>Direction forbidden by Direction Lock (0 none). Items are not in this build.</summary>
    public int LockedDirection { get; set; }

    /// <summary>Last Grounded Height: feet Y of the last stable ground.</summary>
    public float LastGroundedY { get; private set; }

    /// <summary>Ghost time left after respawn (s). Ghosts do not collide with players.</summary>
    public float GhostLeft { get; private set; }

    /// <summary>Knockback protection left (s): walk input cannot override vx.</summary>
    public float ProtectionLeft { get; set; }

    /// <summary>True while ghosted.</summary>
    public bool IsGhost => GhostLeft > 0f;

    /// <summary>Collider top edge.</summary>
    public float TopY => Position.Y - _t.ColliderHeight;

    /// <summary>Collider left edge.</summary>
    public float LeftX => Position.X - _t.ColliderWidth / 2f;

    /// <summary>Collider right edge.</summary>
    public float RightX => Position.X + _t.ColliderWidth / 2f;

    /// <summary>Raised on the tick a jump launches.</summary>
    public event Action? Jumped;

    /// <summary>Raised on the tick the body touches down.</summary>
    public event Action? Landed;

    /// <summary>Place at <paramref name="feet"/> after a respawn: zero velocity and charge, Jump must be re-pressed, Ghost on.</summary>
    public void Respawn(Vector2 feet)
    {
        Position = feet;
        Velocity = Vector2.Zero;
        Jump.ResetForRespawn();
        Grounded = false;
        GroundBlock = -1;
        _groundedTime = 0f;
        LastGroundedY = feet.Y;
        GhostLeft = _t.GhostDuration;
        ProtectionLeft = 0f;
    }

    /// <summary>Advance one physics tick with the keys held this tick.</summary>
    public void Step(InputFrame input, Terrain terrain, float dt)
    {
        int dir = _dir.Update(input.Left, input.Right, input.Left && !_prev.Left, input.Right && !_prev.Right);
        bool cancelPressed = input.Cancel && !_prev.Cancel;
        _prev = input;

        Vector2 v = Velocity;
        var result = Jump.Tick(new JumpTickInput(Grounded, input.Jump, cancelPressed, dir, LockedDirection, v.X), dt);

        if (result.Event == JumpEvent.Launched)
        {
            v = result.LaunchVelocity;
            Grounded = false;
            Facing = result.LaunchDirection;
            Jumped?.Invoke();
        }
        else if (Grounded)
        {
            if (!Jump.IsCharging && dir != 0 && ProtectionLeft <= 0f)
            {
                v.X = dir * _t.WalkSpeed;
                Facing = dir;
            }
            else
            {
                float decel = Surface == SurfaceKind.Slick ? _t.SlickDeceleration : _t.GroundDeceleration;
                v.X = MathF.Sign(v.X) * MathF.Max(0f, MathF.Abs(v.X) - decel * dt);
                if (Jump.IsCharging && dir != 0) Facing = dir;
            }
        }
        else if (MathF.Abs(v.X) > _t.FacingEpsilon)
        {
            Facing = MathF.Sign(v.X);
        }

        if (ProtectionLeft > 0f) ProtectionLeft = MathF.Max(0f, ProtectionLeft - dt);
        v.Y = MathF.Min(v.Y + _t.Gravity * dt, _t.MaxFallSpeed);
        Velocity = v;
        Move(terrain, dt);

        if (Grounded) { _groundedTime += dt; if (_groundedTime >= _t.LghStableTime) LastGroundedY = Position.Y; }
        else _groundedTime = 0f;

        if (GhostLeft > 0f) GhostLeft = MathF.Max(0f, GhostLeft - dt);
    }

    private void Move(Terrain terrain, float dt)
    {
        bool wasGrounded = Grounded;
        Grounded = false;
        GroundBlock = -1;
        float hw = _t.ColliderWidth / 2f, h = _t.ColliderHeight;
        Vector2 p = Position, v = Velocity;

        float dx = v.X * dt;
        if (dx != 0f)
        {
            p.X += dx;
            int hit = terrain.FirstOverlap(p.X - hw, p.Y - h, p.X + hw, p.Y);
            if (hit >= 0)
            {
                Block b = terrain.Blocks[hit];
                p.X = dx > 0f ? b.Left - hw : b.Right + hw;
                if (wasGrounded) v.X = 0f; // walking into a wall stops, no bounce
                else v.X = -MathF.Sign(dx) * MathF.Max(MathF.Abs(v.X) * _t.RestitutionWall, _t.MinWallBounce);
            }
        }

        float dy = v.Y * dt;
        if (dy != 0f)
        {
            p.Y += dy;
            int hit = terrain.FirstOverlap(p.X - hw, p.Y - h, p.X + hw, p.Y);
            if (hit >= 0)
            {
                Block b = terrain.Blocks[hit];
                if (dy > 0f)
                {
                    p.Y = b.Top;
                    v.Y = 0f;
                    Grounded = true;
                    GroundBlock = hit;
                    Surface = b.Surface;
                }
                else
                {
                    p.Y = b.Bottom + h;
                    v.Y = -v.Y * _t.RestitutionCeiling;
                }
            }
        }

        Position = p;
        Velocity = v;
        if (Grounded && !wasGrounded)
        {
            Jump.NotifyLanded();
            Landed?.Invoke();
        }
    }
}
