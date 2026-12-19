using UnityEngine;

/// <summary>
/// Sweeping camera with raycast line of sight. Place it at mount height facing the sweep centre.
/// A pistol shot destroys it; the breaker box disables it temporarily.
/// </summary>
public class SecurityCamera : MonoBehaviour, IShootable, IResettable
{
    [SerializeField] float sweepAngle = 45f;
    [SerializeField] float sweepSpeed = 0.55f;
    [SerializeField] float range = 9f;
    [SerializeField] float viewAngle = 55f;
    [SerializeField] float detectTime = 0.8f;
    [SerializeField] float floorHeight = 0f;
    [SerializeField] float phase;

    VisionCone cone;
    Transform head;
    Renderer lamp;
    Quaternion baseRotation;
    AudioSource hum;
    float clock, suspicion, disabledUntil, alarmReadyAt;

    public bool IsDestroyed { get; private set; }
    public bool IsOnline => !IsDestroyed && Time.time >= disabledUntil;

    void Awake()
    {
        baseRotation = transform.rotation;
        hum = GetComponent<AudioSource>();
        head = VisualKit.Pivot(transform, "Camera Head", Vector3.zero);
        var shell = VisualKit.Lit(new Color(0.6f, 0.62f, 0.66f), 0.65f, 0.85f);
        VisualKit.Part(PrimitiveType.Cube, head, "Housing", Vector3.zero, new Vector3(0.28f, 0.22f, 0.45f), shell);
        lamp = VisualKit.Part(PrimitiveType.Sphere, head, "Lamp", new Vector3(0f, 0f, 0.25f), Vector3.one * 0.12f,
            VisualKit.Glow(Color.green)).GetComponent<Renderer>();

        var hitbox = head.gameObject.AddComponent<BoxCollider>();
        hitbox.size = new Vector3(0.45f, 0.4f, 0.6f);

        cone = VisionCone.Create(name + " Vision");
        Registry.Add(this);
    }

    void OnDestroy()
    {
        Registry.Remove(this);
        if (cone != null) Destroy(cone.gameObject);
    }

    void Update()
    {
        if (hum != null) hum.mute = !IsOnline; // the hum doubles as a power cue
        if (!IsOnline)
        {
            suspicion = 0f;
            cone.SetVisible(false);
            lamp.sharedMaterial.color = new Color(0.15f, 0.15f, 0.15f);
            return;
        }

        if (!HeistGameManager.IsOver) clock += Time.deltaTime;
        float yaw = Mathf.Sin(clock * sweepSpeed + phase) * sweepAngle;
        head.rotation = Quaternion.Euler(0f, yaw, 0f) * baseRotation;

        Vector3 flatForward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        bool seen = !HeistGameManager.IsOver && SeesPlayer(flatForward);
        suspicion = Mathf.Clamp01(suspicion + Time.deltaTime * (seen ? PlayerController.Instance.Visibility / detectTime : -0.6f));
        if (suspicion >= 1f && Time.time >= alarmReadyAt) RaiseAlarm(PlayerController.Instance.transform.position);

        cone.SetVisible(true);
        Color color = suspicion >= 1f ? new Color(0.86f, 0.08f, 0.16f, 0.3f)
            : Color.Lerp(new Color(0.2f, 0.8f, 0.9f, 0.14f), new Color(1f, 0.45f, 0.05f, 0.28f), suspicion);
        // Rays are cast from just under the camera so the fan clips against walls.
        Vector3 eye = new Vector3(transform.position.x, floorHeight + 1f, transform.position.z);
        cone.Draw(eye, flatForward, floorHeight, range, viewAngle, color, transform);
        lamp.sharedMaterial.color = new Color(color.r, color.g, color.b, 1f);
    }

    bool SeesPlayer(Vector3 flatForward)
    {
        PlayerController p = PlayerController.Instance;
        if (p == null || p.InShadow) return false;
        Vector3 target = p.transform.position + Vector3.up * (p.Height * 0.6f);
        Vector3 flat = target - transform.position;
        flat.y = 0f;
        if (flat.magnitude > range * Mathf.Max(p.Visibility, 0.4f) || Vector3.Angle(flatForward, flat) > viewAngle * 0.5f) return false;
        return WorldQuery.HasLineOfSight(head.position, target, transform);
    }

    void RaiseAlarm(Vector3 at)
    {
        alarmReadyAt = Time.time + 4f;
        SoundRipple.Emit(at, 3f, NoiseKind.Alarm, gameObject);
        GuardAI.RadioInvestigate(at, 30f);
        if (HeistGameManager.Instance != null) HeistGameManager.Instance.RegisterAlert();
    }

    public void Disable(float seconds) => disabledUntil = Time.time + seconds;

    public void OnShot(bool suppressed, Vector3 from)
    {
        IsDestroyed = true;
        cone.SetVisible(false);
    }

    public void ResetState()
    {
        IsDestroyed = false;
        clock = suspicion = disabledUntil = alarmReadyAt = 0f;
    }
}
