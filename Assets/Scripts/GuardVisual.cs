using UnityEngine;

/// <summary>
/// The rigged Mixamo guard: drives GuardAnimator (Speed, Hit, KnockOut) and layers on what the clips
/// do not cover, a baton wind-up and strike on the right arm and the fall to the floor when knocked out.
/// Lives on the GuardModel child, so the guard's collider and AI root are never moved by animation.
/// </summary>
[RequireComponent(typeof(Animator))]
public class GuardVisual : MonoBehaviour
{
    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int HitId = Animator.StringToHash("Hit");
    static readonly int KnockOutId = Animator.StringToHash("KnockOut");

    const float FallTime = 0.55f;
    static readonly Vector3 DownPosition = new Vector3(0f, 0.16f, 0.9f); // centres the body on the guard root

    Animator animator;
    Transform upperArm, forearm;
    Transform baton, torch; // dropped out of sight when the guard goes down
    float windup, windupLength, strike, strikeLength, fall;
    bool down;

    void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        forearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        var right = animator.GetBoneTransform(HumanBodyBones.RightHand);
        var left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (right != null) Equip(baton = WeaponModels.Baton(right), Quaternion.Euler(0f, -90f, 0f));
        if (left != null) Equip(torch = Torch(left), Quaternion.Euler(0f, -90f, 0f));
    }

    // Hand bones carry the FBX import scale, so undo it to keep props at world size.
    static void Equip(Transform prop, Quaternion grip)
    {
        Vector3 s = prop.parent.lossyScale;
        prop.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        prop.localPosition = new Vector3(0f, 0.08f / s.y, 0.02f / s.z);
        prop.localRotation = grip;
    }

    static Transform Torch(Transform hand)
    {
        Transform root = VisualKit.Pivot(hand, "Flashlight", Vector3.zero);
        var body = VisualKit.Lit(new Color(0.05f, 0.05f, 0.06f), 0.45f, 0.6f);
        var lens = VisualKit.Lit(new Color(1f, 0.96f, 0.82f), 0.5f, 0f, new Color(2.6f, 2.3f, 1.7f));
        VisualKit.Part(PrimitiveType.Cylinder, root, "Body", new Vector3(0f, 0f, 0.05f), new Vector3(0.045f, 0.09f, 0.045f), body)
            .localRotation = Quaternion.Euler(90f, 0f, 0f);
        VisualKit.Part(PrimitiveType.Sphere, root, "Lens", new Vector3(0f, 0f, 0.14f), new Vector3(0.05f, 0.05f, 0.02f), lens);
        return root;
    }

    public void SetSpeed(float planarSpeed)
    {
        // Damped so path corners do not flicker between idle and walk.
        animator.SetFloat(SpeedId, planarSpeed, 0.12f, Time.deltaTime);
    }

    public void PlayHit()
    {
        windup = strike = 0f;
        animator.SetTrigger(HitId);
    }

    public void KnockOut()
    {
        if (down) return;
        down = true;
        ShowProps(false);
        windup = strike = 0f;
        animator.ResetTrigger(HitId);
        animator.SetTrigger(KnockOutId);
    }

    void ShowProps(bool on)
    {
        if (baton != null) baton.gameObject.SetActive(on);
        if (torch != null) torch.gameObject.SetActive(on);
    }

    public void WindUp(float seconds) => windup = windupLength = seconds;

    public void Strike(float seconds)
    {
        windup = 0f;
        strike = strikeLength = seconds;
    }

    // Runs after the Animator has written this frame's pose.
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (down)
        {
            fall = Mathf.MoveTowards(fall, 1f, dt / FallTime);
            float t = fall * fall; // accelerates like a drop
            transform.localRotation = Quaternion.Euler(-90f * t, 0f, 0f);
            transform.localPosition = DownPosition * t;
            return;
        }

        float raise = 0f;
        if (windup > 0f)
        {
            windup -= dt;
            raise = Mathf.Clamp01(1f - windup / windupLength) * -120f;
        }
        else if (strike > 0f)
        {
            strike -= dt;
            raise = Mathf.Lerp(20f, -120f, Mathf.Clamp01(strike / strikeLength));
        }
        if (raise == 0f || upperArm == null) return;
        upperArm.rotation = Quaternion.AngleAxis(raise, transform.right) * upperArm.rotation;
        if (forearm != null) forearm.rotation = Quaternion.AngleAxis(raise * 0.3f, transform.right) * forearm.rotation;
    }

    public void ResetPose()
    {
        down = false;
        ShowProps(true);
        fall = windup = strike = 0f;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        animator.Rebind();
        animator.Update(0f);
    }
}
