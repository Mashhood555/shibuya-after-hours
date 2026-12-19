using UnityEngine;

/// <summary>Wall terminal that shuts down its laser barrier.</summary>
public class LaserTerminal : MonoBehaviour, IInteractable
{
    [SerializeField] LaserBarrier barrier;

    public bool Hacked => barrier != null && !barrier.IsActive;
    public string Prompt => "[E] Hold to disable lasers";
    public Vector3 Position => transform.position;
    public float Range => 1.7f;
    public float HoldTime => 1f;
    public bool CanInteract => isActiveAndEnabled && barrier != null && barrier.IsActive;

    void Awake()
    {
        VisualKit.Part(PrimitiveType.Cube, transform, "Stand", new Vector3(0f, 0.55f, 0f), new Vector3(0.18f, 1.1f, 0.18f),
            VisualKit.Lit(new Color(0.5f, 0.52f, 0.55f), 0.7f, 0.9f));
        VisualKit.Part(PrimitiveType.Cube, transform, "Screen", new Vector3(0f, 1.2f, 0f), new Vector3(0.45f, 0.3f, 0.08f),
            VisualKit.Lit(new Color(0.02f, 0.1f, 0.12f), 0.8f, 0f, new Color(0.1f, 0.8f, 0.9f)));
        var solid = gameObject.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, 0.65f, 0f);
        solid.size = new Vector3(0.3f, 1.3f, 0.2f);
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    public void Interact() => barrier.SetActive(false);
}
