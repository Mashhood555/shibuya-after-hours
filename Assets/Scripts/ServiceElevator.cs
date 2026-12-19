using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// One half of a linked elevator pair. Press E inside the car: the screen fades and the operator
/// steps out in front of the partner car. The car opens along its local +Z.
/// </summary>
public class ServiceElevator : MonoBehaviour, IInteractable, IResettable
{
    public static bool InTransit { get; private set; }
    static ServiceElevator riding;

    [SerializeField] ServiceElevator partner;
    [SerializeField] string label = "A";
    [SerializeField] float fadeTime = 0.3f;
    [SerializeField] float exitDistance = 1.7f;

    float readyAt;

    public string Prompt => $"[E] Ride service elevator {label} to {(partner != null ? partner.label : "?")}";
    public Vector3 Position => transform.position;
    public float Range => 0.95f; // only from inside the car
    public float HoldTime => 0f;
    public bool CanInteract => isActiveAndEnabled && partner != null && !InTransit && Time.time >= readyAt;

    /// <summary>Where a rider steps out, just clear of the doors.</summary>
    public Vector3 ExitPoint => transform.position + transform.forward * exitDistance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() { InTransit = false; riding = null; }

    void Awake()
    {
        var steel = VisualKit.Lit(new Color(0.55f, 0.57f, 0.62f), 0.7f, 0.85f, new Color(0.04f, 0.045f, 0.055f));
        var glow = VisualKit.Lit(new Color(0.9f, 0.95f, 1f), 0.3f, 0f, new Color(1.6f, 1.8f, 2.2f));
        Wall("Back", new Vector3(0f, 1.3f, -0.9f), new Vector3(2.1f, 2.6f, 0.12f), steel);
        Wall("Left", new Vector3(-1f, 1.3f, 0f), new Vector3(0.12f, 2.6f, 1.9f), steel);
        Wall("Right", new Vector3(1f, 1.3f, 0f), new Vector3(0.12f, 2.6f, 1.9f), steel);
        VisualKit.Part(PrimitiveType.Cube, transform, "Roof", new Vector3(0f, 2.66f, 0f), new Vector3(2.12f, 0.12f, 1.92f), steel);
        VisualKit.Part(PrimitiveType.Cube, transform, "Panel Light", new Vector3(0f, 2.58f, 0f), new Vector3(1.1f, 0.03f, 0.8f), glow);
        VisualKit.Part(PrimitiveType.Cube, transform, "Floor Strip", new Vector3(0f, 0.012f, 0.95f), new Vector3(1.9f, 0.012f, 0.06f), glow);

        // Built at runtime, so it is carved out of the baked NavMesh instead.
        var obstacle = gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = new Vector3(0f, 1.3f, 0f);
        obstacle.size = new Vector3(2.2f, 2.6f, 1.95f);
        obstacle.carving = true;

        var light = VisualKit.Pivot(transform, "Car Light", new Vector3(0f, 2.3f, 0f)).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.8f, 0.9f, 1f);
        light.range = 4f;
        light.intensity = 3f;

        VisualKit.Sign(transform, "Sign", "SERVICE ELEVATOR " + label, new Vector3(0f, 2.95f, 0.98f),
            transform.eulerAngles.y + 180f, 2.4f, new Color(0.75f, 0.9f, 1f));
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    void Wall(string name, Vector3 position, Vector3 size, Material mat)
    {
        VisualKit.Part(PrimitiveType.Cube, transform, name, position, size, mat);
        var solid = gameObject.AddComponent<BoxCollider>();
        solid.center = position;
        solid.size = size;
    }

    public void Interact()
    {
        if (!CanInteract) return;
        InTransit = true;
        riding = this;
        StartCoroutine(Ride());
    }

    IEnumerator Ride()
    {
        yield return Fade(0f, 1f);

        PlayerController p = PlayerController.Instance;
        float yaw = partner.transform.eulerAngles.y;
        p.Teleport(partner.ExitPoint);
        p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (TacticalCamera.Instance != null) TacticalCamera.Instance.LookAlong(yaw);
        readyAt = partner.readyAt = Time.time + 1f;

        yield return Fade(1f, 0f);
        InTransit = false;
        riding = null;
    }

    IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            if (HeistHUD.Instance != null) HeistHUD.Instance.SetFade(Mathf.Lerp(from, to, t / fadeTime));
            yield return null;
        }
        if (HeistHUD.Instance != null) HeistHUD.Instance.SetFade(to);
    }

    public static void CancelTransit()
    {
        if (riding != null) riding.StopAllCoroutines();
        riding = null;
        InTransit = false;
        if (HeistHUD.Instance != null) HeistHUD.Instance.SetFade(0f);
    }

    public void ResetState() => readyAt = 0f;
}
