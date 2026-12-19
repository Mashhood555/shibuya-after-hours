using System;
using UnityEngine;

public enum NoiseKind { Footstep, Roll, Melee, Gunshot, Taser, Decoy, Alarm }

public readonly struct NoiseEvent
{
    public readonly Vector3 Position;
    public readonly float Radius;
    public readonly NoiseKind Kind;
    public readonly GameObject Source;

    public NoiseEvent(Vector3 position, float radius, NoiseKind kind, GameObject source)
    {
        Position = position; Radius = radius; Kind = kind; Source = source;
    }
}

/// <summary>
/// Static noise bus plus the expanding floor ring that visualises each noise.
/// Noise with radius above AudibleThreshold shows a ripple and reaches listeners.
/// </summary>
public class SoundRipple : MonoBehaviour
{
    public const float AudibleThreshold = 1.5f;
    public static event Action<NoiseEvent> NoiseEmitted;

    const float Duration = 0.55f;

    float radius, age;
    Mesh mesh;
    Material material;
    Color color;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearListeners() => NoiseEmitted = null;

    public static void Emit(Vector3 position, float radius, NoiseKind kind, GameObject source = null)
    {
        if (radius <= AudibleThreshold) return;
        Spawn(position, radius, ColorFor(kind));
        NoiseEmitted?.Invoke(new NoiseEvent(position, radius, kind, source));
    }

    static Color ColorFor(NoiseKind kind)
    {
        switch (kind)
        {
            case NoiseKind.Gunshot: return new Color(1f, 0.35f, 0.25f, 0.8f);
            case NoiseKind.Alarm: return new Color(1f, 0.15f, 0.15f, 0.8f);
            case NoiseKind.Taser: return new Color(0.4f, 0.75f, 1f, 0.8f);
            case NoiseKind.Decoy: return new Color(1f, 0.85f, 0.35f, 0.8f);
            default: return new Color(0.75f, 0.85f, 0.95f, 0.45f);
        }
    }

    static void Spawn(Vector3 position, float radius, Color color)
    {
        var mesh = VisualKit.MeshObject(VisualKit.TransientRoot, "Sound Ripple", VisualKit.Glow(color), out GameObject go);
        go.transform.position = new Vector3(position.x, position.y + 0.04f, position.z);
        var ripple = go.AddComponent<SoundRipple>();
        ripple.radius = radius;
        ripple.mesh = mesh;
        ripple.color = color;
        ripple.material = go.GetComponent<MeshRenderer>().sharedMaterial;
        VisualKit.BuildRing(mesh, 0f, 0.01f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = age / Duration;
        if (t >= 1f) { Destroy(gameObject); return; }
        float outer = Mathf.Lerp(0.2f, radius, 1f - (1f - t) * (1f - t));
        VisualKit.BuildRing(mesh, Mathf.Max(0f, outer - 0.12f), outer);
        material.color = new Color(color.r, color.g, color.b, color.a * (1f - t));
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }
}
