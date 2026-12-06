using UnityEngine;

// Makes the player cough as their radiation dose builds up. Nothing below the Dosimeter's
// warning level; from there, coughing fits come more often and last longer the closer the dose
// gets to lethal. FirstPersonArms listens to FitStarted/Coughed to raise a fist to the mouth and
// jolt the head. Each cough is heard (a synthesized cough, louder the worse it gets), and past the
// danger dose it's loud enough for nearby robots to hear and come looking (PlayerNoise).
// Added to the player by FirstPersonPlayer.
public class PlayerCough : MonoBehaviour
{
    [Header("How often")]
    [Tooltip("Seconds between coughing fits right at the warning dose")]
    public float intervalAtWarning = 15f;
    [Tooltip("Seconds between coughing fits at the lethal dose")]
    public float intervalAtLethal = 4f;
    [Tooltip("Most coughs in one fit, reached at the lethal dose")]
    public int maxCoughsPerFit = 6;
    [Tooltip("Pause at the start of a fit before the first cough, so the fist can come up to the mouth")]
    public float leadIn = 0.3f;

    [Header("Sound")]
    [Tooltip("Cough volume at the warning dose, and at lethal")]
    [Range(0f, 1f)] public float volumeAtWarning = 0.3f;
    [Range(0f, 1f)] public float volumeAtLethal = 1f;
    [Tooltip("How far away robots can hear a cough just past the danger dose, and at lethal, in meters. " +
             "Below the danger dose coughs are muffled and nothing hears them")]
    public float heardFromAtDanger = 10f;
    public float heardFromAtLethal = 22f;

    // True from the start of a fit until its last cough finishes
    public bool InFit { get; private set; }
    // How bad the coughing is: 0 below the warning dose, rising to 1 at lethal. Drives how often
    // and how long the fits are, and (in FirstPersonArms) how hard the head jerks
    public float Severity { get; private set; }
    public event System.Action FitStarted;
    public event System.Action Coughed;

    private Dosimeter dosimeter;
    private AudioSource voice;
    private static AudioClip[] coughClips;

    private float nextFitTimer = -1f; // counts down to the next fit; negative while dose is below warning
    private int coughsLeft;
    private float nextCoughTimer;     // until the next cough, or until the fit ends after the last one

    void Awake()
    {
        dosimeter = GetComponentInParent<Dosimeter>();

        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f; // your own cough: the same in both ears
    }

    void Update()
    {
        if (dosimeter == null || PauseMenuController.IsPaused)
            return;

        float dose = dosimeter.TotalDose;
        Severity = dose < dosimeter.doseWarning ? 0f : Mathf.InverseLerp(dosimeter.doseWarning, dosimeter.doseLethal, dose);

        if (InFit)
        {
            UpdateFit();
            return;
        }

        if (dose < dosimeter.doseWarning)
        {
            nextFitTimer = -1f;
            return;
        }

        // First fit comes a few seconds after crossing the warning level, so the player notices the link
        if (nextFitTimer < 0f)
            nextFitTimer = Random.Range(2f, 5f);

        nextFitTimer -= Time.deltaTime;
        if (nextFitTimer <= 0f)
            StartFit(Severity);
    }

    void UpdateFit()
    {
        nextCoughTimer -= Time.deltaTime;
        if (nextCoughTimer > 0f)
            return;

        if (coughsLeft > 0)
            Cough();
        else
            InFit = false;
    }

    void StartFit(float severity)
    {
        int most = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1f, maxCoughsPerFit, severity)));
        coughsLeft = Random.Range(Mathf.Max(1, most - 1), most + 1);
        nextCoughTimer = leadIn;
        InFit = true;

        float interval = Mathf.Lerp(intervalAtWarning, intervalAtLethal, severity);
        nextFitTimer = interval * Random.Range(0.7f, 1.3f);
        FitStarted?.Invoke();
    }

    void Cough()
    {
        float length = Random.Range(0.4f, 0.5f); // how long one cough lasts
        coughsLeft--;
        // Coughs in a fit run together; worse dose, less time to catch a breath between them.
        // After the last one, wait for it to finish before ending the fit
        float gap = length * Random.Range(0.75f, 0.9f) * Mathf.Lerp(1f, 0.7f, Severity);
        nextCoughTimer = coughsLeft > 0 ? Mathf.Max(0.25f, gap) : length;
        Coughed?.Invoke();

        AudioClip[] clips = CoughClips();
        voice.pitch = Random.Range(0.92f, 1.08f);
        voice.PlayOneShot(clips[Random.Range(0, clips.Length)], Mathf.Lerp(volumeAtWarning, volumeAtLethal, Severity));

        if (dosimeter.TotalDose >= dosimeter.doseDanger)
        {
            float t = Mathf.InverseLerp(dosimeter.doseDanger, dosimeter.doseLethal, dosimeter.TotalDose);
            PlayerNoise.Emit(transform.position, Mathf.Lerp(heardFromAtDanger, heardFromAtLethal, t));
        }
    }

    // A few different coughs so they don't repeat: a hard, throaty bark of breathy noise shaped by a
    // couple of vocal resonances, with a little rough voicing at the start, then a rasp trailing off
    static AudioClip[] CoughClips()
    {
        if (coughClips != null)
            return coughClips;

        coughClips = new AudioClip[4];
        for (int v = 0; v < coughClips.Length; v++)
            coughClips[v] = MakeCough(v);
        return coughClips;
    }

    static AudioClip MakeCough(int variant)
    {
        int sampleRate = AudioSettings.outputSampleRate;
        System.Random random = new System.Random(4620 + variant * 17);
        float length = 0.32f + 0.05f * variant;
        float formant1 = 420f + 60f * variant;  // throat
        float formant2 = 1350f + 120f * variant; // mouth
        float voicePitch = 105f + 12f * variant;
        float[] samples = new float[Mathf.CeilToInt(length * sampleRate)];

        // Two resonant band-pass filters (state-variable) for the formants
        float low1 = 0f, band1 = 0f, low2 = 0f, band2 = 0f;
        float f1 = 2f * Mathf.Sin(Mathf.PI * formant1 / sampleRate);
        float f2 = 2f * Mathf.Sin(Mathf.PI * formant2 / sampleRate);
        const float Damp = 0.35f;
        float phase = 0f;
        float peak = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / sampleRate;
            float noise = (float)random.NextDouble() * 2f - 1f;

            // Rough voicing in the first ~80 ms: a buzzy pulse train, slightly unsteady
            phase += voicePitch * (1f + 0.04f * noise) / sampleRate;
            float pulse = Mathf.Repeat(phase, 1f) < 0.25f ? 1f : -0.33f;
            float voiced = pulse * Mathf.Exp(-t / 0.05f) * 0.6f;
            float source = noise + voiced;

            low1 += f1 * band1; float high1 = source - low1 - Damp * band1; band1 += f1 * high1;
            low2 += f2 * band2; float high2 = source - low2 - Damp * band2; band2 += f2 * high2;
            float shaped = band1 * 0.9f + band2 * 0.6f + noise * 0.08f;

            // Sharp burst as the glottis opens, a fast fall, then a softer rasp trailing off
            float attack = Mathf.Clamp01(t / 0.008f);
            float body = Mathf.Exp(-t / 0.07f);
            float tail = 0.25f * Mathf.Exp(-t / 0.16f) * (0.7f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI * 38f));
            float end = Mathf.Clamp01((length - t) / 0.03f);
            samples[i] = shaped * attack * (body + tail) * end;
            peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
        }

        float gain = peak > 0f ? 0.9f / peak : 1f;
        for (int i = 0; i < samples.Length; i++)
            samples[i] *= gain;

        AudioClip clip = AudioClip.Create("Cough" + variant, samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
