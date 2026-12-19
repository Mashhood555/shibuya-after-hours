using UnityEngine;

public enum HeistGrade { Ghost, Shadow, Loud }
public enum HeistPhase { Infiltrate, Extract, Won, Failed }

/// <summary>Objective flow, stat tracking, grading and the in-place instant Retry.</summary>
public class HeistGameManager : MonoBehaviour
{
    public static HeistGameManager Instance { get; private set; }
    public static bool IsOver => Instance != null && (Instance.Phase == HeistPhase.Won || Instance.Phase == HeistPhase.Failed);

    [SerializeField] DataCore dataCore;
    [SerializeField] ExtractionZone extraction;
    [SerializeField] HeistHUD hud;
    [Header("Outer route: Breaker AND (Laser Terminal OR Vent Relay)")]
    [SerializeField] BreakerBox breaker;
    [SerializeField] LaserTerminal laserTerminal;
    [SerializeField] SecurityRelay ventRelay;
    [SerializeField] SecuritySystem security;
    [SerializeField] LaserBarrier barrier;
    [Header("Tunnel route")]
    [SerializeField] VaultOverride vaultOverride;
    [SerializeField] SecretNote secretNote;
    [SerializeField] TunnelKeypad tunnel;

    public const int NodesRequired = 2;
    public bool BreakerDone => breaker != null && breaker.Tripped;
    public bool LaserDone => (laserTerminal != null && laserTerminal.Hacked) || (ventRelay != null && ventRelay.Hacked);
    public int NodesDisabled => (BreakerDone ? 1 : 0) + (LaserDone ? 1 : 0);
    public bool OverrideUsed => vaultOverride != null && vaultOverride.Used;
    public bool ShieldDown => OverrideUsed || NodesDisabled >= NodesRequired;
    public SecretNote Note => secretNote;
    public TunnelKeypad Tunnel => tunnel;
    public SecuritySystem Security => security;

    public HeistPhase Phase { get; private set; }
    public int Alerts { get; private set; }
    public int Takedowns { get; private set; }
    public int LoudShots { get; private set; }
    public float Elapsed { get; private set; }

    public HeistGrade Grade
    {
        get
        {
            if (Alerts == 0 && Takedowns == 0 && LoudShots == 0) return HeistGrade.Ghost;
            if (Alerts <= 1 && LoudShots == 0) return HeistGrade.Shadow;
            return HeistGrade.Loud;
        }
    }

    void Awake()
    {
        Instance = this;
        if (hud == null) hud = GetComponent<HeistHUD>();
        if (hud == null) hud = gameObject.AddComponent<HeistHUD>();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Update()
    {
        if (IsOver)
        {
            if (GameInput.RetryPressed) Retry();
            return;
        }

        Elapsed += Time.deltaTime;
        if (barrier != null && barrier.IsActive && ShieldDown) barrier.SetActive(false);
        if (Phase == HeistPhase.Infiltrate && dataCore != null && dataCore.Stolen) Phase = HeistPhase.Extract;
        else if (Phase == HeistPhase.Extract && extraction != null && PlayerController.Instance != null
            && extraction.Contains(PlayerController.Instance.transform.position))
            Finish(HeistPhase.Won);
    }

    public void RegisterAlert() { if (!IsOver) Alerts++; }
    public void RegisterTakedown() { if (!IsOver) Takedowns++; }
    public void RegisterLoudShot() { if (!IsOver) LoudShots++; }

    public void Fail() { if (!IsOver) Finish(HeistPhase.Failed); }

    void Finish(HeistPhase result)
    {
        Phase = result;
        if (TacticalCamera.Instance != null) TacticalCamera.Instance.RestoreTime();
        hud.ShowEndScreen(this);
    }

    /// <summary>Restores every registered object without reloading the scene.</summary>
    public void Retry()
    {
        ServiceElevator.CancelTransit();
        if (TacticalCamera.Instance != null) TacticalCamera.Instance.RestoreTime();
        VisualKit.ClearTransients();
        foreach (var item in Registry.Resettables.ToArray()) item.ResetState();
        Phase = HeistPhase.Infiltrate;
        Alerts = Takedowns = LoudShots = 0;
        Elapsed = 0f;
        hud.HideEndScreen();
        if (TacticalCamera.Instance != null) TacticalCamera.Instance.Snap();
    }
}
