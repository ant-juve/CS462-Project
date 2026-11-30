using UnityEngine;

// Exposed wiring that arcs: throws a burst of sparks with a crackle and a quick flash every few
// seconds (more often as the station gets worse, and right after a tremor). Does nothing while the
// player is far away. Needs a ParticleSystem set up for sparks; the flash light is optional.
[RequireComponent(typeof(ParticleSystem))]
public class SparkEmitter : MonoBehaviour
{
    public Vector2 calmInterval = new Vector2(6f, 12f);
    public Vector2 panicInterval = new Vector2(1.5f, 4f);
    public Vector2Int burstSize = new Vector2Int(12, 35);
    [Tooltip("Only sparks when the player is this close")]
    public float activeDistance = 30f;
    [Tooltip("Reacts to station tremors within this distance")]
    public float tremorRadius = 25f;

    [Header("Flash")]
    public Light flash;
    public float flashIntensity = 4f;
    public float flashTime = 0.1f;

    [Header("Audio")]
    [Range(0f, 1f)] public float volume = 0.55f;
    public float audibleDistance = 18f;

    ParticleSystem ps;
    AudioSource source;
    float nextBurst;
    float flashTimer;
    float pendingBurst = -1f;
    static Transform listener;

    void Awake()
    {
        ps = GetComponent<ParticleSystem>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = audibleDistance;
        if (flash != null) flash.enabled = false;
    }

    void OnEnable()
    {
        StationTremor.Tremor += OnTremor;
        Schedule();
    }

    void OnDisable()
    {
        StationTremor.Tremor -= OnTremor;
        if (flash != null) flash.enabled = false;
    }

    static float Intensity
    {
        get { return StationTremor.Instance != null ? StationTremor.Instance.Intensity : 0f; }
    }

    void Schedule()
    {
        float i = Intensity;
        nextBurst = Time.time + Random.Range(Mathf.Lerp(calmInterval.x, panicInterval.x, i),
                                             Mathf.Lerp(calmInterval.y, panicInterval.y, i));
    }

    bool PlayerNear(float distance)
    {
        if (listener == null)
        {
            AudioListener l = FindFirstObjectByType<AudioListener>();
            if (l == null) return false;
            listener = l.transform;
        }
        return (listener.position - transform.position).sqrMagnitude < distance * distance;
    }

    void OnTremor(Vector3 origin, float strength)
    {
        if ((origin - transform.position).sqrMagnitude > tremorRadius * tremorRadius) return;
        // Short random delay so several emitters don't all fire on the same frame
        pendingBurst = Time.time + Random.Range(0.1f, 0.6f);
    }

    void Update()
    {
        if (flashTimer > 0f && flash != null)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f)
                flash.enabled = false;
            else
                flash.intensity = flashIntensity * (flashTimer / flashTime) * Random.Range(0.5f, 1f);
        }

        if (pendingBurst > 0f && Time.time >= pendingBurst)
        {
            pendingBurst = -1f;
            Burst(1.6f);
        }

        if (Time.time >= nextBurst)
        {
            Schedule();
            if (PlayerNear(activeDistance))
                Burst(Random.value < 0.25f ? 0.4f : 1f); // sometimes just a small fizz
        }
    }

    public void Burst(float scale)
    {
        ps.Emit(Mathf.RoundToInt(Random.Range(burstSize.x, burstSize.y + 1) * scale));

        source.pitch = Random.Range(0.85f, 1.25f);
        source.PlayOneShot(CatastropheAudio.Crackle, volume * Mathf.Clamp01(0.4f + scale * 0.5f));

        if (flash != null)
        {
            flash.enabled = true;
            flashTimer = flashTime * Mathf.Clamp(scale, 0.5f, 1.5f);
        }
    }
}
