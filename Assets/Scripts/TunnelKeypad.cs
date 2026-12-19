using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Keypad and blast door on the secret tunnel mouth. It only opens once the vault code has been found.
/// The object sits at the doorway; local +Z points out of the tunnel.
/// </summary>
public class TunnelKeypad : MonoBehaviour, IInteractable, IResettable
{
    [SerializeField] SecretNote note;
    [SerializeField] Vector2 doorSize = new Vector2(1.6f, 2.2f);

    Transform door;
    Renderer lamp;

    public bool IsOpen { get; private set; }
    public string Prompt => note != null && note.Found ? $"[E] Enter code {note.Code}" : "[E] Keypad (4-digit code required)";
    public Vector3 Position => transform.position + transform.forward * 0.4f;
    public float Range => 1.5f;
    public float HoldTime => 0f;
    // Outside only: the door cannot be worked from within the tunnel.
    public bool CanInteract => isActiveAndEnabled && !IsOpen && PlayerController.Instance != null
        && transform.InverseTransformPoint(PlayerController.Instance.transform.position).z > 0f;

    void Awake()
    {
        var steel = VisualKit.Lit(new Color(0.34f, 0.36f, 0.42f), 0.65f, 0.85f, new Color(0.03f, 0.035f, 0.045f));
        var brass = VisualKit.Lit(new Color(0.8f, 0.6f, 0.28f), 0.7f, 0.9f, new Color(0.1f, 0.07f, 0.02f));
        door = VisualKit.Pivot(transform, "Door", Vector3.zero);
        VisualKit.Part(PrimitiveType.Cube, door, "Panel", new Vector3(0f, doorSize.y * 0.5f, 0f), new Vector3(doorSize.x, doorSize.y, 0.12f), steel);
        for (int i = 0; i < 3; i++)
            VisualKit.Part(PrimitiveType.Cube, door, "Rib", new Vector3(0f, 0.5f + i * 0.6f, 0.07f), new Vector3(doorSize.x, 0.05f, 0.03f), brass);
        var solid = door.gameObject.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, doorSize.y * 0.5f, 0f);
        solid.size = new Vector3(doorSize.x, doorSize.y, 0.12f);
        // Carves the NavMesh so guards never try to path through a shut door.
        var obstacle = door.gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = solid.center;
        obstacle.size = new Vector3(doorSize.x + 0.3f, doorSize.y, 0.6f);
        obstacle.carving = true;

        var pad = new Vector3(doorSize.x * 0.5f + 0.3f, 1.2f, 0.12f);
        VisualKit.Part(PrimitiveType.Cube, transform, "Keypad", pad, new Vector3(0.22f, 0.32f, 0.08f),
            VisualKit.Lit(new Color(0.05f, 0.12f, 0.14f), 0.8f, 0f, new Color(0.1f, 0.6f, 0.7f)));
        lamp = VisualKit.Part(PrimitiveType.Sphere, transform, "Lamp", pad + new Vector3(0f, 0.24f, 0.03f), Vector3.one * 0.07f,
            VisualKit.Glow(Color.red)).GetComponent<Renderer>();
        VisualKit.Sign(transform, "Sign", "MAINTENANCE ACCESS", new Vector3(0f, 2.55f, 0.15f),
            transform.eulerAngles.y + 180f, 1.6f, new Color(1f, 0.78f, 0.35f));
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    public void Interact()
    {
        if (note == null || !note.Found)
        {
            if (HeistHUD.Instance != null) HeistHUD.Instance.Flash("<color=#FF5A64>ACCESS DENIED</color>  find the security note", 2.5f);
            return;
        }
        SetOpen(true);
        GameAudio.Play(Sfx.Reload, transform.position, 1f);
        if (HeistHUD.Instance != null) HeistHUD.Instance.Flash("<color=#5CF29A>ACCESS GRANTED</color>  tunnel open", 2.5f);
    }

    void SetOpen(bool open)
    {
        IsOpen = open;
        door.gameObject.SetActive(!open);
        lamp.sharedMaterial.color = open ? Color.green : Color.red;
    }

    public void ResetState() => SetOpen(false);
}
