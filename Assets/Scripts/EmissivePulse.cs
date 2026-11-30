using UnityEngine;

// Pulses a renderer's emission colour (e.g. warning beacons) without using a real Light.
// Uses a MaterialPropertyBlock so the shared material asset isn't modified.
public class EmissivePulse : MonoBehaviour
{
    [SerializeField, ColorUsage(false, true)] Color emissionColor = new Color(4f, 0.2f, 0.1f);
    [SerializeField] float pulsesPerSecond = 0.8f;
    [SerializeField, Range(0f, 1f)] float minBrightness = 0.08f;
    [SerializeField] float phaseOffset = 0f;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    Renderer rend;
    MaterialPropertyBlock block;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
    }

    void Update()
    {
        if (rend == null || !rend.isVisible) return;
        // Sharp-ish blink: mostly off, quick bright flash, like a rotating beacon.
        float t = Mathf.Repeat(Time.time * pulsesPerSecond + phaseOffset, 1f);
        float k = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 4f);
        rend.GetPropertyBlock(block);
        block.SetColor(EmissionId, emissionColor * Mathf.Lerp(minBrightness, 1f, k));
        rend.SetPropertyBlock(block);
    }
}
