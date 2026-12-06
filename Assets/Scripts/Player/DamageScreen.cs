using UnityEngine;
using UnityEngine.UI;

// Reddens the screen as the player loses health:
//   - a dark red vignette creeps in from the edges as health drops, closing in further near death
//   - while health is actively draining (a puddle, radiation sickness) the edges flush brighter red,
//     harder the faster it's going; a big single hit flashes the whole screen
//   - at low health the vignette throbs with a heartbeat that speeds up as health runs out
// It's a screen overlay under the HUD, so the health bar and EPD stay readable, and it doesn't need
// post-processing. Added to the player by FirstPersonPlayer.
[RequireComponent(typeof(PlayerHealth))]
public class DamageScreen : MonoBehaviour
{
    [Header("Low health")]
    [Tooltip("Health fraction where the red vignette starts to show")]
    [Range(0f, 1f)] public float startFraction = 0.75f;
    [Tooltip("Vignette strength at 0 health")]
    [Range(0f, 1f)] public float maxVignette = 0.85f;
    [Tooltip("Red tint over the whole screen at 0 health")]
    [Range(0f, 1f)] public float maxTint = 0.1f;
    public Color color = new Color(0.55f, 0f, 0f);

    [Header("Taking damage")]
    [Tooltip("Health lost per second that gives the strongest flush")]
    public float fullFlushRate = 8f;
    [Tooltip("Health lost in one go that counts as a big hit and flashes the screen")]
    public float bigHitDamage = 8f;
    [Tooltip("Seconds for the flush to fade after the damage stops")]
    public float flushFade = 0.8f;

    [Header("Heartbeat")]
    [Tooltip("Health fraction where the heartbeat starts")]
    [Range(0f, 1f)] public float heartbeatFraction = 0.35f;
    [Tooltip("Beats per minute when the heartbeat starts, and at 0 health")]
    public float slowBpm = 70f;
    public float fastBpm = 130f;
    [Range(0f, 1f)] public float heartbeatStrength = 0.25f;

    private PlayerHealth health;
    private Image vignette;
    private Image tint;
    private float lastHealth;
    private float flush;       // 0..1, from health draining
    private float flash;       // 0..1, from a big hit
    private float beatPhase;

    void Start()
    {
        health = GetComponent<PlayerHealth>();
        lastHealth = health.Health;
        BuildUI();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
            return; // paused: hold the current look

        // How fast health is going down right now
        float lost = Mathf.Max(0f, lastHealth - health.Health);
        lastHealth = health.Health;
        float rate = lost / dt;
        float flushTarget = Mathf.Clamp01(rate / Mathf.Max(fullFlushRate, 0.01f));
        flush = flushTarget > flush
            ? Mathf.MoveTowards(flush, flushTarget, dt * 6f)        // comes on quickly
            : Mathf.MoveTowards(flush, flushTarget, dt / Mathf.Max(flushFade, 0.01f));
        if (lost >= bigHitDamage)
            flash = 1f;
        flash = Mathf.MoveTowards(flash, 0f, dt * 2.5f);

        float fraction = health.IsDead ? 0f : health.Fraction;
        float low = 1f - Mathf.Clamp01(fraction / Mathf.Max(startFraction, 0.01f));

        // Heartbeat: a double thump ("lub-dub") each beat, faster as health runs out
        float beat = 0f;
        if (fraction < heartbeatFraction && !health.IsDead)
        {
            float urgency = 1f - fraction / Mathf.Max(heartbeatFraction, 0.01f);
            beatPhase = Mathf.Repeat(beatPhase + dt * Mathf.Lerp(slowBpm, fastBpm, urgency) / 60f, 1f);
            beat = Thump(beatPhase, 0f) + 0.6f * Thump(beatPhase, 0.18f);
            beat *= Mathf.Lerp(0.5f, 1f, urgency);
        }

        float edge = maxVignette * Mathf.Pow(low, 0.8f) + 0.45f * flush + heartbeatStrength * beat;
        vignette.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(edge));
        float wash = maxTint * low * low + 0.05f * flush + 0.15f * flash;
        tint.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(wash));
    }

    // A quick swell and fade starting at `start` in the beat
    static float Thump(float phase, float start)
    {
        float t = (phase - start) / 0.14f;
        if (t < 0f || t > 1f)
            return 0f;
        return Mathf.Sin(t * Mathf.PI);
    }

    void BuildUI()
    {
        GameObject canvasObject = new GameObject("DamageScreenCanvas", typeof(Canvas));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -2; // under the HUD (health bar, EPD) and the pause menu

        tint = FullScreenImage("Tint", canvasObject.transform, null);
        vignette = FullScreenImage("Vignette", canvasObject.transform, VignetteSprite());
        tint.color = Color.clear;
        vignette.color = Color.clear;
    }

    static Image FullScreenImage(string name, Transform parent, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    // White with alpha rising from clear in the middle to solid at the edges; stretched to the screen,
    // so it hugs a widescreen frame
    static Sprite VignetteSprite()
    {
        const int Size = 256;
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            name = "DamageVignette"
        };
        Color32[] pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size * 2f - 1f;
                float v = (y + 0.5f) / Size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v) / 1.4142f; // 0 center, 1 corners
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, r));
                a = Mathf.Pow(a, 1.6f);
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f));
    }
}
