
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FacilityBlackout : MonoBehaviour
{
    [Header("Stable Lighting")]
    public float minStableTime = 20f;
    public float maxStableTime = 30f;

    [Header("Power Failure")]
    public float instabilityDuration = 20f;
    public float minBlackoutDuration = 3f;
    public float maxBlackoutDuration = 6f;
    public float recoveryDuration = 15f;

    [Header("Flickering")]
    [Range(0f, 1f)]
    public float initialFlickerChance = 0.05f;

    [Range(0f, 1f)]
    public float maximumFlickerChance = 0.85f;

    public float minFlickerInterval = 0.08f;
    public float maxFlickerInterval = 0.25f;

    [Header("Recovery")]
    public float minRecoveryDelay = 0f;
    public float maxRecoveryDelay = 1f;

    private UnstableLight[] unstableLights;

    private readonly List<Light> otherLights =
        new List<Light>();

    private readonly List<float> originalIntensities =
        new List<float>();

    // Whether each light was switched on to begin with (lights are disabled while "off")
    private readonly List<bool> originalEnabled =
        new List<bool>();

    private readonly List<EmissionEntry> emissiveMaterials =
        new List<EmissionEntry>();

    private readonly List<LightState> otherLightStates =
        new List<LightState>();

    // MiniMap objects will not be affected.
    private int miniMapLayer;

    public enum PowerPhase
    {
        Stable,
        Unstable,
        Blackout,
        Recovery
    }

    private PowerPhase currentPhase = PowerPhase.Stable;

    // Lets other systems (emergency lighting, tremors) follow the power cycle.
    public PowerPhase Phase => currentPhase;
    public int CompletedBlackouts { get; private set; }
    public static event System.Action<PowerPhase> PhaseChanged;

    // Anything under a BlackoutExempt component runs its own lighting and is left alone here.
    static bool IsExempt(Component c)
    {
        return c.GetComponentInParent<BlackoutExempt>(true) != null;
    }

    private class EmissionEntry
    {
        public Renderer renderer;
        public int materialIndex;
        public Color originalEmission;
        public Material onMaterial;   // the renderer's own material
        public Material offMaterial;  // shared copy of it with the glow turned off
        public bool isOn = true;
        public bool appliedOn = true; // what the renderer is currently showing
        public float nextChange;
    }

    // Glowing panels are switched off by swapping in a shared "off" copy of their material rather
    // than a per-renderer MaterialPropertyBlock. Property blocks knock every renderer out of the
    // GPU Resident Drawer / SRP Batcher, which nearly tripled draw calls during a blackout; a shared
    // material keeps them batched together.
    private readonly Dictionary<Material, Material> offMaterials =
        new Dictionary<Material, Material>();
    private readonly List<Material> materialScratch = new List<Material>();
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private class LightState
    {
        public bool isOn = true;
        public float nextChange;
    }

    void Start()
    {
        // Find the MiniMap layer.
        miniMapLayer = LayerMask.NameToLayer("MiniMap");

        FindFacilityLights();
        FindEmissiveMaterials();

        // Start with everything on.
        SetPhase(PowerPhase.Stable, 0f);

        initialized = true;
        StartCoroutine(PowerCycle());
    }

    // OnDisable stops the cycle, so restart it when re-enabled. Without this, if Start ran before
    // MeltdownWarning disabled this component, the power cycle never came back after the warning.
    private bool initialized;

    void OnEnable()
    {
        if (initialized)
            StartCoroutine(PowerCycle());
    }

    // Check whether an object belongs to the MiniMap layer.
    bool IsMiniMapObject(GameObject obj)
    {
        return miniMapLayer >= 0 &&
               obj.layer == miniMapLayer;
    }

    void FindFacilityLights()
    {
        UnstableLight[] allUnstableLights =
            FindObjectsByType<UnstableLight>(
                FindObjectsSortMode.None
            );

        List<UnstableLight> validUnstableLights =
            new List<UnstableLight>();

        // Exclude UnstableLight components on the MiniMap layer.
        foreach (UnstableLight light in allUnstableLights)
        {
            if (light == null)
                continue;

            if (IsMiniMapObject(light.gameObject))
                continue;

            if (IsExempt(light))
                continue;

            validUnstableLights.Add(light);
        }

        unstableLights = validUnstableLights.ToArray();

        Light[] allLights = FindObjectsByType<Light>(
            FindObjectsSortMode.None
        );

        foreach (Light light in allLights)
        {
            if (IsMiniMapObject(light.gameObject))
                continue;

            if (light.GetComponent<UnstableLight>() != null)
                continue;

            if (IsExempt(light))
                continue;

            otherLights.Add(light);
            originalIntensities.Add(light.intensity);
            originalEnabled.Add(light.enabled);
            otherLightStates.Add(new LightState());
        }
    }

    void FindEmissiveMaterials()
    {
        Renderer[] renderers = FindObjectsByType<Renderer>(
            FindObjectsSortMode.None
        );

        HashSet<Renderer> controlledRenderers =
            new HashSet<Renderer>();

        // These renderers are already controlled by UnstableLight.
        foreach (UnstableLight light in unstableLights)
        {
            if (light != null && light.fixtureRenderer != null)
            {
                controlledRenderers.Add(light.fixtureRenderer);
            }
        }

        foreach (Renderer renderer in renderers)
        {
            // Never flicker or black out MiniMap objects.
            if (IsMiniMapObject(renderer.gameObject))
                continue;

            if (controlledRenderers.Contains(renderer))
                continue;

            if (IsExempt(renderer))
                continue;

            Material[] materials = renderer.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];

                if (material == null ||
                    !material.HasProperty("_EmissionColor"))
                    continue;

                if (!material.IsKeywordEnabled("_EMISSION"))
                    continue;

                Material off;
                if (!offMaterials.TryGetValue(material, out off))
                {
                    off = new Material(material);
                    off.name = material.name + " (Power Off)";
                    off.SetColor(EmissionColorId, Color.black);
                    offMaterials.Add(material, off);
                }

                emissiveMaterials.Add(new EmissionEntry
                {
                    renderer = renderer,
                    materialIndex = i,
                    originalEmission =
                        material.GetColor("_EmissionColor"),
                    onMaterial = material,
                    offMaterial = off
                });
            }
        }
    }

    IEnumerator PowerCycle()
    {
        while (true)
        {
            // PHASE 1: All facility lights remain on.
            SetPhase(PowerPhase.Stable, 0f);

            float stableTime = Random.Range(
                minStableTime,
                maxStableTime
            );

            yield return new WaitForSeconds(
                Mathf.Max(0.1f, stableTime)
            );

            // PHASE 2: Random flickering grows more intense.
            float elapsed = 0f;

            while (elapsed < instabilityDuration)
            {
                float progress = Mathf.Clamp01(
                    elapsed / Mathf.Max(0.01f, instabilityDuration)
                );

                SetPhase(PowerPhase.Unstable, progress);

                yield return null;
                elapsed += Time.deltaTime;
            }

            // PHASE 3: Complete facility blackout.
            SetPhase(PowerPhase.Blackout, 1f);
            CompletedBlackouts++;

            float blackoutTime = Random.Range(
                minBlackoutDuration,
                maxBlackoutDuration
            );

            yield return new WaitForSeconds(
                Mathf.Max(0.1f, blackoutTime)
            );

            // PHASE 4: Random power restoration.
            elapsed = 0f;

            while (elapsed < recoveryDuration)
            {
                float progress = Mathf.Clamp01(
                    elapsed / Mathf.Max(0.01f, recoveryDuration)
                );

                SetPhase(PowerPhase.Recovery, progress);

                yield return null;
                elapsed += Time.deltaTime;
            }

            // Return to stable lighting.
            SetPhase(PowerPhase.Stable, 0f);
        }
    }

    void SetPhase(PowerPhase phase, float progress)
    {
        bool changed = phase != currentPhase;
        currentPhase = phase;
        if (changed && PhaseChanged != null)
            PhaseChanged(phase);

        // Control individual ceiling lights.
        foreach (UnstableLight light in unstableLights)
        {
            if (light == null || !light.isActiveAndEnabled)
                continue;

            switch (phase)
            {
                case PowerPhase.Stable:
                    light.SetStable();
                    break;

                case PowerPhase.Unstable:
                    light.SetInstability(
                        progress,
                        initialFlickerChance,
                        maximumFlickerChance,
                        minFlickerInterval,
                        maxFlickerInterval
                    );
                    break;

                case PowerPhase.Blackout:
                    light.SetBlackout();
                    break;

                case PowerPhase.Recovery:
                    light.SetRecovery(
                        progress,
                        minFlickerInterval,
                        maxFlickerInterval
                    );
                    break;
            }
        }

        UpdateOtherLights(phase, progress);
        UpdateEmissiveMaterials(phase, progress);
    }

    void UpdateOtherLights(PowerPhase phase, float progress)
    {
        for (int i = 0; i < otherLights.Count; i++)
        {
            Light light = otherLights[i];

            if (light == null)
                continue;

            LightState state = otherLightStates[i];

            UpdateState(state, phase, progress);

            light.intensity = originalIntensities[i];

            // Switched-off lights are disabled, not just dimmed: a light at intensity 0 still
            // costs as much to render as a lit one
            light.enabled = originalEnabled[i] && state.isOn;
        }
    }

    void UpdateEmissiveMaterials(PowerPhase phase, float progress)
    {
        for (int i = 0; i < emissiveMaterials.Count; i++)
        {
            EmissionEntry entry = emissiveMaterials[i];

            if (entry.renderer == null)
                continue;

            UpdateEmissionState(entry, phase, progress);

            // Only touch renderers whose on/off state actually changed this frame
            if (entry.isOn == entry.appliedOn)
                continue;

            entry.appliedOn = entry.isOn;

            entry.renderer.GetSharedMaterials(materialScratch);
            if (entry.materialIndex < materialScratch.Count)
            {
                materialScratch[entry.materialIndex] = entry.isOn ? entry.onMaterial : entry.offMaterial;
                entry.renderer.SetSharedMaterials(materialScratch);
            }
        }
    }

    void UpdateState(
        LightState state,
        PowerPhase phase,
        float progress)
    {
        if (phase == PowerPhase.Stable)
        {
            state.isOn = true;
            state.nextChange = 0f;
            return;
        }

        if (phase == PowerPhase.Blackout)
        {
            state.isOn = false;
            return;
        }

        if (Time.time < state.nextChange)
            return;

        if (phase == PowerPhase.Unstable)
        {
            float chance = Mathf.Lerp(
                initialFlickerChance,
                maximumFlickerChance,
                progress
            );

            state.isOn = Random.value >= chance;
        }
        else
        {
            state.isOn = Random.value < progress;
        }

        state.nextChange = Time.time + Random.Range(
            minFlickerInterval,
            maxFlickerInterval
        );
    }

    void UpdateEmissionState(
        EmissionEntry entry,
        PowerPhase phase,
        float progress)
    {
        if (phase == PowerPhase.Stable)
        {
            entry.isOn = true;
            entry.nextChange = 0f;
            return;
        }

        if (phase == PowerPhase.Blackout)
        {
            entry.isOn = false;
            return;
        }

        if (Time.time < entry.nextChange)
            return;

        if (phase == PowerPhase.Unstable)
        {
            float chance = Mathf.Lerp(
                initialFlickerChance,
                maximumFlickerChance,
                progress
            );

            entry.isOn = Random.value >= chance;
        }
        else
        {
            entry.isOn = Random.value < progress;
        }

        entry.nextChange = Time.time + Random.Range(
            minFlickerInterval,
            maxFlickerInterval
        );
    }

    void OnDisable()
    {
        StopAllCoroutines();

        if (unstableLights != null)
        {
            SetPhase(PowerPhase.Stable, 0f);
        }
    }

    void OnDestroy()
    {
        // Put every renderer back on its own material, then free the "off" copies
        foreach (EmissionEntry entry in emissiveMaterials)
        {
            if (entry.renderer == null || entry.appliedOn)
                continue;
            entry.renderer.GetSharedMaterials(materialScratch);
            if (entry.materialIndex < materialScratch.Count)
            {
                materialScratch[entry.materialIndex] = entry.onMaterial;
                entry.renderer.SetSharedMaterials(materialScratch);
            }
        }

        foreach (Material off in offMaterials.Values)
            if (off != null)
                Destroy(off);
        offMaterials.Clear();
    }
}
