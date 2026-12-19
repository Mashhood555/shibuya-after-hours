using System.Collections.Generic;
using UnityEngine;

/// <summary>Procedural rounded and tapered meshes for gear and weapons. Meshes are cached.</summary>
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
