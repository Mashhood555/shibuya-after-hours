using System.Collections;
using UnityEngine;

/// <summary>Smooth 3/4 follow camera with move/cursor look-ahead, micro-shake and hit-stop.</summary>
[RequireComponent(typeof(Camera))]
public class TacticalCamera : MonoBehaviour
{
    public static TacticalCamera Instance { get; private set; }

    [SerializeField] PlayerController target;
    [SerializeField] Vector3 offset = new Vector3(0f, 11f, -7.5f);
    [SerializeField] float smoothTime = 0.16f;
    [SerializeField] float moveLookAhead = 1.4f;
    [SerializeField] float cursorLookAhead = 2.2f;

    Vector3 focus, velocity;
    float shake;
    Coroutine hitStop;
    Camera cam;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        transform.rotation = Quaternion.LookRotation(-offset.normalized, Vector3.up);
    }

    void Start() => Snap();

    void OnDisable() => RestoreTime();

    public void Snap()
    {
        if (target == null) target = PlayerController.Instance;
        if (target == null) return;
        focus = target.transform.position;
        velocity = Vector3.zero;
        shake = 0f;
        transform.position = focus + offset;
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

    void LateUpdate()
    {
        if (target == null) target = PlayerController.Instance;
        if (target == null) return;

        Vector3 desired = target.transform.position + target.PlanarVelocity.normalized * moveLookAhead;

        // Cursor offset from screen centre, mapped onto the ground plane axes.
        Vector2 p = GameInput.PointerPosition;
        var n = new Vector2(p.x / Mathf.Max(1, cam.pixelWidth), p.y / Mathf.Max(1, cam.pixelHeight)) * 2f - Vector2.one;
        n = Vector2.ClampMagnitude(n, 1f);
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        desired += (right * n.x + fwd * n.y) * cursorLookAhead;

        focus = Vector3.SmoothDamp(focus, desired, ref velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 0.6f);
        transform.position = focus + offset + Random.insideUnitSphere * shake;
    }
}
