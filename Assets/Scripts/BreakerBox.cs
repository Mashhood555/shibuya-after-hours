using UnityEngine;

/// <summary>E cuts power to the security cameras for a while and makes an audible clunk.</summary>
public class BreakerBox : MonoBehaviour, IInteractable, IResettable
{
    [SerializeField] SecuritySystem security;
    [SerializeField] float outage = 12f;
    [SerializeField] float noiseRadius = 6f;

    float readyAt;
    Renderer lamp;

    /// <summary>Counts as a security node once thrown, even after the cameras come back.</summary>
    public bool Tripped { get; private set; }
    public string Prompt => "[E] Cut camera power";
    public Vector3 Position => transform.position;
    public float Range => 1.8f;
    public float HoldTime => 0f;
    public bool CanInteract => isActiveAndEnabled && Time.time >= readyAt;

    void Awake()
    {
        VisualKit.Part(PrimitiveType.Cube, transform, "Box", new Vector3(0f, 1.1f, 0f), new Vector3(0.6f, 0.8f, 0.2f),
            VisualKit.Lit(new Color(0.35f, 0.37f, 0.4f), 0.55f, 0.8f));
        lamp = VisualKit.Part(PrimitiveType.Sphere, transform, "Lamp", new Vector3(0f, 1.38f, 0.12f), Vector3.one * 0.09f,
            VisualKit.Glow(Color.green)).GetComponent<Renderer>();
        var solid = gameObject.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, 1.1f, 0f);
        solid.size = new Vector3(0.6f, 0.8f, 0.2f);
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    void Update() => lamp.sharedMaterial.color = CanInteract ? Color.green : Color.red;

    public void Interact()
    {
        Tripped = true;
        readyAt = Time.time + outage + 3f;
        if (security != null) security.DisableCameras(outage);
        SoundRipple.Emit(transform.position, noiseRadius, NoiseKind.Alarm, gameObject);
    }

    public void ResetState()
    {
        readyAt = 0f;
        Tripped = false;
    }
}
