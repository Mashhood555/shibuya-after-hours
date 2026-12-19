using UnityEngine;

/// <summary>
/// Keypad for the sub-floor tunnel. Once the vault code has been found it opens both floor
/// hatches: the entry outside the laser barrier and the exit inside the inner vault.
/// </summary>
public class TunnelKeypad : MonoBehaviour, IInteractable, IResettable
{
    [SerializeField] SecretNote note;
    [Tooltip("Floor lids flush with the marble. They drop and slide into the slab when opened.")]
    [SerializeField] Transform[] hatches;
    [SerializeField] Vector3 slideOffset = new Vector3(-1.42f, -0.16f, 0f);
    [SerializeField] float slideTime = 0.6f;

    Vector3[] closed;
    Renderer lamp;
    float slide;

    public bool IsOpen { get; private set; }
    public string Prompt => note != null && note.Found ? $"[E] Enter code {note.Code}" : "[E] Keypad (4-digit code required)";
    public Vector3 Position => transform.position + transform.forward * 0.4f;
    public float Range => 1.5f;
    public float HoldTime => 0f;
    public bool CanInteract => isActiveAndEnabled && !IsOpen;

    void Awake()
    {
        closed = new Vector3[hatches.Length];
        for (int i = 0; i < hatches.Length; i++) closed[i] = hatches[i].localPosition;

        var steel = VisualKit.Lit(new Color(0.34f, 0.36f, 0.42f), 0.65f, 0.85f, new Color(0.03f, 0.035f, 0.045f));
        VisualKit.Part(PrimitiveType.Cube, transform, "Post", new Vector3(0f, 0.55f, 0f), new Vector3(0.1f, 1.1f, 0.1f), steel);
        VisualKit.Part(PrimitiveType.Cube, transform, "Keypad", new Vector3(0f, 1.2f, 0.02f), new Vector3(0.22f, 0.32f, 0.08f),
            VisualKit.Lit(new Color(0.05f, 0.12f, 0.14f), 0.8f, 0f, new Color(0.1f, 0.6f, 0.7f)));
        lamp = VisualKit.Part(PrimitiveType.Sphere, transform, "Lamp", new Vector3(0f, 1.44f, 0.04f), Vector3.one * 0.07f,
            VisualKit.Glow(Color.red)).GetComponent<Renderer>();
        VisualKit.Sign(transform, "Sign", "MAINTENANCE HATCH", new Vector3(0f, 1.72f, 0f),
            transform.eulerAngles.y + 180f, 0.8f, new Color(1f, 0.78f, 0.35f));
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    void Update()
    {
        float target = IsOpen ? 1f : 0f;
        if (slide == target) return;
        slide = Mathf.MoveTowards(slide, target, Time.deltaTime / slideTime);
        Place();
    }

    // Drops below the marble first, then slides under the neighbouring floor.
    void Place()
    {
        float drop = Mathf.Clamp01(slide * 2f), along = Mathf.Clamp01(slide * 2f - 1f);
        for (int i = 0; i < hatches.Length; i++)
            hatches[i].localPosition = closed[i] + new Vector3(slideOffset.x * along, slideOffset.y * drop, slideOffset.z * along);
    }

    public void Interact()
    {
        if (note == null || !note.Found)
        {
            if (HeistHUD.Instance != null) HeistHUD.Instance.Flash("<color=#FF5A64>ACCESS DENIED</color>  find the security note", 2.5f);
            return;
        }
        SetOpen(true);
        GameAudio.Play(Sfx.Reload, transform.position, 1f);
        if (HeistHUD.Instance != null) HeistHUD.Instance.Flash("<color=#5CF29A>ACCESS GRANTED</color>  floor hatches open", 2.5f);
    }

    void SetOpen(bool open)
    {
        IsOpen = open;
        foreach (var hatch in hatches)
            foreach (var solid in hatch.GetComponentsInChildren<Collider>()) solid.enabled = !open;
        lamp.sharedMaterial.color = open ? Color.green : Color.red;
    }

    public void ResetState()
    {
        SetOpen(false);
        slide = 0f;
        Place();
    }
}
