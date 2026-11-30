using UnityEngine;

// Amber warning beacon: a glowing dome with light beams that sweep around while it is switched on.
// EmergencyLighting switches it on when the power starts failing. It spins up and down smoothly
// and its lights are fully disabled while it is off, so an idle beacon costs nothing.
public class RotatingBeacon : MonoBehaviour
{
    public Transform rotor;
    public Light[] beams;
    public Renderer dome;

    [ColorUsage(false, true)] public Color domeEmission = new Color(2.6f, 0.42f, 0f); // keep G low: no tonemapping, so bright values clip toward yellow
    [ColorUsage(false, true)] public Color domeOffEmission = new Color(0.04f, 0.008f, 0f);
    public float rpm = 80f;
    public float spinUpTime = 1.2f;
    public float beamIntensity = 8f;
    public bool startActive = false;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock block;
    bool active;
    float speed01 = -1f; // forces the first Apply
    float applied = -1f;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        active = startActive;
        Apply(0f);
        speed01 = 0f;
    }

    public void SetActive(bool on)
    {
        active = on;
    }

    void Update()
    {
        float target = active ? 1f : 0f;
        speed01 = Mathf.MoveTowards(speed01, target, Time.deltaTime / Mathf.Max(0.01f, spinUpTime));

        if (speed01 <= 0f)
        {
            if (applied != 0f) Apply(0f);
            return;
        }

        if (rotor != null)
            rotor.Rotate(0f, rpm * 6f * speed01 * Time.deltaTime, 0f, Space.Self);

        Apply(speed01);
    }

    void Apply(float k)
    {
        if (Mathf.Abs(k - applied) < 0.002f) return;
        applied = k;

        if (beams != null)
        {
            foreach (Light beam in beams)
            {
                if (beam == null) continue;
                beam.intensity = beamIntensity * k;
                beam.enabled = k > 0.001f;
            }
        }

        if (dome != null)
        {
            dome.GetPropertyBlock(block);
            block.SetColor(EmissionId, Color.Lerp(domeOffEmission, domeEmission, k));
            dome.SetPropertyBlock(block);
        }
    }
}
