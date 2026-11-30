using UnityEngine;

// A damaged ceiling light that never works properly, even when the power is fine: it buzzes,
// stutters, cuts out for a few seconds, and sometimes spits sparks when it kicks back on.
// It goes dark with everything else during a blackout. Put it on the Light object, with no
// UnstableLight, under a BlackoutExempt parent so FacilityBlackout doesn't fight it.
[RequireComponent(typeof(Light))]
public class FaultyLight : MonoBehaviour
{
    public Renderer fixtureRenderer;
    public int emissionMaterialIndex = 0;
    public SparkEmitter sparks;
    public FacilityBlackout facilityBlackout;

    [Range(0f, 1f)] public float outageChance = 0.3f;
    [Range(0f, 1f)] public float sparkOnRecoverChance = 0.5f;
    [Range(0f, 1f)] public float buzzVolume = 0.25f;

    enum State { On, Stutter, Dead }

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    Light lightSource;
    float baseIntensity;
    Color baseEmission = Color.white;
    MaterialPropertyBlock block;
    AudioSource buzz;
    State state = State.On;
    float stateEnd;
    float applied = -1f;
    float seed;

    void Awake()
    {
        lightSource = GetComponent<Light>();
        baseIntensity = lightSource.intensity;
        block = new MaterialPropertyBlock();
        seed = Random.value * 100f;

        if (fixtureRenderer != null)
        {
            Material[] mats = fixtureRenderer.sharedMaterials;
            if (emissionMaterialIndex < mats.Length && mats[emissionMaterialIndex] != null &&
                mats[emissionMaterialIndex].HasProperty(EmissionId))
                baseEmission = mats[emissionMaterialIndex].GetColor(EmissionId);
        }

        buzz = gameObject.AddComponent<AudioSource>();
        buzz.clip = CatastropheAudio.Buzz;
        buzz.loop = true;
        buzz.playOnAwake = false;
        buzz.spatialBlend = 1f;
        buzz.rolloffMode = AudioRolloffMode.Linear;
        buzz.minDistance = 0.5f;
        buzz.maxDistance = 9f;
        buzz.volume = 0f;
        buzz.Play();
    }

    void Start()
    {
        if (facilityBlackout == null) facilityBlackout = FindFirstObjectByType<FacilityBlackout>();
    }

    void Update()
    {
        bool blackout = facilityBlackout != null && facilityBlackout.isActiveAndEnabled &&
                        facilityBlackout.Phase == FacilityBlackout.PowerPhase.Blackout;

        if (Time.time >= stateEnd)
            NextState();

        float t = Time.time + seed;
        float b;
        switch (state)
        {
            case State.Stutter:
                b = Mathf.PerlinNoise(t * 30f, 1.3f) > 0.48f ? 1f : 0.04f;
                break;
            case State.Dead:
                b = 0f;
                break;
            default:
                b = 1f - 0.18f * Mathf.PerlinNoise(t * 14f, 7.1f); // tired hum
                break;
        }
        if (blackout) b = 0f;

        Apply(b);
        buzz.volume = buzzVolume * (b > 0.5f ? 1f : 0.15f) * (blackout ? 0f : 1f);
    }

    void NextState()
    {
        State previous = state;
        float r = Random.value;
        if (r < outageChance)
        {
            state = State.Dead;
            stateEnd = Time.time + Random.Range(1.5f, 5f);
        }
        else if (r < outageChance + 0.35f)
        {
            state = State.Stutter;
            stateEnd = Time.time + Random.Range(0.3f, 1.4f);
        }
        else
        {
            state = State.On;
            stateEnd = Time.time + Random.Range(1.5f, 6f);
        }

        if (previous == State.Dead && state != State.Dead && sparks != null && Random.value < sparkOnRecoverChance)
            sparks.Burst(0.8f);
    }

    void Apply(float b)
    {
        if (Mathf.Abs(b - applied) < 0.01f) return;
        applied = b;

        lightSource.intensity = baseIntensity * b;

        if (fixtureRenderer != null)
        {
            fixtureRenderer.GetPropertyBlock(block, emissionMaterialIndex);
            block.SetColor(EmissionId, baseEmission * b);
            fixtureRenderer.SetPropertyBlock(block, emissionMaterialIndex);
        }
    }
}
