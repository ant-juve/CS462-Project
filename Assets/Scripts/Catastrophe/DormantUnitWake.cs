using UnityEngine;

// A deactivated robot that isn't quite dead. When the player gets close and looks at it, its eye
// stutters on, its head twitches toward them with a motor whine, holds for a moment, then powers
// back down. Happens once, then again only after a long cooldown, so it stays a surprise.
public class DormantUnitWake : MonoBehaviour
{
    [Tooltip("Small glowing eye renderer (switched on only while awake)")]
    public Renderer eye;
    [Tooltip("Optional tiny red light that comes on with the eye")]
    public Light eyeLight;
    [Tooltip("Part that twitches toward the player (usually the head or body)")]
    public Transform head;
    [Tooltip("Which local axis of the head points out of its face")]
    public Vector3 faceAxis = Vector3.forward;
    [ColorUsage(false, true)] public Color eyeColor = new Color(8f, 0.25f, 0.1f);

    public float triggerDistance = 4.5f;
    [Tooltip("How directly the player must be looking at it (1 = dead centre)")]
    [Range(0f, 1f)] public float lookThreshold = 0.75f;
    public float cooldown = 120f;
    public float twitchAngle = 14f;
    [Range(0f, 1f)] public float volume = 0.8f;

    enum State { Idle, Waking, Awake, Dying }

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    State state = State.Idle;
    float timer;
    float nextAllowed;
    Quaternion headRest;
    Quaternion headTarget;
    MaterialPropertyBlock block;
    AudioSource source;
    Transform viewer;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        if (head != null) headRest = head.localRotation;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = 15f;
        SetEye(0f);
    }

    void Update()
    {
        if (viewer == null)
        {
            AudioListener l = FindFirstObjectByType<AudioListener>();
            if (l == null) return;
            viewer = l.transform;
        }

        Vector3 eyePos = eye != null ? eye.transform.position : transform.position;
        timer += Time.deltaTime;

        switch (state)
        {
            case State.Idle:
                if (Time.time < nextAllowed) return;
                Vector3 toUnit = eyePos - viewer.position;
                if (toUnit.sqrMagnitude > triggerDistance * triggerDistance) return;
                if (Vector3.Dot(viewer.forward, toUnit.normalized) < lookThreshold) return;
                state = State.Waking;
                timer = 0f;
                source.PlayOneShot(CatastropheAudio.Servo, volume);
                if (head != null)
                {
                    // Twitch part-way toward the player, around the vertical axis only
                    Quaternion restWorld = (head.parent != null ? head.parent.rotation : Quaternion.identity) * headRest;
                    Vector3 local = Quaternion.Inverse(restWorld) * (viewer.position - head.position);
                    Vector3 face = Vector3.ProjectOnPlane(faceAxis, Vector3.up);
                    float yaw = Mathf.Clamp(Vector3.SignedAngle(face, Vector3.ProjectOnPlane(local, Vector3.up), Vector3.up),
                                            -twitchAngle, twitchAngle);
                    headTarget = headRest * Quaternion.Euler(0f, yaw, Random.Range(-4f, 4f));
                }
                break;

            case State.Waking:
                SetEye(Mathf.PerlinNoise(Time.time * 30f, 0.5f) > 0.45f ? 1f : 0.05f);
                if (head != null) head.localRotation = Quaternion.Slerp(headRest, headTarget, Mathf.Clamp01(timer / 0.35f));
                if (timer > 0.9f) { state = State.Awake; timer = 0f; SetEye(1f); }
                break;

            case State.Awake:
                if (timer > 1.6f)
                {
                    state = State.Dying;
                    timer = 0f;
                    source.PlayOneShot(CatastropheAudio.PowerDown, volume);
                }
                break;

            case State.Dying:
                float k = 1f - timer / 0.9f;
                SetEye(k > 0f && Random.value < 0.8f ? k : 0f);
                if (head != null) head.localRotation = Quaternion.Slerp(headTarget, headRest, Mathf.Clamp01(timer / 1.2f) * 0.6f);
                if (timer > 1.2f)
                {
                    SetEye(0f);
                    state = State.Idle;
                    nextAllowed = Time.time + cooldown;
                }
                break;
        }
    }

    void SetEye(float k)
    {
        if (eye != null)
        {
            eye.GetPropertyBlock(block);
            block.SetColor(EmissionId, eyeColor * k);
            eye.SetPropertyBlock(block);
        }
        if (eyeLight != null)
        {
            eyeLight.enabled = k > 0.01f;
            eyeLight.intensity = 1.2f * k;
        }
    }
}
