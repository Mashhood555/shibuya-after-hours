using UnityEngine;

/// <summary>Physics queries that treat only level geometry as solid (characters and triggers are ignored).</summary>
public static class WorldQuery
{
    static readonly RaycastHit[] Hits = new RaycastHit[32];
    static readonly Collider[] Overlaps = new Collider[32];

    public static bool IsCharacter(Collider c) => c is CharacterController;

    /// <summary>Distance to the first wall or prop along the ray, or maxDistance if clear.</summary>
    public static float WallDistance(Vector3 origin, Vector3 direction, float maxDistance, Transform ignore = null)
    {
        int n = Physics.RaycastNonAlloc(origin, direction, Hits, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = maxDistance;
        for (int i = 0; i < n; i++)
        {
            Collider c = Hits[i].collider;
            if (IsCharacter(c) || (ignore != null && c.transform.IsChildOf(ignore))) continue;
            best = Mathf.Min(best, Hits[i].distance);
        }
        return best;
    }

    /// <summary>How far a sphere can travel before meeting level geometry, or maxDistance if clear.</summary>
    public static float SphereDistance(Vector3 origin, float radius, Vector3 direction, float maxDistance, Transform ignore = null)
    {
        int n = Physics.SphereCastNonAlloc(origin, radius, direction, Hits, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = maxDistance;
        for (int i = 0; i < n; i++)
        {
            Collider c = Hits[i].collider;
            if (IsCharacter(c) || (ignore != null && c.transform.IsChildOf(ignore))) continue;
            best = Mathf.Min(best, Hits[i].distance);
        }
        return best;
    }

    public static bool HasLineOfSight(Vector3 from, Vector3 to, Transform ignore = null)
    {
        Vector3 d = to - from;
        float len = d.magnitude;
        return len < 0.01f || WallDistance(from, d / len, len, ignore) >= len - 0.05f;
    }

    /// <summary>Closest hit that is not part of 'ignore'. Characters are included (used for gunfire).</summary>
    public static bool FirstHit(Vector3 origin, Vector3 direction, float maxDistance, Transform ignore, out RaycastHit hit)
    {
        int n = Physics.RaycastNonAlloc(origin, direction, Hits, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        hit = default;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            if (ignore != null && Hits[i].collider.transform.IsChildOf(ignore)) continue;
            if (Hits[i].distance < best) { best = Hits[i].distance; hit = Hits[i]; }
        }
        return best < float.MaxValue;
    }

    /// <summary>True if an upright capsule of this size fits at the feet position without touching level geometry.</summary>
    public static bool CapsuleFits(Vector3 feet, float height, float radius)
    {
        float r = radius * 0.95f;
        Vector3 bottom = feet + Vector3.up * (radius + 0.05f);
        Vector3 top = feet + Vector3.up * Mathf.Max(height - radius, radius + 0.05f);
        int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, Overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!IsCharacter(Overlaps[i])) return false;
        return true;
    }
}
