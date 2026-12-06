using UnityEngine;
using UnityEngine.SceneManagement;

// A glowing blue dot over every anti-rad shot lying in the level, so they're easier to spot:
//   - in the world, a small unlit blue ball bobbing just above the shot
//   - on the minimap, a blue dot (on the MiniMap layer, like the player's dot)
// Both hide while the shot is in the player's hand or inventory and go away once it's used.
// Nothing needs setting up: a marker is made for each RadiationShot when a scene loads.
// The markers aren't children of the shot, so they don't change its pickup bounds.
public class ShotMarker : MonoBehaviour
{
    public static readonly Color DotColor = new Color(0.1f, 0.35f, 1f);

    [Tooltip("Height of the world dot above the shot, and how far it bobs")]
    public float hoverHeight = 0.35f;
    public float bobAmount = 0.05f;
    public float bobSpeed = 2.2f;
    [Tooltip("Height of the minimap dot above the shot")]
    public float minimapHeight = 6f; // above the player dot (5 m), so it draws on top

    private RadiationShot shot;
    private PickupItem item;
    private GameObject worldDot;
    private GameObject mapDot;
    private float phase;

    const float WorldDotSize = 0.11f;
    const float MapDotSize = 2.6f;
    const float OutlineWidth = 1f;

    private Camera minimapCamera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        MarkAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => MarkAll();

    static void MarkAll()
    {
        ShotMarker[] existing = FindObjectsByType<ShotMarker>(FindObjectsSortMode.None);
        foreach (RadiationShot shot in FindObjectsByType<RadiationShot>(FindObjectsSortMode.None))
        {
            bool marked = false;
            foreach (ShotMarker m in existing)
                if (m.shot == shot)
                    marked = true;
            if (!marked)
                Create(shot);
        }
    }

    public static ShotMarker Create(RadiationShot shot)
    {
        GameObject go = new GameObject("ShotMarker (" + shot.name + ")");
        SceneManager.MoveGameObjectToScene(go, shot.gameObject.scene);
        ShotMarker marker = go.AddComponent<ShotMarker>();
        marker.shot = shot;
        marker.item = shot.GetComponent<PickupItem>();
        marker.phase = Random.Range(0f, Mathf.PI * 2f);
        return marker;
    }

    void Start()
    {
        Material material = DotMaterial();
        worldDot = Dot("WorldDot", WorldDotSize, gameObject.layer, material);
        int mapLayer = LayerMask.NameToLayer("MiniMap");
        if (mapLayer >= 0)
        {
            mapDot = Dot("MinimapDot", MapDotSize, mapLayer, material);
            // White rim so the dot stands out on the minimap's dark blue background. It's a bigger
            // sphere just under the blue one; seen from above only its edge shows
            GameObject rim = Dot("Rim", 1f + OutlineWidth / MapDotSize, mapLayer, OutlineMaterial());
            rim.transform.SetParent(mapDot.transform, false);
            rim.transform.localPosition = Vector3.down * 0.3f;
            GameObject cam = GameObject.Find("MinimapCamera");
            if (cam != null)
                minimapCamera = cam.GetComponent<Camera>();
        }

        Light glow = worldDot.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = DotColor;
        glow.intensity = 1.2f;
        glow.range = 1.2f;
        glow.shadows = LightShadows.None;

        LateUpdate();
    }

    GameObject Dot(string name, float size, int layer, Material material)
    {
        GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dot.name = name;
        Destroy(dot.GetComponent<Collider>());
        dot.layer = layer;
        dot.transform.SetParent(transform, false);
        dot.transform.localScale = Vector3.one * size;
        MeshRenderer renderer = dot.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return dot;
    }

    void LateUpdate()
    {
        if (shot == null)
        {
            Destroy(gameObject); // used up
            return;
        }

        bool show = shot.gameObject.activeInHierarchy && (item == null || !item.IsHeld);
        if (worldDot != null && worldDot.activeSelf != show)
            worldDot.SetActive(show);
        if (mapDot != null && mapDot.activeSelf != show)
            mapDot.SetActive(show);
        if (!show)
            return;

        Vector3 at = item != null ? item.WorldCenter : shot.transform.position;
        transform.position = at;
        float bob = Mathf.Sin(Time.time * bobSpeed + phase) * bobAmount;
        if (worldDot != null)
            worldDot.transform.position = at + Vector3.up * (hoverHeight + bob);
        if (mapDot != null)
        {
            // Keep it under the minimap camera's near plane, or a shot up on a crate gets sliced
            // into a hollow ring
            float y = at.y + minimapHeight;
            if (minimapCamera != null)
                y = Mathf.Min(y, minimapCamera.transform.position.y - minimapCamera.nearClipPlane - MapDotSize);
            mapDot.transform.position = new Vector3(at.x, y, at.z);
        }
    }

    static Material sharedMaterial;
    static Material outlineMaterial;

    static Material OutlineMaterial()
    {
        if (outlineMaterial == null)
        {
            outlineMaterial = new Material(DotMaterial()) { name = "ShotMarkerRim (runtime)" };
            outlineMaterial.SetColor("_BaseColor", Color.white);
            outlineMaterial.color = Color.white;
        }
        return outlineMaterial;
    }

    // Assets/Resources/ShotMarkerDot.mat (bright unlit blue), or one made on the fly if it's missing
    static Material DotMaterial()
    {
        if (sharedMaterial != null)
            return sharedMaterial;
        sharedMaterial = Resources.Load<Material>("ShotMarkerDot");
        if (sharedMaterial == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            sharedMaterial = new Material(unlit) { name = "ShotMarkerDot (runtime)" };
            sharedMaterial.SetColor("_BaseColor", DotColor);
            sharedMaterial.color = DotColor;
        }
        return sharedMaterial;
    }
}
