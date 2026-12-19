using UnityEngine;

/// <summary>
/// The carbon knife and collapsible baton, shared by the operator rig, the first-person viewmodel
/// and the thrown knife. Both are built along +Z with the grip at the origin.
/// </summary>
public static class WeaponModels
{
    static Material Blade => VisualKit.Lit(new Color(0.5f, 0.53f, 0.58f), 0.86f, 0.92f, new Color(0.045f, 0.052f, 0.065f));
    static Material Steel => VisualKit.Lit(new Color(0.66f, 0.68f, 0.72f), 0.82f, 0.95f, new Color(0.035f, 0.04f, 0.05f));
    static Material Gunmetal => VisualKit.Lit(new Color(0.2f, 0.21f, 0.24f), 0.68f, 0.85f, new Color(0.015f, 0.018f, 0.025f));
    static Material Wrap => VisualKit.Lit(new Color(0.055f, 0.055f, 0.065f), 0.2f, 0f, new Color(0.008f, 0.009f, 0.012f));

    public static Transform Knife(Transform parent)
    {
        Transform root = VisualKit.Pivot(parent, "Knife", Vector3.zero);
        Material steel = Steel, gunmetal = Gunmetal, wrap = Wrap;

        MeshKit.Part(root, "Blade", MeshKit.TantoBlade(), new Vector3(0f, 0.022f, 0.105f), new Vector3(1.15f, 1.15f, 1f), Blade);
        // Guard hilt with quillons, and the collar behind it.
        MeshKit.Part(root, "Guard", MeshKit.RoundedBox(), new Vector3(0f, 0.018f, 0.097f), new Vector3(0.028f, 0.098f, 0.016f), gunmetal);
        MeshKit.Part(root, "Collar", MeshKit.RoundedBox(), new Vector3(0f, 0.018f, 0.084f), new Vector3(0.03f, 0.052f, 0.014f), steel);
        // Cord-wrapped grip: core plus alternating slanted bands.
        MeshKit.Part(root, "Grip", MeshKit.RoundedBox(), new Vector3(0f, 0.014f, 0.01f), new Vector3(0.026f, 0.043f, 0.14f), gunmetal);
        for (int i = 0; i < 8; i++)
        {
            var band = MeshKit.Part(root, "Wrap", MeshKit.RoundedBox(), new Vector3(0f, 0.014f, -0.047f + i * 0.0165f),
                new Vector3(0.032f, 0.049f, 0.01f), wrap);
            band.localRotation = Quaternion.Euler(i % 2 == 0 ? 17f : -17f, 0f, 0f);
        }
        MeshKit.Part(root, "Pommel", MeshKit.RoundedBox(), new Vector3(0f, 0.014f, -0.069f), new Vector3(0.032f, 0.05f, 0.022f), steel);
        return root;
    }

    public static Transform Baton(Transform parent)
    {
        Transform root = VisualKit.Pivot(parent, "Baton", Vector3.zero);
        Material steel = Steel, gunmetal = Gunmetal, wrap = Wrap;

        // Knurled grip and pommel cap.
        Along(root, "Knurled Grip", MeshKit.Knurl(), -0.075f, new Vector3(0.022f, 0.16f, 0.022f), wrap);
        Collar(root, "Pommel Cap", -0.09f, 0.027f, 0.022f, gunmetal);
        MeshKit.Part(root, "Pommel Dome", MeshKit.Dome(), new Vector3(0f, 0f, -0.09f), new Vector3(0.05f, 0.024f, 0.05f), steel)
            .localRotation = Quaternion.Euler(-90f, 0f, 0f);
        Collar(root, "Grip Collar", 0.085f, 0.028f, 0.022f, gunmetal);
        // Three telescoping steel segments with stepped joints.
        Shaft(root, "Segment 1", 0.096f, 0.17f, 0.017f, steel);
        Collar(root, "Joint 1", 0.262f, 0.019f, 0.018f, gunmetal);
        Shaft(root, "Segment 2", 0.268f, 0.16f, 0.0135f, steel);
        Collar(root, "Joint 2", 0.424f, 0.0155f, 0.016f, gunmetal);
        Shaft(root, "Segment 3", 0.43f, 0.15f, 0.0105f, steel);
        MeshKit.Part(root, "Striking Tip", MeshKit.Dome(-90f), new Vector3(0f, 0f, 0.59f), Vector3.one * 0.032f, steel);
        return root;
    }

    static void Along(Transform root, string name, Mesh mesh, float z, Vector3 scale, Material mat)
        => MeshKit.Part(root, name, mesh, new Vector3(0f, 0f, z), scale, mat).localRotation = Quaternion.Euler(90f, 0f, 0f);

    static void Shaft(Transform root, string name, float z, float length, float radius, Material mat)
        => Along(root, name, MeshKit.Lathe(new[]
        {
            new Vector2(radius, 0f), new Vector2(radius, length - 0.006f), new Vector2(radius * 0.75f, length)
        }), z, Vector3.one, mat);

    static void Collar(Transform root, string name, float z, float radius, float length, Material mat)
    {
        float h = length * 0.5f;
        Along(root, name, MeshKit.Lathe(new[]
        {
            new Vector2(0.001f, -h), new Vector2(radius * 0.85f, -h), new Vector2(radius, -h * 0.6f),
            new Vector2(radius, h * 0.6f), new Vector2(radius * 0.85f, h), new Vector2(0.001f, h)
        }), z, Vector3.one, mat);
    }
}
