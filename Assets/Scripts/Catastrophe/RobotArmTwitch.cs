using UnityEngine;

// An industrial robot arm that lost its program mid-task. It holds its last pose with a faint servo
// hunt (tiny drifting corrections), and every so often one joint jerks to a new angle with a motor
// whine, then slowly eases back. Stops moving during a blackout, and does nothing while the player
// is far away.
public class RobotArmTwitch : MonoBehaviour
{
    [System.Serializable]
    public class Joint
    {
        public Transform transform;
        [Tooltip("Local axis this joint turns around")]
        public Vector3 axis = Vector3.up;
        [Tooltip("Largest jerk away from the rest pose, in degrees")]
        public float range = 20f;
        [HideInInspector] public Quaternion rest;
        [HideInInspector] public float offset;
        [HideInInspector] public float target;
    }

    public Joint[] joints;
    public FacilityBlackout facilityBlackout;

    [Tooltip("Seconds between jerks")]
    public Vector2 jerkInterval = new Vector2(6f, 14f);
    [Tooltip("Degrees per second when jerking")]
    public float jerkSpeed = 140f;
    [Tooltip("Degrees per second when easing back")]
    public float returnSpeed = 6f;
    [Tooltip("Size of the constant servo hunting, in degrees")]
    public float huntAmount = 0.6f;
    public float activeDistance = 25f;
    [Range(0f, 1f)] public float volume = 0.5f;

    float nextJerk;
    int jerking = -1;
    AudioSource source;
    Transform listener;

    void Awake()
    {
        foreach (Joint j in joints)
            if (j.transform != null) j.rest = j.transform.localRotation;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = 16f;
        nextJerk = Time.time + Random.Range(jerkInterval.x, jerkInterval.y);
    }

    void Start()
    {
        if (facilityBlackout == null) facilityBlackout = FindFirstObjectByType<FacilityBlackout>();
    }

    void Update()
    {
        if (listener == null)
        {
            AudioListener l = FindFirstObjectByType<AudioListener>();
            if (l == null) return;
            listener = l.transform;
        }
        if ((listener.position - transform.position).sqrMagnitude > activeDistance * activeDistance) return;

        bool powered = facilityBlackout == null || !facilityBlackout.isActiveAndEnabled ||
                       facilityBlackout.Phase != FacilityBlackout.PowerPhase.Blackout;
        if (!powered) return; // arm freezes where it is when the power dies

        if (jerking < 0 && Time.time >= nextJerk && joints.Length > 0)
        {
            jerking = Random.Range(0, joints.Length);
            Joint j = joints[jerking];
            j.target = Random.Range(-j.range, j.range);
            source.pitch = Random.Range(0.9f, 1.3f);
            source.PlayOneShot(CatastropheAudio.Servo, volume);
        }

        for (int i = 0; i < joints.Length; i++)
        {
            Joint j = joints[i];
            if (j.transform == null) continue;

            if (i == jerking)
            {
                j.offset = Mathf.MoveTowards(j.offset, j.target, jerkSpeed * Time.deltaTime);
                if (Mathf.Approximately(j.offset, j.target))
                {
                    jerking = -1;
                    nextJerk = Time.time + Random.Range(jerkInterval.x, jerkInterval.y);
                }
            }
            else
            {
                j.offset = Mathf.MoveTowards(j.offset, 0f, returnSpeed * Time.deltaTime);
            }

            float hunt = (Mathf.PerlinNoise(Time.time * 0.7f, i * 3.1f) - 0.5f) * 2f * huntAmount;
            j.transform.localRotation = j.rest * Quaternion.AngleAxis(j.offset + hunt, j.axis);
        }
    }
}
