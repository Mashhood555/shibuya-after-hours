using UnityEngine;

/// <summary>Hidden security note with this run's 4-digit vault code. Retry rolls a new one.</summary>
public class SecretNote : MonoBehaviour, IInteractable, IResettable
{
    public string Code { get; private set; }
    public bool Found { get; private set; }
    public string Prompt => "[E] Inspect the security note";
    public Vector3 Position => transform.position;
    public float Range => 1.5f;
    public float HoldTime => 0f;
    public bool CanInteract => isActiveAndEnabled;

    void Awake()
    {
        var steel = VisualKit.Lit(new Color(0.45f, 0.47f, 0.52f), 0.65f, 0.85f);
        VisualKit.Part(PrimitiveType.Cube, transform, "Stand", new Vector3(0f, 0.45f, 0f), new Vector3(0.12f, 0.9f, 0.12f), steel);
        VisualKit.Part(PrimitiveType.Cube, transform, "Desk", new Vector3(0f, 0.92f, 0f), new Vector3(0.55f, 0.05f, 0.4f), steel);
        VisualKit.Part(PrimitiveType.Cube, transform, "Note", new Vector3(0f, 0.955f, 0f), new Vector3(0.24f, 0.01f, 0.3f),
            VisualKit.Lit(new Color(0.95f, 0.92f, 0.8f), 0.1f, 0f, new Color(0.35f, 0.32f, 0.22f)));
        var glow = VisualKit.Pivot(transform, "Lamp", new Vector3(0f, 1.5f, 0f)).gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.85f, 0.55f);
        glow.range = 2.2f;
        glow.intensity = 1.4f;
        Roll();
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    void Roll() => Code = Random.Range(1000, 10000).ToString();

    public void Interact()
    {
        Found = true;
        GameAudio.Play(Sfx.GuardRadio, transform.position, 0.3f);
        if (HeistHUD.Instance != null)
            HeistHUD.Instance.Flash($"SECURITY NOTE: \"Maintenance tunnel, east wing.\"\nCODE  <color=#FFC857><b>{Code}</b></color>", 5f);
    }

    public void ResetState()
    {
        Found = false;
        Roll();
    }
}
