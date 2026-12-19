using UnityEngine;

public enum RigPosture { Stand, Crouch, Prone, Down }

/// <summary>
/// Primitive-built tactical character posed procedurally from posture, speed, roll and attack timers.
/// Used by the player (skull balaclava, weapon meshes) and by guards (uniform only).
/// </summary>
public class OperatorRig : MonoBehaviour
{
    Transform body, hips, torso, head, legL, legR, shinL, shinR, armL, armR, hand;
    readonly GameObject[] held = new GameObject[5];
    GameObject holsteredPistol, suppressor;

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
            isPlayer ? VisualKit.Lit(Color.white, 0.05f) : VisualKit.Lit(new Color(0.55f, 0.4f, 0.32f), 0.2f));
        skull.GetComponent<MeshFilter>().sharedMesh = VisualKit.FacingSphere();
        if (isPlayer)
        {
            skull.GetComponent<Renderer>().sharedMaterial.SetTexture("_BaseMap", SkullMaskTexture.Build());
            VisualKit.Part(PrimitiveType.Cube, head, "Goggles", new Vector3(0f, 0.025f, 0.125f), new Vector3(0.2f, 0.065f, 0.04f), visor);
            VisualKit.Part(PrimitiveType.Cube, head, "HeadsetBand", new Vector3(0f, 0.147f, 0f), new Vector3(0.17f, 0.022f, 0.045f), dark);
            for (int s = -1; s <= 1; s += 2)
                VisualKit.Part(PrimitiveType.Cylinder, head, "EarCup", new Vector3(s * 0.145f, 0f, 0f), new Vector3(0.1f, 0.025f, 0.1f), dark)
                    .localRotation = Quaternion.Euler(0f, 0f, 90f);
            VisualKit.Part(PrimitiveType.Cube, head, "Mic", new Vector3(-0.11f, -0.07f, 0.11f), new Vector3(0.02f, 0.02f, 0.12f), dark);
        }
        else
        {
            VisualKit.Part(PrimitiveType.Cylinder, head, "Cap", new Vector3(0f, 0.12f, 0f), new Vector3(0.29f, 0.04f, 0.29f), carrier);
        }

        legL = Leg(-0.11f, cloth, dark, out shinL);
        legR = Leg(0.11f, cloth, dark, out shinR);
        armL = Arm(-0.27f, cloth, dark, out _);
        armR = Arm(0.27f, cloth, dark, out hand);

        if (isPlayer) BuildWeapons(steel, dark);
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
        float armLx = -swing * 35f, armRx = -55f;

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
        head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(headTilt, 0f, 0f), k);
        legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(thighL, 0f, 0f), k);
        legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(thighR, 0f, 0f), k);
        shinL.localRotation = Quaternion.Slerp(shinL.localRotation, Quaternion.Euler(kneeL, 0f, 0f), k);
        shinR.localRotation = Quaternion.Slerp(shinR.localRotation, Quaternion.Euler(kneeR, 0f, 0f), k);
        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(armLx, 0f, 0f), k);
        armR.localRotation = attackTime > 0f ? armRight : Quaternion.Slerp(armR.localRotation, armRight, k);
    }
}
