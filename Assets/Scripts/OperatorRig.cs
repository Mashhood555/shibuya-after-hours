using UnityEngine;

public enum RigPosture { Stand, Crouch, Prone, Down }

/// <summary>
/// The player's operator: a matte-charcoal instance of the rigged guard model (with skull mask, cyan/slate trim
/// and tactical gear on its bones), driven by GuardAnimator. Posture, roll tuck and attacks are layered on the
/// bones in LateUpdate, because the guard clips do not cover them.
/// </summary>
public class OperatorRig : MonoBehaviour
{
    static readonly int SpeedId = Animator.StringToHash("Speed");
    const float HipHeight = 0.9f, RunBlendSpeed = 6f;

    Animator animator;
    Transform body, spine, head, legL, legR, shinL, shinR, armL, armR, hand;
    // Smoothed procedural offsets in degrees, added on top of the animated pose.
    float lean, headTilt, thighL, thighR, kneeL, kneeR, armSwingL, armSwingR;
    readonly GameObject[] held = new GameObject[5];
    GameObject holsteredPistol, suppressor;
    Transform knife;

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

    public void Build(GameObject model, RuntimeAnimatorController controller)
    {
        // body pivots at hip height so prone and roll rotate around the centre of mass.
        body = VisualKit.Pivot(transform, "Body", new Vector3(0f, HipHeight, 0f));
        if (model == null || controller == null)
        {
            Debug.LogError("OperatorRig: assign the operator model and animator on PlayerController.", this);
            return;
        }

        var instance = Instantiate(model, body);
        instance.name = "Operator Model";
        instance.transform.SetLocalPositionAndRotation(new Vector3(0f, -HipHeight, 0f), Quaternion.identity);
        Recolor(instance);

        animator = instance.GetComponent<Animator>();
        if (animator == null) animator = instance.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        // The bone offsets are additive, so the clips must rewrite the pose every frame.
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        legL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        legR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        shinL = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        shinR = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);

        // The FBX does not spawn in a usable pose, so stand it in the idle clip before mounting gear on the bones.
        animator.Update(0f);
        var dark = VisualKit.Lit(new Color(0.05f, 0.05f, 0.06f), 0.45f);
        var steel = VisualKit.Lit(new Color(0.55f, 0.57f, 0.6f), 0.7f, 0.9f);
        BuildGear(dark);
        BuildWeapons(steel, dark);
    }

    static void Recolor(GameObject instance)
    {
        foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            r.updateWhenOffscreen = true; // the tumble leaves the bind-pose bounds
            var materials = r.materials; // per-instance copies, so guards keep their own look
            foreach (var m in materials)
            {
                // Flat obsidian cloth: the guard's colour map reads brown under the warm track lights. The normal map stays.
                m.SetTexture("_BaseMap", null);
                m.SetColor("_BaseColor", new Color(0.075f, 0.08f, 0.095f));
                m.SetFloat("_Smoothness", 0.12f);
                m.SetFloat("_Metallic", 0f);
                m.SetColor("_EmissionColor", Color.black);
                m.DisableKeyword("_EMISSION");
            }
            r.materials = materials;
        }
    }

    // A rig-aligned, world-scale mount on a bone (bones carry the FBX import scale).
    Transform Mount(Transform bone, string name, Vector3 offset)
    {
        var mount = new GameObject(name).transform;
        mount.SetPositionAndRotation(bone.position + transform.TransformDirection(offset), transform.rotation);
        Vector3 s = bone.lossyScale;
        mount.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        mount.SetParent(bone, true);
        return mount;
    }

    static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material mat) =>
        VisualKit.Part(PrimitiveType.Cube, parent, name, position, size, mat);

    void BuildGear(Material dark)
    {
        var slate = VisualKit.Lit(new Color(0.11f, 0.14f, 0.17f), 0.12f);
        var cyan = VisualKit.Lit(new Color(0.1f, 0.75f, 0.85f), 0.5f, 0f, new Color(0.05f, 0.7f, 0.85f));
        var visor = VisualKit.Lit(new Color(0.02f, 0.04f, 0.06f), 0.92f, 0.5f);

        var face = Mount(head, "HeadGear", new Vector3(0f, 0.09f, 0.025f));
        var skull = VisualKit.Part(PrimitiveType.Sphere, face, "Balaclava", Vector3.zero, new Vector3(0.235f, 0.285f, 0.29f),
            VisualKit.Lit(Color.white, 0.05f));
        skull.GetComponent<MeshFilter>().sharedMesh = VisualKit.FacingSphere();
        skull.GetComponent<Renderer>().sharedMaterial.SetTexture("_BaseMap", SkullMaskTexture.Build());
        Box(face, "Goggles", new Vector3(0f, 0.025f, 0.137f), new Vector3(0.17f, 0.055f, 0.035f), visor);
        Box(face, "VisorAccent", new Vector3(0f, 0.058f, 0.144f), new Vector3(0.165f, 0.01f, 0.025f),
            VisualKit.Lit(new Color(0.9f, 0.9f, 0.86f), 0.4f, 0f, new Color(0.12f, 0.12f, 0.11f)));
        Box(face, "HeadsetBand", new Vector3(0f, 0.135f, 0f), new Vector3(0.15f, 0.018f, 0.04f), dark);
        for (int s = -1; s <= 1; s += 2)
            VisualKit.Part(PrimitiveType.Cylinder, face, "EarCup", new Vector3(s * 0.112f, 0f, 0f), new Vector3(0.065f, 0.018f, 0.065f), dark)
                .localRotation = Quaternion.Euler(0f, 0f, 90f);
        Box(face, "Mic", new Vector3(-0.095f, -0.065f, 0.095f), new Vector3(0.015f, 0.015f, 0.09f), dark);

        var chest = Mount(spine, "ChestGear", new Vector3(0f, 0.24f, -0.005f));
        Box(chest, "PlateCarrier", Vector3.zero, new Vector3(0.31f, 0.3f, 0.31f), slate);
        for (int i = -1; i <= 1; i++)
            Box(chest, "Pouch", new Vector3(i * 0.095f, -0.1f, 0.17f), new Vector3(0.075f, 0.1f, 0.045f), dark);
        for (int z = -1; z <= 1; z += 2) // front and back, the back is what the roll camera sees
            Box(chest, "CarrierTrim", new Vector3(0f, 0.1f, z * 0.157f), new Vector3(0.22f, 0.016f, 0.006f), cyan);

        foreach (var shin in new[] { shinL, shinR })
        {
            var knee = Mount(shin, "KneeGear", new Vector3(0f, 0.035f, 0.065f));
            Box(knee, "KneePad", Vector3.zero, new Vector3(0.11f, 0.11f, 0.045f), slate);
            Box(knee, "KneeTrim", new Vector3(0f, 0.03f, 0.025f), new Vector3(0.085f, 0.01f, 0.006f), cyan);
        }

        ArmBand(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, cyan);
        ArmBand(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, cyan);
    }

    // Aligned to the forearm itself, so it sits right whatever pose the model spawns in.
    void ArmBand(HumanBodyBones elbow, HumanBodyBones wrist, Material mat)
    {
        Transform arm = animator.GetBoneTransform(elbow);
        Vector3 along = animator.GetBoneTransform(wrist).position - arm.position;
        var mount = Mount(arm, "ArmGear", Vector3.zero);
        mount.SetPositionAndRotation(arm.position + along * 0.55f, Quaternion.FromToRotation(Vector3.up, along.normalized));
        VisualKit.Part(PrimitiveType.Cylinder, mount, "ArmBand", Vector3.zero, new Vector3(0.085f, 0.012f, 0.085f), mat);
    }

    // Weapon meshes extend along +Z from the grip.
    void BuildWeapons(Material steel, Material dark)
    {
        Vector3 s = hand.lossyScale;
        for (int slot = 1; slot <= 4; slot++)
        {
            var grip = VisualKit.Pivot(hand, "Weapon" + slot, new Vector3(0f, 0.08f / s.y, 0.02f / s.z));
            grip.localRotation = Quaternion.Euler(0f, -90f, 0f);
            grip.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            held[slot] = grip.gameObject;
        }

        knife = WeaponModels.Knife(held[1].transform);
        WeaponModels.Baton(held[2].transform);
        WeaponModels.Sword(held[3].transform);
        Transform pistol = WeaponModels.Pistol(held[4].transform);
        Vector3 can = new Vector3(0f, 0.04f, 0.31f);
        if (pistol != null) can = pistol.Find("Muzzle").localPosition + Vector3.forward * 0.08f;
        else Box(held[4].transform, "Slide", new Vector3(0f, 0.03f, 0.13f), new Vector3(0.06f, 0.08f, 0.2f), dark);
        var silencer = VisualKit.Part(PrimitiveType.Cylinder, held[4].transform, "Suppressor", can, new Vector3(0.042f, 0.08f, 0.042f), dark);
        silencer.localRotation = Quaternion.Euler(90f, 0f, 0f);
        suppressor = silencer.gameObject;

        // Hip holster stays on the right thigh; the pistol shows in it unless drawn.
        var thigh = Mount(legR, "HolsterMount", Vector3.zero);
        Box(thigh, "Holster", new Vector3(0.095f, -0.14f, 0f), new Vector3(0.06f, 0.2f, 0.12f), dark);
        Transform holstered = WeaponModels.Pistol(thigh);
        if (holstered != null)
        {
            holstered.localPosition = new Vector3(0.13f, -0.02f, 0f);
            holstered.localRotation = Quaternion.Euler(90f, 0f, 0f);
            holsteredPistol = holstered.gameObject;
        }
        else holsteredPistol = Box(thigh, "HolsteredGrip", new Vector3(0.105f, -0.01f, -0.03f), new Vector3(0.05f, 0.1f, 0.07f), steel).gameObject;
    }

    public void SetWeapon(int slot)
    {
        for (int i = 1; i <= 4; i++)
            if (held[i] != null) held[i].SetActive(i == slot);
        if (holsteredPistol != null) holsteredPistol.SetActive(slot != 4);
    }

    public void SetKnifeInHand(bool inHand) { if (knife != null) knife.gameObject.SetActive(inHand); }

    public void SetSuppressor(bool on) { if (suppressor != null) suppressor.SetActive(on); }

    public void SetPose(RigPosture newPosture, float planarSpeed)
    {
        posture = newPosture;
        speed = planarSpeed;
        if (animator == null) return;
        // Set from Update so the Animator sees it this frame. A roll plays Run under the tuck.
        if (rollProgress >= 0f) animator.SetFloat(SpeedId, RunBlendSpeed);
        else animator.SetFloat(SpeedId, posture == RigPosture.Prone ? 0f : planarSpeed, 0.1f, Time.deltaTime);
    }

    /// <summary>progress 0..1 during a shoulder roll, negative when not rolling.</summary>
    public void SetRoll(float progress, bool backward) { rollProgress = progress; rollSign = backward ? -1f : 1f; }

    public void PlayAttack(float duration, float side) { attackDuration = attackTime = duration; attackSide = side; }

    public void PlayParry(float duration) => parryTime = duration;

    public void Snap()
    {
        rollProgress = -1f;
        attackTime = parryTime = 0f;
        posture = RigPosture.Stand;
        speed = 0f;
        lean = headTilt = thighL = thighR = kneeL = kneeR = armSwingL = armSwingR = 0f;
        if (body != null) body.SetLocalPositionAndRotation(new Vector3(0f, HipHeight, 0f), Quaternion.identity);
    }

    // Runs after the Animator has written this frame's pose.
    void LateUpdate()
    {
        if (animator == null) return;
        float dt = Time.deltaTime;
        attackTime = Mathf.Max(0f, attackTime - dt);
        parryTime = Mathf.Max(0f, parryTime - dt);
        if (rollProgress >= 0f) Tumble();
        else Settle(dt);
        ApplyBones();
    }

    // Tucked forward (or backward) shoulder roll: a full turn about a slightly tilted axis.
    void Tumble()
    {
        float tuck = Mathf.Sin(rollProgress * Mathf.PI);
        body.localPosition = new Vector3(0f, Mathf.Lerp(0.8f, 0.42f, tuck), 0f);
        body.localRotation = Quaternion.AngleAxis(360f * rollProgress * rollSign, new Vector3(1f, 0f, -0.25f).normalized);
        lean = 55f * tuck;
        headTilt = 35f * tuck;
        thighL = thighR = -85f * tuck;
        kneeL = kneeR = 105f * tuck;
        armSwingL = armSwingR = -60f * tuck;
    }

    void Settle(float dt)
    {
        walkPhase += dt * speed * 2.6f;
        float swing = Mathf.Sin(walkPhase) * Mathf.Clamp01(speed / 4f);
        // Upright locomotion comes from the clips; only the other postures need offsets.
        float height = HipHeight, pitch = 0f, toLean = speed > 5f ? 8f : 0f, toHead = 0f;
        float toThighL = 0f, toThighR = 0f, toKneeL = 0f, toKneeR = 0f, toArmL = 0f, toArmR = 0f;

        switch (posture)
        {
            case RigPosture.Crouch:
                height = 0.55f; toLean = 28f; toHead = -20f;
                toThighL = -70f; toThighR = -45f; toKneeL = 100f; toKneeR = 95f;
                break;
            case RigPosture.Prone:
                height = 0.2f; pitch = 90f; toLean = -6f; toHead = -55f;
                toThighL = swing * 18f; toThighR = -swing * 18f; toKneeL = toKneeR = 6f;
                toArmL = -160f + swing * 20f; toArmR = -160f - swing * 20f;
                break;
            case RigPosture.Down:
                height = 0.18f; pitch = -90f;
                break;
        }

        float k = 1f - Mathf.Exp(-14f * dt);
        body.localPosition = Vector3.Lerp(body.localPosition, new Vector3(0f, height, 0f), k);
        body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(pitch, 0f, 0f), k);
        lean = Mathf.Lerp(lean, toLean, k);
        headTilt = Mathf.Lerp(headTilt, toHead, k);
        thighL = Mathf.Lerp(thighL, toThighL, k);
        thighR = Mathf.Lerp(thighR, toThighR, k);
        kneeL = Mathf.Lerp(kneeL, toKneeL, k);
        kneeR = Mathf.Lerp(kneeR, toKneeR, k);
        armSwingL = Mathf.Lerp(armSwingL, toArmL, k);
        armSwingR = Mathf.Lerp(armSwingR, toArmR, k);
    }

    void ApplyBones()
    {
        // Parents first, so children inherit them.
        Bend(spine, lean);
        Bend(head, headTilt);
        Bend(legL, thighL);
        Bend(legR, thighR);
        Bend(shinL, kneeL);
        Bend(shinR, kneeR);
        Bend(armL, armSwingL);

        float raise = armSwingR, sweep = 0f;
        if (attackTime > 0f)
        {
            float a = 1f - attackTime / attackDuration;
            if (attackSide == 0f) raise = Mathf.Lerp(-160f, -20f, a); // overhead cleave
            else { raise = -75f; sweep = Mathf.Lerp(70f, -70f, a) * attackSide; }
        }
        else if (parryTime > 0f) { raise = -90f; sweep = -55f; }
        Bend(armR, raise);
        if (sweep != 0f) armR.rotation = Quaternion.AngleAxis(sweep, body.up) * armR.rotation;
    }

    // Positive degrees pitch the bone about the operator's right axis (tumbling with the body).
    void Bend(Transform bone, float degrees) => bone.rotation = Quaternion.AngleAxis(degrees, body.right) * bone.rotation;
}
