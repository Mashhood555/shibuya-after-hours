using System.Collections;
using UnityEngine;

/// <summary>
/// First-person camera at the operator's eye height (follows the smoothed capsule through
/// Standing, Crouching, Prone and Rolling) with mouse look. Only while rolling it pulls out behind
/// the operator, so the floor roll can be seen. Also owns micro-shake, landing dip and hit-stop.
/// </summary>
[RequireComponent(typeof(Camera))]
public class TacticalCamera : MonoBehaviour
{
    public static TacticalCamera Instance { get; private set; }

    [SerializeField] PlayerController target;
    [SerializeField] float fov = 72f;
    [SerializeField] float lookSensitivity = 0.11f;

    [Header("Roll camera")]
    [SerializeField] float rollDistance = 2.4f;
    [SerializeField] float rollHeight = 1.35f;

    const float PullOutTime = 0.12f, ReturnTime = 0.18f, ClipRadius = 0.2f;
    const float HideBodyBelow = 0.3f; // blend weight at which the head goes back to shadows-only

    float shake, pitch, eye, bobPhase, bobWeight, fovKick, pullOut, dip, dipSpeed;
    bool lookReady;
    bool? bodyHidden;
    Coroutine hitStop;
    Camera cam;

    public float Yaw { get; private set; }
    public FirstPersonViewmodel Viewmodel { get; private set; }
    /// <summary>0 in first person, 1 fully pulled out for a roll.</summary>
    public float ThirdPersonWeight => Mathf.SmoothStep(0f, 1f, pullOut);
    /// <summary>Where the operator is aiming: from the eyes, even while the camera is pulled out.</summary>
    public Ray AimRay => new Ray(target.transform.position + Vector3.up * eye, Quaternion.Euler(pitch, Yaw, 0f) * Vector3.forward);

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.03f;
        Viewmodel = new GameObject("FP Viewmodel").AddComponent<FirstPersonViewmodel>();
        Viewmodel.transform.SetParent(transform, false);
    }

    void Start() => Snap();

    void OnDisable()
    {
        RestoreTime();
        SetCursorLocked(false);
    }

    /// <summary>Jump straight to the operator's eyes, looking where they face.</summary>
    public void Snap()
    {
        if (target == null) target = PlayerController.Instance;
        if (target == null) return;
        shake = 0f;
        eye = target.EyeHeight;
        bobWeight = fovKick = pullOut = dip = dipSpeed = 0f;
        LookAlong(target.transform.eulerAngles.y);
        transform.SetPositionAndRotation(target.transform.position + Vector3.up * eye, Quaternion.Euler(0f, Yaw, 0f));
    }

    /// <summary>Level the view and turn to a heading (used on spawn and elevator exit).</summary>
    public void LookAlong(float yaw)
    {
        Yaw = yaw;
        pitch = 0f;
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    /// <summary>Soft knee-bend on touchdown, strength 0..1.</summary>
    public void LandDip(float strength) => dipSpeed = -1.6f * strength;

    /// <summary>Briefly freezes game time to sell an impact.</summary>
    public void HitStop(float seconds)
    {
        RestoreTime();
        hitStop = StartCoroutine(HitStopRoutine(seconds));
    }

    public void RestoreTime()
    {
        if (hitStop != null) StopCoroutine(hitStop);
        hitStop = null;
        Time.timeScale = 1f;
    }

    IEnumerator HitStopRoutine(float seconds)
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(seconds);
        Time.timeScale = 1f;
        hitStop = null;
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void LateUpdate()
    {
        if (target == null) target = PlayerController.Instance;
        if (target == null) return;

        // Locked during play; the end screen frees the cursor so Retry can be clicked.
        bool playing = !HeistGameManager.IsOver;
        SetCursorLocked(playing);
        if (playing && lookReady) // skips the first delta after locking: it includes the recentre jump
        {
            Vector2 delta = GameInput.LookDelta * lookSensitivity;
            Yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -75f, 75f);
        }
        lookReady = playing && Cursor.lockState == CursorLockMode.Locked;

        float dt = Time.unscaledDeltaTime;
        eye = Mathf.Lerp(eye, target.EyeHeight, 1f - Mathf.Exp(-(target.IsRolling ? 22f : 11f) * dt));
        shake = Mathf.MoveTowards(shake, 0f, dt * 0.6f);

        // Head bob: each gait has its own cadence and weight.
        float speed = target.PlanarVelocity.magnitude;
        float cadence = 0f, lift = 0f, sway = 0f, fovAdd = 0f;
        switch (target.State)
        {
            case PlayerState.Standing: cadence = 9f; lift = 0.028f; sway = 0.014f; break;
            case PlayerState.Sprinting: cadence = 13f; lift = 0.06f; sway = 0.032f; fovAdd = 11f; break;
            case PlayerState.Crouching: cadence = 7f; lift = 0.022f; sway = 0.022f; fovAdd = -3f; break;
            case PlayerState.CrouchSprinting: cadence = 15f; lift = 0.045f; sway = 0.028f; fovAdd = 6f; break;
            case PlayerState.Prone: cadence = 4.5f; lift = 0.012f; sway = 0.045f; fovAdd = -6f; break;
        }
        bool moving = speed > 0.3f && !target.IsRolling && !target.IsAirborne;
        if (!moving) fovAdd = Mathf.Min(fovAdd, 0f); // widening only while actually running
        bobWeight = Mathf.MoveTowards(bobWeight, moving ? 1f : 0f, dt * 6f);
        if (moving) bobPhase += cadence * Time.deltaTime;
        Vector3 bob = Quaternion.Euler(0f, Yaw, 0f)
            * new Vector3(Mathf.Sin(bobPhase) * sway, Mathf.Abs(Mathf.Cos(bobPhase)) * lift, 0f) * bobWeight;
        float bank = Mathf.Sin(bobPhase) * sway * 30f * bobWeight;

        float progress = target.RollProgress;
        if (progress >= 0f) fovAdd = Mathf.Sin(progress * Mathf.PI) * 14f;
        fovKick = Mathf.Lerp(fovKick, fovAdd, 1f - Mathf.Exp(-12f * dt));
        cam.fieldOfView = fov + fovKick;

        // Landing dip: a damped spring pushed down by LandDip.
        float step = Mathf.Min(Time.deltaTime, 0.033f);
        dipSpeed += (-170f * dip - 19f * dipSpeed) * step;
        dip += dipSpeed * step;

        pullOut = Mathf.MoveTowards(pullOut, target.IsRolling ? 1f : 0f, dt / (target.IsRolling ? PullOutTime : ReturnTime));
        float third = ThirdPersonWeight;
        bool hide = third < HideBodyBelow;
        if (bodyHidden != hide)
        {
            bodyHidden = hide;
            target.Rig.SetFirstPerson(hide);
        }

        Vector3 feet = target.transform.position;
        Vector3 position = feet + Vector3.up * (eye + dip) + bob;
        Quaternion rotation = Quaternion.Euler(pitch, Yaw, 0f) * Quaternion.Euler(0f, 0f, bank);
        if (third > 0f)
        {
            Vector3 behind = BehindPosition(feet);
            Quaternion lookAtBody = Quaternion.LookRotation(feet + Vector3.up * 0.6f - behind);
            position = Vector3.Lerp(position, behind, third);
            rotation = Quaternion.Slerp(rotation, lookAtBody, third);
        }
        transform.SetPositionAndRotation(position + Random.insideUnitSphere * shake * 0.15f, rotation);

        Viewmodel.Tick(target, playing && hide);
    }

    /// <summary>The roll viewpoint, pulled in short of any wall or ceiling between it and the operator.</summary>
    Vector3 BehindPosition(Vector3 feet)
    {
        // Cast from just above the tucked body, which is inside the capsule and so never inside level geometry.
        Vector3 pivot = feet + Vector3.up * Mathf.Min(0.7f, target.Height - ClipRadius);
        Vector3 wanted = feet + Vector3.up * rollHeight - Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward * rollDistance;
        Vector3 offset = wanted - pivot;
        float length = offset.magnitude;
        Vector3 direction = offset / length;
        return pivot + direction * WorldQuery.SphereDistance(pivot, ClipRadius, direction, length, target.transform);
    }
}
