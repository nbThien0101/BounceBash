using System;
using System.Collections.Generic;
using BounceBash.Camera;
using BounceBash.Config;
using BounceBash.Core;
using BounceBash.Level;
using BounceBash.Player;
using Godot;

namespace BounceBash.Gameplay;

/// <summary>
/// Implements GDD v1.0.1 Section 1.2.2, 1.3.3, D-07, and Test T07/T07a:
/// - Each player/bot has 3 HP (lives).
/// - Crossing below the bottom edge of the camera immediately deducts 1 HP (no wait).
/// - Respawn Delay = 0s for all modes (D-07): if HP > 0 and a valid platform exists, respawn immediately with Ghost Mode (1.0s).
/// - Maintains 3 distinct dynamic anchors: Main -> Aux1 -> Aux2 -> Candidate Pool -> PendingRespawn.
/// - Prefers lower valid safe platforms inside camera (anti-elevator rule); never above active Leader in PvE/PvP;
///   never picks collapsing platforms.
/// - 3rd fall (HP = 0) eliminates the character into Spectator.
/// </summary>
public static class LivesRespawnSystem
{
    public static void UpdateMainAuxAndCheckFalls(
        IReadOnlyList<PlayerController> players,
        IReadOnlyList<PlatformCandidate> platforms,
        CameraRig camera,
        TuningConfig tuning,
        bool isCompetitive,
        Action<string, Color>? onFeedback = null)
    {
        float camTop = camera.TopEdgeY + 44.0f; // Clear of 42px Top HUD
        float camBottomSafe = camera.BottomEdgeY - tuning.RespawnSafeMarginBottom;
        float camBottomOut = camera.BottomEdgeY + 12.0f;

        // Leader Y = highest active character (smallest Y)
        float leaderY = float.MaxValue;
        foreach (var p in players)
        {
            if (!p.IsEliminated && p.GlobalPosition.Y < leaderY)
            {
                leaderY = p.GlobalPosition.Y;
            }
        }

        foreach (var player in players)
        {
            if (player.IsEliminated)
            {
                continue;
            }

            // 1. Validate existing Main / Aux1 / Aux2 and promote if needed (GDD v1.0.1 1.3.3)
            bool mainValid = player.HasValidMainRespawn &&
                             IsPointValidForRespawn(player.MainRespawnPoint, camTop, camBottomSafe, leaderY, isCompetitive);
            bool aux1Valid = player.HasValidAux1Respawn &&
                             IsPointValidForRespawn(player.Aux1RespawnPoint, camTop, camBottomSafe, leaderY, isCompetitive);
            bool aux2Valid = player.HasValidAux2Respawn &&
                             IsPointValidForRespawn(player.Aux2RespawnPoint, camTop, camBottomSafe, leaderY, isCompetitive);

            if (!mainValid)
            {
                if (aux1Valid)
                {
                    player.MainRespawnPoint = player.Aux1RespawnPoint;
                    player.HasValidMainRespawn = true;
                    player.HasValidAux1Respawn = aux2Valid;
                    player.Aux1RespawnPoint = player.Aux2RespawnPoint;
                    player.HasValidAux2Respawn = false;
                }
                else if (aux2Valid)
                {
                    player.MainRespawnPoint = player.Aux2RespawnPoint;
                    player.HasValidMainRespawn = true;
                    player.HasValidAux1Respawn = false;
                    player.HasValidAux2Respawn = false;
                }
                else
                {
                    player.HasValidMainRespawn = false;
                }
            }

            // 2. Continuously refresh Main / Aux1 / Aux2 from valid stable platforms inside camera (preferring lower platforms)
            RefreshPlayerMainAux(player, platforms, camTop, camBottomSafe, leaderY, isCompetitive);

            // 3. Check fall below camera bottom edge
            if (player.GlobalPosition.Y > camBottomOut)
            {
                HandlePlayerFallOutOfView(player, platforms, camera, leaderY, isCompetitive, onFeedback);
            }
        }
    }

    private static bool IsPointValidForRespawn(
        Vector2 point,
        float camTop,
        float camBottomSafe,
        float leaderY,
        bool isCompetitive)
    {
        if (point.Y < camTop || point.Y > camBottomSafe)
        {
            return false;
        }

        // GDD 1.3.3: In PvE/PvP, respawn platform cannot be higher (smaller Y) than active Leader
        if (isCompetitive && leaderY < float.MaxValue && point.Y < leaderY - 4.0f)
        {
            return false;
        }

        return true;
    }

    private static void RefreshPlayerMainAux(
        PlayerController player,
        IReadOnlyList<PlatformCandidate> platforms,
        float camTop,
        float camBottomSafe,
        float leaderY,
        bool isCompetitive)
    {
        var validCandidates = new List<PlatformCandidate>();

        foreach (var cand in platforms)
        {
            if (cand.Width < PlayerController.ColliderWidth + 16.0f)
            {
                continue;
            }
            if (!IsPointValidForRespawn(cand.TopCenterGlobal, camTop, camBottomSafe, leaderY, isCompetitive))
            {
                continue;
            }
            validCandidates.Add(cand);
        }

        // GDD v1.0.1 1.3.3: Prefer lowest valid safe platforms (largest Y closest to camBottomSafe) to prevent elevator exploit
        validCandidates.Sort((a, b) => b.TopCenterGlobal.Y.CompareTo(a.TopCenterGlobal.Y));

        float offsetX = (player.SlotIndex - 1.5f) * 8f;

        if (validCandidates.Count >= 1)
        {
            player.MainRespawnPoint = ClampOffsetToPlatform(validCandidates[0], offsetX);
            player.HasValidMainRespawn = true;
        }
        else
        {
            player.HasValidMainRespawn = false;
        }

        if (validCandidates.Count >= 2)
        {
            player.Aux1RespawnPoint = ClampOffsetToPlatform(validCandidates[1], offsetX);
            player.HasValidAux1Respawn = true;
        }
        else
        {
            player.HasValidAux1Respawn = false;
        }

        if (validCandidates.Count >= 3)
        {
            player.Aux2RespawnPoint = ClampOffsetToPlatform(validCandidates[2], offsetX);
            player.HasValidAux2Respawn = true;
        }
        else
        {
            player.HasValidAux2Respawn = false;
        }
    }

    private static Vector2 ClampOffsetToPlatform(PlatformCandidate cand, float offsetX)
    {
        float maxOff = Mathf.Max(0f, cand.Width * 0.5f - PlayerController.ColliderWidth);
        return cand.TopCenterGlobal + new Vector2(Mathf.Clamp(offsetX, -maxOff, maxOff), 0f);
    }

    private static void HandlePlayerFallOutOfView(
        PlayerController player,
        IReadOnlyList<PlatformCandidate> platforms,
        CameraRig camera,
        float leaderY,
        bool isCompetitive,
        Action<string, Color>? onFeedback)
    {
        player.RemainingLives = Mathf.Max(0, player.RemainingLives - 1);
        GameSession.Instance.Audio?.PlayFallLostLife(player.Gender);
        string tag = player.IsBot ? $"{player.PlayerTag} (BOT)" : player.PlayerTag;

        if (player.RemainingLives <= 0)
        {
            player.IsEliminated = true;
            onFeedback?.Invoke($"{tag} kiệt sức! (0/3 lượt — Bị loại)", new Color("e63946"));
            return;
        }

        Vector2 targetPoint;
        if (player.HasValidMainRespawn)
        {
            targetPoint = player.MainRespawnPoint;
        }
        else if (player.HasValidAux1Respawn)
        {
            targetPoint = player.Aux1RespawnPoint;
        }
        else if (player.HasValidAux2Respawn)
        {
            targetPoint = player.Aux2RespawnPoint;
        }
        else
        {
            targetPoint = FindEmergencyPlatformInCamera(platforms, camera, leaderY, isCompetitive, player.SlotIndex);
        }

        player.RespawnAt(targetPoint);
        GameSession.Instance.Audio?.PlayRespawn();
        onFeedback?.Invoke($"{tag} rơi mất lượt! Còn {player.RemainingLives}/3 [Ghost 1s]", new Color("ffd166"));
    }

    private static Vector2 FindEmergencyPlatformInCamera(
        IReadOnlyList<PlatformCandidate> platforms,
        CameraRig camera,
        float leaderY,
        bool isCompetitive,
        int slotIndex)
    {
        PlatformCandidate? lowestSafe = null;
        float bestY = float.MinValue;

        foreach (var cand in platforms)
        {
            if (cand.TopCenterGlobal.Y <= camera.BottomEdgeY - 24.0f &&
                cand.TopCenterGlobal.Y >= camera.TopEdgeY + 44.0f)
            {
                if (isCompetitive && leaderY < float.MaxValue && cand.TopCenterGlobal.Y < leaderY - 12.0f)
                {
                    continue;
                }

                if (cand.TopCenterGlobal.Y > bestY)
                {
                    bestY = cand.TopCenterGlobal.Y;
                    lowestSafe = cand;
                }
            }
        }

        if (lowestSafe.HasValue)
        {
            return ClampOffsetToPlatform(lowestSafe.Value, (slotIndex - 1.5f) * 8f);
        }

        return new Vector2(320f, camera.GlobalPosition.Y);
    }
}
