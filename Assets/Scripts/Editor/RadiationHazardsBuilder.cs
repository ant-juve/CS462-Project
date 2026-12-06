using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the radiation hazards in the SpaceStation scene under one root, Decor_RadiationHazards:
//
//   Hot zone (east corridor, north half): a very high dose corridor between the top hall and the
//     crossing to the main facility. Sprinting through costs about one anti-rad shot; the long way
//     round (west corridor, bottom hall, robotics lab) is safe. Green haze, flickering green lights,
//     two puddles and warning signs at both ends.
//   Vent (west corridor, south half): a ruptured coolant line that blasts radiation across the
//     corridor every few seconds (RadiationVentCycle). Amber blinking means it's about to go.
//   Leaking canister (crossing to the main facility): a cart rolling back and forth on a rail along
//     the north wall (RadiationMover). Keep to the far wall and it barely registers.
//   Main facility (past the security door):
//     Leaking waste barrels in the south corridor's east corner, with a spill.
//     A second coolant vent across the north corridor.
//     A hot zone in the west column of the north wing; the east column is the safe way round.
//     A second leaking canister cart on the south corridor's south wall.
//     A sludge spill just inside the entry hall.
//     The purifier geyser itself is radioactive while it's erupting (RadiationStopsWithParticles).
//   Anti-rad shots on crates, tables and the floor around the map, from a shared prefab. Each gets a
//     blue dot at runtime (ShotMarker) so it's easier to find.
//
// Tools > Radiation > Build Hazards. Running it again deletes the root and rebuilds it, so tweak the
// numbers here rather than in the scene (or stop using the builder once you hand-edit the scene).
public static class RadiationHazardsBuilder
{
    private const string RootName = "Decor_RadiationHazards";
    private const string AssetFolder = "Assets/Decor/Radiation";
    private const string ShotPrefabPath = AssetFolder + "/AntiRadShot.prefab";
    private const string SteamMaterialPath = "Assets/Decor/Catastrophe/Steam.mat";
    private const float DefaultFloor = -10.04f;

    private static readonly Color RadGreen = new Color(0.35f, 1f, 0.25f);

    // Where extra anti-rad shots go: (name, x, z). Each is dropped onto whatever collider is below
    // that spot. Much of the furniture past the security door has no collider, so the shots there
    // lie on open floor
    // lie on open floor. `search`: look around the spot for clear floor not covered by furniture
    private static readonly (string name, float x, float z, bool search)[] ShotSpots =
    {
        ("top hall, by the hot zone", -7.6f, 16.8f, false),
        ("bottom hall crates", -15.2f, -16.7f, false),
        ("main facility floor", 28f, 5f, false),
        ("north-east table", 38.2f, 25.0f, false),
        ("purifier approach", 28.7f, -15.5f, false),
        ("south corridor, east end", 45f, -6.5f, true),
        ("east room", 46f, 0f, true),
        ("north wing, east side", 44f, 26f, true),
        ("north wing, top", 36f, 35f, true),
        ("purifier room", 26f, -24f, true),
    };

    private const string MarkerMaterialPath = "Assets/Resources/ShotMarkerDot.mat";

    [MenuItem("Tools/Radiation/Build Hazards")]
    public static void BuildMenu()
    {
        string report = Build();
        Debug.Log(report);
    }

    public static string Build()
    {
        var notes = new List<string>();
        Physics.SyncTransforms();

        GameObject old = GameObject.Find(RootName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Radiation Hazards");

        EnsureFolder(AssetFolder);
        // Spawn side
        BuildHotZone(root.transform, "HotZone_EastCorridor", -3f, 5f, 15f, 5f, 18000f,
            new[] { new Vector4(-3.9f, 8f, 0.9f, 11), new Vector4(-2.1f, 12.6f, 0.7f, 23) }, notes);
        BuildVent(root.transform, "Vent_WestCorridor", new Vector3(-21.5f, 0f, -11f), Vector3.right,
            new Vector3(6f, 3f, 3f), 9000f, 0f, Vector3.forward * 3.2f, Vector3.right, Vector3.back * 3.2f, Vector3.left, notes);
        BuildCanister(root.transform, "LeakingCanister", new Vector3(8f, 0f, 0.5f), Vector3.forward, 0.5f, -999f, 16f, 15000f, 0f, notes);

        // Main facility
        BuildHotZone(root.transform, "HotZone_NorthWing", 31.8f, 20f, 29f, 4.5f, 14000f,
            new[] { new Vector4(31.2f, 22.5f, 0.8f, 37), new Vector4(32.3f, 26.8f, 1f, 41) }, notes);
        BuildVent(root.transform, "Vent_NorthCorridor", new Vector3(36f, 0f, 8.3f), Vector3.back,
            new Vector3(3.5f, 3f, 6f), 10000f, 2.5f, Vector3.left * 3.2f, Vector3.back, Vector3.right * 3.2f, Vector3.back, notes);
        BuildCanister(root.transform, "LeakingCanister_South", new Vector3(38f, 0f, -8f), Vector3.back, 33f, 43f, 10f, 12000f, 0.5f, notes);
        BuildBarrels(root.transform, notes);
        AddPuddle(root.transform, new Vector3(24f, 0f, 7.5f), 1.1f, 53, 3500f);
        BuildGeyserSource(root.transform, notes);

        PlaceShots(root.transform, notes);
        MarkerMaterial();

        EditorSceneManager.MarkSceneDirty(root.scene);
        return "Radiation hazards built.\n" + string.Join("\n", notes);
    }

    // ------------------------------------------------------------------ hot zone

    // A corridor running north-south at `x`, hot from zMin to zMax. puddles: (x, z, radius, seed)
    static void BuildHotZone(Transform parent, string name, float x, float zMin, float zMax, float width, float rate,
                             Vector4[] puddles, List<string> notes)
    {
        float floor = FloorAt(x, (zMin + zMax) * 0.5f);

        GameObject zone = new GameObject(name);
        zone.transform.SetParent(parent, false);
        zone.transform.position = new Vector3(x, floor + 1.5f, (zMin + zMax) * 0.5f);

        RadiationSource source = zone.AddComponent<RadiationSource>();
        source.shape = RadiationSource.Shape.Area;
        source.areaSize = new Vector3(width, 3f, zMax - zMin);
        source.doseRate = rate;         // 18000: ~300 mrem every second inside; a sprint through costs ~600-700
        source.halfStrengthDistance = 1.5f;
        source.edgeFade = 3f;
        zone.AddComponent<RadiationHaze>();

        // Haze filling the corridor
        GameObject haze = new GameObject("Haze");
        haze.transform.SetParent(zone.transform, false);
        ParticleSystem ps = haze.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        main.startColor = new Color(0.45f, 1f, 0.35f, 0.07f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 220;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 32f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(width - 0.5f, 2.4f, zMax - zMin);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.15f;
        noise.frequency = 0.3f;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        fade.color = new ParticleSystem.MinMaxGradient(FadeInOut());
        haze.GetComponent<ParticleSystemRenderer>().sharedMaterial = HazeMaterial();

        // Two sickly green lamps the haze flickers
        for (int i = 0; i < 2; i++)
        {
            GameObject lamp = new GameObject("GreenLight_" + (i + 1));
            lamp.transform.SetParent(zone.transform, false);
            lamp.transform.position = new Vector3(x, floor + 2.6f, Mathf.Lerp(zMin + 2f, zMax - 2f, i));
            Light light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = RadGreen;
            light.intensity = 3f;
            light.range = 7f;
            light.shadows = LightShadows.None;
        }

        // A couple of spills on the floor (light extra dose, and the puddle sludge look)
        foreach (Vector4 p in puddles)
            AddPuddle(zone.transform, new Vector3(p.x, 0f, p.y), p.z, (int)p.w);

        // Warning signs on the west wall at both ends
        AddWallSign(parent, new Vector3(x, floor + 1.7f, zMax + 0.4f), Vector3.left, "DANGER\nHIGH RADIATION\nAREA", notes);
        AddWallSign(parent, new Vector3(x, floor + 1.7f, zMin - 1.2f), Vector3.left, "DANGER\nHIGH RADIATION\nAREA", notes);

        notes.Add(name + ": z " + zMin + " to " + zMax + ", " + source.doseRate + " mrem/hr.");
    }

    static void AddPuddle(Transform parent, Vector3 xz, float radius, int seed, float rate = 1500f)
    {
        GameObject spill = new GameObject("Spill");
        spill.transform.SetParent(parent, false);
        spill.transform.position = new Vector3(xz.x, FloorAt(xz.x, xz.z), xz.z);
        RadiationSource source = spill.AddComponent<RadiationSource>();
        source.shape = RadiationSource.Shape.Area;
        source.doseRate = rate;
        source.edgeFade = 1.5f;
        RadiationPuddle puddle = spill.AddComponent<RadiationPuddle>();
        puddle.radius = radius;
        puddle.seed = seed;
    }

    // ------------------------------------------------------------------ vent

    // A broken pipe on the wall in `toWall` from `at`, blasting back across the corridor. Signs go at
    // at+signA / at+signB, on the wall in signADir / signBDir
    static void BuildVent(Transform parent, string name, Vector3 at, Vector3 toWall, Vector3 areaSize, float rate, float startOffset,
                          Vector3 signA, Vector3 signADir, Vector3 signB, Vector3 signBDir, List<string> notes)
    {
        float x = at.x, z = at.z;
        float floor = FloorAt(x, z);

        GameObject vent = new GameObject(name);
        vent.transform.SetParent(parent, false);
        vent.transform.position = new Vector3(x, floor + 1.5f, z);

        RadiationSource source = vent.AddComponent<RadiationSource>();
        source.shape = RadiationSource.Shape.Area;
        source.areaSize = areaSize;
        source.doseRate = rate; // during a blast; nothing between blasts
        source.halfStrengthDistance = 1f;
        source.edgeFade = 2.5f;

        // Broken pipe on the wall, blowing across the corridor
        Vector3 origin = new Vector3(x, floor + 1.4f, z);
        Vector3 wallPoint = origin + toWall * 2.6f;
        if (Physics.Raycast(origin, toWall, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            wallPoint = hit.point;
        else
            notes.Add(name + ": no wall found, pipe placed 2.6 m out.");
        Vector3 away = -toWall;

        // Center the blast zone on the stretch of corridor in front of the pipe
        float reach = Mathf.Abs(Vector3.Dot(areaSize, toWall));
        Vector3 center = wallPoint + away * (reach * 0.5f);
        vent.transform.position = new Vector3(center.x, floor + 1.5f, center.z);

        GameObject pipe = Part(vent.transform, PrimitiveType.Cylinder, "BrokenPipe", MetalMaterial());
        pipe.transform.position = wallPoint + away * 0.2f;
        pipe.transform.rotation = Quaternion.FromToRotation(Vector3.up, toWall);
        pipe.transform.localScale = new Vector3(0.22f, 0.2f, 0.22f);

        GameObject plumeObject = new GameObject("Plume");
        plumeObject.transform.SetParent(vent.transform, false);
        plumeObject.transform.position = wallPoint + away * 0.42f;
        plumeObject.transform.rotation = Quaternion.LookRotation(away);
        ParticleSystem plume = plumeObject.AddComponent<ParticleSystem>();
        var main = plume.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        main.startColor = new Color(0.7f, 1f, 0.6f, 0.35f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 300;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.05f;
        var emission = plume.emission;
        emission.rateOverTime = 70f;
        var shape = plume.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 16f;
        shape.radius = 0.08f;
        var size = plume.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.5f));
        var fade = plume.colorOverLifetime;
        fade.enabled = true;
        fade.color = new ParticleSystem.MinMaxGradient(FadeInOut());
        plumeObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = PlumeMaterial();

        GameObject lamp = new GameObject("VentLight");
        lamp.transform.SetParent(vent.transform, false);
        lamp.transform.position = wallPoint + away * 0.6f + Vector3.up * 0.6f;
        Light light = lamp.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 7f;
        light.shadows = LightShadows.None;

        RadiationVentCycle cycle = vent.AddComponent<RadiationVentCycle>();
        cycle.plume = plume;
        cycle.ventLight = light;
        cycle.startOffset = startOffset;

        Vector3 signHeight = new Vector3(x, floor + 1.7f, z);
        AddWallSign(parent, signHeight + signA, signADir, "CAUTION\nRADIOACTIVE\nCOOLANT LEAK", notes);
        AddWallSign(parent, signHeight + signB, signBDir, "CAUTION\nRADIOACTIVE\nCOOLANT LEAK", notes);

        notes.Add(name + ": pipe at " + wallPoint.ToString("F1") + ", " + source.doseRate + " mrem/hr while venting.");
    }

    // ------------------------------------------------------------------ moving canister

    // A cart on a rail running east-west along the wall in `toWall` (forward or back) from `probe`.
    // The rail runs between the walls at either end, kept within minX..maxX and at most maxLength long
    static void BuildCanister(Transform parent, string name, Vector3 probeAt, Vector3 toWall, float minX, float maxX,
                              float maxLength, float rate, float startPhase, List<string> notes)
    {
        float probeX = probeAt.x;
        float floor = FloorAt(probeX, probeAt.z);
        Vector3 probe = new Vector3(probeX, floor + 0.8f, probeAt.z);

        float wallZ = probeAt.z + toWall.z * 2.5f;
        if (Physics.Raycast(probe, toWall, out RaycastHit wall, 6f, ~0, QueryTriggerInteraction.Ignore))
            wallZ = wall.point.z;
        else
            notes.Add(name + ": no wall found, assumed 2.5 m out.");
        float railZ = wallZ - toWall.z * 0.65f;

        Vector3 railProbe = new Vector3(probeX, floor + 0.8f, railZ);
        float west = probeX - 7f, east = probeX + 7f;
        if (Physics.Raycast(railProbe, Vector3.left, out RaycastHit w, 15f, ~0, QueryTriggerInteraction.Ignore))
            west = w.point.x;
        if (Physics.Raycast(railProbe, Vector3.right, out RaycastHit e, 15f, ~0, QueryTriggerInteraction.Ignore))
            east = e.point.x;
        // Stop short of the ends and stay in range (the spawn-side one starts east of the hot
        // corridor's mouth at x -5..-1)
        float a = Mathf.Max(west + 1.2f, minX);
        float b = Mathf.Min(east - 1.2f, a + maxLength);
        if (maxX > minX)
            b = Mathf.Min(b, maxX);

        GameObject rails = new GameObject(name + "_Rail");
        rails.transform.SetParent(parent, false);
        for (int i = 0; i < 2; i++)
        {
            GameObject rail = Part(rails.transform, PrimitiveType.Cube, "Rail", MetalMaterial());
            rail.transform.position = new Vector3((a + b) * 0.5f, floor + 0.03f, railZ + (i == 0 ? -0.25f : 0.25f));
            rail.transform.localScale = new Vector3(b - a + 1.2f, 0.06f, 0.08f);
        }

        GameObject cart = new GameObject(name);
        cart.transform.SetParent(parent, false);
        Vector3 start = new Vector3(a, floor, railZ);
        cart.transform.position = start;

        GameObject bed = Part(cart.transform, PrimitiveType.Cube, "CartBed", MetalMaterial());
        bed.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        bed.transform.localScale = new Vector3(0.9f, 0.22f, 0.7f);
        GameObject drum = Part(cart.transform, PrimitiveType.Cylinder, "Canister", CanisterMaterial());
        drum.transform.localPosition = new Vector3(0f, 0.76f, 0f);
        drum.transform.localScale = new Vector3(0.52f, 0.45f, 0.52f);
        GameObject band = Part(cart.transform, PrimitiveType.Cylinder, "GlowBand", GlowMaterial());
        band.transform.localPosition = new Vector3(0f, 0.76f, 0f);
        band.transform.localScale = new Vector3(0.54f, 0.05f, 0.54f);
        GameObject lid = Part(cart.transform, PrimitiveType.Cylinder, "CrackedLid", GlowMaterial());
        lid.transform.localPosition = new Vector3(0f, 1.215f, 0f);
        lid.transform.localScale = new Vector3(0.3f, 0.01f, 0.3f);

        GameObject lamp = new GameObject("Glow");
        lamp.transform.SetParent(cart.transform, false);
        lamp.transform.localPosition = new Vector3(0f, 1.4f, 0f);
        Light light = lamp.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = RadGreen;
        light.intensity = 2.5f;
        light.range = 4f;
        light.shadows = LightShadows.None;

        // Solid, so the player and robots walk round it rather than through it
        BoxCollider box = cart.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.62f, 0f);
        box.size = new Vector3(0.9f, 1.24f, 0.7f);
        Rigidbody body = cart.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        RadiationSource source = cart.AddComponent<RadiationSource>();
        source.shape = RadiationSource.Shape.Point;
        source.doseRate = rate;
        source.radius = 5f;
        source.halfStrengthDistance = 1f;

        RadiationMover mover = cart.AddComponent<RadiationMover>();
        mover.pointA = start;
        mover.pointB = new Vector3(b, floor, railZ);
        mover.speed = 1.4f;
        mover.pauseAtEnds = 2f;
        mover.startPhase = startPhase;

        notes.Add(name + ": rail from x " + a.ToString("F1") + " to " + b.ToString("F1") + " at z " + railZ.ToString("F1") + ".");
    }

    // ------------------------------------------------------------------ anti-rad shots

    static void PlaceShots(Transform parent, List<string> notes)
    {
        GameObject prefab = ShotPrefab();
        GameObject group = new GameObject("AntiRadShots");
        group.transform.SetParent(parent, false);

        List<Bounds> furniture = null;
        foreach (var spot in ShotSpots)
        {
            RaycastHit hit;
            bool found;
            if (spot.search)
            {
                if (furniture == null)
                    furniture = FurnitureBounds();
                found = FindClearFloor(spot.x, spot.z, furniture, out hit);
            }
            else
                found = Physics.Raycast(new Vector3(spot.x, -7.6f, spot.z), Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore);
            if (!found)
            {
                notes.Add("Shot (" + spot.name + "): nothing below " + spot.x + ", " + spot.z + "; skipped.");
                continue;
            }

            GameObject shot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
            shot.name = "Anti-Rad Shot (" + spot.name + ")";
            shot.transform.position = hit.point + Vector3.up * 0.03f;
            shot.transform.rotation = Quaternion.Euler(0f, Mathf.Abs(spot.x * 37f + spot.z * 11f) % 360f, 90f);
            notes.Add("Shot (" + spot.name + ") on " + hit.collider.name + " at " + shot.transform.position.ToString("F1") + ".");
        }
    }

    // The same stand-in autoinjector as RadiationShot.CreatePlaceholder, saved as a prefab with
    // material assets so every shot in the scene shares them
    static GameObject ShotPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(ShotPrefabPath);
        if (existing != null)
            return existing;

        GameObject shot = new GameObject("Anti-Rad Shot");
        ShotPart(shot.transform, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.035f, 0.065f, 0.035f), LitMaterial("AntiRadShot_Body", new Color(0.25f, 0.75f, 0.2f)));
        ShotPart(shot.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.075f, 0f), new Vector3(0.03f, 0.012f, 0.03f), LitMaterial("AntiRadShot_Cap", new Color(0.95f, 0.8f, 0.1f)));
        ShotPart(shot.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.07f, 0f), new Vector3(0.015f, 0.008f, 0.015f), LitMaterial("AntiRadShot_Tip", new Color(0.7f, 0.72f, 0.75f)));

        CapsuleCollider collider = shot.AddComponent<CapsuleCollider>();
        collider.radius = 0.02f;
        collider.height = 0.17f;
        collider.direction = 1;
        shot.AddComponent<Rigidbody>().mass = 0.1f;

        PickupItem item = shot.AddComponent<PickupItem>();
        item.itemName = "Anti-Rad Shot";
        item.fixedGrip = true;
        item.gripAxis = Vector3.down;
        item.gripRadius = collider.radius;
        shot.AddComponent<RadiationShot>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(shot, ShotPrefabPath);
        Object.DestroyImmediate(shot);
        return prefab;
    }

    static void ShotPart(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = type.ToString();
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.GetComponent<Renderer>().sharedMaterial = material;
    }

    // Spirals out from (x, z) for floor with nothing on it: no collider within reach of the player
    // standing there, and no furniture mesh (much of which has no collider) over the spot
    static bool FindClearFloor(float x, float z, List<Bounds> furniture, out RaycastHit hit)
    {
        for (float r = 0f; r <= 3f; r += 0.35f)
        {
            int steps = r <= 0f ? 1 : Mathf.CeilToInt(2f * Mathf.PI * r / 0.35f);
            for (int i = 0; i < steps; i++)
            {
                float angle = i * 2f * Mathf.PI / steps;
                Vector3 from = new Vector3(x + Mathf.Cos(angle) * r, -7.6f, z + Mathf.Sin(angle) * r);
                if (!Physics.Raycast(from, Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                if (Vector3.Dot(hit.normal, Vector3.up) < 0.95f)
                    continue;
                if (Physics.CheckSphere(hit.point + Vector3.up * 0.7f, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                Vector3 above = hit.point + Vector3.up * 0.08f;
                bool covered = false;
                foreach (Bounds b in furniture)
                {
                    Bounds grown = b;
                    grown.Expand(new Vector3(0.5f, 0f, 0.5f));
                    if (grown.Contains(above))
                    {
                        covered = true;
                        break;
                    }
                }
                if (!covered)
                    return true;
            }
        }
        hit = default;
        return false;
    }

    // Bounds of every prop-sized renderer that stands up off the floor; skips floor tiles, walls and
    // whole rooms (anything big), the minimap layer and our own hazards
    static List<Bounds> FurnitureBounds()
    {
        var list = new List<Bounds>();
        int minimap = LayerMask.NameToLayer("MiniMap");
        foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (renderer.gameObject.layer == minimap || renderer is ParticleSystemRenderer)
                continue;
            Bounds b = renderer.bounds;
            if (b.size.x > 8f || b.size.z > 8f || b.size.y < 0.1f)
                continue;
            if (b.max.y < -9.9f || b.min.y > -8f) // flat on the floor, or up on the ceiling
                continue;
            list.Add(b);
        }
        return list;
    }

    // ------------------------------------------------------------------ waste barrels

    // A cluster of leaking waste drums in the south corridor's east corner
    static void BuildBarrels(Transform parent, List<string> notes)
    {
        const float x = 47.5f, z = -10f;
        float floor = FloorAt(x, z);

        GameObject group = new GameObject("LeakingBarrels");
        group.transform.SetParent(parent, false);
        group.transform.position = new Vector3(x, floor, z);

        // (x, z offset, tipped over, yaw)
        Vector4[] drums =
        {
            new Vector4(0f, 0f, 0f, 0f),
            new Vector4(0.75f, 0.15f, 0f, 30f),
            new Vector4(0.3f, 0.7f, 0f, 70f),
            new Vector4(-1.1f, 0.9f, 1f, 115f),
        };
        foreach (Vector4 d in drums)
        {
            GameObject drum = new GameObject(d.z > 0f ? "WasteDrum_Tipped" : "WasteDrum");
            drum.transform.SetParent(group.transform, false);
            bool tipped = d.z > 0f;
            drum.transform.localPosition = new Vector3(d.x, tipped ? 0.3f : 0f, d.y);
            drum.transform.localRotation = Quaternion.Euler(0f, d.w, tipped ? 90f : 0f);
            Vector3 center = tipped ? Vector3.zero : new Vector3(0f, 0.45f, 0f);

            GameObject body = Part(drum.transform, PrimitiveType.Cylinder, "Drum", CanisterMaterial());
            body.transform.localPosition = center;
            body.transform.localScale = new Vector3(0.58f, 0.44f, 0.58f);
            for (int i = 0; i < 2; i++)
            {
                GameObject band = Part(drum.transform, PrimitiveType.Cylinder, "Band", i == 0 ? GlowMaterial() : MetalMaterial());
                band.transform.localPosition = center + new Vector3(0f, i == 0 ? 0.12f : -0.25f, 0f);
                band.transform.localScale = new Vector3(0.6f, 0.035f, 0.6f);
            }

            CapsuleCollider c = drum.AddComponent<CapsuleCollider>();
            c.center = center;
            c.radius = 0.29f;
            c.height = 0.88f;
            c.direction = 1;
        }

        GameObject lamp = new GameObject("Glow");
        lamp.transform.SetParent(group.transform, false);
        lamp.transform.localPosition = new Vector3(0f, 1.2f, 0.4f);
        Light light = lamp.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = RadGreen;
        light.intensity = 2.5f;
        light.range = 5f;
        light.shadows = LightShadows.None;
        group.AddComponent<RadiationHaze>().flickerDepth = 0.35f;

        RadiationSource source = group.AddComponent<RadiationSource>();
        source.shape = RadiationSource.Shape.Point;
        source.doseRate = 8000f;
        source.radius = 5f;
        source.halfStrengthDistance = 1f;

        // What's leaked out of the tipped one
        AddPuddle(group.transform, new Vector3(45.6f, 0f, -8.8f), 1f, 61, 2000f);
        AddWallSign(parent, new Vector3(x - 3f, floor + 1.7f, z), Vector3.back, "DANGER\nRADIOACTIVE\nWASTE", notes);

        notes.Add("Barrels: " + group.transform.position.ToString("F1") + ", " + source.doseRate + " mrem/hr at the drums.");
    }

    // ------------------------------------------------------------------ purifier geyser

    // The purifier room's geyser gives off radiation while it erupts; shutting it off makes it safe
    static void BuildGeyserSource(Transform parent, List<string> notes)
    {
        GameObject geyser = GameObject.Find("Bubble_Explosion");
        ParticleSystem particles = geyser != null ? geyser.GetComponent<ParticleSystem>() : null;
        if (particles == null)
        {
            notes.Add("Geyser: Bubble_Explosion particle system not found; skipped.");
            return;
        }

        GameObject go = new GameObject("GeyserRadiation");
        go.transform.SetParent(parent, false);
        go.transform.position = geyser.transform.position;
        RadiationSource source = go.AddComponent<RadiationSource>();
        source.shape = RadiationSource.Shape.Point;
        source.doseRate = 2500f;
        source.radius = 6f;
        source.halfStrengthDistance = 2f;
        go.AddComponent<RadiationStopsWithParticles>().particles = particles;

        notes.Add("Geyser: " + source.doseRate + " mrem/hr at " + go.transform.position.ToString("F1") + " while erupting.");
    }

    // ------------------------------------------------------------------ shot marker material

    // ShotMarker loads this from Resources: a flat, bright blue that reads in the dark
    static void MarkerMaterial()
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(MarkerMaterialPath) != null)
            return;
        EnsureFolder("Assets/Resources");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        Material m = new Material(unlit) { name = "ShotMarkerDot" };
        Color blue = new Color(0.1f, 0.35f, 1f);
        m.SetColor("_BaseColor", blue);
        m.color = blue;
        AssetDatabase.CreateAsset(m, MarkerMaterialPath);
    }

    // ------------------------------------------------------------------ signs

    // A yellow warning plate on the nearest wall in `direction` from `near`, facing back out
    static void AddWallSign(Transform parent, Vector3 near, Vector3 direction, string text, List<string> notes)
    {
        Vector3 position;
        Vector3 normal;
        if (Physics.Raycast(near, direction, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            position = hit.point + hit.normal * 0.03f;
            normal = hit.normal;
        }
        else
        {
            notes.Add("Sign at " + near.ToString("F1") + ": no wall found, left free-standing.");
            position = near;
            normal = -direction;
        }

        GameObject sign = new GameObject("WarningSign");
        sign.transform.SetParent(parent, false);
        sign.transform.position = position;
        sign.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up); // forward into the wall

        GameObject plate = Part(sign.transform, PrimitiveType.Cube, "Plate", LitMaterial("WarningSign_Yellow", new Color(0.95f, 0.78f, 0.05f)));
        plate.transform.localScale = new Vector3(0.8f, 0.5f, 0.02f);

        GameObject label = new GameObject("Text");
        label.transform.SetParent(sign.transform, false);
        label.transform.localPosition = new Vector3(0f, 0f, -0.015f);
        TextMeshPro tmp = label.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.color = new Color(0.05f, 0.05f, 0.05f);
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.3f;
        tmp.fontSizeMax = 3f;
        tmp.rectTransform.sizeDelta = new Vector2(0.72f, 0.42f);
    }

    // ------------------------------------------------------------------ helpers

    static float FloorAt(float x, float z)
    {
        if (Physics.Raycast(new Vector3(x, -8f, z), Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return DefaultFloor;
    }

    static GameObject Part(Transform parent, PrimitiveType type, string name, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    static Gradient FadeInOut()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    static Material LoadOrCreate(string name, System.Func<Material> create)
    {
        string path = AssetFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;
        material = create();
        material.name = name;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Material LitMaterial(string name, Color color, Color emission = default)
    {
        return LoadOrCreate(name, () =>
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(lit) { color = color };
            if (emission != default)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        });
    }

    static Material MetalMaterial() => LitMaterial("Radiation_DarkMetal", new Color(0.22f, 0.23f, 0.25f));
    static Material CanisterMaterial() => LitMaterial("Radiation_Canister", new Color(0.9f, 0.72f, 0.08f));
    static Material GlowMaterial() => LitMaterial("Radiation_Glow", new Color(0.3f, 0.9f, 0.2f), new Color(0.4f, 2.2f, 0.3f));

    // Particle materials start from the station's steam (soft dot, transparent) and are tinted and
    // given a faint glow so they show in the dark
    static Material SteamCopy(string name, Color tint, Color glow)
    {
        return LoadOrCreate(name, () =>
        {
            Material steam = AssetDatabase.LoadAssetAtPath<Material>(SteamMaterialPath);
            Material m = steam != null ? new Material(steam) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetColor("_BaseColor", tint);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", glow);
            return m;
        });
    }

    static Material HazeMaterial() => SteamCopy("Radiation_Haze", new Color(0.55f, 1f, 0.45f, 1f), new Color(0.12f, 0.35f, 0.08f));
    static Material PlumeMaterial() => SteamCopy("Radiation_Plume", new Color(0.8f, 1f, 0.75f, 1f), new Color(0.15f, 0.4f, 0.1f));
}
