using System.Collections.Generic;
using BounceBash.Config;
using BounceBash.Core;
using BounceBash.Player;
using Godot;

namespace BounceBash.Camera;

/// <summary>
/// Camera controller implementing GDD v1.0.1 Section 1.2.4, D-05, and Test T06:
/// - Singleplayer (Solo): Continuous upward scroll at SinglePlayerCameraScrollSpeed,
///   clamped cleanly at Roof Cap so GoalZone, Elixir, and recovery ledges never disappear.
/// - PvE & PvP (2-4 players/bots): Shared camera following the highest non-eliminated character,
///   monotonic upward only (High-water Mark: only moves up or holds position; never scrolls down),
///   and locked at Roof Cap in Sector 3 Temple.
/// </summary>
public partial class CameraRig : Camera2D
{
    public const float ViewportWidth = 640.0f;
    public const float ViewportHeight = 360.0f;

    public float TopEdgeY => GlobalPosition.Y - ViewportHeight * 0.5f;
    public float BottomEdgeY => GlobalPosition.Y + ViewportHeight * 0.5f;
    public float RoofCapCenterY => _minCenterYLimit;
    public bool IsAtRoofCap => _highestCenterY <= _minCenterYLimit + 0.5f;

    private float _highestCenterY;
    private float _minCenterYLimit = -2160.0f + ViewportHeight * 0.5f;
    private TuningConfig Tuning => GameSession.Instance.Tuning;

    public override void _Ready()
    {
        Enabled = true;
        PositionSmoothingEnabled = false;
    }

    public void ResetCamera(float startBottomY, float towerTopY)
    {
        _minCenterYLimit = towerTopY + ViewportHeight * 0.5f;
        _highestCenterY = Mathf.Max(_minCenterYLimit, startBottomY - ViewportHeight * 0.5f);
        GlobalPosition = new Vector2(ViewportWidth * 0.5f, _highestCenterY);
        QueueRedraw();
    }

    public void JumpCameraToY(float bottomY)
    {
        _highestCenterY = Mathf.Max(_minCenterYLimit, bottomY - ViewportHeight * 0.5f);
        GlobalPosition = new Vector2(ViewportWidth * 0.5f, _highestCenterY);
        QueueRedraw();
    }

    public void UpdateCamera(float dt, IReadOnlyList<PlayerController> players, GameMode mode)
    {
        if (mode == GameMode.SinglePlayer)
        {
            // GDD v1.0.1 D-05: Continuous upward auto-scroll, stopping cleanly at Roof Cap
            float nextY = _highestCenterY - Tuning.SinglePlayerCameraScrollSpeed * dt;
            foreach (var p in players)
            {
                if (!p.IsEliminated)
                {
                    float desiredPlayerCenterY = p.GlobalPosition.Y - 30.0f;
                    if (desiredPlayerCenterY < nextY)
                    {
                        nextY = Mathf.Lerp(nextY, desiredPlayerCenterY, Mathf.Clamp(dt * Tuning.PvPCameraSmoothSpeed, 0f, 1f));
                    }
                }
            }

            _highestCenterY = Mathf.Max(_minCenterYLimit, Mathf.Min(_highestCenterY, nextY));
        }
        else
        {
            // PvE & PvP: Follow highest non-eliminated player or bot (smallest Y in Godot 2D)
            float leaderY = float.MaxValue;
            foreach (var p in players)
            {
                if (!p.IsEliminated && p.GlobalPosition.Y < leaderY)
                {
                    leaderY = p.GlobalPosition.Y;
                }
            }

            if (leaderY < float.MaxValue)
            {
                float desiredCenterY = leaderY - 24.0f;
                // Monotonic upward High-water Mark (never scrolls down even when leader falls or is eliminated!)
                if (desiredCenterY < _highestCenterY)
                {
                    float smoothed = Mathf.Lerp(
                        _highestCenterY,
                        desiredCenterY,
                        Mathf.Clamp(dt * Tuning.PvPCameraSmoothSpeed, 0f, 1f));
                    _highestCenterY = Mathf.Max(_minCenterYLimit, Mathf.Min(_highestCenterY, smoothed));
                }
            }
        }

        GlobalPosition = new Vector2(ViewportWidth * 0.5f, _highestCenterY);
        QueueRedraw();
    }

    public void ApplyAuthoritativeCameraY(float centerY)
    {
        _highestCenterY = Mathf.Max(_minCenterYLimit, centerY);
        GlobalPosition = new Vector2(ViewportWidth * 0.5f, _highestCenterY);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float halfW = ViewportWidth * 0.5f;
        float halfH = ViewportHeight * 0.5f;
        // Subtle danger-zone edge along bottom of viewport (crossing below deducts 1 life immediately)
        DrawRect(
            new Rect2(-halfW, halfH - 3f, ViewportWidth, 3f),
            new Color(0.95f, 0.22f, 0.28f, 0.72f),
            true);
    }
}
