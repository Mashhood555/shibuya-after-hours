using UnityEngine;

/// <summary>Floor fan showing what a guard or camera can see, clipped against walls by raycasts.</summary>
public class VisionCone : MonoBehaviour
{
    const int Rays = 36;

    Mesh mesh;
    Material material;
    readonly Vector3[] verts = new Vector3[Rays + 2];
    readonly int[] tris = new int[Rays * 3];

    public static VisionCone Create(string name)
    {
        // Lives at the scene root in world space so parent rotation and scale never distort it.
        var mat = VisualKit.Glow(Color.clear);
        var mesh = VisualKit.MeshObject(null, name, mat, out GameObject go);
        var cone = go.AddComponent<VisionCone>();
        cone.mesh = mesh;
        cone.material = mat;
        var colors = new Color[Rays + 2];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        for (int i = 0; i < Rays; i++) { cone.tris[i * 3] = 0; cone.tris[i * 3 + 1] = i + 1; cone.tris[i * 3 + 2] = i + 2; }
        mesh.vertices = cone.verts;
        mesh.colors = colors;
        mesh.triangles = cone.tris;
        mesh.MarkDynamic();
        return cone;
    }

    public void Draw(Vector3 eye, Vector3 forward, float floorY, float range, float angle, Color color, Transform ignore)
    {
        forward.y = 0f;
        forward.Normalize();
        verts[0] = new Vector3(eye.x, floorY + 0.03f, eye.z);
        for (int i = 0; i <= Rays; i++)
        {
            Vector3 dir = Quaternion.AngleAxis(-angle * 0.5f + angle * i / Rays, Vector3.up) * forward;
            float dist = WorldQuery.WallDistance(eye, dir, range, ignore);
            verts[i + 1] = verts[0] + dir * dist;
        }
        mesh.vertices = verts;
        mesh.RecalculateBounds();
        material.color = color;
    }

    public void SetVisible(bool visible) { if (gameObject.activeSelf != visible) gameObject.SetActive(visible); }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }
}
