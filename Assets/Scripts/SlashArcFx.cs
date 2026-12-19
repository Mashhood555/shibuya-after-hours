using UnityEngine;

/// <summary>Crescent swipe left behind by a melee swing.</summary>
public class SlashArcFx : MonoBehaviour
{
    public const float Life = 0.18f;
    Mesh mesh;
    Material material;
    Color color;
    float age, side, sweep, radius, width;

    public static void Spawn(Transform camera, float side, float radius, float sweep, float width, Color color)
    {
        var mat = VisualKit.Glow(color);
        var mesh = VisualKit.MeshObject(VisualKit.TransientRoot, "Slash Arc", mat, out GameObject go);
        go.transform.SetPositionAndRotation(camera.position, camera.rotation);
        go.transform.position += camera.forward * 0.25f - camera.up * 0.16f;
        go.transform.rotation *= Quaternion.Euler(-24f, 0f, -18f * side); // tipped up so the crescent faces the eye
        var arc = go.AddComponent<SlashArcFx>();
        arc.mesh = mesh;
        arc.material = mat;
        arc.color = color;
        arc.side = side;
        arc.radius = radius;
        arc.sweep = sweep;
        arc.width = width;
        arc.Build(0.05f);
    }

    void Update()
    {
        age += Time.unscaledDeltaTime;
        if (age >= Life) { Destroy(gameObject); return; }
        float t = age / Life;
        Build(Mathf.Clamp01(t * 2f));
        material.color = new Color(color.r, color.g, color.b, color.a * (1f - t));
    }

    // Arc on the camera's XZ plane, sweeping from one side to the other; thickest at the leading edge.
    void Build(float head)
    {
        const int n = 20;
        var verts = new Vector3[(n + 1) * 2];
        var colors = new Color[verts.Length];
        var tris = new int[n * 6];
        for (int i = 0; i <= n; i++)
        {
            float u = i / (float)n * head;
            float a = Mathf.Lerp(0.5f, -0.5f, u) * sweep * side * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            float w = width * Mathf.Sin(Mathf.Clamp01(i / (float)n) * Mathf.PI * 0.85f);
            verts[i * 2] = dir * (radius - w);
            verts[i * 2 + 1] = dir * radius;
            colors[i * 2] = new Color(1f, 1f, 1f, 0f);
            colors[i * 2 + 1] = new Color(1f, 1f, 1f, i / (float)n);
        }
        for (int i = 0; i < n; i++)
        {
            int v = i * 2, k = i * 6;
            tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 3;
            tris[k + 3] = v; tris[k + 4] = v + 3; tris[k + 5] = v + 2;
        }
        mesh.Clear();
        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }
}
