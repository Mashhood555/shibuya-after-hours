using UnityEngine;

/// <summary>Hidden security note with this run's 4-digit vault code. Retry rolls a new one.</summary>
public class SecretNote : MonoBehaviour, IInteractable, IResettable
{
    public string Code { get; private set; }
    public bool Found { get; private set; }
    public string Prompt => "[E] Inspect the security note";
    public Vector3 Position => transform.position;
    public float Range => 1.05f;
    public float HoldTime => 0f;
    public bool CanInteract => isActiveAndEnabled;

    const float GlintRange = 2.6f;
    Transform glint;
    Material glintMaterial;

    void Awake()
    {
        var steel = VisualKit.Lit(new Color(0.16f, 0.17f, 0.2f), 0.45f, 0.7f);
        // A creased card left on a low ledge: no lamp, nothing that reads from a distance.
        VisualKit.Part(PrimitiveType.Cube, transform, "Ledge", new Vector3(0f, 0.3f, 0f), new Vector3(0.3f, 0.03f, 0.22f), steel);
        VisualKit.Part(PrimitiveType.Cube, transform, "Bracket", new Vector3(0f, 0.15f, -0.07f), new Vector3(0.04f, 0.3f, 0.04f), steel);
        VisualKit.Part(PrimitiveType.Cube, transform, "Note", new Vector3(0f, 0.32f, 0f), new Vector3(0.17f, 0.006f, 0.12f),
            VisualKit.Lit(new Color(0.55f, 0.52f, 0.44f), 0.1f, 0f, new Color(0.035f, 0.03f, 0.02f))).localRotation = Quaternion.Euler(0f, 17f, 0f);

        glintMaterial = VisualKit.Glow(Color.clear);
        glint = VisualKit.Pivot(transform, "Glint", new Vector3(0.05f, 0.345f, 0.02f));
        VisualKit.Part(PrimitiveType.Cube, glint, "Ray", Vector3.zero, new Vector3(0.07f, 0.004f, 0.004f), glintMaterial);
        VisualKit.Part(PrimitiveType.Cube, glint, "Ray", Vector3.zero, new Vector3(0.004f, 0.07f, 0.004f), glintMaterial);
        Roll();
        Registry.Add(this);
    }

    // A short wink every couple of seconds, only when the operator is almost on top of it.
    void Update()
    {
        PlayerController p = PlayerController.Instance;
        float near = 0f;
        if (p != null && !Found)
            near = 1f - Mathf.Clamp01((Vector3.Distance(p.transform.position, transform.position) - 1.2f) / (GlintRange - 1.2f));
        float wink = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 2.4f)), 12f);
        glintMaterial.color = new Color(1f, 0.93f, 0.72f, near * wink * 0.85f);
        glint.localScale = Vector3.one * (0.6f + wink * 0.5f);
    }

    void OnDestroy() => Registry.Remove(this);

    void Roll() => Code = Random.Range(1000, 10000).ToString();

    public void Interact()
    {
        Found = true;
        GameAudio.Play(Sfx.GuardRadio, transform.position, 0.3f);
        if (HeistHUD.Instance != null)
            HeistHUD.Instance.Flash($"SECURITY NOTE: \"Sub-floor crawlway: floor hatch, east wing, south glass.\"\nCODE  <color=#FFC857><b>{Code}</b></color>", 5f);
    }

    public void ResetState()
    {
        Found = false;
        Roll();
    }
}
