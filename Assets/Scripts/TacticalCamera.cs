using System.Collections;
using UnityEngine;

/// <summary>
/// Dual-view camera. Tab blends between the elevated 3/4 tactical follow (move/cursor look-ahead)
/// and a first-person view at the operator's eye height with mouse look.
/// Also owns micro-shake and hit-stop.
/// </summary>
[RequireComponent(typeof(Camera))]
public class TacticalCamera : MonoBehaviour
{
    public static TacticalCamera Instance { get; private set; }
    public static bool IsFirstPerson => Instance != null && Instance.firstPerson;

    [SerializeField] PlayerController target;
    [Header("3/4 tactical")]
    [SerializeField] Vector3 offset = new Vector3(0f, 11f, -7.5f);
    [SerializeField] float smoothTime = 0.16f;
    [SerializeField] float moveLookAhead = 1.4f;
    [SerializeField] float cursorLookAhead = 2.2f;
    [SerializeField] float tacticalFov = 50f;
    [Header("First person")]
    [SerializeField] float firstPersonFov = 72f;
    [SerializeField] float lookSensitivity = 0.11f;
    [SerializeField] float blendTime = 0.3f;
    [Tooltip("Ceiling detail that would block the overhead view; shown only when the camera is below it.")]
    [SerializeField] GameObject ceiling;
    [SerializeField] float ceilingHeight = 4f;

    Vector3 focus, velocity;
    float shake, blend, pitch, eye;
    bool firstPerson, cursorLocked, bodyHidden;
    Coroutine hitStop;
    Camera cam;

    public float Yaw { get; private set; }
    public FirstPersonViewmodel Viewmodel { get; private set; }

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        transform.rotation = TacticalRotation;
        Viewmodel = new GameObject("FP Viewmodel").AddComponent<FirstPersonViewmodel>();
        Viewmodel.transform.SetParent(transform, false);
    }

    void Start() => Snap();

    void OnDisable()
    {
        RestoreTime();
        SetCursorLocked(false);
        GameInput.CrosshairOverride = null;
    }

    Quaternion TacticalRotation => Quaternion.LookRotation(-offset.normalized, Vector3.up);

    public void Snap()
    {
        if (target == null) target = PlayerController.Instance;
        if (target == null) return;
        focus = target.transform.position;
        velocity = Vector3.zero;
        shake = 0f;
        blend = firstPerson ? 1f : 0f;
        Yaw = target.transform.eulerAngles.y;
        pitch = 0f;
        eye = target.EyeHeight;
        if (!firstPerson) transform.SetPositionAndRotation(focus + offset, TacticalRotation);
    }

    public void ToggleView() => SetFirstPerson(!firstPerson);

    public void SetFirstPerson(bool on)
    {
        if (on == firstPerson || target == null) return;
        firstPerson = on;
        if (on)
        {
            Yaw = target.transform.eulerAngles.y;
            pitch = 0f;
            eye = target.EyeHeight;
        }
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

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

    void SetCursorLocked(bool locked)
    {
        if (locked == cursorLocked) return;
        cursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void LateUpdate()
    {
        if (target == null) target = PlayerController.Instance;
        if (target == null) return;

        if (GameInput.ViewTogglePressed && !HeistGameManager.IsOver) ToggleView();

        // The end screen always frees the cursor so Retry can be clicked.
        bool wantLock = firstPerson && !HeistGameManager.IsOver;
        bool wasLocked = cursorLocked;
        SetCursorLocked(wantLock);
        if (wantLock && wasLocked) // skip the first delta after locking: it includes the recentre jump
        {
            Vector2 delta = GameInput.LookDelta * lookSensitivity;
            Yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -75f, 75f);
        }
        GameInput.CrosshairOverride = firstPerson ? (Vector2?)cam.pixelRect.center : null;

        float dt = Time.unscaledDeltaTime;
        blend = Mathf.MoveTowards(blend, firstPerson ? 1f : 0f, dt / Mathf.Max(0.01f, blendTime));
        float t = Mathf.SmoothStep(0f, 1f, blend);

        // 3/4 follow with look-ahead (cursor look-ahead only while the cursor is free).
        Quaternion tacticalRotation = TacticalRotation;
        Vector3 desired = target.transform.position + target.PlanarVelocity.normalized * moveLookAhead;
        if (!firstPerson)
        {
            Vector2 p = GameInput.PointerPosition;
            var n = new Vector2(p.x / Mathf.Max(1, cam.pixelWidth), p.y / Mathf.Max(1, cam.pixelHeight)) * 2f - Vector2.one;
            n = Vector2.ClampMagnitude(n, 1f);
            Vector3 fwd = Vector3.ProjectOnPlane(tacticalRotation * Vector3.forward, Vector3.up).normalized;
            desired += (tacticalRotation * Vector3.right * n.x + fwd * n.y) * cursorLookAhead;
        }
        focus = Vector3.SmoothDamp(focus, desired, ref velocity, smoothTime, Mathf.Infinity, dt);

        // Eye height follows stance; a roll dips the view forward.
        eye = Mathf.Lerp(eye, target.EyeHeight, 1f - Mathf.Exp(-18f * dt));
        float rollDip = target.IsRolling ? 9f : 0f;
        Vector3 eyePosition = target.transform.position + Vector3.up * eye;
        Quaternion eyeRotation = Quaternion.Euler(pitch + rollDip, Yaw, 0f);

        shake = Mathf.MoveTowards(shake, 0f, dt * 0.6f);
        transform.SetPositionAndRotation(
            Vector3.Lerp(focus + offset, eyePosition, t) + Random.insideUnitSphere * shake * Mathf.Lerp(1f, 0.15f, t),
            Quaternion.Slerp(tacticalRotation, eyeRotation, t));
        cam.fieldOfView = Mathf.Lerp(tacticalFov, firstPersonFov, t);
        cam.nearClipPlane = blend > 0.8f ? 0.03f : 0.3f;

        // Hide the body once the camera is nearly inside it.
        bool hide = t > 0.75f;
        if (hide != bodyHidden)
        {
            bodyHidden = hide;
            target.Rig.SetFirstPerson(hide);
        }
        Viewmodel.Tick(target, hide && !HeistGameManager.IsOver);

        if (ceiling != null) ceiling.SetActive(transform.position.y < ceilingHeight);
    }
}
