using System.Collections;
using UnityEngine;

/// <summary>
/// First-person camera at the operator's eye height (follows the smoothed capsule through
/// Standing, Crouching, Prone and Rolling) with mouse look. Also owns micro-shake and hit-stop.
/// </summary>
[RequireComponent(typeof(Camera))]
public class TacticalCamera : MonoBehaviour
{
    public static TacticalCamera Instance { get; private set; }

    [SerializeField] PlayerController target;
    [SerializeField] float fov = 72f;
    [SerializeField] float lookSensitivity = 0.11f;

    float shake, pitch, eye;
    bool bodyHidden, lookReady;
    Coroutine hitStop;
    Camera cam;

    public float Yaw { get; private set; }
    public FirstPersonViewmodel Viewmodel { get; private set; }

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

        if (!bodyHidden)
        {
            bodyHidden = true;
            target.Rig.SetFirstPerson(true);
        }

        float dt = Time.unscaledDeltaTime;
        eye = Mathf.Lerp(eye, target.EyeHeight, 1f - Mathf.Exp(-18f * dt));
        float rollDip = target.IsRolling ? 9f : 0f;
        shake = Mathf.MoveTowards(shake, 0f, dt * 0.6f);
        transform.SetPositionAndRotation(
            target.transform.position + Vector3.up * eye + Random.insideUnitSphere * shake * 0.15f,
            Quaternion.Euler(pitch + rollDip, Yaw, 0f));

        Viewmodel.Tick(target, playing);
    }
}
