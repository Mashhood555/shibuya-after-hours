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

    /// <summary>Capsule limb segment hanging from its joint.</summary>
    static void Segment(Transform joint, string name, float length, float width, float depth, Material mat)
        => VisualKit.Part(PrimitiveType.Capsule, joint, name, new Vector3(0f, -length * 0.5f, 0f),
            new Vector3(width, length * 0.56f, depth), mat);

    /// <summary>A guard of realistic proportions, about 1.8 m tall, with baton and flashlight.</summary>
    void BuildGuard(Material cloth, Material vest, Material dark, Material steel, Material visor)
    {
        var skin = VisualKit.Lit(new Color(0.72f, 0.52f, 0.4f), 0.25f);
        var lens = VisualKit.Lit(new Color(1f, 0.96f, 0.82f), 0.5f, 0f, new Color(2.6f, 2.3f, 1.7f));

        body = VisualKit.Pivot(transform, "Body", new Vector3(0f, 0.92f, 0f));
        hips = VisualKit.Pivot(body, "Hips", Vector3.zero);
        VisualKit.Part(PrimitiveType.Capsule, hips, "Pelvis", new Vector3(0f, -0.01f, 0f), new Vector3(0.2f, 0.16f, 0.2f), cloth)
            .localRotation = Quaternion.Euler(0f, 0f, 90f);
        Box(hips, "Belt", new Vector3(0f, 0.06f, 0f), new Vector3(0.31f, 0.06f, 0.21f), dark);

        torso = VisualKit.Pivot(hips, "Torso", new Vector3(0f, 0.06f, 0f));
        VisualKit.Part(PrimitiveType.Capsule, torso, "Abdomen", new Vector3(0f, 0.12f, 0f), new Vector3(0.28f, 0.16f, 0.19f), cloth);
        VisualKit.Part(PrimitiveType.Capsule, torso, "Chest", new Vector3(0f, 0.34f, 0f), new Vector3(0.36f, 0.22f, 0.23f), cloth);
        Box(torso, "Vest", new Vector3(0f, 0.32f, 0f), new Vector3(0.34f, 0.3f, 0.255f), vest);
        for (int i = -1; i <= 1; i++)
            Box(torso, "Pouch", new Vector3(i * 0.1f, 0.21f, 0.14f), new Vector3(0.075f, 0.09f, 0.04f), dark);
        Box(torso, "Badge", new Vector3(-0.09f, 0.4f, 0.13f), new Vector3(0.05f, 0.035f, 0.01f), steel);
        Box(torso, "Radio", new Vector3(0.12f, 0.43f, 0.12f), new Vector3(0.05f, 0.09f, 0.035f), dark);
        VisualKit.Part(PrimitiveType.Capsule, torso, "Shoulders", new Vector3(0f, 0.47f, 0f), new Vector3(0.13f, 0.23f, 0.15f), cloth)
            .localRotation = Quaternion.Euler(0f, 0f, 90f);
        VisualKit.Part(PrimitiveType.Cylinder, torso, "Neck", new Vector3(0f, 0.57f, 0f), new Vector3(0.1f, 0.05f, 0.1f), skin);

        head = VisualKit.Pivot(torso, "Head", new Vector3(0f, 0.6f, 0f));
        Ball(head, "Skull", new Vector3(0f, 0.11f, 0f), new Vector3(0.2f, 0.245f, 0.22f), skin);
        Box(head, "Jaw", new Vector3(0f, 0.035f, 0.025f), new Vector3(0.13f, 0.07f, 0.14f), skin);
        Ball(head, "Nose", new Vector3(0f, 0.095f, 0.11f), new Vector3(0.033f, 0.05f, 0.04f), skin);
        Box(head, "Visor", new Vector3(0f, 0.138f, 0.092f), new Vector3(0.175f, 0.045f, 0.045f), visor);
        Ball(head, "Cap", new Vector3(0f, 0.185f, -0.005f), new Vector3(0.222f, 0.12f, 0.238f), vest);
        Box(head, "Brim", new Vector3(0f, 0.175f, 0.12f), new Vector3(0.14f, 0.014f, 0.07f), vest);
        for (int s = -1; s <= 1; s += 2)
            Ball(head, "Ear", new Vector3(s * 0.1f, 0.1f, 0f), new Vector3(0.025f, 0.055f, 0.035f), skin);

        legL = GuardLeg(-0.095f, cloth, dark, out shinL);
        legR = GuardLeg(0.095f, cloth, dark, out shinR);
        armL = GuardArm(-0.235f, cloth, vest, dark, out elbowL, out Transform handL);
        armR = GuardArm(0.235f, cloth, vest, dark, out elbowR, out hand);

        // Flashlight in the left hand, baton in the right; both extend from the fist along the forearm's axis.
        VisualKit.Part(PrimitiveType.Cylinder, handL, "Flashlight", new Vector3(0f, -0.06f, 0f), new Vector3(0.05f, 0.09f, 0.05f), dark);
        Ball(handL, "Lens", new Vector3(0f, -0.155f, 0f), new Vector3(0.055f, 0.025f, 0.055f), lens);
        VisualKit.Part(PrimitiveType.Cylinder, hand, "Baton", new Vector3(0f, -0.04f, 0.16f), new Vector3(0.032f, 0.2f, 0.032f), dark)
            .localRotation = Quaternion.Euler(90f, 0f, 0f);
    }

    Transform GuardLeg(float x, Material cloth, Material dark, out Transform shin)
    {
        var thigh = VisualKit.Pivot(hips, "Leg", new Vector3(x, -0.02f, 0f));
        Segment(thigh, "Thigh", 0.44f, 0.15f, 0.16f, cloth);
        shin = VisualKit.Pivot(thigh, "Shin", new Vector3(0f, -0.43f, 0f));
        Segment(shin, "Calf", 0.4f, 0.115f, 0.125f, cloth);
        Box(shin, "KneePad", new Vector3(0f, -0.02f, 0.065f), new Vector3(0.09f, 0.11f, 0.035f), dark);
        VisualKit.Part(PrimitiveType.Cylinder, shin, "Boot Shaft", new Vector3(0f, -0.37f, 0f), new Vector3(0.125f, 0.07f, 0.13f), dark);
        Box(shin, "Boot", new Vector3(0f, -0.43f, 0.04f), new Vector3(0.12f, 0.08f, 0.25f), dark);
        return thigh;
    }

    Transform GuardArm(float x, Material cloth, Material vest, Material dark, out Transform elbow, out Transform grip)
    {
        var shoulder = VisualKit.Pivot(torso, "Arm", new Vector3(x, 0.46f, 0f));
        Ball(shoulder, "Shoulder Pad", Vector3.zero, new Vector3(0.13f, 0.12f, 0.14f), vest);
        Segment(shoulder, "Upper Arm", 0.29f, 0.1f, 0.1f, cloth);
        elbow = VisualKit.Pivot(shoulder, "Elbow", new Vector3(0f, -0.29f, 0f));
        Segment(elbow, "Forearm", 0.26f, 0.082f, 0.082f, cloth);
        grip = VisualKit.Pivot(elbow, "Hand", new Vector3(0f, -0.28f, 0f));
        Ball(grip, "Glove", Vector3.zero, new Vector3(0.075f, 0.095f, 0.08f), dark);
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

        VisualKit.Part(PrimitiveType.Cube, held[1].transform, "Blade", new Vector3(0f, -0.2f, 0f), new Vector3(0.012f, 0.28f, 0.05f), dark);
        VisualKit.Part(PrimitiveType.Cylinder, held[2].transform, "Rod", new Vector3(0f, -0.34f, 0f), new Vector3(0.04f, 0.3f, 0.04f), steel);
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
        float armLx = -swing * 35f, armRx = -55f;
        float bendL = -20f, bendR = -20f, headYaw = 0f;
        if (guard)
        {
            // Flashlight arm held forward and steady; baton arm swings.
            armLx = -28f - swing * 8f;
            armRx = swing * 30f - 6f;
            bendL = -58f;
            bendR = -28f - Mathf.Abs(swing) * 20f;
            // Standing idle: slow glances left and right, offset per guard.
            if (speed < 0.1f) headYaw = Mathf.Sin(Time.time * 0.9f + GetHashCode() % 100) * 50f;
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
                height = 0.18f; pitch = -90f; lean = 0f; thighL = -8f; thighR = 6f; kneeL = 10f; kneeR = 4f; armLx = -20f; armRx = 12f;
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

        var armRight = Quaternion.Euler(armRx, 0f, 0f);
        if (attackTime > 0f)
        {
            float a = 1f - attackTime / attackDuration;
            armRight = Quaternion.Euler(-90f, Mathf.Lerp(70f, -70f, a) * attackSide, 0f);
        }
        else if (parryTime > 0f) armRight = Quaternion.Euler(-100f, -55f, 0f);

        body.localPosition = Vector3.Lerp(body.localPosition, new Vector3(0f, height, 0f), k);
        body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(pitch, 0f, 0f), k);
        torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(lean, 0f, 0f), k);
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
        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(armLx, 0f, 0f), k);
        armR.localRotation = attackTime > 0f ? armRight : Quaternion.Slerp(armR.localRotation, armRight, k);
    }
}
