using System;
using System.Collections.Generic;

namespace BounceBash.Core;

/// <summary>
/// Checks that every standing platform can be reached by a single jump from
/// some lower platform, using the jump limits from tuning (GDD v1.0.1 §1.4.3).
/// Ignores wall bounces, so it is conservative: a platform it flags may still be
/// reachable through a wall bounce, and must then be checked by hand.
/// </summary>
public static class LevelValidator
{
    /// <summary>Kinds that are not standing platforms (walls, ceilings, collapsing traps).</summary>
    private static readonly HashSet<string> NonStanding = new(StringComparer.OrdinalIgnoreCase) { "W", "C", "T", "ground" };

    /// <summary>Return a message per platform that no single jump can reach. Empty = all reachable.</summary>
    public static IReadOnlyList<string> FindUnreachable(LevelData level, Tuning tuning)
    {
        var problems = new List<string>();
        float ts = level.TileSize;
        float maxRise = JumpLimits.MaxRise(tuning);
        float tApex = tuning.JumpVerticalMax / tuning.Gravity;

        foreach (var target in level.Platforms)
        {
            if (NonStanding.Contains(target.Kind)) continue;

            bool reachable = false;
            foreach (var from in level.Platforms)
            {
                if (ReferenceEquals(from, target) || from.Kind.Equals("W", StringComparison.OrdinalIgnoreCase)
                    || from.Kind.Equals("C", StringComparison.OrdinalIgnoreCase)) continue;

                float rise = (from.Y - target.Y) * ts;
                if (rise <= 0f || rise > maxRise) continue;

                float fallAfterApex = MathF.Sqrt(2f * (maxRise - rise) / tuning.Gravity);
                float reach = tuning.JumpHorizontalSpeed * (tApex + fallAfterApex);
                float gapTiles = MathF.Max(0f, MathF.Max(target.X - (from.X + from.W), from.X - (target.X + target.W)));
                if (gapTiles * ts <= reach) { reachable = true; break; }
            }

            if (!reachable)
                problems.Add($"Platform {target.Kind} at tile ({target.X},{target.Y}) has no lower platform within one jump.");
        }

        return problems;
    }
}
