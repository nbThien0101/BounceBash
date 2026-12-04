using System;
using System.Collections.Generic;
using System.Linq;

namespace BounceBash.Core;

/// <summary>A place a character can be respawned: the top surface of a platform (screen space, Y down).</summary>
/// <param name="X">Horizontal centre of the spawn spot (px).</param>
/// <param name="Y">Surface Y where the feet stand (px). Smaller = higher.</param>
/// <param name="Stable">False for collapsing platforms (never a respawn point).</param>
/// <param name="BlockIndex">Owning block index in <see cref="Terrain"/>, or −1 if synthetic in unit tests.</param>
public readonly record struct RespawnCandidate(float X, float Y, bool Stable = true, int BlockIndex = -1);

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
    /// <summary>Primary backup point if Main becomes invalid.</summary>
    public RespawnCandidate? Aux1 => Ordered.Count > 1 ? Ordered[1] : null;
    /// <summary>Secondary backup point.</summary>
    public RespawnCandidate? Aux2 => Ordered.Count > 2 ? Ordered[2] : null;
}

/// <summary>
/// Chooses dynamic Main → Aux1 → Aux2 → Candidate Pool → PendingRespawn with
/// GDD v1.0.1 §1.3.3 validity &amp; anti-elevator rules:
/// - Inside camera safe band, clear collider headroom, stable (never trap T), climbable, unoccupied.
/// - Never higher than highest living Leader in PvE/PvP.
/// - SelfFall: capped no higher than Last Grounded Height (LGH).
/// - LeftBehind: lowest valid platform near camera bottom first.
/// </summary>
public static class RespawnSelector
{
    /// <summary>Build the respawn plan.</summary>
    public static RespawnPlan Select(
        IEnumerable<RespawnCandidate> candidates,
        float lghY,
        CameraBand camera,
        float margin,
        float bodyHeight,
        float? leaderY = null,
        Func<RespawnCandidate, bool>? isBlocked = null,
        Func<RespawnCandidate, bool>? hasClearance = null,
        Func<RespawnCandidate, bool>? isClimbable = null)
    {
        var valid = candidates
            .Where(c => c.Stable)
            .Where(c => c.Y <= camera.Bottom - margin && c.Y - bodyHeight >= camera.Top)
            .Where(c => leaderY is null || c.Y >= leaderY.Value)
            .Where(c => isBlocked is null || !isBlocked(c))
            .Where(c => hasClearance is null || hasClearance(c))
            .Where(c => isClimbable is null || isClimbable(c))
            .ToList();

        if (valid.Count == 0) return new RespawnPlan(RespawnCase.Pending, Array.Empty<RespawnCandidate>());

        var capped = valid.Where(c => c.Y >= lghY).ToList();
        if (capped.Count > 0)
            return new RespawnPlan(RespawnCase.SelfFall, capped.OrderBy(c => c.Y).ToList());

        return new RespawnPlan(RespawnCase.LeftBehind, valid.OrderByDescending(c => c.Y).ToList());
    }
}
