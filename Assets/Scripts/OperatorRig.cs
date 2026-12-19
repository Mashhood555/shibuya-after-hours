using UnityEngine;

public enum RigPosture { Stand, Crouch, Prone, Down }

/// <summary>
/// Primitive-built tactical character posed procedurally from posture, speed, roll and attack timers.
/// Used by the player (skull balaclava, weapon meshes) and by guards (human proportions, flashlight, baton).
/// </summary>
public class OperatorRig : MonoBehaviour
{
    Transform body, hips, torso, head, legL, legR, shinL, shinR, armL, armR, hand;
    readonly GameObject[] held = new GameObject[5];
    GameObject holsteredPistol, suppressor;
    Transform knife;
    Transform elbowL, elbowR; // guards only

    RigPosture posture;
    float speed, rollProgress = -1f, rollSign = 1f, walkPhase, attackTime, attackDuration = 0.3f, attackSide = 1f, parryTime;

    public Vector3 MuzzlePosition => hand != null ? hand.position + transform.forward * 0.35f : transform.position + Vector3.up;

    /// <summary>0..1 through the current swing, or -1 when idle.</summary>
    public float AttackProgress => attackTime > 0f ? 1f - attackTime / attackDuration : -1f;
    public float AttackSide => attackSide;
    public bool IsParryPose => parryTime > 0f;

    /// <summary>First person: the body only casts shadows, so nothing clips into the camera.</summary>
    public void SetFirstPerson(bool on)
    {
        var mode = on ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
    }

    public void Build(bool isPlayer, Color uniform)
    {
        var cloth = VisualKit.Lit(uniform, 0.1f);
        var carrier = VisualKit.Lit(isPlayer ? new Color(0.27f, 0.32f, 0.37f) : new Color(0.12f, 0.14f, 0.2f), 0.3f);
        var dark = VisualKit.Lit(new Color(0.05f, 0.05f, 0.06f), 0.45f);
        var steel = VisualKit.Lit(new Color(0.55f, 0.57f, 0.6f), 0.7f, 0.9f);
        var visor = VisualKit.Lit(new Color(0.02f, 0.04f, 0.06f), 0.92f, 0.5f);

        if (!isPlayer)
        {
            BuildGuard(cloth, carrier, dark, steel, visor);
            return;
        }

        // body pivots at hip height so prone and roll rotate around the centre of mass.
        body = VisualKit.Pivot(transform, "Body", new Vector3(0f, 0.9f, 0f));
        hips = VisualKit.Pivot(body, "Hips", Vector3.zero);
        VisualKit.Part(PrimitiveType.Cube, hips, "Belt", new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.14f, 0.22f), dark);
        torso = VisualKit.Pivot(hips, "Torso", new Vector3(0f, 0.08f, 0f));
        VisualKit.Part(PrimitiveType.Cube, torso, "Chest", new Vector3(0f, 0.26f, 0f), new Vector3(0.38f, 0.5f, 0.22f), cloth);
        VisualKit.Part(PrimitiveType.Cube, torso, "PlateCarrier", new Vector3(0f, 0.28f, 0f), new Vector3(0.42f, 0.36f, 0.3f), carrier);
        for (int i = -1; i <= 1; i++)
            VisualKit.Part(PrimitiveType.Cube, torso, "Pouch", new Vector3(i * 0.12f, 0.14f, 0.17f), new Vector3(0.09f, 0.12f, 0.06f), dark);

        head = VisualKit.Pivot(torso, "Head", new Vector3(0f, 0.66f, 0f));
        var skull = VisualKit.Part(PrimitiveType.Sphere, head, "Balaclava", Vector3.zero, new Vector3(0.27f, 0.3f, 0.27f),
            VisualKit.Lit(Color.white, 0.05f));
        skull.GetComponent<MeshFilter>().sharedMesh = VisualKit.FacingSphere();
        skull.GetComponent<Renderer>().sharedMaterial.SetTexture("_BaseMap", SkullMaskTexture.Build());
        VisualKit.Part(PrimitiveType.Cube, head, "Goggles", new Vector3(0f, 0.025f, 0.125f), new Vector3(0.2f, 0.065f, 0.04f), visor);
        VisualKit.Part(PrimitiveType.Cube, head, "HeadsetBand", new Vector3(0f, 0.147f, 0f), new Vector3(0.17f, 0.022f, 0.045f), dark);
        for (int s = -1; s <= 1; s += 2)
            VisualKit.Part(PrimitiveType.Cylinder, head, "EarCup", new Vector3(s * 0.145f, 0f, 0f), new Vector3(0.1f, 0.025f, 0.1f), dark)
                .localRotation = Quaternion.Euler(0f, 0f, 90f);
        VisualKit.Part(PrimitiveType.Cube, head, "Mic", new Vector3(-0.11f, -0.07f, 0.11f), new Vector3(0.02f, 0.02f, 0.12f), dark);

        legL = Leg(-0.11f, cloth, dark, out shinL);
        legR = Leg(0.11f, cloth, dark, out shinR);
        armL = Arm(-0.27f, cloth, dark, out _);
        armR = Arm(0.27f, cloth, dark, out hand);

        BuildWeapons(steel, dark);
    }

    static Transform Ball(Transform parent, string name, Vector3 at, Vector3 size, Material mat)
        => VisualKit.Part(PrimitiveType.Sphere, parent, name, at, size, mat);

    static Transform Box(Transform parent, string name, Vector3 at, Vector3 size, Material mat)
        => VisualKit.Part(PrimitiveType.Cube, parent, name, at, size, mat);

    /// <summary>A guard of realistic proportions, about 1.8 m tall: helmet, visor, plate carrier, pads, boots.</summary>
    void BuildGuard(Material cloth, Material vest, Material dark, Material steel, Material visor)
    {
        var skin = VisualKit.Lit(new Color(0.66f, 0.47f, 0.36f), 0.2f);
        var helmet = VisualKit.Lit(new Color(0.085f, 0.095f, 0.11f), 0.16f, 0.1f);
        var pad = VisualKit.Lit(new Color(0.07f, 0.075f, 0.09f), 0.3f, 0.1f);
        var amber = VisualKit.Lit(new Color(0.9f, 0.55f, 0.1f), 0.6f, 0.2f, new Color(1.1f, 0.6f, 0.08f));
        var lens = VisualKit.Lit(new Color(1f, 0.96f, 0.82f), 0.5f, 0f, new Color(2.6f, 2.3f, 1.7f));

        body = VisualKit.Pivot(transform, "Body", new Vector3(0f, 0.92f, 0f));
        hips = VisualKit.Pivot(body, "Hips", Vector3.zero);
        Shape(hips, "Pelvis", new Vector3(1f, 1f, 0.68f), cloth, V(0.001f, -0.13f), V(0.11f, -0.1f), V(0.155f, -0.02f), V(0.14f, 0.07f));
        // Utility belt: band, buckle, pouches.
        Shape(hips, "Belt", new Vector3(1f, 1f, 0.7f), dark, V(0.158f, 0.02f), V(0.163f, 0.035f), V(0.163f, 0.085f), V(0.152f, 0.1f));
        Soft(hips, "Buckle", new Vector3(0f, 0.06f, 0.115f), new Vector3(0.055f, 0.045f, 0.02f), steel);
        for (int s = -1; s <= 1; s += 2)
        {
            Soft(hips, "Belt Pouch", new Vector3(s * 0.11f, 0.035f, 0.098f), new Vector3(0.065f, 0.09f, 0.045f), pad);
            Soft(hips, "Side Pouch", new Vector3(s * 0.168f, 0.03f, -0.01f), new Vector3(0.045f, 0.11f, 0.075f), pad);
        }

        torso = VisualKit.Pivot(hips, "Torso", new Vector3(0f, 0.06f, 0f));
        // One smooth V-taper from waist to shoulders.
        Shape(torso, "Trunk", new Vector3(1f, 1f, 0.64f), cloth,
            V(0.138f, 0f), V(0.133f, 0.1f), V(0.158f, 0.22f), V(0.192f, 0.36f), V(0.2f, 0.44f), V(0.165f, 0.51f), V(0.075f, 0.555f), V(0.001f, 0.56f));
        // Plate carrier: front and back plates canted to follow the chest, cummerbund and straps.
        var front = VisualKit.Pivot(torso, "Front Plate", new Vector3(0f, 0.325f, 0.112f));
        front.localRotation = Quaternion.Euler(-7f, 0f, 0f);
        Soft(front, "Plate", Vector3.zero, new Vector3(0.29f, 0.3f, 0.075f), vest);
        for (int i = -1; i <= 1; i++)
        {
            Soft(front, "Pouch", new Vector3(i * 0.083f, -0.085f, 0.048f), new Vector3(0.072f, 0.11f, 0.045f), pad);
            Soft(front, "Flap", new Vector3(i * 0.083f, -0.038f, 0.056f), new Vector3(0.076f, 0.03f, 0.04f), dark);
        }
        Soft(front, "Admin Pouch", new Vector3(0.02f, 0.045f, 0.042f), new Vector3(0.14f, 0.075f, 0.03f), pad);
        Soft(front, "Badge", new Vector3(-0.085f, 0.095f, 0.04f), new Vector3(0.05f, 0.03f, 0.012f), steel);
        Soft(front, "Radio", new Vector3(0.105f, 0.095f, 0.05f), new Vector3(0.048f, 0.095f, 0.04f), dark);
        Soft(torso, "Back Plate", new Vector3(0f, 0.32f, -0.108f), new Vector3(0.29f, 0.32f, 0.07f), vest);
        Shape(torso, "Cummerbund", new Vector3(1f, 1f, 0.68f), vest, V(0.163f, 0.16f), V(0.178f, 0.2f), V(0.19f, 0.28f), V(0.186f, 0.3f));
        for (int s = -1; s <= 1; s += 2)
            Soft(torso, "Strap", new Vector3(s * 0.1f, 0.505f, 0f), new Vector3(0.062f, 0.045f, 0.24f), vest);
        // Stand-up collar around the neck.
        Shape(torso, "Collar", new Vector3(1f, 1f, 0.92f), vest, V(0.098f, 0.52f), V(0.078f, 0.575f), V(0.068f, 0.605f), V(0.058f, 0.6f));
        Shape(torso, "Neck", Vector3.one, skin, V(0.052f, 0.53f), V(0.047f, 0.66f));

        head = VisualKit.Pivot(torso, "Head", new Vector3(0f, 0.6f, 0f));
        Ball(head, "Skull", new Vector3(0f, 0.11f, 0f), new Vector3(0.185f, 0.235f, 0.205f), skin);
        Soft(head, "Jaw", new Vector3(0f, 0.045f, 0.025f), new Vector3(0.125f, 0.075f, 0.13f), skin);
        Ball(head, "Nose", new Vector3(0f, 0.093f, 0.1f), new Vector3(0.03f, 0.048f, 0.038f), skin);
        // Matte ballistic helmet with a lower rear skirt, side rails and a front mount.
        MeshKit.Part(head, "Helmet", MeshKit.Dome(-8f), new Vector3(0f, 0.158f, -0.008f), new Vector3(0.248f, 0.225f, 0.272f), helmet);
        MeshKit.Part(head, "Helmet Rim", MeshKit.Lathe(new[] { V(0.5f, -0.085f), V(0.52f, -0.06f), V(0.5f, -0.035f) }),
            new Vector3(0f, 0.158f, -0.008f), new Vector3(0.252f, 0.23f, 0.276f), dark);
        var nape = MeshKit.Part(head, "Nape Guard", MeshKit.Lathe(new[] { V(0.46f, -0.3f), V(0.5f, 0f) }, 170f),
            new Vector3(0f, 0.14f, -0.01f), new Vector3(0.24f, 0.19f, 0.26f), helmet);
        nape.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Soft(head, "Mount", new Vector3(0f, 0.222f, 0.112f), new Vector3(0.045f, 0.035f, 0.02f), dark);
        for (int s = -1; s <= 1; s += 2)
        {
            Soft(head, "Rail", new Vector3(s * 0.124f, 0.16f, -0.005f), new Vector3(0.018f, 0.028f, 0.14f), dark);
            Ball(head, "Ear Pro", new Vector3(s * 0.102f, 0.095f, -0.005f), new Vector3(0.05f, 0.085f, 0.07f), pad);
        }
        // Dark wrap visor with a thin amber rim above and below.
        Wrap(head, "Visor", 0.092f, 0.148f, 0.112f, visor);
        Wrap(head, "Visor Rim", 0.146f, 0.153f, 0.114f, amber);
        Wrap(head, "Visor Rim", 0.088f, 0.093f, 0.114f, amber);

        legL = GuardLeg(-0.095f, cloth, dark, pad, out shinL);
        legR = GuardLeg(0.095f, cloth, dark, pad, out shinR);
        armL = GuardArm(-0.232f, cloth, vest, dark, pad, out elbowL, out Transform handL);
        armR = GuardArm(0.232f, cloth, vest, dark, pad, out elbowR, out hand);

        // Flashlight in the left fist and baton in the right, both along the forearm, fists meeting ahead.
        MeshKit.Part(handL, "Flashlight", MeshKit.Limb(0.16f, 0.024f, 0.03f), new Vector3(0f, 0.04f, 0f), Vector3.one, dark);
        Ball(handL, "Lens", new Vector3(0f, -0.15f, 0f), new Vector3(0.055f, 0.022f, 0.055f), lens);
        WeaponModels.Baton(hand).localRotation = Quaternion.Euler(90f, 0f, 0f);
    }

    static Vector2 V(float radius, float height) => new Vector2(radius, height);

    static void Shape(Transform parent, string name, Vector3 scale, Material mat, params Vector2[] profile)
        => MeshKit.Part(parent, name, MeshKit.Lathe(profile), Vector3.zero, scale, mat);

    static Transform Soft(Transform parent, string name, Vector3 at, Vector3 size, Material mat)
        => MeshKit.Part(parent, name, MeshKit.RoundedBox(), at, size, mat);

    // Band curving around the front of the face.
    static void Wrap(Transform head, string name, float bottom, float top, float radius, Material mat)
        => MeshKit.Part(head, name, MeshKit.Lathe(new[] { V(radius, bottom), V(radius, top) }, 165f),
            new Vector3(0f, 0f, -0.002f), new Vector3(0.97f, 1f, 1.02f), mat);

    Transform GuardLeg(float x, Material cloth, Material dark, Material pad, out Transform shin)
    {
        var thigh = VisualKit.Pivot(hips, "Leg", new Vector3(x, -0.02f, 0f));
        MeshKit.Part(thigh, "Thigh", MeshKit.Limb(0.43f, 0.082f, 0.057f), Vector3.zero, Vector3.one, cloth);
        Soft(thigh, "Cargo Pocket", new Vector3(Mathf.Sign(x) * 0.068f, -0.22f, 0f), new Vector3(0.035f, 0.14f, 0.09f), cloth);
        shin = VisualKit.Pivot(thigh, "Shin", new Vector3(0f, -0.43f, 0f));
        MeshKit.Part(shin, "Calf", MeshKit.Limb(0.36f, 0.06f, 0.044f), Vector3.zero, Vector3.one, cloth);
        Soft(shin, "KneePad", new Vector3(0f, -0.015f, 0.058f), new Vector3(0.1f, 0.13f, 0.045f), pad);
        Soft(shin, "Knee Strap", new Vector3(0f, -0.04f, 0f), new Vector3(0.128f, 0.022f, 0.125f), dark);
        MeshKit.Part(shin, "Boot Shaft", MeshKit.Limb(0.12f, 0.062f, 0.055f), new Vector3(0f, -0.29f, 0f), Vector3.one, dark);
        Soft(shin, "Boot", new Vector3(0f, -0.425f, 0.04f), new Vector3(0.118f, 0.075f, 0.24f), dark);
        Soft(shin, "Sole", new Vector3(0f, -0.458f, 0.04f), new Vector3(0.128f, 0.028f, 0.255f), pad);
        return thigh;
    }

    Transform GuardArm(float x, Material cloth, Material vest, Material dark, Material pad, out Transform elbow, out Transform grip)
    {
        var shoulder = VisualKit.Pivot(torso, "Arm", new Vector3(x, 0.45f, 0f));
        MeshKit.Part(shoulder, "Upper Arm", MeshKit.Limb(0.29f, 0.063f, 0.043f), Vector3.zero, Vector3.one, cloth);
        MeshKit.Part(shoulder, "Shoulder Pad", MeshKit.Dome(-15f), new Vector3(Mathf.Sign(x) * 0.012f, 0.005f, 0f),
            new Vector3(0.15f, 0.15f, 0.17f), vest).localRotation = Quaternion.Euler(0f, 0f, -Mathf.Sign(x) * 24f);
        elbow = VisualKit.Pivot(shoulder, "Elbow", new Vector3(0f, -0.29f, 0f));
        MeshKit.Part(elbow, "Forearm", MeshKit.Limb(0.25f, 0.045f, 0.03f), Vector3.zero, Vector3.one, cloth);
        Soft(elbow, "Elbow Pad", new Vector3(0f, -0.01f, -0.038f), new Vector3(0.08f, 0.1f, 0.045f), pad);
        grip = VisualKit.Pivot(elbow, "Hand", new Vector3(0f, -0.28f, 0f));
        Soft(grip, "Glove", Vector3.zero, new Vector3(0.07f, 0.085f, 0.08f), dark);
        Soft(grip, "Cuff", new Vector3(0f, 0.05f, 0f), new Vector3(0.068f, 0.03f, 0.068f), pad);
        return shoulder;
    }

    Transform Leg(float x, Material cloth, Material dark, out Transform shin)
    {
        var thigh = VisualKit.Pivot(hips, "Leg", new Vector3(x, 0f, 0f));
        VisualKit.Part(PrimitiveType.Cube, thigh, "Thigh", new Vector3(0f, -0.22f, 0f), new Vector3(0.15f, 0.44f, 0.17f), cloth);
        shin = VisualKit.Pivot(thigh, "Shin", new Vector3(0f, -0.44f, 0f));
        VisualKit.Part(PrimitiveType.Cube, shin, "Calf", new Vector3(0f, -0.21f, 0f), new Vector3(0.13f, 0.42f, 0.15f), cloth);
        VisualKit.Part(PrimitiveType.Cube, shin, "KneePad", new Vector3(0f, -0.01f, 0.09f), new Vector3(0.15f, 0.13f, 0.06f), dark);
        VisualKit.Part(PrimitiveType.Cube, shin, "Boot", new Vector3(0f, -0.42f, 0.04f), new Vector3(0.15f, 0.1f, 0.26f), dark);
        return thigh;
    }

    Transform Arm(float x, Material cloth, Material glove, out Transform handPivot)
    {
        var arm = VisualKit.Pivot(torso, "Arm", new Vector3(x, 0.46f, 0f));
        VisualKit.Part(PrimitiveType.Cube, arm, "Sleeve", new Vector3(0f, -0.27f, 0f), new Vector3(0.11f, 0.54f, 0.12f), cloth);
        handPivot = VisualKit.Pivot(arm, "Hand", new Vector3(0f, -0.57f, 0f));
        VisualKit.Part(PrimitiveType.Cube, handPivot, "Glove", Vector3.zero, new Vector3(0.1f, 0.1f, 0.11f), glove);
        return arm;
    }

    // Weapon meshes extend along -Y from the hand, i.e. forward when the arm is raised.
    void BuildWeapons(Material steel, Material dark)
    {
        for (int slot = 1; slot <= 4; slot++)
            held[slot] = VisualKit.Pivot(hand, "Weapon" + slot, Vector3.zero).gameObject;

        knife = WeaponModels.Knife(held[1].transform);
        knife.localRotation = Quaternion.Euler(90f, 0f, 0f);
        WeaponModels.Baton(held[2].transform).localRotation = Quaternion.Euler(90f, 0f, 0f);
        VisualKit.Part(PrimitiveType.Cube, held[3].transform, "TaserBody", new Vector3(0f, -0.12f, 0.02f), new Vector3(0.09f, 0.2f, 0.09f),
            VisualKit.Lit(new Color(0.95f, 0.75f, 0.1f), 0.4f));
        VisualKit.Part(PrimitiveType.Cube, held[4].transform, "Slide", new Vector3(0f, -0.13f, 0.03f), new Vector3(0.06f, 0.2f, 0.08f), dark);
        suppressor = VisualKit.Part(PrimitiveType.Cylinder, held[4].transform, "Suppressor", new Vector3(0f, -0.31f, 0.04f), new Vector3(0.055f, 0.08f, 0.055f), steel).gameObject;

        // Hip holster stays on the right thigh; the pistol shows in it unless drawn.
        VisualKit.Part(PrimitiveType.Cube, legR, "Holster", new Vector3(0.1f, -0.14f, 0f), new Vector3(0.06f, 0.2f, 0.12f), dark);
        holsteredPistol = VisualKit.Part(PrimitiveType.Cube, legR, "HolsteredGrip", new Vector3(0.11f, -0.01f, -0.03f), new Vector3(0.05f, 0.1f, 0.07f), steel).gameObject;
    }

    public void SetWeapon(int slot)
    {
        for (int i = 1; i <= 4; i++)
            if (held[i] != null) held[i].SetActive(i == slot);
        if (holsteredPistol != null) holsteredPistol.SetActive(slot != 4);
    }

    public void SetKnifeInHand(bool inHand) { if (knife != null) knife.gameObject.SetActive(inHand); }

    public void SetSuppressor(bool on) { if (suppressor != null) suppressor.SetActive(on); }

    public void SetPose(RigPosture newPosture, float planarSpeed) { posture = newPosture; speed = planarSpeed; }

    /// <summary>progress 0..1 during a shoulder roll, negative when not rolling.</summary>
    public void SetRoll(float progress, bool backward) { rollProgress = progress; rollSign = backward ? -1f : 1f; }

    public void PlayAttack(float duration, float side) { attackDuration = attackTime = duration; attackSide = side; }

    public void PlayParry(float duration) => parryTime = duration;

    public void Snap() { rollProgress = -1f; attackTime = parryTime = 0f; posture = RigPosture.Stand; speed = 0f; Animate(100f); }

    void LateUpdate() => Animate(Time.deltaTime);

    void Animate(float dt)
    {
        if (body == null) return;
        attackTime = Mathf.Max(0f, attackTime - dt);
        parryTime = Mathf.Max(0f, parryTime - dt);
        walkPhase += dt * speed * 2.6f;
        float k = 1f - Mathf.Exp(-14f * dt);
        float swing = Mathf.Sin(walkPhase) * Mathf.Clamp01(speed / 4f);

        float height = 0.9f, pitch = 0f, lean = speed > 5f ? 18f : 3f, headTilt = 0f;
        float thighL = swing * 40f, thighR = -swing * 40f, kneeL = Mathf.Max(0f, -swing) * 45f, kneeR = Mathf.Max(0f, swing) * 45f;
        bool guard = elbowL != null;
        if (guard && lean < 10f) lean = 2f;
        float armLx = -swing * 35f, armRx = -55f, armLy = 0f, armRy = 0f;
        float bendL = -20f, bendR = -20f, headYaw = 0f, breath = 0f;
        if (guard)
        {
            // Two-handed low ready: both arms angle inward so the fists meet in front of the chest.
            float phase = GetHashCode() % 100;
            breath = Mathf.Sin(Time.time * 1.9f + phase);
            float moving = Mathf.Clamp01(speed / 2f);
            armLx = -22f - swing * 4f + breath * 1.2f;
            armRx = -18f + swing * 4f + breath * 1.2f;
            armLy = 33f;
            armRy = -31f;
            bendL = -66f;
            bendR = -64f;
            // Planted stride: the knees flex under load and the body rises over each step.
            thighL = swing * 30f; thighR = -swing * 30f;
            kneeL = 6f + Mathf.Max(0f, -Mathf.Cos(walkPhase)) * 48f * moving;
            kneeR = 6f + Mathf.Max(0f, Mathf.Cos(walkPhase)) * 48f * moving;
            height = 0.915f + Mathf.Abs(Mathf.Cos(walkPhase)) * 0.028f * moving + breath * 0.004f;
            lean += breath * 0.9f;
            // Head scan: wide glances when standing, smaller sweeps on the move.
            headYaw = Mathf.Sin(Time.time * 0.9f + phase) * (speed < 0.1f ? 50f : 22f);
        }

        switch (posture)
        {
            case RigPosture.Crouch:
                height = 0.55f; lean = 28f; headTilt = -20f;
                thighL = -70f + swing * 30f; thighR = -45f - swing * 30f; kneeL = 100f; kneeR = 95f;
                break;
            case RigPosture.Prone:
                height = 0.2f; pitch = 90f; lean = -6f; headTilt = -70f;
                thighL = swing * 18f; thighR = -swing * 18f; kneeL = kneeR = 6f;
                armLx = -165f + swing * 20f; armRx = -165f - swing * 20f;
                break;
            case RigPosture.Down:
                height = 0.18f; pitch = -90f; lean = 0f; thighL = -8f; thighR = 6f; kneeL = 10f; kneeR = 4f; armLx = -20f; armRx = 12f; armRy = 0f;
                break;
        }

        if (rollProgress >= 0f)
        {
            // Tucked forward (or backward) shoulder roll: a full turn about a slightly tilted axis.
            float tuck = Mathf.Sin(rollProgress * Mathf.PI);
            body.localPosition = new Vector3(0f, Mathf.Lerp(0.8f, 0.42f, tuck), 0f);
            body.localRotation = Quaternion.AngleAxis(360f * rollProgress * rollSign, new Vector3(1f, 0f, -0.25f).normalized);
            torso.localRotation = Quaternion.Euler(50f * tuck, 0f, 0f);
            legL.localRotation = legR.localRotation = Quaternion.Euler(-100f * tuck, 0f, 0f);
            shinL.localRotation = shinR.localRotation = Quaternion.Euler(120f * tuck, 0f, 0f);
            armL.localRotation = armR.localRotation = Quaternion.Euler(-70f * tuck, 0f, 0f);
            return;
        }

        var armRight = Quaternion.Euler(armRx, armRy, 0f);
        if (attackTime > 0f)
        {
            float a = 1f - attackTime / attackDuration;
            armRight = Quaternion.Euler(-90f, Mathf.Lerp(70f, -70f, a) * attackSide, 0f);
        }
        else if (parryTime > 0f) armRight = Quaternion.Euler(-100f, -55f, 0f);

        body.localPosition = Vector3.Lerp(body.localPosition, new Vector3(0f, height, 0f), k);
        body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(pitch, 0f, 0f), k);
        torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(lean, guard ? swing * 6f : 0f, 0f), k);
        head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(headTilt, posture == RigPosture.Stand ? headYaw : 0f, 0f), k);
        if (guard)
        {
            bool down = posture == RigPosture.Down;
            elbowL.localRotation = Quaternion.Slerp(elbowL.localRotation, Quaternion.Euler(down ? -10f : bendL, 0f, 0f), k);
            elbowR.localRotation = Quaternion.Slerp(elbowR.localRotation, Quaternion.Euler(down ? -10f : attackTime > 0f ? -5f : bendR, 0f, 0f), k);
        }
        legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(thighL, 0f, 0f), k);
        legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(thighR, 0f, 0f), k);
        shinL.localRotation = Quaternion.Slerp(shinL.localRotation, Quaternion.Euler(kneeL, 0f, 0f), k);
        shinR.localRotation = Quaternion.Slerp(shinR.localRotation, Quaternion.Euler(kneeR, 0f, 0f), k);
        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(armLx, posture == RigPosture.Down ? 0f : armLy, 0f), k);
        armR.localRotation = attackTime > 0f ? armRight : Quaternion.Slerp(armR.localRotation, armRight, k);
    }
}
