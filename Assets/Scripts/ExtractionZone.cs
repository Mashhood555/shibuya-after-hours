using UnityEngine;

/// <summary>Green rooftop elevator pad. Walking onto it with the core completes the heist.</summary>
public class ExtractionZone : MonoBehaviour
{
    [SerializeField] float radius = 1.5f;

    void Awake()
    {
        var mesh = VisualKit.MeshObject(transform, "Pad", VisualKit.Glow(new Color(0.2f, 1f, 0.45f, 0.7f)), out GameObject pad);
        pad.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        VisualKit.BuildRing(mesh, radius - 0.2f, radius);

        var light = VisualKit.Pivot(transform, "Beacon", new Vector3(0f, 2.4f, 0f)).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.25f, 1f, 0.5f);
        light.range = 5f;
        light.intensity = 3f;
    }

    public bool Contains(Vector3 position)
    {
        Vector3 d = position - transform.position;
        d.y = 0f;
        return d.magnitude <= radius;
    }
}
