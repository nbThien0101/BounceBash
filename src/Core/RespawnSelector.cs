using System;
using System.Collections.Generic;
using System.Linq;

namespace BounceBash.Core;

/// <summary>A place a character can be respawned: the top surface of a platform (screen space, Y down).</summary>
/// <param name="X">Horizontal centre of the spawn spot (px).</param>
/// <param name="Y">Surface Y where the feet stand (px). Smaller = higher.</param>
/// <param name="Stable">False for collapsing platforms (never a respawn point).</param>
public readonly record struct RespawnCandidate(float X, float Y, bool Stable = true);

/// <summary>Vertical extent of the camera (screen space, Y down).</summary>
public readonly record struct CameraBand(float Top, float Bottom);

/// <summary>Why a respawn plan was chosen.</summary>
public enum RespawnCase
{
    /// <summary>No valid point; character waits in PendingRespawn.</summary>
    Pending,
    /// <summary>Last ground still in frame: respawn no higher than it (anti-elevator).</summary>
    SelfFall,
    /// <summary>Camera left the character behind: lowest valid point in frame.</summary>
    LeftBehind,
}

/// <summary>Ordered respawn choice: Main, Aux1, Aux2, then the rest of the pool.</summary>
public sealed record RespawnPlan(RespawnCase Case, IReadOnlyList<RespawnCandidate> Ordered)
{
    /// <summary>Main spawn point, or null while pending.</summary>
    public RespawnCandidate? Main => Ordered.Count > 0 ? Ordered[0] : null;
}

/// <summary>
/// Chooses respawn points with the Last Grounded Height ceiling.
/// GDD v1.0.1 §1.3.3 "Chống thang máy":
/// 1. C = valid points in the camera; 2. C_cap = points not higher than LGH;
/// 3. C_cap non-empty → highest of C_cap first (SelfFall);
/// 4. else → lowest of C first (LeftBehind); 5. C empty → Pending.
/// </summary>
public static class RespawnSelector
{
    /// <summary>Build the respawn plan.</summary>
    /// <param name="candidates">All respawn candidates on the map.</param>
    /// <param name="lghY">Surface Y of the character's last stable ground.</param>
    /// <param name="camera">Camera band at the moment of spawning.</param>
    /// <param name="margin">Minimum distance above the camera bottom (px).</param>
    /// <param name="bodyHeight">Character collider height; the body must fit inside the frame (px).</param>
    /// <param name="leaderY">PvE/PvP: Y of the highest living leader (cannot respawn higher). Null in Solo.</param>
    /// <param name="isBlocked">Optional occupancy test (another collider on the spot).</param>
    public static RespawnPlan Select(
        IEnumerable<RespawnCandidate> candidates,
        float lghY,
        CameraBand camera,
        float margin,
        float bodyHeight,
        float? leaderY = null,
        Func<RespawnCandidate, bool>? isBlocked = null)
    {
        var valid = candidates
            .Where(c => c.Stable)
            .Where(c => c.Y <= camera.Bottom - margin && c.Y - bodyHeight >= camera.Top)
            .Where(c => leaderY is null || c.Y >= leaderY.Value)
            .Where(c => isBlocked is null || !isBlocked(c))
            .ToList();

        if (valid.Count == 0) return new RespawnPlan(RespawnCase.Pending, Array.Empty<RespawnCandidate>());

        var capped = valid.Where(c => c.Y >= lghY).ToList();
        if (capped.Count > 0)
            return new RespawnPlan(RespawnCase.SelfFall, capped.OrderBy(c => c.Y).ToList());

        return new RespawnPlan(RespawnCase.LeftBehind, valid.OrderByDescending(c => c.Y).ToList());
    }
}
