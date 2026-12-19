using UnityEngine;

/// <summary>
/// The single inner override. It arms only after the operator comes in through the secret tunnel,
/// then one press drops every laser and unlocks the core.
/// </summary>
public class VaultOverride : MonoBehaviour, IInteractable, IResettable
{
    [SerializeField] TunnelKeypad tunnel;
    [Tooltip("World-space box covering the tunnel interior.")]
    [SerializeField] Bounds tunnelVolume;

    Renderer button;

    public bool Armed { get; private set; }
    public bool Used { get; private set; }
    public string Prompt => Armed ? "[E] Hit the vault override" : "Override offline: arms only for tunnel access";
    public Vector3 Position => transform.position;
    public float Range => 1.5f;
    public float HoldTime => 0f;
    public bool CanInteract => isActiveAndEnabled && !Used;

    void Awake()
    {
        VisualKit.Part(PrimitiveType.Cube, transform, "Stand", new Vector3(0f, 0.55f, 0f), new Vector3(0.16f, 1.1f, 0.16f),
            VisualKit.Lit(new Color(0.55f, 0.57f, 0.62f), 0.7f, 0.9f));
        VisualKit.Part(PrimitiveType.Cube, transform, "Housing", new Vector3(0f, 1.14f, 0f), new Vector3(0.34f, 0.1f, 0.34f),
            VisualKit.Lit(new Color(0.9f, 0.7f, 0.1f), 0.4f, 0f, new Color(0.2f, 0.14f, 0f)));
        button = VisualKit.Part(PrimitiveType.Sphere, transform, "Button", new Vector3(0f, 1.2f, 0f), new Vector3(0.2f, 0.12f, 0.2f),
            VisualKit.Glow(Color.red)).GetComponent<Renderer>();
        var solid = gameObject.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, 0.6f, 0f);
        solid.size = new Vector3(0.34f, 1.2f, 0.34f);
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    void Update()
    {
        PlayerController p = PlayerController.Instance;
        if (!Armed && p != null && tunnel != null && tunnel.IsOpen && tunnelVolume.Contains(p.transform.position + Vector3.up * 0.3f))
            Armed = true;
        button.sharedMaterial.color = Used ? Color.green : Armed ? new Color(1f, 0.25f, 0.15f) : new Color(0.3f, 0.3f, 0.32f);
    }

    public void Interact()
    {
        if (!Armed)
        {
            if (HeistHUD.Instance != null) HeistHUD.Instance.Flash("Override offline: enter through the secret tunnel", 2.5f);
            return;
        }
        Used = true;
        if (HeistHUD.Instance != null) HeistHUD.Instance.Flash("<color=#5CF29A>VAULT OVERRIDE</color>  lasers down, core unlocked", 3f);
    }

    public void ResetState() => Armed = Used = false;
}
