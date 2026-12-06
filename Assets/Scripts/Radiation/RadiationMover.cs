using UnityEngine;

// Carries something radioactive back and forth between two points, like a leaking canister on a
// rail cart. Put it on the object that should move (with a RadiationSource on it or a child) and
// set the two ends in world space. It eases in and out at each end and waits there a moment, so a
// player can watch it go by and slip past behind it.
public class RadiationMover : MonoBehaviour
{
    public Vector3 pointA;
    public Vector3 pointB;
    [Tooltip("Meters per second at full speed")]
    public float speed = 1.5f;
    [Tooltip("Seconds it waits at each end")]
    public float pauseAtEnds = 1.5f;
    [Tooltip("0 starts at A heading to B; 0.5 starts at B heading back")]
    [Range(0f, 1f)] public float startPhase = 0f;

    [Header("Audio")]
    [Tooltip("Low electrical buzz while it moves, so it can be heard coming")]
    [Range(0f, 1f)] public float volume = 0.25f;
    public float audibleDistance = 12f;

    private float timer;
    private AudioSource hum;

    void Awake()
    {
        timer = startPhase * CycleLength();

        hum = gameObject.AddComponent<AudioSource>();
        hum.clip = CatastropheAudio.Buzz;
        hum.loop = true;
        hum.playOnAwake = false;
        hum.spatialBlend = 1f;
        hum.rolloffMode = AudioRolloffMode.Linear;
        hum.minDistance = 1f;
        hum.maxDistance = audibleDistance;
        hum.volume = 0f;
        hum.Play();
    }

    float TravelTime() => Vector3.Distance(pointA, pointB) / Mathf.Max(speed, 0.01f);
    float CycleLength() => 2f * (TravelTime() + pauseAtEnds);

    void Update()
    {
        float travel = TravelTime();
        float cycle = CycleLength();
        if (cycle <= 0f)
            return;

        timer += Time.deltaTime;
        float t = Mathf.Repeat(timer, cycle);

        // A -> pause -> B -> pause
        float along;
        bool moving;
        if (t < travel) { along = t / travel; moving = true; }
        else if (t < travel + pauseAtEnds) { along = 1f; moving = false; }
        else if (t < 2f * travel + pauseAtEnds) { along = 1f - (t - travel - pauseAtEnds) / travel; moving = true; }
        else { along = 0f; moving = false; }

        transform.position = Vector3.Lerp(pointA, pointB, Mathf.SmoothStep(0f, 1f, along));

        float target = moving ? volume : volume * 0.3f;
        hum.volume = Mathf.MoveTowards(hum.volume, target, Time.deltaTime);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 1f, 0.3f);
        Gizmos.DrawLine(pointA, pointB);
        Gizmos.DrawWireSphere(pointA, 0.2f);
        Gizmos.DrawWireSphere(pointB, 0.2f);
    }
}
