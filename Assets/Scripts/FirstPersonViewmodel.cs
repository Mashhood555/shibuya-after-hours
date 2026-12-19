using UnityEngine;

/// <summary>
/// Procedural first-person hands and weapons 1-4, parented to the camera and posed from the
/// same swing / parry / reload state as the third-person rig. The whole model is scaled down and
/// held close, so it stays inside the player's capsule and never pokes through walls.
/// </summary>
public class FirstPersonViewmodel : MonoBehaviour
{
    const float Scale = 0.4f;
    static readonly Vector3 Rest = new Vector3(0.24f, -0.22f, 0.56f);

    readonly Transform[] weapons = new Transform[5];
    readonly Transform[] tips = new Transform[5];
    Transform pivot, suppressor;
    float bob, kick;
    int lastMagazine, lastCharges;

    public Vector3 MuzzlePosition { get; private set; }

    void Awake()
    {
        transform.localScale = Vector3.one * Scale;
        pivot = VisualKit.Pivot(transform, "Hands", Rest);

        var glove = VisualKit.Lit(new Color(0.07f, 0.07f, 0.08f), 0.35f, 0f, new Color(0.012f, 0.014f, 0.02f));
        var sleeve = VisualKit.Lit(new Color(0.17f, 0.19f, 0.23f), 0.15f, 0f, new Color(0.02f, 0.024f, 0.034f));
        var steel = VisualKit.Lit(new Color(0.62f, 0.65f, 0.7f), 0.75f, 0.85f, new Color(0.05f, 0.06f, 0.08f));
        var gunmetal = VisualKit.Lit(new Color(0.16f, 0.17f, 0.2f), 0.6f, 0.7f, new Color(0.02f, 0.025f, 0.035f));
        var brass = VisualKit.Lit(new Color(0.8f, 0.6f, 0.28f), 0.7f, 0.9f, new Color(0.08f, 0.05f, 0.02f));
        var yellow = VisualKit.Lit(new Color(0.95f, 0.75f, 0.1f), 0.4f, 0f, new Color(0.12f, 0.09f, 0f));
        var spark = VisualKit.Lit(new Color(0.3f, 0.7f, 1f), 0.5f, 0f, new Color(0.5f, 1.6f, 3f));

        for (int slot = 1; slot <= 4; slot++)
        {
            weapons[slot] = VisualKit.Pivot(pivot, "Weapon" + slot, Vector3.zero);
            Hand(weapons[slot], Vector3.zero, glove, sleeve, 1f);
            tips[slot] = VisualKit.Pivot(weapons[slot], "Tip", new Vector3(0f, 0.08f, 0.34f));
        }

        // 1: carbon knife
        Box(weapons[1], "Grip", new Vector3(0f, 0.01f, 0.03f), new Vector3(0.045f, 0.055f, 0.16f), gunmetal);
        Box(weapons[1], "Guard", new Vector3(0f, 0.02f, 0.12f), new Vector3(0.06f, 0.11f, 0.02f), steel);
        Box(weapons[1], "Blade", new Vector3(0f, 0.035f, 0.28f), new Vector3(0.012f, 0.062f, 0.3f), steel);
        Box(weapons[1], "Spine", new Vector3(0f, 0.07f, 0.27f), new Vector3(0.018f, 0.012f, 0.28f), gunmetal);

        // 2: collapsible baton
        var rod = VisualKit.Pivot(weapons[2], "Rod", new Vector3(0f, 0.02f, 0.05f));
        rod.localRotation = Quaternion.Euler(-28f, -8f, 0f);
        Tube(rod, "Handle", 0.05f, 0.052f, 0.18f, gunmetal);
        Tube(rod, "Mid", 0.23f, 0.036f, 0.18f, steel);
        Tube(rod, "End", 0.40f, 0.028f, 0.17f, steel);
        Tube(rod, "Cap", 0.50f, 0.038f, 0.035f, brass);
        tips[2].SetParent(rod, false);
        tips[2].localPosition = new Vector3(0f, 0f, 0.52f);

        // 3: compact taser
        Box(weapons[3], "Body", new Vector3(0f, 0.055f, 0.1f), new Vector3(0.085f, 0.09f, 0.22f), yellow);
        Box(weapons[3], "Grip", new Vector3(0f, -0.04f, 0.02f), new Vector3(0.06f, 0.13f, 0.07f), gunmetal);
        for (int s = -1; s <= 1; s += 2)
            Box(weapons[3], "Prong", new Vector3(s * 0.025f, 0.06f, 0.23f), new Vector3(0.012f, 0.012f, 0.05f), spark);

        // 4: tactical pistol (two handed)
        Hand(weapons[4], new Vector3(-0.09f, -0.04f, 0.02f), glove, sleeve, -1f);
        Box(weapons[4], "Slide", new Vector3(0f, 0.075f, 0.13f), new Vector3(0.06f, 0.065f, 0.28f), gunmetal);
        Box(weapons[4], "Frame", new Vector3(0f, 0.03f, 0.11f), new Vector3(0.052f, 0.04f, 0.22f), glove);
        Box(weapons[4], "Grip", new Vector3(0f, -0.045f, 0.015f), new Vector3(0.052f, 0.14f, 0.075f), glove);
        Box(weapons[4], "FrontSight", new Vector3(0f, 0.118f, 0.25f), new Vector3(0.008f, 0.022f, 0.012f), spark);
        for (int s = -1; s <= 1; s += 2)
            Box(weapons[4], "RearSight", new Vector3(s * 0.018f, 0.118f, 0.01f), new Vector3(0.012f, 0.022f, 0.014f), steel);
        suppressor = VisualKit.Pivot(weapons[4], "Suppressor", new Vector3(0f, 0.075f, 0.27f));
        Tube(suppressor, "Can", 0.09f, 0.055f, 0.18f, steel);
        tips[4].localPosition = new Vector3(0f, 0.075f, 0.46f);

        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        gameObject.SetActive(false);
    }

    static void Box(Transform parent, string name, Vector3 position, Vector3 scale, Material mat)
        => VisualKit.Part(PrimitiveType.Cube, parent, name, position, scale, mat);

    // Cylinder lying along +Z, centred at the given depth.
    static void Tube(Transform parent, string name, float z, float diameter, float length, Material mat)
        => VisualKit.Part(PrimitiveType.Cylinder, parent, name, new Vector3(0f, 0f, z), new Vector3(diameter, length * 0.5f, diameter), mat)
            .localRotation = Quaternion.Euler(90f, 0f, 0f);

    static void Hand(Transform parent, Vector3 at, Material glove, Material sleeve, float side)
    {
        Box(parent, "Glove", at + new Vector3(0f, -0.015f, 0f), new Vector3(0.085f, 0.085f, 0.11f), glove);
        var arm = VisualKit.Pivot(parent, "Forearm", at + new Vector3(0f, -0.03f, -0.03f));
        arm.localRotation = Quaternion.Euler(-24f, side * 22f, 0f);
        Box(arm, "Sleeve", new Vector3(0f, 0f, -0.2f), new Vector3(0.095f, 0.095f, 0.36f), sleeve);
    }

    /// <summary>Called by the camera every frame.</summary>
    public void Tick(PlayerController player, bool visible)
    {
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        WeaponSystem w = player.Weapons;
        if (!visible) { lastMagazine = w.Magazine; lastCharges = w.TaserCharges; return; }

        int slot = (int)w.Active;
        for (int i = 1; i <= 4; i++) weapons[i].gameObject.SetActive(i == slot);
        suppressor.gameObject.SetActive(w.Suppressed);

        if (w.Magazine < lastMagazine || w.TaserCharges < lastCharges) kick = 1f;
        lastMagazine = w.Magazine;
        lastCharges = w.TaserCharges;
        kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 7f);

        float speed = player.PlanarVelocity.magnitude;
        bob += Time.deltaTime * speed * 2.2f;
        float amount = Mathf.Clamp01(speed / 6f) * 0.018f;
        Vector3 position = Rest + new Vector3(Mathf.Cos(bob) * amount, -Mathf.Abs(Mathf.Sin(bob)) * amount, -kick * 0.07f);
        Vector3 euler = new Vector3(-kick * 11f, 0f, 0f);

        OperatorRig rig = player.Rig;
        float swing = rig.AttackProgress;
        if (swing >= 0f && slot <= 2)
        {
            float arc = Mathf.Lerp(1f, -1f, swing) * rig.AttackSide;
            position += new Vector3(arc * 0.16f - 0.1f, 0.04f * Mathf.Sin(swing * Mathf.PI), 0.07f * Mathf.Sin(swing * Mathf.PI));
            euler += new Vector3(10f, arc * 55f, arc * 35f);
        }
        else if (rig.IsParryPose && slot == 2)
        {
            position += new Vector3(-0.14f, 0.09f, 0f);
            euler += new Vector3(-10f, -55f, 25f);
        }
        if (w.IsReloading) { position.y -= 0.12f; euler.z += 35f; }
        if (player.IsRolling) position.y -= 0.14f;

        float k = 1f - Mathf.Exp(-22f * Time.deltaTime);
        pivot.localPosition = Vector3.Lerp(pivot.localPosition, position, k);
        pivot.localRotation = Quaternion.Slerp(pivot.localRotation, Quaternion.Euler(euler), k);
        MuzzlePosition = tips[slot].position;
    }
}
