using UnityEngine;

/// <summary>Short-lived weapon effects: muzzle flash, tracer and shell casing.</summary>
public static class CombatFx
{
    public static void Tracer(Vector3 from, Vector3 to, Color color, float life = 0.06f)
    {
        var go = new GameObject("Tracer");
        go.transform.SetParent(VisualKit.TransientRoot, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = VisualKit.Glow(color);
        line.startWidth = 0.035f;
        line.endWidth = 0.01f;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        Object.Destroy(line.sharedMaterial, life);
        Object.Destroy(go, life);
    }

    public static void MuzzleFlash(Vector3 position, float intensity)
    {
        var go = new GameObject("Muzzle Flash");
        go.transform.SetParent(VisualKit.TransientRoot, false);
        go.transform.position = position;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.75f, 0.4f);
        light.range = 4f;
        light.intensity = intensity;
        Object.Destroy(go, 0.05f);
    }

    public static void ShellEject(Vector3 position, Vector3 right)
    {
        var brass = VisualKit.Lit(new Color(0.8f, 0.62f, 0.25f), 0.7f, 0.9f);
        var shell = VisualKit.Part(PrimitiveType.Cylinder, VisualKit.TransientRoot, "Shell", position, new Vector3(0.025f, 0.03f, 0.025f), brass);
        var body = shell.gameObject.AddComponent<ShellCasing>();
        body.velocity = right * Random.Range(1.2f, 2f) + Vector3.up * Random.Range(1.5f, 2.2f);
        Object.Destroy(brass, 1f);
        Object.Destroy(shell.gameObject, 1f);
    }
}
