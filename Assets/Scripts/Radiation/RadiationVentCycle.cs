using UnityEngine;

// A ruptured coolant line that blows radioactive steam on a cycle. Put it next to an Area (or Point)
// RadiationSource: the source's Dose Rate is the strength at full blast, and between blasts it drops
// to nothing. Each cycle goes quiet -> warning (sputtering hiss, amber light) -> venting (full rate,
// plume, green light), so a player who watches and listens can time a run past it.
[RequireComponent(typeof(RadiationSource))]
public class RadiationVentCycle : MonoBehaviour
{
    public enum Phase { Quiet, Warning, Venting }

    [Header("Timing (seconds)")]
    public float quietTime = 5f;
    public float warningTime = 1.5f;
    public float ventTime = 3.5f;
    [Tooltip("How long the dose takes to build up at the start of a blast and die off at the end")]
    public float rampTime = 0.4f;
    [Tooltip("Shifts where in the cycle this vent starts, so neighbouring vents don't fire together")]
    public float startOffset = 0f;

    [Header("Effects (optional)")]
    [Tooltip("Plays while venting")]
    public ParticleSystem plume;
    [Tooltip("Blinks amber during the warning and glows green while venting")]
    public Light ventLight;
    public Color warningColor = new Color(1f, 0.55f, 0.1f);
    public Color ventColor = new Color(0.35f, 1f, 0.25f);
    public float lightIntensity = 4f;

    [Header("Audio")]
    [Range(0f, 1f)] public float volume = 0.6f;
    public float audibleDistance = 18f;

    public Phase CurrentPhase { get; private set; }
    // 0 while quiet, 1 at full blast
    public float Intensity { get; private set; }

    private RadiationSource source;
    private float peakRate;
    private float timer;
    private AudioSource hiss;

    void Awake()
    {
        source = GetComponent<RadiationSource>();
        peakRate = source.doseRate;
        source.doseRate = 0f;
        timer = startOffset;

        hiss = gameObject.AddComponent<AudioSource>();
        hiss.clip = CatastropheAudio.Hiss;
        hiss.loop = true;
        hiss.playOnAwake = false;
        hiss.spatialBlend = 1f;
        hiss.rolloffMode = AudioRolloffMode.Linear;
        hiss.minDistance = 1f;
        hiss.maxDistance = audibleDistance;
        hiss.volume = 0f;
        hiss.Play();

        if (plume != null)
            plume.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    void OnDisable()
    {
        if (source != null)
            source.doseRate = 0f;
    }

    void Update()
    {
        float cycle = quietTime + warningTime + ventTime;
        if (cycle <= 0f)
            return;

        timer += Time.deltaTime;
        float t = Mathf.Repeat(timer, cycle);

        Phase phase;
        float intensity = 0f;
        if (t < quietTime)
            phase = Phase.Quiet;
        else if (t < quietTime + warningTime)
            phase = Phase.Warning;
        else
        {
            phase = Phase.Venting;
            float into = t - quietTime - warningTime;
            float left = ventTime - into;
            float ramp = Mathf.Max(rampTime, 0.01f);
            intensity = Mathf.Clamp01(Mathf.Min(into, left) / ramp);
        }

        CurrentPhase = phase;
        Intensity = intensity;
        source.doseRate = peakRate * intensity;

        if (plume != null)
        {
            if (phase == Phase.Venting && !plume.isEmitting)
                plume.Play(true);
            else if (phase != Phase.Venting && plume.isEmitting)
                plume.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        UpdateLight(phase, t);
        UpdateAudio(phase, intensity);
    }

    void UpdateLight(Phase phase, float t)
    {
        if (ventLight == null)
            return;

        switch (phase)
        {
            case Phase.Quiet:
                ventLight.color = ventColor;
                ventLight.intensity = lightIntensity * 0.08f;
                break;
            case Phase.Warning:
                // Fast amber blink, so the player sees it coming
                ventLight.color = warningColor;
                ventLight.intensity = Mathf.Repeat(t * 6f, 1f) < 0.5f ? lightIntensity : lightIntensity * 0.1f;
                break;
            default:
                ventLight.color = ventColor;
                ventLight.intensity = lightIntensity * (0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 12f, 0.4f));
                break;
        }
    }

    void UpdateAudio(Phase phase, float intensity)
    {
        float target = phase == Phase.Venting ? volume * Mathf.Max(intensity, 0.3f)
                     : phase == Phase.Warning ? volume * 0.35f * Mathf.PerlinNoise(Time.time * 9f, 1.3f) // sputtering
                     : volume * 0.05f;
        hiss.volume = Mathf.MoveTowards(hiss.volume, target, Time.deltaTime * 3f);
        hiss.pitch = phase == Phase.Venting ? 0.9f : 1.15f;
    }
}
