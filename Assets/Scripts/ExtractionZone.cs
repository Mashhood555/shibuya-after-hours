using TMPro;
using UnityEngine;

/// <summary>
/// Green rooftop elevator pad. Dim and "locked" until the core is stolen, then lit; walking onto it
/// with the core completes the heist.
/// </summary>
public class ExtractionZone : MonoBehaviour
{
    [SerializeField] float radius = 1.5f;

    Material pad;
    Light beacon;
    TextMeshPro label;

    void Awake()
    {
        pad = VisualKit.Glow(new Color(0.2f, 1f, 0.45f, 0.25f));
        var mesh = VisualKit.MeshObject(transform, "Pad", pad, out GameObject padObject);
        padObject.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        VisualKit.BuildRing(mesh, radius - 0.2f, radius);

        beacon = VisualKit.Pivot(transform, "Beacon", new Vector3(0f, 2.4f, 0f)).gameObject.AddComponent<Light>();
        beacon.type = LightType.Point;
        beacon.color = new Color(0.25f, 1f, 0.5f);
        beacon.range = 6f;

        // The pad sits against the east wall, so the sign is read looking east.
        label = VisualKit.Sign(transform, "Label", "", new Vector3(1.4f, 3.45f, 0f), 90f, 2.6f, new Color(0.35f, 1f, 0.55f));
    }

    void Update()
    {
        bool active = HeistGameManager.Instance != null && HeistGameManager.Instance.Phase == HeistPhase.Extract;
        pad.color = new Color(0.2f, 1f, 0.45f, active ? 0.65f + 0.3f * Mathf.Sin(Time.time * 4f) : 0.22f);
        beacon.intensity = active ? 6f : 1.2f;
        label.text = active ? "ROOFTOP EXTRACTION\n<size=70%>ACTIVE</size>" : "ROOFTOP EXTRACTION\n<size=70%>STEAL THE CORE FIRST</size>";
    }

    public bool Contains(Vector3 position)
    {
        Vector3 d = position - transform.position;
        d.y = 0f;
        return d.magnitude <= radius;
    }
}
