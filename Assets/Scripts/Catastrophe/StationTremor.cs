using UnityEngine;
using Unity.Cinemachine;

// Makes the station feel like it's coming apart, and gets worse the longer you survive.
// Every so often (more often as things escalate) the station shudders: the camera shakes, a deep
// structural rumble plays, dust falls from the ceiling, and nearby sparks and steam vents react.
// The power failing always causes a jolt, and the blackout itself hits with a loud metal clang.
//
// Intensity (0-1) climbs with time played and with every blackout survived. Sparks and steam read it too.
public class StationTremor : MonoBehaviour
{
    public static StationTremor Instance { get; private set; }

    // Origin (player position) and strength 0-1
    public static event System.Action<Vector3, float> Tremor;

    public FacilityBlackout facilityBlackout;
    [Tooltip("The player camera's noise component (PlayerFollowCamera)")]
    public CinemachineBasicMultiChannelPerlin cameraNoise;
    public Transform player;
    [Tooltip("Dust that falls from the ceiling, moved above the player for each tremor")]
    public ParticleSystem dust;

    [Header("Escalation")]
    [Tooltip("Minutes of play until the station reaches full intensity on time alone")]
    public float minutesToFull = 12f;
    [Tooltip("Extra intensity added by each blackout")]
    public float intensityPerBlackout = 0.15f;

    [Header("Random tremors (seconds between them)")]
    public Vector2 calmInterval = new Vector2(40f, 70f);
    public Vector2 panicInterval = new Vector2(12f, 22f);

    [Header("Camera shake")]
    public float shakeAmplitude = 2.2f;
    public float shakeFrequency = 5f;
    public float shakeDuration = 1.8f;

    [Header("Audio")]
    [Range(0f, 1f)] public float rumbleVolume = 0.85f;
    [Range(0f, 1f)] public float clangVolume = 0.6f;

    public float Intensity { get; private set; }

    float elapsed;
    float nextTremor;
    float baseAmplitude, baseFrequency;
    float shakeTime, shakeLength, shakeStrength;
    bool shaking;
    AudioSource source;

    void OnEnable()
    {
        Instance = this;
        FacilityBlackout.PhaseChanged += OnPhaseChanged;
    }

    void OnDisable()
    {
        FacilityBlackout.PhaseChanged -= OnPhaseChanged;
        if (Instance == this) Instance = null;
        StopShake();
    }

    void Start()
    {
        if (facilityBlackout == null) facilityBlackout = FindFirstObjectByType<FacilityBlackout>();
        if (cameraNoise == null) cameraNoise = FindFirstObjectByType<CinemachineBasicMultiChannelPerlin>();
        if (player == null)
        {
            GameObject p = GameObject.Find("PlayerCapsule");
            if (p != null) player = p.transform;
        }

        if (cameraNoise != null)
        {
            baseAmplitude = cameraNoise.AmplitudeGain;
            baseFrequency = cameraNoise.FrequencyGain;
        }

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        ScheduleNext();
    }

    bool Running
    {
        // FacilityBlackout is switched off while the opening warnings are on screen
        get { return facilityBlackout == null || facilityBlackout.isActiveAndEnabled; }
    }

    void OnPhaseChanged(FacilityBlackout.PowerPhase phase)
    {
        if (!Running) return;
        if (phase == FacilityBlackout.PowerPhase.Unstable)
            Trigger(0.45f, false);
        else if (phase == FacilityBlackout.PowerPhase.Blackout)
            Trigger(1f, true);
    }

    void Update()
    {
        if (Running)
        {
            elapsed += Time.deltaTime;
            int blackouts = facilityBlackout != null ? facilityBlackout.CompletedBlackouts : 0;
            Intensity = Mathf.Clamp01(elapsed / Mathf.Max(1f, minutesToFull * 60f) + blackouts * intensityPerBlackout);

            if (Time.time >= nextTremor)
            {
                float strength = Random.Range(0.3f, 0.7f) * Mathf.Lerp(0.8f, 1.3f, Intensity);
                Trigger(Mathf.Clamp01(strength), Random.value < Intensity * 0.4f);
                ScheduleNext();
            }
        }

        UpdateShake();
    }

    void ScheduleNext()
    {
        float min = Mathf.Lerp(calmInterval.x, panicInterval.x, Intensity);
        float max = Mathf.Lerp(calmInterval.y, panicInterval.y, Intensity);
        nextTremor = Time.time + Random.Range(min, max);
    }

    public void Trigger(float strength, bool withClang)
    {
        strength = Mathf.Clamp01(strength);

        // Don't let a small tremor cut a big one short
        float remaining = shaking ? shakeStrength * (1f - shakeTime / shakeLength) : 0f;
        shakeStrength = Mathf.Max(strength, remaining);
        shakeLength = shakeDuration * (0.6f + 0.7f * shakeStrength);
        shakeTime = 0f;
        shaking = true;

        if (source != null)
        {
            source.pitch = Random.Range(0.85f, 1.1f);
            source.PlayOneShot(CatastropheAudio.Rumble, rumbleVolume * Mathf.Lerp(0.5f, 1f, strength));
            if (withClang)
                source.PlayOneShot(CatastropheAudio.Clang, clangVolume * strength);
        }

        Vector3 origin = player != null ? player.position : transform.position;

        if (dust != null)
        {
            dust.transform.position = origin + Vector3.up * 3.2f;
            dust.Emit(Mathf.RoundToInt(Mathf.Lerp(25f, 110f, strength)));
        }

        if (Tremor != null) Tremor(origin, strength);
    }

    void UpdateShake()
    {
        if (!shaking || cameraNoise == null) return;

        shakeTime += Time.deltaTime;
        float t = shakeTime / shakeLength;
        if (t >= 1f)
        {
            StopShake();
            return;
        }

        // Quick hit, long rolling decay
        float env = Mathf.Clamp01(shakeTime / 0.12f) * (1f - t) * (1f - t);
        cameraNoise.AmplitudeGain = baseAmplitude + shakeAmplitude * shakeStrength * env;
        cameraNoise.FrequencyGain = Mathf.Lerp(baseFrequency, shakeFrequency, Mathf.Clamp01(env * 3f));
    }

    void StopShake()
    {
        shaking = false;
        if (cameraNoise != null && (baseAmplitude > 0f || baseFrequency > 0f))
        {
            cameraNoise.AmplitudeGain = baseAmplitude;
            cameraNoise.FrequencyGain = baseFrequency;
        }
    }
}
