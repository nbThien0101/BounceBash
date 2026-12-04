using System.Collections.Generic;
using BounceBash.Config;
using BounceBash.Core;
using BounceBash.Physics;
using Godot;

namespace BounceBash.Player;

/// <summary>
/// Core player controller implementing GDD v1.0.1 Sections 1.2.1-1.2.3, 1.3.1-1.3.3, 1.5.4, 1.6.2:
/// - GroundedIdle / GroundedMove / Charging / Airborne / Landing state machine
/// - Cyclic Charge Min->Max->Min (no plateau, no auto-jump)
/// - Last Input Wins on A/D; NO straight jump; releasing Jump with no direction or locked direction cancels jump
/// - Low-friction surface (L) inertia glide support
/// - Ghost Mode (1.0s) after respawn with two-way player collision immunity & overlap deferral
/// - Identical hitbox (14x24) and foot baseline anchor for Male, Female, Human, and AI Bot
/// - High-readability overhead P1-P4 / BOT tag, cyclic charge bar, and status overlays
/// </summary>
public partial class PlayerController : CharacterBody2D
{
    public int SlotIndex { get; set; }
    public int PeerId { get; set; } = 1;
    public string PlayerTag { get; set; } = "P1";
    public Color TagColor { get; set; } = Colors.Red;
    public CharacterGender Gender { get; set; } = CharacterGender.Male;
    public bool IsLocalSecondaryKeyboard { get; set; }
    public bool IsBot { get; set; }

    public PlayerState CurrentState { get; private set; } = PlayerState.GroundedIdle;
    public int FacingDirection { get; private set; } = 1; // -1 = West/Left, +1 = East/Right
    public int IntendedJumpDirection { get; private set; } // -1 = Left, +1 = Right, 0 = None (cancel!)
    public float CurrentChargeTime { get; private set; }
    public bool ChargePhaseIncreasing { get; private set; } = true;
    public float ChargeRatio { get; private set; }

    // Lives & Elimination (GDD 1.2.2: 3 HP, 3rd fall = eliminated -> Spectator)
    public int RemainingLives { get; set; } = 3;
    public bool IsEliminated { get; set; }
    public bool RequireJumpReleaseAfterRespawn { get; set; }

    // Ghost Mode after respawn (GDD v1.0.1 1.3.3)
    public float GhostRemaining { get; set; }
    public bool IsGhostActive => GhostRemaining > 0f || _deferredGhostCollision;

    // Main / Aux1 / Aux2 Respawn anchors (GDD v1.0.1 1.3.3)
    public Vector2 MainRespawnPoint { get; set; }
    public Vector2 Aux1RespawnPoint { get; set; }
    public Vector2 Aux2RespawnPoint { get; set; }
    public bool HasValidMainRespawn { get; set; }
    public bool HasValidAux1Respawn { get; set; }
    public bool HasValidAux2Respawn { get; set; }

    // GoalZone tracking (GDD v1.0.1 D-01: 10.0s default)
    public float PersonalGoalTimer { get; set; } = 10.0f;
    public int GoalZoneEntriesCount { get; set; }
    public float BestAltitudeReached { get; set; }

    // Buff: Kinetic Nullifier (GDD 1.2.3 - lost on respawn)
    public float KineticNullifierRemaining { get; set; }
    public bool HasKineticNullifier => KineticNullifierRemaining > 0f;

    // Debuff: Direction Lock (GDD v1.0.1 D-06 & D-09 - Left/-1 or Right/+1 ONLY; persists across respawn!)
    public float DirectionLockRemaining { get; set; }
    public bool HasDirectionLock => DirectionLockRemaining > 0f;
    public int LockedJumpDirection { get; set; } = -1; // -1 = Left, +1 = Right

    // Network / Input snapshot state (used by Human, LAN Client, and BotController alike)
    public float NetMoveInput { get; set; }
    public bool NetJumpHeld { get; set; }
    public bool NetJumpReleasedBuffer { get; set; }

    public bool IsOnSlipperySurface { get; private set; }
    public bool IsGroundedNow => CheckIsGrounded(out _);

    private TuningConfig Tuning => GameSession.Instance.Tuning;
    private float _landingTimer;
    private float _bounceSfxCooldown;
    private float _groundInertiaVx;
    private bool _deferredGhostCollision;
    private float _chargeSfxPulseTimer;

    // Last Input Wins tracking for local human keyboard
    private bool _prevLeftKey;
    private bool _prevRightKey;
    private ulong _leftPressStamp;
    private ulong _rightPressStamp;
    private ulong _inputTickCounter;

    private Sprite2D _sprite = null!;
    private CollisionShape2D _collisionShape = null!;

    private Texture2D? _texIdleSouth;
    private Texture2D? _texIdleEast;
    private Texture2D? _texIdleWest;
    private Texture2D? _texMoveEast;
    private Texture2D? _texMoveWest;
    private Texture2D? _texChargeSouth;
    private Texture2D? _texChargeEast;
    private Texture2D? _texChargeWest;

    public const float ColliderWidth = 14.0f;
    public const float ColliderHeight = 24.0f;

    // Collision layers: Layer 1 (bit 0) = Terrain, Layer 2 (bit 1) = Solid Players, Layer 3 (bit 2) = Ghost Players
    private const uint LayerTerrain = 1;
    private const uint LayerPlayerSolid = 2;
    private const uint LayerPlayerGhost = 4;

    public override void _Ready()
    {
        FloorStopOnSlope = true;
        FloorMaxAngle = Mathf.DegToRad(40f);
        UpDirection = Vector2.Up;

        CollisionLayer = LayerPlayerSolid;
        CollisionMask = LayerTerrain | LayerPlayerSolid;

        _collisionShape = new CollisionShape2D();
        var rect = new RectangleShape2D
        {
            Size = new Vector2(ColliderWidth, ColliderHeight)
        };
        _collisionShape.Shape = rect;
        _collisionShape.Position = new Vector2(0f, -ColliderHeight * 0.5f);
        AddChild(_collisionShape);

        _sprite = new Sprite2D
        {
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Position = new Vector2(0f, -15f)
        };
        if (ResourceLoader.Exists("res://Assets/Shaders/player_accent.gdshader"))
        {
            var shader = GD.Load<Shader>("res://Assets/Shaders/player_accent.gdshader");
            if (shader != null)
            {
                var mat = new ShaderMaterial { Shader = shader };
                mat.SetShaderParameter("accent_color", TagColor);
                _sprite.Material = mat;
            }
        }
        AddChild(_sprite);

        LoadCharacterSprites();
        UpdateSpritePose();

        RemainingLives = Tuning.InitialLives;
        PersonalGoalTimer = Tuning.GoalHoldTimeSeconds;
        BestAltitudeReached = GlobalPosition.Y;
    }

    public void LoadCharacterSprites()
    {
        string prefix = Gender == CharacterGender.Female ? "female" : "male";
        _texIdleSouth = LoadSpriteOrNull($"res://Assets/Sprites/Characters/{prefix}_idle_south.png");
        _texIdleEast = LoadSpriteOrNull($"res://Assets/Sprites/Characters/{prefix}_idle_east.png");
        _texIdleWest = LoadSpriteOrNull($"res://Assets/Sprites/Characters/{prefix}_idle_west.png");
        _texMoveEast = LoadSpriteOrNull($"res://Assets/Sprites/Characters/{prefix}_move_east.png");
        _texMoveWest = LoadSpriteOrNull($"res://Assets/Sprites/Characters/{prefix}_move_west.png");
        _texChargeSouth = LoadSpriteOrNull($"res://Assets/Sprites/Characters/{prefix}_charge_south.png");
        _texChargeEast = LoadSpriteOrNull($"res://Assets/Sprites/Characters/{prefix}_charge_east.png");
        _texChargeWest = LoadSpriteOrNull($"res://Assets/Sprites/Characters/{prefix}_charge_west.png");
    }

    private static Texture2D? LoadSpriteOrNull(string path)
    {
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    public void SampleLocalInput()
    {
        if (IsBot)
        {
            return;
        }

        bool left;
        bool right;
        bool jumpHeld;

        if (IsLocalSecondaryKeyboard)
        {
            left = Input.IsKeyPressed(Key.J) || Input.IsKeyPressed(Key.Left);
            right = Input.IsKeyPressed(Key.L) || Input.IsKeyPressed(Key.Right);
            jumpHeld = Input.IsKeyPressed(Key.I) || Input.IsKeyPressed(Key.Up) || Input.IsKeyPressed(Key.Enter);
        }
        else
        {
            bool useSharedArrows = GameSession.Instance.CurrentMode != GameMode.LocalTwoPlayerTest;
            left = Input.IsKeyPressed(Key.A) || (useSharedArrows && Input.IsKeyPressed(Key.Left));
            right = Input.IsKeyPressed(Key.D) || (useSharedArrows && Input.IsKeyPressed(Key.Right));
            jumpHeld = Input.IsKeyPressed(Key.Space) || Input.IsKeyPressed(Key.W) || (useSharedArrows && Input.IsKeyPressed(Key.Up));
        }

        // GDD v1.0.1 D-08: Last Input Wins for A/D during Walking and Charging
        _inputTickCounter++;
        if (left && !_prevLeftKey)
        {
            _leftPressStamp = _inputTickCounter;
        }
        if (right && !_prevRightKey)
        {
            _rightPressStamp = _inputTickCounter;
        }
        _prevLeftKey = left;
        _prevRightKey = right;

        if (left && right)
        {
            NetMoveInput = _rightPressStamp >= _leftPressStamp ? 1f : -1f;
        }
        else if (left)
        {
            NetMoveInput = -1f;
        }
        else if (right)
        {
            NetMoveInput = 1f;
        }
        else
        {
            NetMoveInput = 0f;
        }

        if (NetJumpHeld && !jumpHeld)
        {
            NetJumpReleasedBuffer = true;
        }
        NetJumpHeld = jumpHeld;
    }

    public void SimulateTick(float dt, bool isAuthoritativeHost, IReadOnlyList<PlayerController>? allPlayers = null)
    {
        if (IsEliminated)
        {
            Visible = false;
            _collisionShape.Disabled = true;
            return;
        }

        Visible = true;
        _collisionShape.Disabled = false;

        if (_bounceSfxCooldown > 0f)
        {
            _bounceSfxCooldown -= dt;
        }

        // Update Ghost Mode timer & collision layer isolation (GDD v1.0.1 1.3.3)
        if (GhostRemaining > 0f)
        {
            GhostRemaining = Mathf.Max(0f, GhostRemaining - dt);
            if (GhostRemaining <= 0f)
            {
                _deferredGhostCollision = true;
            }
        }
        if (_deferredGhostCollision && !IsOverlappingAnotherPlayer(allPlayers))
        {
            _deferredGhostCollision = false;
        }
        UpdateGhostCollisionAndVisual();

        // Update active Buff / Debuff timers
        if (KineticNullifierRemaining > 0f)
        {
            KineticNullifierRemaining = Mathf.Max(0f, KineticNullifierRemaining - dt);
        }
        if (DirectionLockRemaining > 0f)
        {
            DirectionLockRemaining = Mathf.Max(0f, DirectionLockRemaining - dt);
        }

        if (!isAuthoritativeHost)
        {
            UpdateSpritePose();
            QueueRedraw();
            return;
        }

        // Respawn input lock check (GDD 1.2.1: after respawn, player must release jump and press again)
        if (RequireJumpReleaseAfterRespawn)
        {
            if (!NetJumpHeld)
            {
                RequireJumpReleaseAfterRespawn = false;
                NetJumpReleasedBuffer = false;
            }
        }

        int moveDir = NetMoveInput < -0.2f ? -1 : (NetMoveInput > 0.2f ? 1 : 0);

        switch (CurrentState)
        {
            case PlayerState.Landing:
                _landingTimer -= dt;
                bool groundedLand = CheckIsGrounded(out bool landSlippery);
                IsOnSlipperySurface = landSlippery;
                DecayGroundInertia(dt, landSlippery);
                Velocity = new Vector2(_groundInertiaVx, 0f);
                if (!groundedLand)
                {
                    CurrentState = PlayerState.Airborne;
                }
                else if (_landingTimer <= 0f)
                {
                    CurrentState = PlayerState.GroundedIdle;
                }
                break;

            case PlayerState.GroundedIdle:
            case PlayerState.GroundedMove:
                if (!CheckIsGrounded(out bool onSlippery))
                {
                    IsOnSlipperySurface = false;
                    CurrentState = PlayerState.Airborne;
                    break;
                }
                IsOnSlipperySurface = onSlippery;

                if (NetJumpHeld && !RequireJumpReleaseAfterRespawn)
                {
                    // Enter Charging immediately; stop active walking, preserve residual slide inertia
                    CurrentState = PlayerState.Charging;
                    CurrentChargeTime = 0f;
                    ChargeRatio = 0f;
                    ChargePhaseIncreasing = true;
                    _chargeSfxPulseTimer = 0f;
                    IntendedJumpDirection = moveDir;
                    if (moveDir != 0)
                    {
                        FacingDirection = moveDir;
                    }
                    GameSession.Instance.Audio?.PlayChargePulse(0.05f, true, IsBot);
                }
                else
                {
                    DecayGroundInertia(dt, onSlippery);
                    if (moveDir != 0)
                    {
                        FacingDirection = moveDir;
                        CurrentState = PlayerState.GroundedMove;
                        float walkVx = moveDir * Tuning.WalkSpeed;
                        // Combine walk speed with any residual slippery slide
                        Velocity = new Vector2(
                            Mathf.Abs(_groundInertiaVx) > Mathf.Abs(walkVx) && Mathf.Sign(_groundInertiaVx) == moveDir
                                ? _groundInertiaVx
                                : walkVx,
                            0f);
                    }
                    else
                    {
                        CurrentState = PlayerState.GroundedIdle;
                        Velocity = new Vector2(_groundInertiaVx, 0f);
                    }
                }
                break;

            case PlayerState.Charging:
                if (!CheckIsGrounded(out bool chargeSlippery))
                {
                    IsOnSlipperySurface = false;
                    ResetChargeState();
                    CurrentState = PlayerState.Airborne;
                    break;
                }
                IsOnSlipperySurface = chargeSlippery;

                // GDD v1.0.1 1.2.1 & 1.3.1: Residual inertia glides during Charging; if it slides off ledge -> Airborne
                DecayGroundInertia(dt, chargeSlippery);
                Velocity = new Vector2(_groundInertiaVx, 0f);

                // GDD v1.0.1 D-08: Track live A/D only (no storing released directions!)
                IntendedJumpDirection = moveDir;
                if (moveDir != 0)
                {
                    FacingDirection = moveDir;
                }

                // GDD v1.0.1 1.3.2: Cyclic Min -> Max -> Min -> Max (no plateau, no auto-jump!)
                CurrentChargeTime += dt;
                float tUp = Mathf.Max(0.05f, Tuning.MaxChargeTime);
                float tDown = Mathf.Max(0.05f, Tuning.ChargeDownTime);
                float cycleLen = tUp + tDown;
                float tau = CurrentChargeTime % cycleLen;
                if (tau <= tUp)
                {
                    ChargePhaseIncreasing = true;
                    ChargeRatio = Mathf.Clamp(tau / tUp, 0f, 1f);
                }
                else
                {
                    ChargePhaseIncreasing = false;
                    ChargeRatio = Mathf.Clamp(1.0f - (tau - tUp) / tDown, 0f, 1f);
                }

                _chargeSfxPulseTimer += dt;
                if (_chargeSfxPulseTimer >= 0.28f)
                {
                    _chargeSfxPulseTimer = 0f;
                    GameSession.Instance.Audio?.PlayChargePulse(ChargeRatio, ChargePhaseIncreasing, IsBot);
                }

                if (NetJumpReleasedBuffer || !NetJumpHeld)
                {
                    NetJumpReleasedBuffer = false;
                    ExecuteJumpRelease();
                }
                break;

            case PlayerState.Airborne:
                NetJumpReleasedBuffer = false;
                IsOnSlipperySurface = false;
                // NO air control, NO double jump (GDD 1.2.1 & T03)
                float newVy = Mathf.Min(Tuning.MaxFallSpeed, Velocity.Y + Tuning.Gravity * dt);
                Velocity = new Vector2(Velocity.X, newVy);
                break;
        }

        PerformPhysicsStep(dt);

        if (GlobalPosition.Y < BestAltitudeReached)
        {
            BestAltitudeReached = GlobalPosition.Y;
        }

        UpdateSpritePose();
        QueueRedraw();
    }

    private void DecayGroundInertia(float dt, bool onSlippery)
    {
        if (Mathf.Abs(_groundInertiaVx) <= 0.5f)
        {
            _groundInertiaVx = 0f;
            return;
        }
        float decel = onSlippery ? Tuning.SlipperyDeceleration : Tuning.NormalGroundDeceleration;
        float mag = Mathf.Max(0f, Mathf.Abs(_groundInertiaVx) - decel * dt);
        _groundInertiaVx = Mathf.Sign(_groundInertiaVx) * mag;
    }

    private void ResetChargeState()
    {
        CurrentChargeTime = 0f;
        ChargeRatio = 0f;
        ChargePhaseIncreasing = true;
    }

    private void ExecuteJumpRelease()
    {
        int finalDir = IntendedJumpDirection;

        // GDD v1.0.1 D-08 & D-09:
        // - No straight jump: releasing Jump while holding neither A nor D CANCELS the jump.
        // - If priority direction is locked by DirectionLock, CANCEL the jump (never auto-flip!).
        if (finalDir == 0 || (HasDirectionLock && finalDir == LockedJumpDirection))
        {
            ResetChargeState();
            CurrentState = PlayerState.GroundedIdle;
            return;
        }

        float ratio = ChargeRatio;
        float jumpSpeed = Mathf.Lerp(Tuning.MinJumpSpeed, Tuning.MaxJumpSpeed, ratio);

        // GDD v1.0.1 1.3.1: Preserve horizontal inertia without reversing chosen jump direction
        float speedMag = Mathf.Clamp(
            Tuning.HorizontalJumpSpeed + finalDir * _groundInertiaVx,
            Tuning.MinDirectionalJumpSpeed,
            Tuning.MaxHorizontalJumpSpeed);
        float vx = finalDir * speedMag;
        float vy = -jumpSpeed;

        FacingDirection = finalDir;
        _groundInertiaVx = 0f;
        Velocity = new Vector2(vx, vy);
        ResetChargeState();
        CurrentState = PlayerState.Airborne;
        GameSession.Instance.Audio?.PlayJumpRelease(Gender, ratio, IsBot);
    }

    private void PerformPhysicsStep(float dt)
    {
        Vector2 remainingMotion = Velocity * dt;
        const int maxBounces = 3;

        for (int i = 0; i < maxBounces && remainingMotion.LengthSquared() > 0.0001f; i++)
        {
            var collision = MoveAndCollide(remainingMotion);
            if (collision == null)
            {
                break;
            }

            remainingMotion = collision.GetRemainder();
            Vector2 normal = collision.GetNormal();
            GodotObject? collider = collision.GetCollider();

            if (collider is PlayerController otherPlayer)
            {
                if (IsGhostActive || otherPlayer.IsGhostActive)
                {
                    continue;
                }

                float relSpeed = (Velocity - otherPlayer.Velocity).Length();
                bool resolved = CollisionResolver.TryResolvePlayerPair(this, otherPlayer, normal, Tuning);
                if (resolved && _bounceSfxCooldown <= 0f)
                {
                    _bounceSfxCooldown = 0.14f;
                    GameSession.Instance.Audio?.PlayPlayerCollision(Mathf.Max(110f, relSpeed), otherPlayer.Gender);
                }

                UpdateAirborneFacingFromVelocity();
                remainingMotion = remainingMotion.Bounce(normal) * 0.5f;
                continue;
            }

            if (CurrentState == PlayerState.Airborne)
            {
                bool isBounceWall = collider is Node node && node.IsInGroup("BounceWall");
                bool isSlipperyLand = collider is Node slipNode && slipNode.IsInGroup("LowFrictionL");
                float preLandingVx = Velocity.X;
                float preImpactSpeed = Velocity.Length();

                Vector2 newVel = CollisionResolver.ResolveTerrainBounce(
                    Velocity,
                    normal,
                    isBounceWall,
                    Tuning,
                    out bool landedOnGround,
                    out bool bouncedOffWallOrCeiling);

                Velocity = newVel;

                if (landedOnGround)
                {
                    CurrentState = PlayerState.Landing;
                    _landingTimer = Tuning.LandingRecoveryTime;
                    // On Low-Friction surface L, keep partial horizontal slide momentum!
                    _groundInertiaVx = isSlipperyLand ? Mathf.Clamp(preLandingVx * 0.78f, -210f, 210f) : 0f;
                    IsOnSlipperySurface = isSlipperyLand;
                    GameSession.Instance.Audio?.PlayLand(preImpactSpeed, IsBot);
                    remainingMotion = Vector2.Zero;
                    break;
                }

                if (bouncedOffWallOrCeiling)
                {
                    if (_bounceSfxCooldown <= 0f)
                    {
                        _bounceSfxCooldown = 0.11f;
                        GameSession.Instance.Audio?.PlayWallBounce(preImpactSpeed, IsBot);
                    }
                    UpdateAirborneFacingFromVelocity();
                    remainingMotion = remainingMotion.Bounce(normal) * Tuning.WallRestitution;
                }
            }
            else
            {
                if (Mathf.Abs(normal.X) > 0.7f)
                {
                    Velocity = new Vector2(0f, Velocity.Y);
                    _groundInertiaVx = 0f;
                    break;
                }
                remainingMotion = remainingMotion.Slide(normal);
            }
        }
    }

    private bool CheckIsGrounded(out bool onSlipperySurface)
    {
        onSlipperySurface = false;
        var col = MoveAndCollide(new Vector2(0f, 2.2f), testOnly: true);
        if (col == null)
        {
            return false;
        }
        if (col.GetNormal().Y > -0.5f)
        {
            return false;
        }
        if (col.GetCollider() is Node node && node.IsInGroup("LowFrictionL"))
        {
            onSlipperySurface = true;
        }
        return true;
    }

    public void ApplyExternalImpulse(Vector2 impulseVelocityDelta)
    {
        Velocity += impulseVelocityDelta;
        Velocity = new Vector2(
            Mathf.Clamp(Velocity.X, -420f, 420f),
            Mathf.Clamp(Velocity.Y, -Tuning.MaxJumpSpeed * 1.15f, Tuning.MaxFallSpeed));

        if (Velocity.Y < -20f || !CheckIsGrounded(out bool slippery))
        {
            ResetChargeState();
            CurrentState = PlayerState.Airborne;
        }
        else
        {
            _groundInertiaVx = Mathf.Clamp(Velocity.X, -260f, 260f);
            IsOnSlipperySurface = slippery;
        }

        UpdateAirborneFacingFromVelocity();
    }

    private void UpdateAirborneFacingFromVelocity()
    {
        if (Mathf.Abs(Velocity.X) > Tuning.FacingVelocityEpsilon)
        {
            FacingDirection = Velocity.X > 0f ? 1 : -1;
        }
    }

    public void ActivateKineticNullifier(float duration)
    {
        KineticNullifierRemaining = duration;
        GameSession.Instance.Audio?.PlayItemEffect(ItemEffectType.KineticNullifier);
    }

    public void ApplyDirectionLock(int lockedDir, float duration)
    {
        // GDD v1.0.1 D-06: Only Left (-1) or Right (+1); never Straight (0); persists across respawn!
        LockedJumpDirection = lockedDir < 0 ? -1 : 1;
        DirectionLockRemaining = duration;
        GameSession.Instance.Audio?.PlayItemEffect(ItemEffectType.DirectionLock);
    }

    public void RespawnAt(Vector2 targetPoint)
    {
        // GDD v1.0.1 1.2.1 & 1.3.3:
        // Reset velocity & charge to 0, require jump release, lose Nullifier, KEEP DirectionLock, activate 1s Ghost Mode!
        GlobalPosition = targetPoint;
        Velocity = Vector2.Zero;
        _groundInertiaVx = 0f;
        ResetChargeState();
        KineticNullifierRemaining = 0f;
        GhostRemaining = Tuning.GhostDurationSeconds;
        _deferredGhostCollision = false;
        CurrentState = PlayerState.GroundedIdle;
        RequireJumpReleaseAfterRespawn = true;
        NetJumpReleasedBuffer = false;
        UpdateGhostCollisionAndVisual();
    }

    private bool IsOverlappingAnotherPlayer(IReadOnlyList<PlayerController>? allPlayers)
    {
        if (allPlayers == null)
        {
            return false;
        }

        Rect2 myRect = new(
            GlobalPosition.X - ColliderWidth * 0.5f,
            GlobalPosition.Y - ColliderHeight,
            ColliderWidth,
            ColliderHeight);

        foreach (var other in allPlayers)
        {
            if (other == this || other.IsEliminated)
            {
                continue;
            }
            Rect2 otherRect = new(
                other.GlobalPosition.X - ColliderWidth * 0.5f,
                other.GlobalPosition.Y - ColliderHeight,
                ColliderWidth,
                ColliderHeight);
            if (myRect.Intersects(otherRect))
            {
                return true;
            }
        }
        return false;
    }

    private void UpdateGhostCollisionAndVisual()
    {
        if (IsGhostActive)
        {
            CollisionLayer = LayerPlayerGhost;
            CollisionMask = LayerTerrain;
            if (_sprite != null)
            {
                _sprite.Modulate = new Color(1f, 1f, 1f, 0.48f);
            }
        }
        else
        {
            CollisionLayer = LayerPlayerSolid;
            CollisionMask = LayerTerrain | LayerPlayerSolid;
            if (_sprite != null)
            {
                _sprite.Modulate = Colors.White;
            }
        }
    }

    private void UpdateSpritePose()
    {
        if (_sprite == null)
        {
            return;
        }

        bool faceRight = FacingDirection >= 0;

        switch (CurrentState)
        {
            case PlayerState.Charging:
                if (IntendedJumpDirection == 0 && _texChargeSouth != null)
                {
                    _sprite.Texture = _texChargeSouth;
                }
                else
                {
                    _sprite.Texture = faceRight ? _texChargeEast : _texChargeWest;
                }
                break;

            case PlayerState.GroundedMove:
                _sprite.Texture = faceRight ? _texMoveEast : _texMoveWest;
                break;

            case PlayerState.Airborne:
            case PlayerState.GroundedIdle:
            case PlayerState.Landing:
            default:
                _sprite.Texture = faceRight ? _texIdleEast : (_texIdleWest ?? _texIdleSouth);
                break;
        }
    }

    public override void _Draw()
    {
        if (IsEliminated)
        {
            return;
        }

        // 1. High-contrast P1-P4 / BOT Tag Badge above head (UI-02: never obscures feet or platform edges!)
        string displayTag = IsBot ? $"{PlayerTag}·AI" : PlayerTag;
        float badgeW = IsBot ? 34f : 22f;
        Vector2 badgePos = new(-badgeW * 0.5f, -44f);
        DrawRect(new Rect2(badgePos, new Vector2(badgeW, 11f)), new Color(0.04f, 0.06f, 0.11f, 0.92f), true);
        DrawRect(new Rect2(badgePos, new Vector2(badgeW, 11f)), TagColor, false, 1.2f);
        if (ThemeDB.FallbackFont != null)
        {
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(badgePos.X, badgePos.Y + 9f),
                displayTag,
                HorizontalAlignment.Center,
                badgeW,
                8,
                TagColor);
        }

        // 2. Cyclic Charge Bar + Direction Arrow when Charging (UI-01: never shows straight-up jump option!)
        if (CurrentState == PlayerState.Charging)
        {
            float ratio = ChargeRatio;
            bool isCancelledOrBlocked = IntendedJumpDirection == 0 || (HasDirectionLock && IntendedJumpDirection == LockedJumpDirection);

            Vector2 barPos = new(-14f, -31f);
            DrawRect(new Rect2(barPos, new Vector2(28f, 5f)), new Color(0.03f, 0.04f, 0.08f, 0.92f), true);

            Color chargeCol = isCancelledOrBlocked
                ? new Color("6c757d")
                : (ChargePhaseIncreasing
                    ? new Color("ffd166").Lerp(new Color("ff595e"), ratio)
                    : new Color("4cc9f0").Lerp(new Color("ff595e"), ratio));

            DrawRect(new Rect2(barPos + new Vector2(1f, 1f), new Vector2(26f * ratio, 3f)), chargeCol, true);
            DrawRect(new Rect2(barPos, new Vector2(28f, 5f)), new Color(1f, 1f, 1f, 0.35f), false, 0.8f);

            // Phase arrow + Left/Right indicator
            if (ThemeDB.FallbackFont != null)
            {
                string dirSym = isCancelledOrBlocked
                    ? (IntendedJumpDirection == 0 ? "GIỮ A/D" : "BỊ KHÓA")
                    : (IntendedJumpDirection < 0
                        ? (ChargePhaseIncreasing ? "◄▲" : "◄▼")
                        : (ChargePhaseIncreasing ? "▲►" : "▼►"));
                DrawString(
                    ThemeDB.FallbackFont,
                    new Vector2(-24f, -33f),
                    dirSym,
                    HorizontalAlignment.Center,
                    48f,
                    7,
                    isCancelledOrBlocked ? new Color("ff6b6b") : new Color("fff3b0"));
            }

            // Optional parabola preview ONLY when a valid Left/Right unlocked direction is held
            if (GameSession.Instance.ShowTrajectoryPreview && !isCancelledOrBlocked)
            {
                DrawJumpParabolaPreview(ratio, chargeCol);
            }
        }

        // 3. Ghost Mode subtle ring
        if (IsGhostActive)
        {
            DrawArc(new Vector2(0f, -12f), 14f, 0f, Mathf.Tau, 20, new Color(0.9f, 0.96f, 1.0f, 0.55f), 1.2f);
        }

        // 4. Kinetic Nullifier Shield aura (GDD 1.2.3)
        if (HasKineticNullifier)
        {
            DrawArc(new Vector2(0f, -12f), 16f, 0f, Mathf.Tau, 24, new Color(0.25f, 0.88f, 1.0f, 0.90f), 1.8f);
        }

        // 5. Direction Lock warning badge (Left or Right ONLY)
        if (HasDirectionLock && ThemeDB.FallbackFont != null)
        {
            string lockText = LockedJumpDirection < 0 ? "✕←" : "✕→";
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(-12f, -47f),
                lockText,
                HorizontalAlignment.Center,
                24f,
                8,
                new Color("ff4d6d"));
        }
    }

    private void DrawJumpParabolaPreview(float chargeRatio, Color color)
    {
        int dir = IntendedJumpDirection;
        if (dir == 0 || (HasDirectionLock && dir == LockedJumpDirection))
        {
            return;
        }

        float jumpSpeed = Mathf.Lerp(Tuning.MinJumpSpeed, Tuning.MaxJumpSpeed, chargeRatio);
        float speedMag = Mathf.Clamp(
            Tuning.HorizontalJumpSpeed + dir * _groundInertiaVx,
            Tuning.MinDirectionalJumpSpeed,
            Tuning.MaxHorizontalJumpSpeed);
        Vector2 simVel = new(dir * speedMag, -jumpSpeed);
        Vector2 simPos = new(0f, -12f);
        const float stepDt = 1.0f / 30.0f;

        for (int i = 1; i <= 16; i++)
        {
            simPos += simVel * stepDt;
            simVel.Y = Mathf.Min(Tuning.MaxFallSpeed, simVel.Y + Tuning.Gravity * stepDt);
            if (i % 2 == 0)
            {
                DrawCircle(simPos, 1.5f, new Color(color.R, color.G, color.B, 0.72f));
            }
        }
    }
}
