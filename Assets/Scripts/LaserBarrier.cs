using UnityEngine;

/// <summary>
/// Horizontal beams along the local X axis. Any beam below the player's capsule top trips it,
/// so the default high beams are cleared only by going Prone. A terminal shuts it off.
/// </summary>
public class LaserBarrier : MonoBehaviour, IResettable
{
    [SerializeField] float width = 3f;
    [SerializeField] float[] beamHeights = { 0.8f, 1.15f, 1.5f };

    LineRenderer[] beams;
    float alarmReadyAt;

    public bool IsActive { get; private set; } = true;

    void Awake()
    {
        var mat = VisualKit.Glow(new Color(1f, 0.1f, 0.15f, 0.85f));
        var post = VisualKit.Lit(new Color(0.5f, 0.52f, 0.55f), 0.7f, 0.9f);
        for (int side = -1; side <= 1; side += 2)
            VisualKit.Part(PrimitiveType.Cube, transform, "Post", new Vector3(side * width * 0.5f, 0.9f, 0f), new Vector3(0.1f, 1.8f, 0.1f), post);

        beams = new LineRenderer[beamHeights.Length];
        for (int i = 0; i < beams.Length; i++)
        {
            var line = VisualKit.Pivot(transform, "Beam", Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = mat;
            line.startWidth = line.endWidth = 0.025f;
            line.SetPosition(0, new Vector3(-width * 0.5f, beamHeights[i], 0f));
            line.SetPosition(1, new Vector3(width * 0.5f, beamHeights[i], 0f));
            beams[i] = line;
        }
        Registry.Add(this);
    }

    void OnDestroy() => Registry.Remove(this);

    void Update()
    {
        PlayerController p = PlayerController.Instance;
        if (!IsActive || p == null || HeistGameManager.IsOver || Time.time < alarmReadyAt || !Touches(p)) return;
        alarmReadyAt = Time.time + 3f;
        SoundRipple.Emit(p.transform.position, 9f, NoiseKind.Alarm, gameObject);
        GuardAI.RadioInvestigate(p.transform.position, 25f);
        if (HeistGameManager.Instance != null) HeistGameManager.Instance.RegisterAlert();
    }

    bool Touches(PlayerController p)
    {
        // Assumes unit scale on this object.
        Vector3 local = transform.InverseTransformPoint(p.transform.position);
        float dx = Mathf.Max(0f, Mathf.Abs(local.x) - width * 0.5f);
        if (new Vector2(dx, local.z).magnitude > p.BodyRadius) return false;
        foreach (float h in beamHeights)
            if (h >= local.y && h <= local.y + p.Height) return true;
        return false;
    }

    public void SetActive(bool active)
    {
        IsActive = active;
        foreach (var b in beams) b.enabled = active;
    }

    public void ResetState()
    {
        alarmReadyAt = 0f;
        SetActive(true);
    }
}
