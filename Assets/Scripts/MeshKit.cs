using System.Collections.Generic;
using UnityEngine;

/// <summary>Procedural rounded and tapered meshes for gear, weapons and guard silhouettes. Meshes are cached.</summary>
public static class MeshKit
{
    static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => Cache.Clear();

    /// <summary>Places a mesh as a visual-only child.</summary>
    public static Transform Part(Transform parent, string name, Mesh mesh, Vector3 position, Vector3 scale, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    /// <summary>
    /// Surface of revolution about +Y. Profile points are (radius, height) from bottom to top.
    /// Arc limits it to a wrap-around band centred on +Z (degrees).
    /// </summary>
    public static Mesh Lathe(Vector2[] profile, float arc = 360f, int segments = 24)
    {
        string key = arc + ":" + segments;
        foreach (var p in profile) key += ";" + p.x + "," + p.y;
        if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

        int rows = profile.Length, cols = segments + 1;
        var verts = new Vector3[rows * cols];
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                float a = (x / (float)segments - 0.5f) * arc * Mathf.Deg2Rad;
                verts[y * cols + x] = new Vector3(Mathf.Sin(a) * profile[y].x, profile[y].y, Mathf.Cos(a) * profile[y].x);
            }
        var tris = new List<int>();
        for (int y = 0; y < rows - 1; y++)
            for (int x = 0; x < segments; x++)
            {
                int a = y * cols + x, b = a + cols;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
            }
        var mesh = new Mesh { name = "Lathe", vertices = verts, triangles = tris.ToArray() };
        mesh.RecalculateNormals();
        // Weld the normals across the seam of a closed surface.
        if (arc >= 360f)
        {
            var n = mesh.normals;
            for (int y = 0; y < rows; y++)
                n[y * cols] = n[y * cols + segments] = (n[y * cols] + n[y * cols + segments]).normalized;
            mesh.normals = n;
        }
        mesh.RecalculateBounds();
        Cache[key] = mesh;
        return mesh;
    }

    /// <summary>Smooth tapered limb with rounded ends, hanging from y = 0 down to y = -length.</summary>
    public static Mesh Limb(float length, float topRadius, float bottomRadius) => Lathe(new[]
    {
        new Vector2(0.001f, -length - bottomRadius * 0.7f),
        new Vector2(bottomRadius * 0.7f, -length - bottomRadius * 0.5f),
        new Vector2(bottomRadius, -length),
        new Vector2(Mathf.Lerp(bottomRadius, topRadius, 0.65f) * 1.06f, -length * 0.4f),
        new Vector2(topRadius, 0f),
        new Vector2(topRadius * 0.7f, topRadius * 0.55f),
        new Vector2(0.001f, topRadius * 0.75f)
    });

    /// <summary>Unit dome (radius 0.5) from the given latitude (degrees, negative dips below the equator) to the pole.</summary>
    public static Mesh Dome(float fromLatitude = 0f, int rows = 10)
    {
        var profile = new Vector2[rows + 1];
        for (int i = 0; i <= rows; i++)
        {
            float a = Mathf.Lerp(fromLatitude, 90f, i / (float)rows) * Mathf.Deg2Rad;
            profile[i] = new Vector2(Mathf.Max(0.001f, Mathf.Cos(a)) * 0.5f, Mathf.Sin(a) * 0.5f);
        }
        return Lathe(profile);
    }

    /// <summary>Unit box (size 1) with softly rounded edges.</summary>
    public static Mesh RoundedBox()
    {
        if (Cache.TryGetValue("rbox", out Mesh cached) && cached != null) return cached;
        const int n = 8;
        const float r = 0.18f, core = 0.5f - r;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var tris = new List<int>();
        Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 d in dirs)
        {
            Vector3 u = new Vector3(d.y, d.z, d.x), v = Vector3.Cross(d, u);
            int start = verts.Count;
            for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                {
                    Vector3 p = d * 0.5f + u * (x / (float)n - 0.5f) + v * (y / (float)n - 0.5f);
                    Vector3 inner = new Vector3(Mathf.Clamp(p.x, -core, core), Mathf.Clamp(p.y, -core, core), Mathf.Clamp(p.z, -core, core));
                    Vector3 normal = (p - inner).normalized;
                    verts.Add(inner + normal * r);
                    normals.Add(normal);
                }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int a = start + y * (n + 1) + x, b = a + n + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
        }
        var mesh = new Mesh { name = "RoundedBox" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        Cache["rbox"] = mesh;
        return mesh;
    }

    /// <summary>
    /// Tanto blade along +Z with its spine up: ground bevel down to the edge, a sunken fuller on both
    /// flats and the angled tanto point. Flat shaded so every facet catches the light.
    /// </summary>
    public static Mesh TantoBlade()
    {
        if (Cache.TryGetValue("tanto", out Mesh cached) && cached != null) return cached;
        // Stations: z, spine height, edge height, thickness, fuller depth (0 = flush).
        float[][] s =
        {
            new[] { 0.000f, 0.022f, -0.028f, 0.0070f, 0f },
            new[] { 0.030f, 0.022f, -0.028f, 0.0070f, 1f },
            new[] { 0.180f, 0.022f, -0.028f, 0.0065f, 1f },
            new[] { 0.215f, 0.021f, -0.027f, 0.0060f, 0f },
            new[] { 0.245f, 0.020f, -0.026f, 0.0055f, 0f }, // yokote: the tanto point starts here
            new[] { 0.305f, 0.018f,  0.017f, 0.0008f, 0f }
        };
        var rings = new Vector3[s.Length][];
        for (int i = 0; i < s.Length; i++)
        {
            float z = s[i][0], top = s[i][1], bottom = s[i][2], t = s[i][3], groove = s[i][4];
            float h = top - bottom;
            float g = t * (1f - 0.75f * groove);
            // Right side from spine to edge, then left side back up.
            var side = new[]
            {
                new Vector2(t * 0.55f, top), new Vector2(t, top - h * 0.14f), new Vector2(g, top - h * 0.24f),
                new Vector2(g, top - h * 0.40f), new Vector2(t, top - h * 0.50f), new Vector2(t * 0.85f, top - h * 0.64f)
            };
            var ring = new Vector3[side.Length * 2 + 1];
            for (int k = 0; k < side.Length; k++)
            {
                ring[k] = new Vector3(side[k].x, side[k].y, z);
                ring[ring.Length - 1 - k] = new Vector3(-side[k].x, side[k].y, z);
            }
            ring[side.Length] = new Vector3(0f, bottom, z);
            rings[i] = ring;
        }
        var verts = new List<Vector3>();
        var tris = new List<int>();
        void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            for (int i = 0; i < 3; i++) tris.Add(verts.Count + i);
            verts.Add(a); verts.Add(b); verts.Add(c);
        }
        int count = rings[0].Length;
        for (int i = 0; i < rings.Length - 1; i++)
            for (int k = 0; k < count; k++)
            {
                int j = (k + 1) % count;
                // Double sided so winding never leaves a hole in the thin blade.
                Tri(rings[i][k], rings[i][j], rings[i + 1][k]);
                Tri(rings[i][j], rings[i + 1][j], rings[i + 1][k]);
            }
        for (int k = 1; k < count - 1; k++) Tri(rings[0][0], rings[0][k + 1], rings[0][k]);
        // Make every triangle face away from the blade axis.
        for (int i = 0; i < tris.Count; i += 3)
        {
            Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a), mid = (a + b + c) / 3f;
            Vector3 outward = mid.z < 0.001f ? Vector3.back : new Vector3(mid.x, mid.y + 0.003f, 0f);
            if (Mathf.Abs(n.x) > n.magnitude * 0.6f) outward = new Vector3(mid.x, 0f, 0f);
            if (Vector3.Dot(n, outward) < 0f) { int swap = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = swap; }
        }
        var mesh = new Mesh { name = "TantoBlade" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        Cache["tanto"] = mesh;
        return mesh;
    }

    /// <summary>Diamond-knurled sleeve along +Y: radius 1, height 0..1. Flat shaded.</summary>
    public static Mesh Knurl()
    {
        if (Cache.TryGetValue("knurl", out Mesh cached) && cached != null) return cached;
        const int around = 20, up = 16;
        var verts = new List<Vector3>();
        Vector3 P(int x, int y)
        {
            float a = x / (float)around * Mathf.PI * 2f;
            float r = (x + y) % 2 == 0 ? 1f : 0.86f;
            return new Vector3(Mathf.Sin(a) * r, y / (float)up, Mathf.Cos(a) * r);
        }
        for (int y = 0; y < up; y++)
            for (int x = 0; x < around; x++)
            {
                verts.Add(P(x, y)); verts.Add(P(x + 1, y)); verts.Add(P(x, y + 1));
                verts.Add(P(x + 1, y)); verts.Add(P(x + 1, y + 1)); verts.Add(P(x, y + 1));
            }
        var tris = new int[verts.Count];
        for (int i = 0; i < tris.Length; i++) tris[i] = i;
        var mesh = new Mesh { name = "Knurl" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        Cache["knurl"] = mesh;
        return mesh;
    }
}
