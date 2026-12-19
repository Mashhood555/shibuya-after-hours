using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Procedural materials, primitives and meshes shared by the gameplay visuals.</summary>
public static class VisualKit
{
    static Transform transientRoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => transientRoot = null;

    /// <summary>Parent for short-lived effects, so Retry can wipe them in one call.</summary>
    public static Transform TransientRoot
    {
        get
        {
            if (transientRoot == null) transientRoot = new GameObject("Transient FX").transform;
            return transientRoot;
        }
    }

    public static void ClearTransients()
    {
        if (transientRoot == null) return;
        for (int i = transientRoot.childCount - 1; i >= 0; i--)
            Object.Destroy(transientRoot.GetChild(i).gameObject);
    }

    /// <summary>Opaque URP Lit material cloned from the pipeline default.</summary>
    public static Material Lit(Color color, float smoothness = 0.25f, float metallic = 0f, Color? emission = null)
    {
        var pipeline = GraphicsSettings.currentRenderPipeline;
        var mat = pipeline != null && pipeline.defaultMaterial != null
            ? new Material(pipeline.defaultMaterial)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        return mat;
    }

    /// <summary>Unlit alpha-blended, double-sided material for rings, cones, beams and tracers.</summary>
    public static Material Glow(Color color)
    {
        var mat = new Material(Shader.Find("Sprites/Default"));
        mat.color = color;
        return mat;
    }

    /// <summary>Primitive with its collider removed (visual only).</summary>
    public static Transform Part(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        col.enabled = false; // Destroy is deferred, so disable first
        Object.Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    public static Transform Pivot(Transform parent, string name, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    /// <summary>World-space TextMeshPro sign. facingYaw is the direction the reader looks (TMP's +Z).</summary>
    public static TextMeshPro Sign(Transform parent, string name, string text, Vector3 localPos, float facingYaw, float fontSize, Color color)
    {
        var sign = new GameObject(name).AddComponent<TextMeshPro>();
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = localPos;
        sign.transform.rotation = Quaternion.Euler(0f, facingYaw, 0f);
        sign.rectTransform.sizeDelta = new Vector2(3.2f, 1f);
        sign.alignment = TextAlignmentOptions.Center;
        sign.fontSize = fontSize;
        sign.color = color;
        sign.text = text;
        return sign;
    }

    public static Mesh MeshObject(Transform parent, string name, Material mat, out GameObject go)
    {
        go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mesh = new Mesh { name = name };
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return mesh;
    }

    /// <summary>Flat annulus on the XZ plane.</summary>
    public static void BuildRing(Mesh mesh, float inner, float outer, int segments = 48)
    {
        var verts = new Vector3[(segments + 1) * 2];
        var colors = new Color[verts.Length];
        var tris = new int[segments * 6];
        for (int i = 0; i <= segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            verts[i * 2] = dir * inner;
            verts[i * 2 + 1] = dir * outer;
            colors[i * 2] = colors[i * 2 + 1] = Color.white;
        }
        for (int i = 0; i < segments; i++)
        {
            int v = i * 2, t = i * 6;
            tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 3;
            tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
        }
        mesh.Clear();
        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
    }

    /// <summary>UV sphere whose texture centre (u = 0.5) faces +Z, used for the balaclava mask.</summary>
    public static Mesh FacingSphere(int lon = 32, int lat = 20)
    {
        var verts = new Vector3[(lon + 1) * (lat + 1)];
        var uvs = new Vector2[verts.Length];
        var tris = new int[lon * lat * 6];
        for (int y = 0, i = 0; y <= lat; y++)
        {
            float v = y / (float)lat, phi = (v - 0.5f) * Mathf.PI;
            for (int x = 0; x <= lon; x++, i++)
            {
                float u = x / (float)lon, theta = (u - 0.5f) * Mathf.PI * 2f;
                verts[i] = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Sin(phi), Mathf.Cos(theta) * Mathf.Cos(phi)) * 0.5f;
                uvs[i] = new Vector2(u, v);
            }
        }
        for (int y = 0, t = 0; y < lat; y++)
            for (int x = 0; x < lon; x++, t += 6)
            {
                int a = y * (lon + 1) + x, b = a + lon + 1;
                tris[t] = a; tris[t + 1] = a + 1; tris[t + 2] = b;
                tris[t + 3] = a + 1; tris[t + 4] = b + 1; tris[t + 5] = b;
            }
        var mesh = new Mesh { name = "FacingSphere", vertices = verts, uv = uvs, triangles = tris };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
