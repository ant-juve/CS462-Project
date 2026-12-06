using UnityEngine;

// Ties a RadiationSource to a particle effect: the source only gives off radiation while the
// particles are emitting. Used on the purifier geyser, so shutting it off with the valves also
// makes the room safe.
[RequireComponent(typeof(RadiationSource))]
public class RadiationStopsWithParticles : MonoBehaviour
{
    public ParticleSystem particles;

    private RadiationSource source;

    void Awake()
    {
        source = GetComponent<RadiationSource>();
    }

    void Update()
    {
        bool on = particles != null && particles.gameObject.activeInHierarchy && particles.isEmitting;
        if (source.enabled != on)
            source.enabled = on;
    }
}
