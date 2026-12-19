using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Code-built TextMeshPro HUD and end screen.</summary>
public class HeistHUD : MonoBehaviour
{
    public static HeistHUD Instance { get; private set; }

    TMP_Text status, objective, route, hidden, prompt, result, message;
    Image fade, rollFill;
    TMP_Text posture, rollLabel;
    float messageUntil;
    GameObject endPanel, crosshair;

    void Awake()
    {
        Instance = this;
        var canvasGo = new GameObject("Heist HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        Transform root = canvasGo.transform;

        objective = Text(root, "Objective", new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1400f, 60f), 30f, TextAlignmentOptions.Center);
        status = Text(root, "Status", new Vector2(0f, 0f), new Vector2(490f, 125f), new Vector2(900f, 190f), 27f, TextAlignmentOptions.BottomLeft);
        // Dim backings keep the text crisp over bright marble reflections.
        Backing(root, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1100f, 56f));
        Backing(root, Vector2.zero, new Vector2(335f, 125f), new Vector2(630f, 210f));
        objective.transform.SetAsLastSibling();
        status.transform.SetAsLastSibling();

        // Route / security status strip under the objective, plus the in-world state cues.
        Backing(root, new Vector2(0.5f, 1f), new Vector2(0f, -102f), new Vector2(1420f, 40f));
        route = Text(root, "Route", new Vector2(0.5f, 1f), new Vector2(0f, -102f), new Vector2(1800f, 40f), 23f, TextAlignmentOptions.Center);
        hidden = Text(root, "Hidden", new Vector2(0.5f, 0f), new Vector2(0f, 310f), new Vector2(600f, 44f), 28f, TextAlignmentOptions.Center);
        hidden.characterSpacing = 18f;
        var dot = new GameObject("Crosshair", typeof(Image)).GetComponent<Image>();
        dot.transform.SetParent(root, false);
        dot.rectTransform.sizeDelta = new Vector2(5f, 5f);
        dot.color = new Color(0.85f, 0.95f, 1f, 0.85f);
        dot.raycastTarget = false;
        crosshair = dot.gameObject;

        prompt = Text(root, "Prompt", new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(1000f, 60f), 32f, TextAlignmentOptions.Center);

        message = Text(root, "Message", new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1400f, 110f), 36f, TextAlignmentOptions.Center);

        // Posture badge and roll cooldown, bottom right.
        var corner = new Vector2(1f, 0f);
        Backing(root, corner, new Vector2(-235f, 130f), new Vector2(420f, 200f));
        posture = Text(root, "Posture", corner, new Vector2(-235f, 155f), new Vector2(390f, 130f), 26f, TextAlignmentOptions.Center);
        rollLabel = Text(root, "Roll Label", corner, new Vector2(-235f, 73f), new Vector2(400f, 30f), 17f, TextAlignmentOptions.Left);
        Bar(root, "Roll Track", corner, new Vector2(-415f, 48f), new Color(1f, 1f, 1f, 0.15f));
        rollFill = Bar(root, "Roll Fill", corner, new Vector2(-415f, 48f), Color.white);

        // Full-screen blackout for the service elevator ride.
        fade = new GameObject("Fade", typeof(Image)).GetComponent<Image>();
        fade.transform.SetParent(root, false);
        fade.rectTransform.anchorMin = Vector2.zero;
        fade.rectTransform.anchorMax = Vector2.one;
        fade.rectTransform.offsetMin = fade.rectTransform.offsetMax = Vector2.zero;
        fade.color = Color.clear;
        fade.raycastTarget = false;

        endPanel = new GameObject("End Screen", typeof(Image));
        endPanel.transform.SetParent(root, false);
        var rect = (RectTransform)endPanel.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        endPanel.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.88f);

        result = Text(endPanel.transform, "Result", new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1200f, 460f), 40f, TextAlignmentOptions.Center);

        var button = new GameObject("Retry Button", typeof(Image), typeof(Button));
        button.transform.SetParent(endPanel.transform, false);
        var br = (RectTransform)button.transform;
        br.anchoredPosition = new Vector2(0f, -240f);
        br.sizeDelta = new Vector2(320f, 80f);
        button.GetComponent<Image>().color = new Color(0.12f, 0.45f, 0.3f);
        button.GetComponent<Button>().onClick.AddListener(() => HeistGameManager.Instance.Retry());
        Text(button.transform, "Label", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 80f), 32f, TextAlignmentOptions.Center).text = "RETRY  [R]";
        endPanel.SetActive(false);

        if (EventSystem.current == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }

    static void Backing(Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var image = new GameObject("Backing", typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = anchor;
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.color = new Color(0.02f, 0.03f, 0.05f, 0.62f);
        image.raycastTarget = false;
    }

    const float RollBarWidth = 360f;

    // Left-anchored bar, so its width can be driven directly.
    static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 position, Color color)
    {
        var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = anchor;
        image.rectTransform.pivot = new Vector2(0f, 0.5f);
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = new Vector2(RollBarWidth, 10f);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    void UpdatePosture(PlayerController player)
    {
        string name, color;
        switch (player.State)
        {
            case PlayerState.Sprinting: name = "SPRINT"; color = "#FF8A4C"; break;
            case PlayerState.Crouching: name = "CROUCH"; color = "#5CF29A"; break;
            case PlayerState.CrouchSprinting: name = "CROUCH SPRINT"; color = "#FFC857"; break;
            case PlayerState.Prone: name = "PRONE"; color = "#7FE3FF"; break;
            case PlayerState.Dodging: name = "DODGE"; color = "#D59CFF"; break;
            case PlayerState.Rolling: name = "ROLL"; color = "#D59CFF"; break;
            default: name = "STANDING"; color = "#E6F0FF"; break;
        }
        posture.text = $"<color={color}><size=42><b>{name}</b></size></color>\n" +
            $"{player.PlanarVelocity.magnitude:0.0} m/s\n<size=21><color=#9AA6BC>noise {player.Noise:0.0}   visibility {Mathf.RoundToInt(player.Visibility * 100f)}%</color></size>";
        float ready = player.RollReady;
        rollFill.rectTransform.sizeDelta = new Vector2(RollBarWidth * ready, 10f);
        rollFill.color = ready >= 1f ? new Color(0.36f, 0.95f, 0.6f) : new Color(1f, 0.62f, 0.25f);
        rollLabel.text = (ready >= 1f ? "[L-CTRL] ROLL READY" : "ROLL RECOVERING") + "   [SPACE] JUMP";
    }

    static TMP_Text Text(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions align)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        var r = t.rectTransform;
        r.anchorMin = r.anchorMax = anchor;
        r.anchoredPosition = position;
        r.sizeDelta = size;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = new Color(0.9f, 0.94f, 1f);
        t.raycastTarget = false;
        return t;
    }

    void Update()
    {
        var game = HeistGameManager.Instance;
        var player = PlayerController.Instance;
        if (game == null || player == null) return;

        UpdatePosture(player);
        var w = player.Weapons;
        status.text =
            $"HP <color=#FF5A64>{new string('|', Mathf.Max(0, player.Health))}</color> {player.Health}/{PlayerController.MaxHealth}" +
            "\n" +
            $"{Slot(w, WeaponSlot.Knife)}   {Slot(w, WeaponSlot.Baton)}   {Slot(w, WeaponSlot.Sword)}   {Slot(w, WeaponSlot.Pistol)}\n" +
            $"Pistol {w.Magazine}/{w.Reserve}  {(w.Suppressed ? "Suppressed" : "<color=#FF8A4C>UNSUPPRESSED</color>")}{(w.IsReloading ? "  reloading" : "")}\n" +
            (w.Active == WeaponSlot.Knife
                ? $"[RMB] Throw Knife ({w.Knives}/{WeaponSystem.MaxKnives})"
                : $"Knives {w.Knives}/{WeaponSystem.MaxKnives}") +
            $"    [Q] Decoys {w.Decoys}/{WeaponSystem.MaxDecoys}";
        objective.text = (game.Phase == HeistPhase.Extract ? "Extract at the green rooftop elevator" : "Steal the Kurogane Data Core")
                         + $"    |    Alerts {game.Alerts}    Time {Clock(game.Elapsed)}";

        int cams = game.Security != null ? game.Security.Online : 0;
        string code = game.Note != null && game.Note.Found ? $"<color=#5CF29A>VAULT CODE {game.Note.Code}</color>" : "<color=#8A93A6>VAULT CODE ????</color>";
        route.text =
            $"{Node("Breaker", game.BreakerDone)}  {Node("Laser/Vent", game.LaserDone)}   |   " +
            $"SHIELD {(game.ShieldDown ? "<color=#5CF29A>DOWN</color>" : "<color=#7FE3FF>UP</color>")}   |   {code}   |   " +
            $"CAMERAS {cams}/{(game.Security != null ? game.Security.Total : 0)}   |   " +
            (player.IsHidden ? "<color=#5CF29A>HIDDEN</color>" : "<color=#8A93A6>EXPOSED</color>");
        hidden.text = player.IsHidden && !HeistGameManager.IsOver ? "<color=#8FD9B6>HIDDEN</color>" : "";
        crosshair.SetActive(!HeistGameManager.IsOver);
        if (Time.unscaledTime > messageUntil || HeistGameManager.IsOver) message.text = "";

        string text = w.TakedownTarget() != null ? "[E] Silent takedown" : player.Prompt;
        if (player.HoldProgress > 0f) text += $"  {Mathf.RoundToInt(player.HoldProgress * 100f)}%";
        prompt.text = HeistGameManager.IsOver ? "" : text ?? "";
    }

    static string Node(string name, bool done) => done ? $"<color=#5CF29A>[{name}: OFF]</color>" : $"<color=#FFC857>[{name}: ON]</color>";

    static string Slot(WeaponSystem w, WeaponSlot slot) => w.Active == slot
        ? $"<color=#FFC857><b>[{(int)slot}] {slot}</b></color>"
        : $"<color=#6C778A>{(int)slot} {slot}</color>";

    static string Clock(float seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";

    /// <summary>Short centre-screen notice (code found, access denied).</summary>
    public void Flash(string text, float seconds = 3f)
    {
        message.text = text;
        messageUntil = Time.unscaledTime + seconds;
    }

    public void SetFade(float alpha) => fade.color = new Color(0f, 0f, 0f, alpha);

    public void ShowEndScreen(HeistGameManager game)
    {
        string headline = game.Phase == HeistPhase.Won ? $"EXTRACTED\n<size=96>{game.Grade.ToString().ToUpper()}</size>" : "<size=80>OPERATOR DOWN</size>";
        result.text = $"{headline}\n\nAlerts {game.Alerts}    Takedowns {game.Takedowns}    Unsuppressed shots {game.LoudShots}\nTime {Clock(game.Elapsed)}";
        endPanel.SetActive(true);
    }

    public void HideEndScreen()
    {
        endPanel.SetActive(false);
        message.text = "";
        SetFade(0f);
    }
}
