using UnityEngine;

/// <summary>
/// The third security node, hidden behind the vault's ventilation duct.
/// Crawling in and tapping it replaces the Laser Terminal.
/// </summary>
public class SecurityRelay : MonoBehaviour, IInteractable, IResettable
{
    Renderer lamp;

    public bool Hacked { get; private set; }
    public string Prompt => "[E] Hold to splice the vent relay";
    public Vector3 Position => transform.position;
    public float Range => 1.6f;
    public float HoldTime => 1.2f;
    public bool CanInteract => isActiveAndEnabled && !Hacked;

    void Awake()
    {
        VisualKit.Part(PrimitiveType.Cube, transform, "Case", new Vector3(0f, 0.3f, 0f), new Vector3(0.4f, 0.5f, 0.22f),
            VisualKit.Lit(new Color(0.3f, 0.32f, 0.36f), 0.6f, 0.85f));
        lamp = VisualKit.Part(PrimitiveType.Sphere, transform, "Lamp", new Vector3(0f, 0.6f, 0f), Vector3.one * 0.1f,
            VisualKit.Glow(Color.red)).GetComponent<Renderer>();
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    void Update() => lamp.sharedMaterial.color = Hacked ? Color.green : new Color(1f, 0.6f, 0.1f);

    public void Interact() => Hacked = true;

    public void ResetState() => Hacked = false;
}
