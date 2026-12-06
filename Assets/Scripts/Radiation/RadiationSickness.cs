using StarterAssets;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Radiation sickness past the Dosimeter's danger dose. Nothing below it; from there it builds up
// to full at the lethal dose:
//   - vision swims: blur that comes and goes, color fringing, a dark sickly-green vignette
//   - the hands shake and the head sways (FirstPersonArms reads Amount)
//   - the player tires: sprinting slows toward walking pace and walking slows a little.
//     Coughing fits (PlayerCough, from the warning dose) slow the player too while they last
// Getting the dose back under danger with a shot makes it all fade away again.
// Added to the player by FirstPersonPlayer.
public class RadiationSickness : MonoBehaviour
{
    [Tooltip("Seconds for the effects to catch up when the dose changes, so a shot fades them out instead of cutting")]
    public float fadeTime = 1.5f;

    [Header("Vision")]
    [Tooltip("Blur starts this far away (m) just past the danger dose, and this close at lethal")]
    public float blurStartAtDanger = 10f;
    public float blurStartAtLethal = 0.3f;
    [Tooltip("Biggest blur radius at lethal")]
    [Range(0.5f, 1.5f)] public float maxBlurRadius = 1.5f;
    [Tooltip("Seconds per swell of the blur coming and going")]
    public float blurWavePeriod = 4f;
    public float maxChromaticAberration = 0.8f;
    public float maxVignette = 0.45f;
    public Color vignetteColor = new Color(0.05f, 0.12f, 0.02f);
    public float maxDesaturation = 35f;

    [Header("Fatigue")]
    [Tooltip("Walking speed multiplier at lethal")]
    [Range(0.3f, 1f)] public float walkSpeedAtLethal = 0.8f;
    [Tooltip("How much of the sprint bonus is left at lethal (0: can't sprint at all)")]
    [Range(0f, 1f)] public float sprintBonusAtLethal = 0f;
    [Tooltip("Speed multiplier during a coughing fit, at the warning dose and at lethal")]
    [Range(0.2f, 1f)] public float coughSlowAtWarning = 0.85f;
    [Range(0.2f, 1f)] public float coughSlowAtLethal = 0.5f;

    // 0 below the danger dose, 1 at lethal (smoothed)
    public float Amount { get; private set; }

    private Dosimeter dosimeter;
    private PlayerCough cough;
    private FirstPersonController controller;
    private FirstPersonArms arms;
    private float baseMoveSpeed;
    private float baseSprintSpeed;
    private float coughSlow = 1f;

    private Volume volume;
    private DepthOfField blur;
    private ChromaticAberration fringe;
    private Vignette vignette;
    private ColorAdjustments color;
    private UniversalAdditionalCameraData cameraData;
    private bool postWasOn;
    private LayerMask maskBefore;
    private bool postTakenOver;

    void Awake()
    {
        dosimeter = GetComponent<Dosimeter>();
        cough = GetComponentInChildren<PlayerCough>();
        controller = GetComponent<FirstPersonController>();
        if (controller != null)
        {
            baseMoveSpeed = controller.MoveSpeed;
            baseSprintSpeed = controller.SprintSpeed;
        }
        BuildVolume();
    }

    void Start()
    {
        arms = FindFirstObjectByType<FirstPersonArms>();
    }

    // Our own global volume, on a layer the camera only looks at while the player is sick. The
    // camera normally renders with post-processing off, so it's switched on only while needed and
    // only this volume is used then: nothing else about the game's look changes
    void BuildVolume()
    {
        GameObject go = new GameObject("RadiationSicknessFX");
        go.transform.SetParent(transform, false);
        go.layer = SicknessLayer;
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.weight = 0f;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "RadiationSickness (runtime)";
        volume.profile = profile;

        blur = profile.Add<DepthOfField>(true);
        blur.mode.Override(DepthOfFieldMode.Gaussian);
        blur.highQualitySampling.Override(true);

        fringe = profile.Add<ChromaticAberration>(true);
        vignette = profile.Add<Vignette>(true);
        vignette.color.Override(vignetteColor);
        vignette.smoothness.Override(0.6f);
        color = profile.Add<ColorAdjustments>(true);
    }

    static int SicknessLayer => LayerMask.NameToLayer("Ignore Raycast") >= 0 ? LayerMask.NameToLayer("Ignore Raycast") : 2;

    void Update()
    {
        if (dosimeter == null || Time.deltaTime <= 0f)
            return;

        float target = dosimeter.TotalDose < dosimeter.doseDanger ? 0f
                     : Mathf.InverseLerp(dosimeter.doseDanger, dosimeter.doseLethal, dosimeter.TotalDose);
        Amount = Mathf.MoveTowards(Amount, target, Time.deltaTime / Mathf.Max(fadeTime, 0.01f));

        UpdateVision();
        UpdateFatigue();
        if (arms != null)
            arms.Sickness = Amount;
    }

    void UpdateVision()
    {
        bool on = Amount > 0.001f;
        SetPostProcessing(on);
        volume.weight = on ? 1f : 0f;
        if (!on)
            return;

        // The blur swells and eases off in waves, worse the sicker the player is
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 2f * Mathf.PI / Mathf.Max(blurWavePeriod, 0.1f));
        float swim = Mathf.Clamp01(Amount * (0.55f + 0.45f * wave));
        float start = Mathf.Lerp(blurStartAtDanger, blurStartAtLethal, swim);
        blur.gaussianStart.Override(start);
        blur.gaussianEnd.Override(start + Mathf.Lerp(15f, 2f, swim));
        blur.gaussianMaxRadius.Override(Mathf.Lerp(0.5f, maxBlurRadius, swim));

        fringe.intensity.Override(maxChromaticAberration * Amount * (0.6f + 0.4f * wave));
        vignette.intensity.Override(maxVignette * Amount);
        color.saturation.Override(-maxDesaturation * Amount);
    }

    void SetPostProcessing(bool on)
    {
        if (cameraData == null)
        {
            Camera cam = Camera.main;
            if (cam == null)
                return;
            cameraData = cam.GetUniversalAdditionalCameraData();
        }

        if (on && !postTakenOver)
        {
            postWasOn = cameraData.renderPostProcessing;
            maskBefore = cameraData.volumeLayerMask;
            cameraData.renderPostProcessing = true;
            // If post-processing was already on, keep the scene's volumes and add ours on top
            cameraData.volumeLayerMask = postWasOn ? (maskBefore | (1 << SicknessLayer)) : (LayerMask)(1 << SicknessLayer);
            postTakenOver = true;
        }
        else if (!on && postTakenOver)
        {
            cameraData.renderPostProcessing = postWasOn;
            cameraData.volumeLayerMask = maskBefore;
            postTakenOver = false;
        }
    }

    void UpdateFatigue()
    {
        if (controller == null)
            return;

        float coughTarget = 1f;
        if (cough != null && cough.InFit)
            coughTarget = Mathf.Lerp(coughSlowAtWarning, coughSlowAtLethal, cough.Severity);
        coughSlow = Mathf.MoveTowards(coughSlow, coughTarget, Time.deltaTime * 2f);

        float walk = baseMoveSpeed * Mathf.Lerp(1f, walkSpeedAtLethal, Amount);
        float sprintBonus = (baseSprintSpeed - baseMoveSpeed) * Mathf.Lerp(1f, sprintBonusAtLethal, Amount);
        controller.MoveSpeed = walk * coughSlow;
        controller.SprintSpeed = (walk + sprintBonus) * coughSlow;
    }

    void OnDisable()
    {
        SetPostProcessing(false);
        if (controller != null)
        {
            controller.MoveSpeed = baseMoveSpeed;
            controller.SprintSpeed = baseSprintSpeed;
        }
        if (arms != null)
            arms.Sickness = 0f;
    }

    void OnDestroy()
    {
        if (volume != null && volume.profile != null)
            Destroy(volume.profile);
    }
}
