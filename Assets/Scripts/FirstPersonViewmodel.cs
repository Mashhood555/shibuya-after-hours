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
    Transform pivot, suppressor, knife;
    float bob, kick, pump;
    int lastMagazine;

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
        var spark = VisualKit.Lit(new Color(0.3f, 0.7f, 1f), 0.5f, 0f, new Color(0.5f, 1.6f, 3f));

        for (int slot = 1; slot <= 4; slot++)
        {
            weapons[slot] = VisualKit.Pivot(pivot, "Weapon" + slot, Vector3.zero);
            Hand(weapons[slot], Vector3.zero, glove, sleeve, 1f);
            tips[slot] = VisualKit.Pivot(weapons[slot], "Tip", new Vector3(0f, 0.08f, 0.34f));
        }

        // 1: cyberpunk knife, point forward with the flat turned to the eye
        knife = WeaponModels.Knife(weapons[1]);
        knife.localPosition = new Vector3(0f, -0.006f, 0.022f);
        knife.localRotation = Quaternion.Euler(-12f, -22f, -62f);
        knife.localScale = Vector3.one * 1.15f;

        // 2: collapsible baton
        var baton = WeaponModels.Baton(weapons[2]);
        baton.localPosition = new Vector3(0f, 0.004f, 0.03f);
        baton.localRotation = Quaternion.Euler(-28f, -8f, 0f);
        baton.localScale = Vector3.one * 1.15f;
        tips[2].SetParent(baton, false);
        tips[2].localPosition = new Vector3(0f, 0f, 0.58f);

        // 3: shattered crystal sword, raised from the lower right and angled across the view
        var sword = WeaponModels.Sword(weapons[3]);
        sword.localPosition = new Vector3(0.02f, 0f, 0.02f);
        sword.localRotation = Quaternion.Euler(-40f, 4f, -24f);
        sword.localScale = Vector3.one * 0.62f;
        tips[3].SetParent(sword, false);
        tips[3].localPosition = new Vector3(0f, 0f, 0.95f);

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

    static void Soft(Transform parent, string name, Vector3 position, Vector3 scale, Material mat)
        => MeshKit.Part(parent, name, MeshKit.RoundedBox(), position, scale, mat);

    // Cylinder lying along +Z, centred at the given depth.
    static void Tube(Transform parent, string name, float z, float diameter, float length, Material mat)
        => VisualKit.Part(PrimitiveType.Cylinder, parent, name, new Vector3(0f, 0f, z), new Vector3(diameter, length * 0.5f, diameter), mat)
            .localRotation = Quaternion.Euler(90f, 0f, 0f);

    static void Hand(Transform parent, Vector3 at, Material glove, Material sleeve, float side)
    {
        Soft(parent, "Glove", at + new Vector3(0f, -0.015f, 0f), new Vector3(0.085f, 0.085f, 0.11f), glove);
        // Fingers curled over the grip and a thumb along its inner side.
        for (int i = 0; i < 4; i++)
            Soft(parent, "Finger", at + new Vector3(-side * 0.012f, 0.026f, -0.036f + i * 0.025f), new Vector3(0.062f, 0.028f, 0.022f), glove);
        Soft(parent, "Thumb", at + new Vector3(-side * 0.04f, 0.012f, 0.035f), new Vector3(0.026f, 0.03f, 0.065f), glove);
        var arm = VisualKit.Pivot(parent, "Forearm", at + new Vector3(0f, -0.03f, -0.03f));
        arm.localRotation = Quaternion.Euler(-24f, side * 22f, 0f);
        Soft(arm, "Sleeve", new Vector3(0f, 0f, -0.2f), new Vector3(0.095f, 0.095f, 0.36f), sleeve);
    }

    /// <summary>Called by the camera every frame.</summary>
    public void Tick(PlayerController player, bool visible)
    {
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        WeaponSystem w = player.Weapons;
        if (!visible) { lastMagazine = w.Magazine; return; }

        int slot = (int)w.Active;
        for (int i = 1; i <= 4; i++) weapons[i].gameObject.SetActive(i == slot);
        suppressor.gameObject.SetActive(w.Suppressed);
        knife.gameObject.SetActive(w.KnifeInHand);

        if (w.Magazine < lastMagazine) kick = 1f;
        lastMagazine = w.Magazine;
        kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 7f);

        float speed = player.PlanarVelocity.magnitude;
        bool sprinting = player.State == PlayerState.Sprinting || player.State == PlayerState.CrouchSprinting;
        bob += Time.deltaTime * speed * (player.State == PlayerState.CrouchSprinting ? 3f : 2.2f);
        float amount = Mathf.Clamp01(speed / 6f) * 0.018f;
        Vector3 position = Rest + new Vector3(Mathf.Cos(bob) * amount, -Mathf.Abs(Mathf.Sin(bob)) * amount, -kick * 0.07f);
        Vector3 euler = new Vector3(-kick * 11f, 0f, 0f);

        // Sprinting drops the hands and pumps the arms.
        pump = Mathf.MoveTowards(pump, sprinting && speed > 2f ? 1f : 0f, Time.deltaTime * 6f);
        position += new Vector3(Mathf.Sin(bob) * 0.07f, -0.07f + Mathf.Abs(Mathf.Cos(bob)) * 0.05f, Mathf.Sin(bob) * 0.09f) * pump;
        euler += new Vector3(16f + Mathf.Sin(bob) * 14f, -12f, Mathf.Sin(bob) * 9f) * pump;
        // Prone: forearms low and canted, dragging with the crawl.
        if (player.IsProne) { position += new Vector3(0.02f, -0.025f + Mathf.Sin(bob * 0.6f) * amount * 2f, 0f); euler.z += 14f; }

        OperatorRig rig = player.Rig;
        float swing = rig.AttackProgress;
        if (swing >= 0f && slot <= 3 && rig.AttackSide == 0f)
        {
            // Overhead cleave: wind back high, then chop down through the centre.
            float t = Mathf.SmoothStep(0f, 1f, swing);
            position += new Vector3(-0.16f, Mathf.Lerp(0.16f, -0.12f, t), 0.1f * Mathf.Sin(swing * Mathf.PI));
            euler += new Vector3(Mathf.Lerp(-35f, 85f, t), 8f, 0f);
        }
        else if (swing >= 0f && slot <= 3)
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
