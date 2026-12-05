namespace BounceBash.Core;

/// <summary>Semantic gameplay events emitted deterministically by <see cref="Match"/> for presentation (audio, VFX, HUD).</summary>
public enum CoreEventKind : byte
{
    None = 0,
    ChargeStarted = 1,
    ChargePhaseChanged = 2,
    ChargeCancelled = 3,
    Jumped = 4,
    Landed = 5,
    WallBounced = 6,
    PlayerCollided = 7,
    StalemateTriggered = 8,
    FellOff = 9,
    Respawned = 10,
    GhostEnded = 11,
    ItemSpawned = 12,
    ItemCollected = 13,
    DirectionLocked = 14,
    TrapWarn = 15,
    TrapCollapsed = 16,
    TrapRestored = 17,
    GoalEntered = 18,
    GoalTick = 19,
    GoalContested = 20,
    GoalReset = 21,
    MatchEnded = 22,
    ThemeLifeGranted = 23,
}

/// <summary>Item / status effect types defined by GDD v1.0.1 §1.2.3.</summary>
public enum ItemEffectType : byte
{
    None = 0,
    KineticNullifier = 1,
    DirectionLock = 2,
    Recovery = 3,
}

/// <summary>Explorer visual rig selection (cosmetic only; identical collider &amp; physics per GDD §1.5.4).</summary>
public enum CharacterGender : byte
{
    Male = 0,
    Female = 1,
}

/// <summary>Map combination preset per GDD §1.4.1.</summary>
public enum MapCombination : byte
{
    Random = 0,
    CombinationA = 1,
    CombinationB = 2,
}

/// <summary>Sector theme per GDD §1.4.1–1.4.2.</summary>
public enum SectorTheme : byte
{
    Forest = 0,
    Mountain = 1,
    Temple = 2,
}

/// <summary>Collapsing platform (Temple Trap T) lifecycle state per GDD §1.2.3.</summary>
public enum TrapState : byte
{
    Ready = 0,
    Triggered = 1,
    Collapsed = 2,
    Restoring = 3,
}

/// <summary>One semantic gameplay event emitted during a simulation tick.</summary>
public readonly record struct CoreEvent(
    CoreEventKind Kind,
    sbyte PlayerIndex = -1,
    sbyte TargetIndex = -1,
    int Value = 0,
    float Magnitude = 0f);
