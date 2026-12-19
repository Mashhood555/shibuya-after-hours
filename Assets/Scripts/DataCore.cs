using UnityEngine;

/// <summary>The Kurogane Data Core: hold E to steal it.</summary>
public class DataCore : MonoBehaviour, IInteractable, IResettable
{
    Transform core;
    Light glow;

    public bool Stolen { get; private set; }
    Transform shield;

    static bool Locked => HeistGameManager.Instance != null && !HeistGameManager.Instance.ShieldDown;
    public string Prompt => Locked
        ? $"Core shield locked: disable {HeistGameManager.NodesRequired - HeistGameManager.Instance.NodesDisabled} more security node(s) or use the vault override"
        : "[E] Hold to steal the Kurogane Data Core";
    public Vector3 Position => transform.position;
    public float Range => 1.9f;
    public float HoldTime => Locked ? 0f : 2.5f;
    public bool CanInteract => isActiveAndEnabled && !Stolen;

    void Awake()
    {
        VisualKit.Part(PrimitiveType.Cylinder, transform, "Pedestal", new Vector3(0f, 0.45f, 0f), new Vector3(0.7f, 0.45f, 0.7f),
            VisualKit.Lit(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.95f));
        core = VisualKit.Part(PrimitiveType.Cube, transform, "Core", new Vector3(0f, 1.2f, 0f), Vector3.one * 0.3f,
            VisualKit.Lit(new Color(0.1f, 0.6f, 0.8f), 0.9f, 0.2f, new Color(0.2f, 1.6f, 2.2f)));
        glow = core.gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.3f, 0.85f, 1f);
        glow.range = 4f;
        glow.intensity = 2f;
        var solid = gameObject.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, 0.45f, 0f);
        solid.size = new Vector3(0.7f, 0.9f, 0.7f);
        shield = VisualKit.Part(PrimitiveType.Cylinder, transform, "Shield", new Vector3(0f, 1.25f, 0f), new Vector3(0.85f, 0.42f, 0.85f),
            VisualKit.Glow(new Color(0.35f, 0.85f, 1f, 0.16f)));
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    void Update()
    {
        core.Rotate(new Vector3(20f, 45f, 0f) * Time.deltaTime, Space.Self);
        shield.gameObject.SetActive(Locked && !Stolen);
    }

    public void Interact()
    {
        if (Locked) return;
        Stolen = true;
        core.gameObject.SetActive(false);
    }

    public void ResetState()
    {
        Stolen = false;
        core.gameObject.SetActive(true);
    }
}
