using UnityEngine;
using TMPro;

// A terminal screen that types out pages of text and glitches now and then: characters scramble,
// the text jumps sideways and the brightness stutters. Used for the robotics lab's diagnostic wall
// and the tech's last log. Does nothing while it's off-screen.
[RequireComponent(typeof(TMP_Text))]
public class GlitchScreen : MonoBehaviour
{
    [TextArea(3, 14)] public string[] pages;
    [Tooltip("Characters typed per second")]
    public float typeSpeed = 45f;
    [Tooltip("Seconds a finished page stays up before the next one")]
    public float holdTime = 7f;
    [Tooltip("Glitches per second, on average")]
    public float glitchRate = 0.25f;
    [Tooltip("Optional screen backing that flickers with glitches")]
    public Renderer screenGlow;
    [ColorUsage(false, true)] public Color glowColor = new Color(0.05f, 0.25f, 0.18f);

    const string GlitchChars = "#$%&@!?/\\|=+*01";
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    TMP_Text text;
    Renderer textRenderer;
    MaterialPropertyBlock block;
    int page;
    float shown;
    float holdTimer;
    float glitchTimer;
    Vector3 basePosition;
    string current;

    void Awake()
    {
        text = GetComponent<TMP_Text>();
        textRenderer = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        basePosition = transform.localPosition;
        if (pages == null || pages.Length == 0) pages = new[] { text.text };
        ShowPage(0);
    }

    void ShowPage(int index)
    {
        page = index % pages.Length;
        current = pages[page];
        text.text = current;
        text.maxVisibleCharacters = 0;
        shown = 0f;
        holdTimer = 0f;
    }

    void Update()
    {
        if (textRenderer != null && !textRenderer.isVisible) return;

        int length = current.Length;
        if (shown < length)
        {
            shown += typeSpeed * Time.deltaTime;
            text.maxVisibleCharacters = Mathf.Min(length, Mathf.FloorToInt(shown));
        }
        else
        {
            holdTimer += Time.deltaTime;
            if (holdTimer >= holdTime) ShowPage(page + 1);
        }

        if (glitchTimer > 0f)
        {
            glitchTimer -= Time.deltaTime;
            if (glitchTimer <= 0f) EndGlitch();
        }
        else if (Random.value < glitchRate * Time.deltaTime)
        {
            StartGlitch();
        }
    }

    void StartGlitch()
    {
        glitchTimer = Random.Range(0.06f, 0.22f);

        char[] chars = current.ToCharArray();
        int swaps = Mathf.Max(2, chars.Length / 12);
        for (int i = 0; i < swaps; i++)
        {
            int k = Random.Range(0, chars.Length);
            if (chars[k] != '\n' && chars[k] != ' ' && !InsideTag(chars, k))
                chars[k] = GlitchChars[Random.Range(0, GlitchChars.Length)];
        }
        text.text = new string(chars);
        transform.localPosition = basePosition + transform.parent.InverseTransformDirection(transform.right) * Random.Range(-0.02f, 0.02f);
        text.alpha = Random.Range(0.35f, 1f);
        SetGlow(Random.Range(0.3f, 1.8f));
    }

    // True if index k is part of a rich-text tag like <color=#FF4A3A>, which must never be scrambled
    static bool InsideTag(char[] chars, int k)
    {
        if (chars[k] == '<' || chars[k] == '>') return true;
        for (int i = k - 1; i >= 0; i--)
        {
            if (chars[i] == '>') return false;
            if (chars[i] == '<') return true;
        }
        return false;
    }

    void EndGlitch()
    {
        text.text = current;
        transform.localPosition = basePosition;
        text.alpha = 1f;
        SetGlow(1f);
    }

    void SetGlow(float k)
    {
        if (screenGlow == null) return;
        screenGlow.GetPropertyBlock(block);
        block.SetColor(EmissionId, glowColor * k);
        screenGlow.SetPropertyBlock(block);
    }
}
