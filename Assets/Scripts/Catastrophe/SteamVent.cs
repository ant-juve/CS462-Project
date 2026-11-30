using UnityEngine;

// A ruptured pipe venting steam. Hisses constantly, puffs harder every few seconds and right after
// a tremor, and vents more as the station gets worse. Needs a looping ParticleSystem set up for steam.
[RequireComponent(typeof(ParticleSystem))]
public class SteamVent : MonoBehaviour
{
    public float calmRate = 14f;
    public float panicRate = 32f;
    public Vector2 puffInterval = new Vector2(5f, 12f);
    public float puffDuration = 1.2f;
    public float puffMultiplier = 3f;
    public float tremorRadius = 25f;

    [Header("Audio")]
    [Range(0f, 1f)] public float volume = 0.35f;
    public float audibleDistance = 14f;

    ParticleSystem ps;
    ParticleSystem.EmissionModule emission;
    AudioSource source;
    float nextPuff;
    float puffTimer;

    void Awake()
    {
        ps = GetComponent<ParticleSystem>();
        emission = ps.emission;

        source = gameObject.AddComponent<AudioSource>();
        source.clip = CatastropheAudio.Hiss;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = audibleDistance;
        source.volume = volume * 0.5f;
        source.time = Random.Range(0f, source.clip.length * 0.9f);
        source.Play();

        nextPuff = Time.time + Random.Range(puffInterval.x, puffInterval.y);
    }

    void OnEnable() { StationTremor.Tremor += OnTremor; }
    void OnDisable() { StationTremor.Tremor -= OnTremor; }

    void OnTremor(Vector3 origin, float strength)
    {
        if ((origin - transform.position).sqrMagnitude < tremorRadius * tremorRadius)
            puffTimer = puffDuration * (1f + strength);
    }

    void Update()
    {
        if (Time.time >= nextPuff)
        {
            puffTimer = puffDuration;
            nextPuff = Time.time + Random.Range(puffInterval.x, puffInterval.y);
        }

        float intensity = StationTremor.Instance != null ? StationTremor.Instance.Intensity : 0f;
        float puff = 0f;
        if (puffTimer > 0f)
        {
            puffTimer -= Time.deltaTime;
            puff = Mathf.Clamp01(puffTimer / 0.4f); // drop off over the last 0.4s
        }

        emission.rateOverTime = Mathf.Lerp(calmRate, panicRate, intensity) * Mathf.Lerp(1f, puffMultiplier, puff);
        source.volume = volume * Mathf.Lerp(0.5f, 1f, puff);
    }
}
