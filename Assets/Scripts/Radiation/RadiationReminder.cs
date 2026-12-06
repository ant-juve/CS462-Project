using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A short on-screen reminder when the player's dose gets high enough to start hurting them
// (PlayerHealth's sickness start dose): "Find anti-rad shots to lower radiation". It fades in near
// the top of the screen, stays a few seconds and fades out. It shows again only after the dose has
// dropped back under that level and climbed over it again, and not more often than the cooldown.
// Added to the player by FirstPersonPlayer.
[RequireComponent(typeof(PlayerHealth))]
public class RadiationReminder : MonoBehaviour
{
    public string heading = "RADIATION SICKNESS";
    public string message = "Find anti-rad shots to lower radiation";
    public string hint = "Look for the blue dots";

    [Tooltip("Seconds the reminder stays fully visible")]
    public float showTime = 4f;
    public float fadeTime = 0.4f;
    [Tooltip("Shortest time between two reminders, in seconds")]
    public float cooldown = 30f;

    private const string FontResource = "Fonts & Materials/Audiowide-Regular SDF";
    private static readonly Color Amber = new Color(1f, 0.72f, 0.15f);

    private Dosimeter dosimeter;
    private PlayerHealth health;
    private CanvasGroup group;
    private bool wasHurting;
    private float shownAt = -999f;
    private float timer = -1f; // seconds since the reminder appeared, or -1 when hidden

    void Start()
    {
        dosimeter = GetComponent<Dosimeter>();
        health = GetComponent<PlayerHealth>();
        BuildUI();
        wasHurting = Hurting();
    }

    bool Hurting() => dosimeter != null && health.sicknessDamageAtStart > 0f && dosimeter.TotalDose >= health.sicknessStartDose;

    void Update()
    {
        if (Time.deltaTime <= 0f)
            return; // paused

        bool hurting = Hurting();
        if (hurting && !wasHurting && !health.IsDead && Time.time - shownAt >= cooldown)
            Show();
        wasHurting = hurting;

        if (timer < 0f)
            return;
        timer += Time.deltaTime;
        float alpha = timer < fadeTime ? timer / fadeTime
                    : timer < fadeTime + showTime ? 1f
                    : 1f - (timer - fadeTime - showTime) / fadeTime;
        if (alpha <= 0f || health.IsDead)
        {
            alpha = 0f;
            timer = -1f;
        }
        group.alpha = Mathf.Clamp01(alpha);
    }

    public void Show()
    {
        shownAt = Time.time;
        timer = 0f;
    }

    void BuildUI()
    {
        GameObject canvasObject = new GameObject("RadiationReminderCanvas", typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1; // stay under the pause menu
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // A dark band across the upper middle of the screen
        GameObject panel = new GameObject("Reminder", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        panel.transform.SetParent(canvasObject.transform, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -170f);
        rect.sizeDelta = new Vector2(760f, 150f);
        Image background = panel.GetComponent<Image>();
        background.color = new Color(0.02f, 0.03f, 0.02f, 0.72f);
        background.raycastTarget = false;
        group = panel.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // Amber strip along the top edge
        GameObject strip = new GameObject("Strip", typeof(RectTransform), typeof(Image));
        strip.transform.SetParent(panel.transform, false);
        RectTransform stripRect = strip.GetComponent<RectTransform>();
        stripRect.anchorMin = new Vector2(0f, 1f);
        stripRect.anchorMax = new Vector2(1f, 1f);
        stripRect.pivot = new Vector2(0.5f, 1f);
        stripRect.sizeDelta = new Vector2(0f, 5f);
        Image stripImage = strip.GetComponent<Image>();
        stripImage.color = Amber;
        stripImage.raycastTarget = false;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>(FontResource);
        Label(panel.transform, "Heading", heading, font, 26f, Amber, -18f, 34f);
        Label(panel.transform, "Message", message, font, 36f, Color.white, -56f, 46f);
        Label(panel.transform, "Hint", hint, font, 22f, new Color(0.45f, 0.7f, 1f), -106f, 30f);
    }

    static void Label(Transform parent, string name, string text, TMP_FontAsset font, float size, Color color, float y, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(-40f, height);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null)
            tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
    }
}
