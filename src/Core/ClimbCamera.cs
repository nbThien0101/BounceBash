using System;

namespace BounceBash.Core;

/// <summary>
/// Shared vertical camera for every mode. GDD v1.0.1 §1.4.2 + team note 03/12/2026:
/// the frame follows the leading (highest) living player and only ever rises —
/// it never scrolls back down. Optional auto-scroll (Solo pressure) is a floor on
/// the rise speed. Stops at the Roof Cap.
///
/// Per tick: follow = Top + (leaderFeetY − H·anchor − Top)·(1 − e^(−k·dt));
/// scroll = Top − s·dt; Top' = max(roof, min(Top, follow, scroll)).
/// </summary>
public sealed class ClimbCamera
{
    private readonly float _roofTop;
    private readonly float _anchor;
    private readonly float _smoothing;
    private readonly float _autoScroll;

    /// <summary>Create a camera whose bottom starts on the map floor.</summary>
    /// <param name="roofTop">Highest allowed camera top (Roof Cap), px.</param>
    /// <param name="mapBottom">Map floor, px.</param>
    /// <param name="viewHeight">Visible height, px.</param>
    /// <param name="leaderAnchor">Leader's feet sit this fraction of the view from the top.</param>
    /// <param name="smoothing">Catch-up rate (1/s); 0 snaps.</param>
    /// <param name="autoScroll">Minimum rise speed (px/s); 0 = none.</param>
    public ClimbCamera(float roofTop, float mapBottom, float viewHeight, float leaderAnchor, float smoothing, float autoScroll)
    {
        if (viewHeight <= 0f) throw new ArgumentOutOfRangeException(nameof(viewHeight));
        _roofTop = roofTop;
        _anchor = leaderAnchor;
        _smoothing = smoothing;
        _autoScroll = autoScroll;
        ViewHeight = viewHeight;
        Top = MathF.Max(roofTop, mapBottom - viewHeight);
    }

    /// <summary>Visible height (px).</summary>
    public float ViewHeight { get; }

    /// <summary>Current top edge (px). Never increases.</summary>
    public float Top { get; private set; }

    /// <summary>Current bottom edge (px).</summary>
    public float Bottom => Top + ViewHeight;

    /// <summary>True once the camera reached the Roof Cap.</summary>
    public bool AtRoofCap => Top <= _roofTop;

    /// <summary>Band for respawn selection.</summary>
    public CameraBand Band => new(Top, Bottom);

    /// <summary>Advance. <paramref name="leaderFeetY"/> is the highest living player's feet, or null.</summary>
    public void Tick(float dt, float? leaderFeetY)
    {
        float next = Top;
        if (leaderFeetY is float y)
        {
            float target = y - ViewHeight * _anchor;
            float follow = _smoothing > 0f ? Top + (target - Top) * (1f - MathF.Exp(-_smoothing * dt)) : target;
            next = MathF.Min(next, follow);
        }
        if (_autoScroll > 0f) next = MathF.Min(next, Top - _autoScroll * dt);
        Top = MathF.Max(_roofTop, MathF.Min(Top, next));
    }

    /// <summary>True when a collider whose top edge is at <paramref name="colliderTopY"/> is fully below the frame.</summary>
    public bool HasFallenOff(float colliderTopY) => colliderTopY > Bottom;
}
