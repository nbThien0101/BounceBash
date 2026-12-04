using System;
using System.Numerics;

namespace BounceBash.Core;

/// <summary>
/// One explorer's body and controller, simulated without the engine so the
/// host, the bot planner and the tests all run the exact same rules.
/// GDD v1.0.1 §1.2.1 (controls), §1.3.1 (bounce, L surface), §1.3.3 (LGH, Ghost).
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

    /// <summary>Last resolved horizontal input direction (−1, 0, +1).</summary>
    public int LastInputDir { get; private set; }

    /// <summary>True while actively walking along a platform.</summary>
    public bool IsWalking => Grounded && !Jump.IsCharging && LastInputDir != 0 && ProtectionLeft <= 0f;

    /// <summary>Direction forbidden by Direction Lock (0 none).</summary>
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

    /// <summary>Raised on the tick the body touches down (passes pre-impact vertical speed in px/s).</summary>
    public event Action<float>? Landed;

    /// <summary>Raised on the tick charging starts.</summary>
    public event Action? ChargeStarted;

    /// <summary>Raised on the tick a charge is cancelled without launching.</summary>
    public event Action? ChargeCancelled;

    /// <summary>Raised on an airborne horizontal wall bounce (passes impact horizontal speed in px/s).</summary>
    public event Action<float>? WallBounced;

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
        int dir = _dir.Update(
            input.Left,
            input.Right,
            input.Left && !_prev.Left,
            input.Right && !_prev.Right,
            input.SameTickLastPressedDir);
        LastInputDir = dir;
        _prev = input;

        Vector2 v = Velocity;
        var result = Jump.Tick(new JumpTickInput(Grounded, input.Jump, dir, LockedDirection, v.X, input.JumpReleaseCapture), dt);

        if (result.Event == JumpEvent.ChargeStarted) ChargeStarted?.Invoke();
        else if (result.Event == JumpEvent.Cancelled) ChargeCancelled?.Invoke();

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
                if (Surface == SurfaceKind.Slick && MathF.Sign(v.X) == dir && MathF.Abs(v.X) > _t.WalkSpeed)
                {
                    v.X = MathF.Sign(v.X) * MathF.Max(_t.WalkSpeed, MathF.Abs(v.X) - _t.SlickDeceleration * dt);
                }
                else
                {
                    v.X = dir * _t.WalkSpeed;
                }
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

        if (Grounded && terrain.CanRecordLgh(GroundBlock))
        {
            _groundedTime += dt;
            if (_groundedTime >= _t.LghStableTime) LastGroundedY = Position.Y;
        }
        else
        {
            _groundedTime = 0f;
        }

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
                if (wasGrounded)
                {
                    v.X = 0f;
                }
                else
                {
                    float impactSpeed = MathF.Abs(v.X);
                    v.X = -MathF.Sign(dx) * MathF.Max(impactSpeed * _t.RestitutionWall, _t.MinWallBounce);
                    WallBounced?.Invoke(impactSpeed);
                }
            }
        }

        float preVy = v.Y;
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
                    if (!wasGrounded && b.Surface == SurfaceKind.Normal)
                        v.X = 0f;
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
            Landed?.Invoke(MathF.Abs(preVy));
        }
    }
}
