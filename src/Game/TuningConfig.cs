using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Godot resource holding all gameplay tuning (GDD v1.0.1 §1.3.2).
/// Data lives in assets/data/tuning_default.tres; property defaults mirror the
/// GDD preset only so a fresh resource starts from valid values.
/// </summary>
[GlobalClass]
public partial class TuningConfig : Resource
{
    private static readonly Tuning P = Tuning.GddPreset();

    [ExportGroup("Movement")]
    [Export] public float WalkSpeed { get; set; } = P.WalkSpeed;
    [Export] public float Gravity { get; set; } = P.Gravity;
    [Export] public float MaxFallSpeed { get; set; } = P.MaxFallSpeed;
    [Export] public float GroundDeceleration { get; set; } = P.GroundDeceleration;
    [Export] public float SlickDeceleration { get; set; } = P.SlickDeceleration;
    [Export] public float LandingRecovery { get; set; } = P.LandingRecovery;
    [Export] public float FacingEpsilon { get; set; } = P.FacingEpsilon;

    [ExportGroup("Jump")]
    [Export] public float ChargeUpTime { get; set; } = P.ChargeUpTime;
    [Export] public float ChargeDownTime { get; set; } = P.ChargeDownTime;
    [Export] public float JumpVerticalMin { get; set; } = P.JumpVerticalMin;
    [Export] public float JumpVerticalMax { get; set; } = P.JumpVerticalMax;
    [Export] public float JumpHorizontalSpeed { get; set; } = P.JumpHorizontalSpeed;
    [Export] public float JumpHorizontalCap { get; set; } = P.JumpHorizontalCap;
    [Export] public float JumpHorizontalMinDir { get; set; } = P.JumpHorizontalMinDir;

    [ExportGroup("Bounce")]
    [Export] public float RestitutionWall { get; set; } = P.RestitutionWall;
    [Export] public float RestitutionCeiling { get; set; } = P.RestitutionCeiling;
    [Export] public float RestitutionPlayer { get; set; } = P.RestitutionPlayer;
    [Export] public float MinWallBounce { get; set; } = P.MinWallBounce;

    [ExportGroup("Camera and lives")]
    [Export] public float SoloScrollSpeed { get; set; } = P.SoloScrollSpeed;
    [Export] public float RespawnMargin { get; set; } = P.RespawnMargin;
    [Export] public float RespawnDelay { get; set; } = P.RespawnDelay;
    [Export] public int MaxHp { get; set; } = P.MaxHp;
    [Export] public float GhostDuration { get; set; } = P.GhostDuration;
    [Export] public float LghStableTime { get; set; } = P.LghStableTime;

    [ExportGroup("Character")]
    [Export] public float ColliderWidth { get; set; } = P.ColliderWidth;
    [Export] public float ColliderHeight { get; set; } = P.ColliderHeight;

    [ExportGroup("Camera")]
    [Export] public float CameraLeaderAnchor { get; set; } = P.CameraLeaderAnchor;
    [Export] public float CameraSmoothing { get; set; } = P.CameraSmoothing;

    [ExportGroup("Match")]
    [Export] public float GoalHoldTime { get; set; } = P.GoalHoldTime;
    [Export] public float StalemateDelay { get; set; } = P.StalemateDelay;
    [Export] public float StalemateProtection { get; set; } = P.StalemateProtection;
    [Export] public float SeparationImpulse { get; set; } = P.SeparationImpulse;
    [Export] public float StalemateProgressThreshold { get; set; } = P.StalemateProgressThreshold;
    [Export] public int LanPort { get; set; } = P.LanPort;

    [ExportGroup("Items and Traps")]
    [Export] public float NullifierDuration { get; set; } = P.NullifierDuration;
    [Export] public float NullifierCooldown { get; set; } = P.NullifierCooldown;
    [Export] public float DirectionLockDuration { get; set; } = P.DirectionLockDuration;
    [Export] public float DirectionLockCooldown { get; set; } = P.DirectionLockCooldown;
    [Export] public float RecoveryCooldown { get; set; } = P.RecoveryCooldown;
    [Export] public float CollapseTriggerDelay { get; set; } = P.CollapseTriggerDelay;
    [Export] public float CollapseInactiveDuration { get; set; } = P.CollapseInactiveDuration;
    [Export] public float CollapseRestoreWarning { get; set; } = P.CollapseRestoreWarning;

    [ExportGroup("Bot")]
    [Export] public float BotReactionTime { get; set; } = P.BotReactionTime;
    [Export] public int BotChargeJitterTicks { get; set; } = P.BotChargeJitterTicks;

    /// <summary>Convert to the engine-independent tuning used by src/Core.</summary>
    public Tuning ToCore() => new()
    {
        WalkSpeed = WalkSpeed,
        Gravity = Gravity,
        MaxFallSpeed = MaxFallSpeed,
        ChargeUpTime = ChargeUpTime,
        ChargeDownTime = ChargeDownTime,
        JumpVerticalMin = JumpVerticalMin,
        JumpVerticalMax = JumpVerticalMax,
        JumpHorizontalSpeed = JumpHorizontalSpeed,
        JumpHorizontalCap = JumpHorizontalCap,
        JumpHorizontalMinDir = JumpHorizontalMinDir,
        RestitutionWall = RestitutionWall,
        RestitutionCeiling = RestitutionCeiling,
        RestitutionPlayer = RestitutionPlayer,
        GroundDeceleration = GroundDeceleration,
        SlickDeceleration = SlickDeceleration,
        LandingRecovery = LandingRecovery,
        FacingEpsilon = FacingEpsilon,
        MinWallBounce = MinWallBounce,
        SoloScrollSpeed = SoloScrollSpeed,
        RespawnMargin = RespawnMargin,
        RespawnDelay = RespawnDelay,
        MaxHp = MaxHp,
        GhostDuration = GhostDuration,
        LghStableTime = LghStableTime,
        ColliderWidth = ColliderWidth,
        ColliderHeight = ColliderHeight,
        CameraLeaderAnchor = CameraLeaderAnchor,
        CameraSmoothing = CameraSmoothing,
        GoalHoldTime = GoalHoldTime,
        StalemateDelay = StalemateDelay,
        StalemateProtection = StalemateProtection,
        SeparationImpulse = SeparationImpulse,
        StalemateProgressThreshold = StalemateProgressThreshold,
        NullifierDuration = NullifierDuration,
        NullifierCooldown = NullifierCooldown,
        DirectionLockDuration = DirectionLockDuration,
        DirectionLockCooldown = DirectionLockCooldown,
        RecoveryCooldown = RecoveryCooldown,
        CollapseTriggerDelay = CollapseTriggerDelay,
        CollapseInactiveDuration = CollapseInactiveDuration,
        CollapseRestoreWarning = CollapseRestoreWarning,
        GoalCaptureHeight = P.GoalCaptureHeight,
        BotReactionTime = BotReactionTime,
        BotChargeJitterTicks = BotChargeJitterTicks,
        LanPort = LanPort,
    };
}
