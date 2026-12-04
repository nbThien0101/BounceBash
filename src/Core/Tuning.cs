namespace BounceBash.Core;

/// <summary>
/// Engine-independent tuning values. Populated from the TuningConfig resource
/// (assets/data/tuning_default.tres) at runtime; tests build it directly.
/// Units: px, s. Coordinates are screen space (Y grows downward).
/// Source: design/gdd/bounce-bash-gdd-v1.0.1.md §1.3.2.
/// </summary>
public sealed record Tuning
{
    /// <summary>Grounded walk speed (px/s).</summary>
    public float WalkSpeed { get; init; }
    /// <summary>Gravity acceleration (px/s²).</summary>
    public float Gravity { get; init; }
    /// <summary>Terminal fall speed (px/s).</summary>
    public float MaxFallSpeed { get; init; }
    /// <summary>Duration of the Min→Max charge phase (s).</summary>
    public float ChargeUpTime { get; init; }
    /// <summary>Duration of the Max→Min charge phase (s).</summary>
    public float ChargeDownTime { get; init; }
    /// <summary>Vertical launch speed at minimum charge (px/s).</summary>
    public float JumpVerticalMin { get; init; }
    /// <summary>Vertical launch speed at maximum charge (px/s).</summary>
    public float JumpVerticalMax { get; init; }
    /// <summary>Base horizontal launch speed v_h (px/s).</summary>
    public float JumpHorizontalSpeed { get; init; }
    /// <summary>Horizontal launch cap v_cap (px/s). GDD: TBD tuning.</summary>
    public float JumpHorizontalCap { get; init; }
    /// <summary>Minimum horizontal launch speed keeping the chosen direction v_min,dir (px/s). GDD: TBD tuning.</summary>
    public float JumpHorizontalMinDir { get; init; }
    /// <summary>Restitution against walls.</summary>
    public float RestitutionWall { get; init; }
    /// <summary>Restitution against ceilings.</summary>
    public float RestitutionCeiling { get; init; }
    /// <summary>Restitution between players.</summary>
    public float RestitutionPlayer { get; init; }
    /// <summary>Horizontal deceleration on a normal platform when not walking (px/s²).</summary>
    public float GroundDeceleration { get; init; }
    /// <summary>Horizontal deceleration on an L (slick) surface (px/s²). Must be &gt; 0 and &lt; GroundDeceleration.</summary>
    public float SlickDeceleration { get; init; }
    /// <summary>Time after landing before a new charge may start (s).</summary>
    public float LandingRecovery { get; init; }
    /// <summary>|vx| threshold for updating facing while airborne (px/s).</summary>
    public float FacingEpsilon { get; init; }
    /// <summary>Minimum horizontal speed after an airborne wall bounce (px/s).</summary>
    public float MinWallBounce { get; init; }
    /// <summary>Solo camera auto-scroll speed (px/s).</summary>
    public float SoloScrollSpeed { get; init; }
    /// <summary>Respawn point must be at least this far above the camera bottom (px).</summary>
    public float RespawnMargin { get; init; }
    /// <summary>Delay before respawn (s). v1.0.1: 0.</summary>
    public float RespawnDelay { get; init; }
    /// <summary>Lives at match start and maximum lives.</summary>
    public int MaxHp { get; init; }
    /// <summary>Ghost mode duration after respawn (s).</summary>
    public float GhostDuration { get; init; }
    /// <summary>Continuous grounded time before Last Grounded Height is recorded (s).</summary>
    public float LghStableTime { get; init; }
    /// <summary>Character collider width (px). Same for every character (GDD §1.5.4).</summary>
    public float ColliderWidth { get; init; }
    /// <summary>Character collider height (px).</summary>
    public float ColliderHeight { get; init; }
    /// <summary>Where the leader's feet sit in the frame, as a fraction of view height from the top.</summary>
    public float CameraLeaderAnchor { get; init; }
    /// <summary>Camera catch-up rate toward the leader (1/s). GDD "PvP smoothing 8". 0 = snap.</summary>
    public float CameraSmoothing { get; init; }
    /// <summary>Time a lone player must hold the GoalZone to win (s). v1.0.1: 10.</summary>
    public float GoalHoldTime { get; init; }
    /// <summary>Anti-stalemate: deadlock time before the separation impulse (s).</summary>
    public float StalemateDelay { get; init; }
    /// <summary>Anti-stalemate: time walk input cannot override knockback (s).</summary>
    public float StalemateProtection { get; init; }
    /// <summary>Anti-stalemate: horizontal separation speed given to each player (px/s).</summary>
    public float SeparationImpulse { get; init; }
    /// <summary>Bot: pause after landing before acting (s).</summary>
    public float BotReactionTime { get; init; }
    /// <summary>Bot: max ± error on planned charge, in physics ticks.</summary>
    public int BotChargeJitterTicks { get; init; }
    /// <summary>LAN port (GDD default 7777).</summary>
    public int LanPort { get; init; }
    /// <summary>Anti-stalemate: combined horizontal progress speed threshold (px/s). GDD: TBD tuning.</summary>
    public float StalemateProgressThreshold { get; init; }
    /// <summary>Kinetic Nullifier duration (s). GDD v1.0.1: 8 s.</summary>
    public float NullifierDuration { get; init; }
    /// <summary>Kinetic Nullifier spawn cooldown (s). GDD: TBD tuning.</summary>
    public float NullifierCooldown { get; init; }
    /// <summary>Direction Lock duration (s). GDD v1.0.1: 10 s preset.</summary>
    public float DirectionLockDuration { get; init; }
    /// <summary>Direction Lock spawn cooldown (s). GDD: TBD tuning.</summary>
    public float DirectionLockCooldown { get; init; }
    /// <summary>Recovery Buff spawn cooldown (s). GDD: TBD tuning.</summary>
    public float RecoveryCooldown { get; init; }
    /// <summary>Collapsing platform T warn delay before collapsing (s). GDD preset: 1.5 s.</summary>
    public float CollapseTriggerDelay { get; init; }
    /// <summary>Collapsing platform T inactive duration while collapsed (s). GDD preset: 4.0 s.</summary>
    public float CollapseInactiveDuration { get; init; }
    /// <summary>Collapsing platform T restore warning duration (s). GDD preset: 0.5 s.</summary>
    public float CollapseRestoreWarning { get; init; }
    /// <summary>GoalZone visual/physical capture margin height above pedestal (px).</summary>
    public float GoalCaptureHeight { get; init; }

    /// <summary>
    /// The v0.1 / v1.0.1 preset from the GDD table. Used by tests and as the
    /// fallback when the tuning resource is missing.
    /// </summary>
    public static Tuning GddPreset() => new()
    {
        WalkSpeed = 95f,
        Gravity = 925.71f,
        MaxFallSpeed = 600f,
        ChargeUpTime = 0.6f,
        ChargeDownTime = 0.6f,
        JumpVerticalMin = 145f,
        JumpVerticalMax = 524.57f,
        JumpHorizontalSpeed = 210f,
        JumpHorizontalCap = 300f,
        JumpHorizontalMinDir = 60f,
        RestitutionWall = 0.72f,
        RestitutionCeiling = 0.45f,
        RestitutionPlayer = 0.88f,
        GroundDeceleration = 900f,
        SlickDeceleration = 280f,
        LandingRecovery = 0.05f,
        FacingEpsilon = 8f,
        MinWallBounce = 65f,
        SoloScrollSpeed = 16f,
        RespawnMargin = 48f,
        RespawnDelay = 0f,
        MaxHp = 3,
        GhostDuration = 1f,
        LghStableTime = 0.05f,
        ColliderWidth = 14f,
        ColliderHeight = 26f,
        CameraLeaderAnchor = 0.6f,
        CameraSmoothing = 8f,
        GoalHoldTime = 10f,
        StalemateDelay = 0.5f,
        StalemateProtection = 0.2f,
        SeparationImpulse = 160f,
        BotReactionTime = 0.25f,
        BotChargeJitterTicks = 1,
        LanPort = 7777,
        StalemateProgressThreshold = 12f,
        NullifierDuration = 8f,
        NullifierCooldown = 6f,
        DirectionLockDuration = 10f,
        DirectionLockCooldown = 10f,
        RecoveryCooldown = 12f,
        CollapseTriggerDelay = 1.5f,
        CollapseInactiveDuration = 4.0f,
        CollapseRestoreWarning = 0.5f,
        GoalCaptureHeight = 48f,
    };
}
