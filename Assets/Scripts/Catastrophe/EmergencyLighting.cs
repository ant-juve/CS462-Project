using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Station emergency system. When FacilityBlackout reports the power failing, it:
//  - turns on dim red emergency lamps (half strength while flickering, full during the blackout)
//    that stutter on and then slowly "breathe", like battery backup lighting,
//  - spins up every RotatingBeacon in the scene,
//  - sounds an alarm klaxon,
//  - darkens the screen edges.
// Everything fades back out when power returns. Put it on a parent object with BlackoutExempt,
// so FacilityBlackout doesn't also try to control these lights.
public class EmergencyLighting : MonoBehaviour
{
    public FacilityBlackout facilityBlackout;

    [Header("Emergency lamps")]
    [Tooltip("Material on the lamp lenses. A runtime copy is made, so the asset is never changed")]
    public Material lampGlowMaterial;
    public float lampIntensity = 2.5f;
    [ColorUsage(false, true)] public Color lampEmission = new Color(3.2f, 0.06f, 0.02f); // keep G/B low so it stays red after clipping
    [Tooltip("Lamp strength while the power is flickering, before the full blackout")]
    [Range(0f, 1f)] public float flickerPhaseStrength = 0.5f;
    [Tooltip("Slow breathing pulse: cycles per second and how much it dims")]
    public float breathSpeed = 0.35f;
    [Range(0f, 1f)] public float breathDepth = 0.35f;
    public float startupStutterTime = 0.7f;
    public float fadeOutTime = 1.5f;

    [Header("Alarm")]
    public bool playKlaxon = true;
    [Range(0f, 1f)] public float klaxonVolume = 0.3f;
    public int klaxonRepeats = 3;

    [Header("Screen")]
    [Tooltip("Global volume whose vignette darkens during emergencies (optional)")]
    public Volume postVolume;
    public float emergencyVignette = 0.45f;

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    Light[] lamps;
    RotatingBeacon[] beacons;
    Material glowMaterial;
    AudioSource klaxonSource;
    Vignette vignette;
    float baseVignette;

    bool active;
    float level;
    float appliedLevel = -1f;
    float stutterTimer;
    Coroutine klaxonRoutine;

    void Start()
    {
        if (facilityBlackout == null)
            facilityBlackout = FindFirstObjectByType<FacilityBlackout>();

        // Beacons can live anywhere in the scene (e.g. the spawn room's exit beacons)
        beacons = FindObjectsByType<RotatingBeacon>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // Lamps are the point lights that aren't part of a beacon
        var lampList = new System.Collections.Generic.List<Light>();
        foreach (Light l in GetComponentsInChildren<Light>(true))
            if (l.GetComponentInParent<RotatingBeacon>() == null && l.GetComponentInParent<FaultyLight>() == null &&
                l.GetComponentInParent<SparkEmitter>() == null)
                lampList.Add(l);
        lamps = lampList.ToArray();

        if (lampGlowMaterial != null)
        {
            glowMaterial = new Material(lampGlowMaterial);
            glowMaterial.name = lampGlowMaterial.name + " (Runtime)";
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == lampGlowMaterial) { mats[i] = glowMaterial; changed = true; }
                if (changed) r.sharedMaterials = mats;
            }
        }

        klaxonSource = gameObject.AddComponent<AudioSource>();
        klaxonSource.playOnAwake = false;
        klaxonSource.spatialBlend = 0f;

        if (postVolume != null && postVolume.profile.TryGet(out vignette))
            baseVignette = vignette.intensity.value;

        Apply(0f);
    }

    void Update()
    {
        bool running = facilityBlackout != null && facilityBlackout.isActiveAndEnabled;
        FacilityBlackout.PowerPhase phase = running ? facilityBlackout.Phase : FacilityBlackout.PowerPhase.Stable;
        bool want = phase != FacilityBlackout.PowerPhase.Stable;

        if (want && !active)
        {
            active = true;
            stutterTimer = 0f;
            foreach (RotatingBeacon b in beacons) if (b != null) b.SetActive(true);
            if (playKlaxon && klaxonRoutine == null) klaxonRoutine = StartCoroutine(SoundKlaxon());
        }
        else if (!want && active)
        {
            active = false;
            foreach (RotatingBeacon b in beacons) if (b != null) b.SetActive(false);
        }

        if (active)
        {
            stutterTimer += Time.deltaTime;
            float strength = phase == FacilityBlackout.PowerPhase.Blackout ? 1f : flickerPhaseStrength;
            float breath = 1f - breathDepth * (0.5f + 0.5f * Mathf.Sin(Time.time * breathSpeed * 2f * Mathf.PI));
            float target = strength * breath;

            if (stutterTimer < startupStutterTime)
                target *= Mathf.PerlinNoise(Time.time * 22f, 3.7f) > 0.5f ? 1f : 0.05f;

            // Ease between strengths so the step up at blackout isn't a hard pop
            level = stutterTimer < startupStutterTime ? target : Mathf.MoveTowards(level, target, Time.deltaTime * 2f);
        }
        else
        {
            level = Mathf.MoveTowards(level, 0f, Time.deltaTime / Mathf.Max(0.01f, fadeOutTime));
        }

        Apply(level);
    }

    IEnumerator SoundKlaxon()
    {
        AudioClip clip = CatastropheAudio.Klaxon;
        for (int i = 0; i < klaxonRepeats; i++)
        {
            klaxonSource.PlayOneShot(clip, klaxonVolume);
            yield return new WaitForSeconds(clip.length * 0.95f);
        }
        klaxonRoutine = null;
    }

    void Apply(float k)
    {
        if (Mathf.Abs(k - appliedLevel) < 0.002f) return;
        appliedLevel = k;

        foreach (Light l in lamps)
        {
            if (l == null) continue;
            l.intensity = lampIntensity * k;
            l.enabled = k > 0.001f;
        }

        if (glowMaterial != null)
            glowMaterial.SetColor(EmissionId, lampEmission * Mathf.Max(k, 0.015f));

        if (vignette != null)
            vignette.intensity.value = Mathf.Lerp(baseVignette, emergencyVignette, Mathf.Clamp01(k * 1.5f));
    }

    void OnDisable()
    {
        Apply(0f);
    }

    void OnDestroy()
    {
        if (glowMaterial != null) Destroy(glowMaterial);
    }
}
