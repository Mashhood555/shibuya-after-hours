using UnityEngine;

/// <summary>
/// First-person hands and weapons 1-4, parented to the camera and posed from the same swing / parry /
/// reload state as the third-person rig. The hands are the imported gloved arms, baked into curled and
/// relaxed poses by ImportedViewmodelBuilder. The whole model is scaled down and held close, so it stays
/// inside the player's capsule and never pokes through walls.
/// </summary>
public class FirstPersonViewmodel : MonoBehaviour
{
    const float Scale = 0.4f;
    const float HandScale = 0.4f;  // the source arms are one unit long
    const float ThrowGesture = 0.4f, DecoyGesture = 0.5f;
    const float HammerWrist = 35f; // matches ImportedViewmodelBuilder
    // Melee forearm: up and in from below the right edge of the frame.
    static readonly Vector3 Reach = new Vector3(-0.36f, 0.36f, 0.86f);
    static readonly Vector3 Rest = new Vector3(0.24f, -0.22f, 0.56f);
    // Swings rotate about a point back toward the elbow, so the hands travel and the arm ends stay out of frame.
    static readonly Vector3 Elbow = new Vector3(0f, -0.1f, -0.3f);
    // Left hand, in viewmodel space, when it is not holding anything.
    static readonly Vector3 OffHand = new Vector3(-0.3f, -0.37f, 0.54f);

    readonly Transform[] weapons = new Transform[5];
    readonly Transform[] tips = new Transform[5];
    Transform pivot, suppressor, knife, leftHand, bolt, magazine;
    MeshFilter leftMesh;
    Mesh leftGrip, leftOpen;
    Material handMaterial;
    Vector3 muzzle;
    Quaternion offRotation, supportRotation, gestureRotation;
    Vector3 supportPosition;
    float bob, kick, pump;
    int lastMagazine;

    public Vector3 MuzzlePosition { get; private set; }

    void Awake()
    {
        transform.localScale = Vector3.one * Scale;
        pivot = VisualKit.Pivot(transform, "Hands", Rest);

        var glove = VisualKit.Lit(new Color(0.07f, 0.07f, 0.08f), 0.35f, 0f, new Color(0.012f, 0.014f, 0.02f));
        var steel = VisualKit.Lit(new Color(0.62f, 0.65f, 0.7f), 0.75f, 0.85f, new Color(0.05f, 0.06f, 0.08f));
        var gunmetal = VisualKit.Lit(new Color(0.16f, 0.17f, 0.2f), 0.6f, 0.7f, new Color(0.02f, 0.025f, 0.035f));
        var spark = VisualKit.Lit(new Color(0.3f, 0.7f, 1f), 0.5f, 0f, new Color(0.5f, 1.6f, 3f));

        var rightGrip = Resources.Load<Mesh>("Hands/RightGrip");
        var rightHammer = Resources.Load<Mesh>("Hands/RightHammer");
        leftGrip = Resources.Load<Mesh>("Hands/LeftGrip");
        leftOpen = Resources.Load<Mesh>("Hands/LeftOpen");
        handMaterial = Resources.Load<Material>("Hands/FPHands");

        for (int slot = 1; slot <= 4; slot++)
        {
            weapons[slot] = VisualKit.Pivot(pivot, "Weapon" + slot, Vector3.zero);
            tips[slot] = VisualKit.Pivot(weapons[slot], "Tip", new Vector3(0f, 0.08f, 0.34f));
        }

        // 1: cyberpunk knife, hammer grip with the point up and forward
        knife = WeaponModels.Knife(weapons[1]);
        knife.localPosition = new Vector3(-0.02f, 0.01f, 0.02f);
        Vector3 knifeAxis = new Vector3(-0.4f, 0.66f, 0.63f).normalized;
        knife.localRotation = Quaternion.LookRotation(knifeAxis, Vector3.up) * Quaternion.Euler(0f, 0f, -70f);
        knife.localScale = Vector3.one * 1.15f;
        RightHand(weapons[1], rightHammer, knife.localPosition, knifeAxis, Reach, HammerWrist);

        // 2: collapsible baton
        var baton = WeaponModels.Baton(weapons[2]);
        baton.localPosition = new Vector3(-0.01f, 0.01f, 0.02f);
        Vector3 batonAxis = new Vector3(-0.3f, 0.62f, 0.72f).normalized;
        baton.localRotation = Quaternion.LookRotation(batonAxis, Vector3.up);
        baton.localScale = Vector3.one * 1.15f;
        tips[2].SetParent(baton, false);
        tips[2].localPosition = new Vector3(0f, 0f, 0.58f);
        RightHand(weapons[2], rightHammer, baton.localPosition, batonAxis, Reach, HammerWrist);

        // 3: shattered crystal sword, raised from the lower right and angled across the view
        var sword = WeaponModels.Sword(weapons[3]);
        sword.localPosition = new Vector3(0.02f, 0f, 0.02f);
        sword.localRotation = Quaternion.Euler(-40f, 4f, -24f);
        sword.localScale = Vector3.one * 0.62f;
        tips[3].SetParent(sword, false);
        tips[3].localPosition = new Vector3(0f, 0f, 0.95f);
        RightHand(weapons[3], rightHammer, sword.localPosition, sword.localRotation * Vector3.forward, Reach, HammerWrist);

        // 4: Desert Eagle (two handed), or the primitive pistol if the import is absent
        Vector3 gripAxis = new Vector3(0f, 0.95f, 0.31f).normalized;
        Transform pistol = WeaponModels.Pistol(weapons[4]);
        if (pistol != null)
        {
            muzzle = pistol.Find("Muzzle").localPosition;
            // The magazine shown in the left hand during a reload.
            Transform source = pistol.Find("Model/Magazine_low");
            if (source != null)
            {
                magazine = Instantiate(source.gameObject, transform, false).transform;
                magazine.localRotation = source.localRotation;
                magazine.localScale = source.localScale;
            }
        }
        else
        {
            muzzle = new Vector3(0f, 0.075f, 0.27f);
            Box(weapons[4], "Slide", new Vector3(0f, 0.075f, 0.13f), new Vector3(0.06f, 0.065f, 0.28f), gunmetal);
            Box(weapons[4], "Frame", new Vector3(0f, 0.03f, 0.11f), new Vector3(0.052f, 0.04f, 0.22f), glove);
            Box(weapons[4], "Grip", new Vector3(0f, -0.045f, 0.015f), new Vector3(0.052f, 0.14f, 0.075f), glove);
            Box(weapons[4], "FrontSight", new Vector3(0f, 0.118f, 0.25f), new Vector3(0.008f, 0.022f, 0.012f), spark);
        }
        suppressor = VisualKit.Pivot(weapons[4], "Suppressor", muzzle);
        Tube(suppressor, "Can", 0.08f, 0.042f, 0.16f, gunmetal);
        RightHand(weapons[4], rightGrip, Vector3.zero, gripAxis, new Vector3(-0.2f, 0.3f, 0.93f));

        // Left hand: supports the pistol, otherwise idles low and performs the gestures.
        leftHand = VisualKit.Pivot(transform, "Left Hand", OffHand);
        leftMesh = HandMesh(leftHand, leftOpen);
        supportPosition = new Vector3(-0.035f, -0.028f, 0.008f);
        supportRotation = HandRotation(-1f, gripAxis, new Vector3(0.45f, 0.36f, 0.82f));
        offRotation = HandRotation(-1f, new Vector3(0.45f, 0.75f, 0.45f), new Vector3(0.25f, 0.45f, 0.86f));
        // Gestures keep the forearm rising from below, so its end never swings up into the lens.
        gestureRotation = HandRotation(-1f, new Vector3(0.6f, 0.6f, 0.2f), new Vector3(0.3f, 0.75f, 0.59f));
        leftHand.localRotation = offRotation;
        bolt = VisualKit.Part(PrimitiveType.Cylinder, leftHand, "Decoy Bolt", new Vector3(0f, 0.02f, 0f), new Vector3(0.035f, 0.045f, 0.035f), steel);
        if (magazine != null) magazine.SetParent(leftHand, false);
        if (magazine != null) magazine.localPosition = new Vector3(0.01f, 0.04f, 0f);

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

    MeshFilter HandMesh(Transform parent, Mesh mesh)
    {
        var go = new GameObject("Arm", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * HandScale;
        var filter = go.GetComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = handMaterial;
        return filter;
    }

    /// <summary>
    /// Orientation of a baked hand whose handle runs along gripAxis (out of the thumb side) with the
    /// knuckles pointing as near to reach as the grip allows. side is +1 right, -1 left.
    /// </summary>
    static Quaternion HandRotation(float side, Vector3 gripAxis, Vector3 reach, float wrist = 0f)
    {
        // In mesh space the handle lies across the palm, tipped toward the fingers (+Y).
        var meshAxis = new Vector3(0f, 0.31f, side * 0.95f);
        // "reach" is where the forearm points, so a cocked wrist shifts the mesh direction that matches it.
        Vector3 meshForearm = Quaternion.Euler(side * wrist, 0f, 0f) * Vector3.up;
        return Quaternion.LookRotation(gripAxis, reach) * Quaternion.Inverse(Quaternion.LookRotation(meshAxis, meshForearm));
    }

    void RightHand(Transform weapon, Mesh mesh, Vector3 grip, Vector3 gripAxis, Vector3 reach, float wrist = 0f)
    {
        var hand = VisualKit.Pivot(weapon, "Right Hand", grip);
        hand.localRotation = HandRotation(1f, gripAxis, reach, wrist);
        HandMesh(hand, mesh);
    }

    void UpdateLeftHand(PlayerController player, WeaponSystem w, int slot, float swayX, float swayY)
    {
        bool pistol = slot == 4;
        Vector3 position = OffHand + new Vector3(-swayX, swayY, 0f);
        Quaternion rotation = offRotation;
        Mesh mesh = leftOpen;
        bool showBolt = false, showMagazine = false;
        if (pistol)
        {
            position = transform.InverseTransformPoint(pivot.TransformPoint(supportPosition));
            rotation = pivot.localRotation * supportRotation;
            mesh = leftGrip;
        }
        if (player.IsRolling || player.IsProne) position.y -= 0.08f;

        float decoy = (Time.time - w.DecoyThrownAt) / DecoyGesture;
        float thrown = (Time.time - w.KnifeThrownAt) / ThrowGesture;
        if (w.IsReloading)
        {
            // Drop to the belt, come up with a fresh magazine, seat it under the grip.
            float t = w.ReloadProgress;
            Vector3 belt = new Vector3(-0.16f, -0.48f, 0.5f);
            Vector3 well = transform.InverseTransformPoint(pivot.TransformPoint(new Vector3(-0.01f, -0.14f, 0.01f)));
            position = t < 0.3f ? Vector3.Lerp(position, belt, t / 0.3f)
                : t < 0.7f ? Vector3.Lerp(belt, well, Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.4f))
                : Vector3.Lerp(well, position, Mathf.InverseLerp(0.85f, 1f, t));
            rotation = gestureRotation;
            mesh = leftGrip;
            showMagazine = t > 0.3f && t < 0.8f;
        }
        else if (decoy >= 0f && decoy < 1f)
        {
            // Wind back beside the head, then flick the bolt forward.
            position = Arc(position, new Vector3(-0.34f, -0.18f, 0.48f), new Vector3(-0.16f, -0.14f, 0.82f), decoy);
            rotation = gestureRotation * Quaternion.Euler(Mathf.Lerp(-20f, 25f, Mathf.SmoothStep(0f, 1f, (decoy - 0.25f) / 0.35f)), 0f, 0f);
            showBolt = decoy < 0.45f;
        }
        else if (thrown >= 0f && thrown < 1f)
        {
            // Counter-sweep that clears the way as the knife is loosed.
            position = Arc(position, new Vector3(-0.16f, -0.24f, 0.7f), new Vector3(-0.38f, -0.34f, 0.5f), thrown);
            rotation = gestureRotation;
        }

        float k = 1f - Mathf.Exp(-28f * Time.deltaTime);
        leftHand.localPosition = Vector3.Lerp(leftHand.localPosition, position, k);
        leftHand.localRotation = Quaternion.Slerp(leftHand.localRotation, rotation, k);
        leftMesh.sharedMesh = mesh;
        bolt.gameObject.SetActive(showBolt);
        if (magazine != null) magazine.gameObject.SetActive(showMagazine);
    }

    // Home, out to the first point, through to the second, and home again.
    static Vector3 Arc(Vector3 home, Vector3 first, Vector3 second, float t)
    {
        if (t < 0.3f) return Vector3.Lerp(home, first, Mathf.SmoothStep(0f, 1f, t / 0.3f));
        if (t < 0.6f) return Vector3.Lerp(first, second, Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.3f));
        return Vector3.Lerp(second, home, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f));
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

        // Idle breathing.
        float swayX = Mathf.Sin(Time.time * 0.9f) * 0.005f, swayY = Mathf.Sin(Time.time * 1.8f) * 0.006f;
        position += new Vector3(swayX, swayY, 0f);
        euler.x += swayY * 90f;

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
            position += new Vector3(-0.14f, Mathf.Lerp(0.08f, -0.03f, t), 0.1f * Mathf.Sin(swing * Mathf.PI));
            euler += new Vector3(Mathf.Lerp(-30f, 60f, t), 6f, 0f);
        }
        else if (swing >= 0f && slot <= 3)
        {
            float arc = Mathf.Lerp(1f, -1f, swing) * rig.AttackSide;
            position += new Vector3(arc * 0.06f - 0.08f, 0.04f * Mathf.Sin(swing * Mathf.PI), 0.07f * Mathf.Sin(swing * Mathf.PI));
            euler += new Vector3(10f, arc * 38f, arc * 30f);
        }
        else if (rig.IsParryPose && slot == 2)
        {
            position += new Vector3(-0.02f, 0.06f, 0f);
            euler += new Vector3(-10f, -40f, 25f);
        }
        if (w.IsReloading) { position.y -= 0.02f; euler.x -= 14f; euler.z += 35f; } // canted up to take the magazine
        if (player.IsRolling) position.y -= 0.14f;

        float k = 1f - Mathf.Exp(-22f * Time.deltaTime);
        Quaternion turn = Quaternion.Euler(euler);
        position += Elbow - turn * Elbow;
        pivot.localPosition = Vector3.Lerp(pivot.localPosition, position, k);
        pivot.localRotation = Quaternion.Slerp(pivot.localRotation, turn, k);
        UpdateLeftHand(player, w, slot, swayX, swayY);

        // Flashes and tracers leave from the suppressor's mouth when it is fitted.
        Vector3 mouth = muzzle + Vector3.forward * (w.Suppressed ? 0.16f : 0f);
        MuzzlePosition = slot == 4 ? weapons[4].TransformPoint(mouth) : tips[slot].position;
    }
}
