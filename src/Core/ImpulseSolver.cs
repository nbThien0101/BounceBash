using System.Numerics;

namespace BounceBash.Core;

/// <summary>
/// Player–player collision impulse. GDD v1.0.1 §1.3.1:
/// n points from body 2 to body 1; v_rel = v1 − v2; resolve only when v_rel·n &lt; 0;
/// J = −(1 + e)(v_rel·n) / (1/m1 + 1/m2); v1' = v1 + J·n/m1; v2' = v2 − J·n/m2.
///
/// Kinetic Nullifier: a nullified body ignores impulses from opponents and acts
/// as an immovable wall for the other body (treated as infinite mass). If both
/// are nullified (not reachable under the v1.0.1 cap) the solve is normal.
/// </summary>
public static class ImpulseSolver
{
    /// <summary>Resolve one contact. Returns the new velocities.</summary>
    public static (Vector2 V1, Vector2 V2) Resolve(
        Vector2 v1, Vector2 v2, Vector2 normal, float m1, float m2, float restitution,
        bool nullifier1 = false, bool nullifier2 = false)
    {
        Vector2 n = Vector2.Normalize(normal);
        float approach = Vector2.Dot(v1 - v2, n);
        if (approach >= 0f) return (v1, v2);

        bool wall1 = nullifier1 && !nullifier2;
        bool wall2 = nullifier2 && !nullifier1;

        float invM1 = wall1 ? 0f : 1f / m1;
        float invM2 = wall2 ? 0f : 1f / m2;
        float j = -(1f + restitution) * approach / (invM1 + invM2);

        return (v1 + j * n * invM1, v2 - j * n * invM2);
    }
}
