using UnityEngine;

// Makes a high-radiation zone look sick: the green lights under it waver and now and then drop out.
// Put it on the zone's root; it finds the Lights among its children. The radiation itself comes from
// a RadiationSource, and the haze from a ParticleSystem set up in the scene.
public class RadiationHaze : MonoBehaviour
{
    [Tooltip("How fast the lights waver")]
    public float flickerSpeed = 3f;
    [Tooltip("How far the lights dip below their set intensity, 0 to 1")]
    [Range(0f, 1f)] public float flickerDepth = 0.6f;
    [Tooltip("Chance per second of a short blackout flicker")]
    public float dropoutChance = 0.4f;

    private Light[] lights;
    private float[] baseIntensity;
    private float[] seeds;
    private float dropoutTimer;

    void Awake()
    {
        lights = GetComponentsInChildren<Light>();
        baseIntensity = new float[lights.Length];
        seeds = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
        {
            baseIntensity[i] = lights[i].intensity;
            seeds[i] = Random.Range(0f, 100f);
        }
    }

    void Update()
    {
        if (Time.deltaTime <= 0f)
            return;

        if (dropoutTimer > 0f)
            dropoutTimer -= Time.deltaTime;
        else if (Random.value < dropoutChance * Time.deltaTime)
            dropoutTimer = Random.Range(0.05f, 0.18f);

        for (int i = 0; i < lights.Length; i++)
        {
            float noise = Mathf.PerlinNoise(seeds[i], Time.time * flickerSpeed);
            float level = 1f - flickerDepth * noise;
            if (dropoutTimer > 0f)
                level *= 0.15f;
            lights[i].intensity = baseIntensity[i] * level;
        }
    }
}
