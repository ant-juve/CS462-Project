using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Tools > Decor > Decorate Spawn Room
//
// Places a first-pass "abandoned staging bay" layout in the spawn room using props already in the
// project. It's a starting draft: everything goes under one "Decor_SpawnRoom" object so it's easy
// to move, tweak or delete, and the whole thing is one Undo step.
//
// Props are snapped onto the floor (or whatever is under them, so crates stack), pushed away from
// walls if they'd clip into them, and wall pieces (signs, intercom) are stuck flat onto the
// nearest wall. Crates come with 2 lights each in the kit; those are removed (performance) and a
// collider is added so the player can't walk through them.
//
// Running it again offers to replace the previous layout.
public static class SpawnRoomDecorator
{
    const string RootName = "Decor_SpawnRoom";

    // Spawn room, in world space (the octagonal hall the player starts in)
    static readonly Vector3 RoomCenter = new Vector3(-42f, -8f, 27.5f);

    static Transform root;
    static float floorY;
    static readonly List<string> notes = new List<string>();

    [MenuItem("Tools/Decor/Decorate Spawn Room")]
    public static void Decorate() => Run(ask: true);

    // Same, but replaces any existing layout without asking and without the summary popup.
    // Notes go to the Console and Temp/decor_notes.txt.
    [MenuItem("Tools/Decor/Rebuild Spawn Room (no prompts)")]
    public static void Rebuild() => Run(ask: false);

    static void Run(bool ask)
    {
        notes.Clear();

        GameObject existing = GameObject.Find(RootName);
        if (existing != null && ask)
        {
            if (!EditorUtility.DisplayDialog("Decorate Spawn Room",
                    "A spawn room layout already exists. Replace it?", "Replace", "Cancel"))
                return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Decorate Spawn Room");

        if (existing != null)
            Undo.DestroyObjectImmediate(existing);

        Physics.SyncTransforms();

        if (!FindSurfaceBelow(RoomCenter, out floorY))
        {
            EditorUtility.DisplayDialog("Decorate Spawn Room",
                "Couldn't find the spawn room floor. Has the level moved?", "OK");
            return;
        }

        GameObject rootObject = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootObject, "Decorate Spawn Room");
        root = rootObject.transform;
        root.position = new Vector3(RoomCenter.x, floorY, RoomCenter.z);

        BuildStorage();
        BuildCheckpoint();
        BuildIntercomWall();
        BuildLabBench();
        BuildSpill();
        BuildExitSigns();
        BuildCeiling();

        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = rootObject;

        string summary = "Spawn room decorated: " + root.childCount + " groups placed.";
        if (notes.Count > 0)
            summary += "\n\nCheck these:\n- " + string.Join("\n- ", notes);
        Debug.Log(summary, rootObject);
        System.IO.File.WriteAllText(
            System.IO.Path.Combine(Application.dataPath, "../Temp/decor_notes.txt"), summary);

        if (ask)
            EditorUtility.DisplayDialog("Decorate Spawn Room", summary +
                "\n\nEverything is under Decor_SpawnRoom. Ctrl/Cmd+Z undoes it all.", "OK");
    }

    // ---------------------------------------------------------------- zones

    // West wall: crates stacked against the wall, one knocked over, a box, a riser pipe
    static void BuildStorage()
    {
        Transform group = Group("Storage");

        GameObject a = PlaceOnFloor("Crate_01", group, new Vector3(-49.6f, 0, 30.6f), 0f);
        PrepareCrate(a);
        GameObject b = PlaceOnFloor("Crate_01", group, new Vector3(-49.6f, 0, 30.6f), 8f); // lands on top of a
        PrepareCrate(b);
        GameObject c = PlaceOnFloor("Crate_01", group, new Vector3(-49.5f, 0, 28.9f), -4f);
        PrepareCrate(c);
        GameObject tipped = PlaceOnFloor("Crate_01", group, new Vector3(-47.9f, 0, 27.4f), 25f, roll: 90f);
        PrepareCrate(tipped);

        // Clear of the tipped crate so it sits on the floor
        PlaceOnFloor("Box", group, new Vector3(-50.0f, 0, 25.6f), 15f);

        // Pipes_02 is a floor-to-ceiling riser, so it goes against the wall, not mid-room.
        // (Airing_01 was dropped: its renderer bounds reach the world origin, which made a
        // 51 m collider.)
        PlaceRiser("Pipes_02", group, new Vector3(-47.5f, 0, 23.8f), Vector3.left);
    }

    // Pipe hung tight under the ceiling and pushed flush against the first wall found going in
    // `towardWall`. Used for the floor-to-ceiling riser, and (alongCeiling) for a horizontal
    // run, where the wall is found near ceiling height in case the wall leans or steps in.
    static void PlaceRiser(string prefabName, Transform parent, Vector3 near, Vector3 towardWall,
                           bool alongCeiling = false, float yaw = 0f)
    {
        Vector3 start = new Vector3(near.x, floorY + 1.2f, near.z);
        if (!Physics.Raycast(start, Vector3.up, out RaycastHit ceiling, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            notes.Add(prefabName + ": no ceiling found for the pipe, skipped.");
            return;
        }
        // Look for the wall just under the ceiling first; the wall colliders don't always reach
        // that high, so fall back to chest height
        RaycastHit wall = default;
        bool foundWall =
            (alongCeiling && RaycastIgnoringDecor(new Vector3(start.x, ceiling.point.y - 0.5f, start.z), towardWall, 6f, out wall)) ||
            RaycastIgnoringDecor(start, towardWall, 6f, out wall);
        if (!foundWall)
        {
            notes.Add(prefabName + ": no wall found for the pipe, skipped.");
            return;
        }

        GameObject go = PlaceUnderCeiling(prefabName, parent, near, yaw, ceiling.point.y + 0.1f);
        if (go == null)
            return;

        // Slide it so its back edge touches the wall
        Bounds b = WorldBounds(go);
        Vector3 normal = new Vector3(wall.normal.x, 0f, wall.normal.z).normalized;
        float halfDepth = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(normal.x), 0f, Mathf.Abs(normal.z))));
        Vector3 target = wall.point + normal * (halfDepth + 0.05f);
        go.transform.position += new Vector3(target.x - b.center.x, 0f, target.z - b.center.z);
    }

    // East wall: abandoned desk, knocked-over chair, shelving rack
    static void BuildCheckpoint()
    {
        Transform group = Group("Checkpoint");

        GameObject desk = PlaceOnFloor("table with drawers", group, new Vector3(-35.2f, 0, 30.0f), -90f);
        PlaceOnTop("analytical_lab_instruments", group, desk, new Vector2(0f, 0.15f), -90f);

        PlaceOnFloor("chair", group, new Vector3(-36.9f, 0, 28.8f), 40f, roll: 90f);
        PlaceOnFloor("rack", group, new Vector3(-34.6f, 0, 32.8f), -90f);
    }

    // North wall between the two doors: where the emergency broadcast "comes from"
    static void BuildIntercomWall()
    {
        Transform group = Group("Intercom");
        Vector3 from = new Vector3(-41.9f, 0, 32.5f);

        // x -41.9 is a big sliding door, so the intercom goes on the wall panel to its left
        // and the label goes above the door frame (the door top is ~2.9 m up)
        GameObject intercom = PlaceOnWall("Intercom_01", group, new Vector3(-45.5f, 0, from.z), Vector3.forward, 1.5f, 1f);
        RemoveLights(intercom); // its emissive panel still glows

        // Word is ~22 units wide; at 0.1 it's about 2.2 m. Number sits just to its right.
        PlaceOnWall("Word_Deck", group, from + Vector3.left * 0.5f, Vector3.forward, 3.25f, 0.1f);
        PlaceOnWall("Num_1", group, from + Vector3.right * 0.9f, Vector3.forward, 3.25f, 0.1f);
    }

    // South-east: lab bench with glassware and the first anti-rad shot
    static void BuildLabBench()
    {
        Transform group = Group("LabBench");

        GameObject bench = PlaceOnFloor("table with drawers", group, new Vector3(-36.6f, 0, 23.2f), 180f);
        PlaceOnTop("Beaker", group, bench, new Vector2(-0.35f, 0.05f), 0f);
        PlaceOnTop("Erlenmeyer_flask with water", group, bench, new Vector2(-0.1f, -0.1f), 30f);
        PlaceOnTop("Glass_Lab_test_tube with liquid", group, bench, new Vector2(0.15f, 0.1f), 0f);

        if (bench != null)
        {
            Bounds b = WorldBounds(bench);
            Vector3 shotSpot = new Vector3(b.center.x + 0.35f, b.max.y + 0.05f, b.center.z);
            CreateShot(group, shotSpot);
        }

        // ("shelf" is just a wall board; the showcase is a standing cabinet)
        PlaceOnFloor("shelf showcase", group, new Vector3(-34.2f, 0, 25.6f), -90f);
    }

    // South-west corner, off the walking path: faint enough to start the Geiger counter
    // ticking without setting off the alarm
    static void BuildSpill()
    {
        Transform group = Group("Spill");
        Vector3 spot = new Vector3(-48.4f, 0, 22.9f);
        if (!FindSurfaceBelow(new Vector3(spot.x, floorY + 2f, spot.z), out float y))
            y = floorY;

        GameObject spill = new GameObject("Radiation Spill (small)");
        Undo.RegisterCreatedObjectUndo(spill, "Decorate Spawn Room");
        spill.SetActive(false); // settings must be in before the puddle's Awake
        spill.transform.SetParent(group, false);
        spill.transform.position = new Vector3(spot.x, y, spot.z);

        RadiationSource source = spill.AddComponent<RadiationSource>();
        source.doseRate = 600f;   // under the 1000 mrem/hr rate alarm
        source.edgeFade = 3f;

        RadiationPuddle puddle = spill.AddComponent<RadiationPuddle>();
        puddle.radius = 0.8f;
        puddle.droplets = 3;
        puddle.seed = 7;

        spill.SetActive(true);
        if (RadiationTestSpawner.Enabled)
            notes.Add("RadiationTestSpawner still spawns its own test spill + 2 shots in front of the player " +
                      "on load. Set RadiationTestSpawner.Enabled = false once you're happy with this one.");
    }

    // Beside the south exit: hazard signs and a floor arrow toward the corridor
    static void BuildExitSigns()
    {
        Transform group = Group("ExitSigns");

        // Try a few spots along the south wall on the far side of the exit
        foreach (float x in new[] { -41.0f, -40.0f, -39.0f, -38.0f })
        {
            if (PlaceOnWall("Sign_Danger_01", group, new Vector3(x, 0, 22.5f), Vector3.back, 1.8f, 0.2f, quiet: true) != null)
                break;
        }
        // ~3 m wide; kept clear of the curved corner on the west side
        PlaceOnWall("Word_Warning", group, new Vector3(-46.4f, 0, 22.5f), Vector3.back, 2.2f, 0.08f);

        GameObject arrow = Instantiate("Symb_Arrow", group);
        if (arrow != null)
        {
            // The symbol is flat in its local YZ plane; Z=90 lays it on the floor
            arrow.transform.position = new Vector3(-43.4f, floorY + 0.02f, 23.6f);
            arrow.transform.rotation = Quaternion.Euler(0f, 180f, 90f);
            arrow.transform.localScale = Vector3.one * 0.48f; // same as the other floor arrows
            notes.Add("Floor arrow (ExitSigns/Symb_Arrow) should point south toward the exit corridor. " +
                      "If not, change its Y rotation.");
        }
        notes.Add("If a sign shows its back or is mirrored, set its Y rotation +180.");
    }

    // Pipes along the ceiling so the room isn't an empty box
    static void BuildCeiling()
    {
        Transform group = Group("Ceiling");

        Vector3 up = new Vector3(RoomCenter.x, floorY + 1.5f, RoomCenter.z);
        if (!Physics.Raycast(up, Vector3.up, out RaycastHit ceiling, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            notes.Add("Couldn't find the ceiling, so no ceiling pipes were placed.");
            return;
        }

        // Run the bundle along the straight east wall, tight under the ceiling, instead of
        // hanging in the middle of the room with both ends in mid-air
        // yaw 180 so the curved ends bend into the wall instead of out toward the room
        PlaceRiser("Pipes_01", group, new Vector3(-37.0f, 0, 28.0f), Vector3.right, alongCeiling: true, yaw: 180f);
    }

    // ---------------------------------------------------------------- placement helpers

    static Transform Group(string name)
    {
        GameObject g = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(g, "Decorate Spawn Room");
        g.transform.SetParent(root, false);
        return g.transform;
    }

    static GameObject Instantiate(string prefabName, Transform parent)
    {
        GameObject prefab = FindPrefab(prefabName);
        if (prefab == null)
        {
            notes.Add("Prefab '" + prefabName + "' not found, skipped.");
            return null;
        }

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(go, "Decorate Spawn Room");
        return go;
    }

    // Puts a prop on whatever is below the target spot (floor, or another prop), facing yaw
    static GameObject PlaceOnFloor(string prefabName, Transform parent, Vector3 xz, float yaw, float roll = 0f)
    {
        GameObject go = Instantiate(prefabName, parent);
        if (go == null)
            return null;

        go.transform.rotation = Quaternion.Euler(0f, yaw, roll);
        go.transform.position = new Vector3(xz.x, floorY, xz.z);

        Vector3 probe = new Vector3(xz.x, floorY + 3f, xz.z);
        float surface = FindSurfaceBelow(probe, out float y, go) ? y : floorY;
        RestBottomOn(go, surface);
        KeepOutOfWalls(go);
        CheckSize(go, prefabName);

        Physics.SyncTransforms();
        return go;
    }

    // Puts a prop on top of another one (offset is in meters from its center, x/z)
    static GameObject PlaceOnTop(string prefabName, Transform parent, GameObject under, Vector2 offset, float yaw)
    {
        if (under == null)
            return null;

        GameObject go = Instantiate(prefabName, parent);
        if (go == null)
            return null;

        Bounds below = WorldBounds(under);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.position = new Vector3(below.center.x + offset.x, below.max.y, below.center.z + offset.y);
        RestBottomOn(go, below.max.y);
        CheckSize(go, prefabName);

        Physics.SyncTransforms();
        return go;
    }

    // Sticks a flat prop onto the first wall hit going in `direction` from `from`
    static GameObject PlaceOnWall(string prefabName, Transform parent, Vector3 from, Vector3 direction,
                                  float heightAboveFloor, float scale, bool quiet = false)
    {
        Vector3 start = new Vector3(from.x, floorY + heightAboveFloor, from.z);
        // Short reach so a missing wall doesn't put the sign on something far down a corridor
        if (!RaycastIgnoringDecor(start, direction, 4f, out RaycastHit hit))
        {
            if (!quiet)
                notes.Add(prefabName + ": no wall within 4 m, skipped.");
            return null;
        }

        GameObject go = Instantiate(prefabName, parent);
        if (go == null)
            return null;

        // These kit pieces are flat in their local YZ plane and face along local +X,
        // so turn local +X to point out of the wall
        go.transform.position = hit.point + hit.normal * 0.03f;
        go.transform.rotation = Quaternion.LookRotation(hit.normal, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    static GameObject PlaceUnderCeiling(string prefabName, Transform parent, Vector3 xz, float yaw, float ceilingY)
    {
        GameObject go = Instantiate(prefabName, parent);
        if (go == null)
            return null;

        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.position = new Vector3(xz.x, ceilingY, xz.z);
        Bounds b = WorldBounds(go);
        go.transform.position += Vector3.up * (ceilingY - 0.1f - b.max.y);
        return go;
    }

    // The kit's crates each carry 2 lights and no collider
    static void PrepareCrate(GameObject crate)
    {
        RemoveLights(crate);
        AddBoxCollider(crate);
    }

    static void RemoveLights(GameObject go)
    {
        if (go == null)
            return;

        foreach (Light light in go.GetComponentsInChildren<Light>(true))
            Undo.DestroyObjectImmediate(light);
    }

    static void AddBoxCollider(GameObject go)
    {
        if (go == null || go.GetComponentInChildren<Collider>() != null)
            return;

        // Guard against prefabs with broken bounds (one reported 51 m across)
        Vector3 size = WorldBounds(go).size;
        if (Mathf.Max(size.x, size.y, size.z) > 5f)
        {
            notes.Add(go.name + ": bounds are " + size.ToString("F1") + ", too big for a collider. Skipped the collider.");
            return;
        }

        Bounds local = LocalBounds(go);
        BoxCollider box = Undo.AddComponent<BoxCollider>(go);
        box.center = local.center;
        box.size = local.size;
        Physics.SyncTransforms();
    }

    // Anti-rad shot like RadiationShot.CreatePlaceholder, but with shared materials so it doesn't
    // leak material instances in edit mode
    static void CreateShot(Transform parent, Vector3 position)
    {
        GameObject shot = new GameObject("Anti-Rad Shot");
        Undo.RegisterCreatedObjectUndo(shot, "Decorate Spawn Room");
        shot.transform.SetParent(parent, true);
        shot.transform.position = position;
        shot.transform.rotation = Quaternion.Euler(0f, 70f, 90f);

        ShotPart(shot.transform, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.035f, 0.065f, 0.035f), new Color(0.25f, 0.75f, 0.2f));
        ShotPart(shot.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.075f, 0f), new Vector3(0.03f, 0.012f, 0.03f), new Color(0.95f, 0.8f, 0.1f));
        ShotPart(shot.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.07f, 0f), new Vector3(0.015f, 0.008f, 0.015f), new Color(0.7f, 0.72f, 0.75f));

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
    }

    static readonly Dictionary<Color, Material> shotMaterials = new Dictionary<Color, Material>();

    static void ShotPart(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = type.ToString();
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;

        if (!shotMaterials.TryGetValue(color, out Material material) || material == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(lit) { name = "AntiRadShot_" + ColorUtility.ToHtmlStringRGB(color) };
            material.color = color;
            shotMaterials[color] = material;
        }
        part.GetComponent<Renderer>().sharedMaterial = material;
    }

    // ---------------------------------------------------------------- geometry helpers

    static GameObject FindPrefab(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }

    static bool IsDecor(Collider c) => root != null && c.transform.IsChildOf(root);

    static bool RaycastIgnoringDecor(Vector3 origin, Vector3 direction, float distance, out RaycastHit result)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits.OrderBy(h => h.distance))
        {
            if (!IsDecor(h.collider))
            {
                result = h;
                return true;
            }
        }
        result = default;
        return false;
    }

    // Highest surface under a point. Decor props count (so crates stack), except `ignore` itself
    static bool FindSurfaceBelow(Vector3 from, out float y, GameObject ignore = null)
    {
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits.OrderBy(h => h.distance))
        {
            if (ignore != null && h.collider.transform.IsChildOf(ignore.transform))
                continue;
            y = h.point.y;
            return true;
        }
        y = 0f;
        return false;
    }

    static void RestBottomOn(GameObject go, float surfaceY)
    {
        Bounds b = WorldBounds(go);
        go.transform.position += Vector3.up * (surfaceY - b.min.y);
    }

    // If the prop overlaps a wall, slide it toward the room center until it doesn't
    static void KeepOutOfWalls(GameObject go)
    {
        Vector3 start = go.transform.position;
        for (int step = 0; step < 30; step++)
        {
            Bounds b = WorldBounds(go);
            Vector3 half = new Vector3(b.extents.x * 0.95f, Mathf.Max(0.01f, b.extents.y * 0.9f), b.extents.z * 0.95f);
            Vector3 center = b.center + Vector3.up * 0.05f;

            bool blocked = Physics.OverlapBox(center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Any(c => !IsDecor(c) && !c.transform.IsChildOf(go.transform));
            if (!blocked)
                break;

            Vector3 toCenter = RoomCenter - go.transform.position;
            toCenter.y = 0f;
            go.transform.position += toCenter.normalized * 0.1f;
            Physics.SyncTransforms();
        }

        float moved = Vector3.Distance(start, go.transform.position);
        if (moved > 0.05f)
            notes.Add(go.name + " was moved " + moved.ToString("0.0") + " m away from a wall.");
        if (moved > 2.9f)
            notes.Add(go.name + " still overlaps something; place it by hand.");
    }

    static void CheckSize(GameObject go, string prefabName)
    {
        Vector3 size = WorldBounds(go).size;
        float biggest = Mathf.Max(size.x, size.y, size.z);
        if (biggest > 4f || biggest < 0.03f)
            notes.Add(prefabName + " is " + biggest.ToString("0.00") + " m across, which looks off. Check its scale.");
    }

    static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.one * 0.1f);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    // Renderer bounds in the object's own space (for colliders)
    static Bounds LocalBounds(GameObject go)
    {
        Bounds world = WorldBounds(go);
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? world.min.x : world.max.x,
                (i & 2) == 0 ? world.min.y : world.max.y,
                (i & 4) == 0 ? world.min.z : world.max.z);
            Vector3 local = go.transform.InverseTransformPoint(corner);
            min = Vector3.Min(min, local);
            max = Vector3.Max(max, local);
        }
        Bounds result = new Bounds();
        result.SetMinMax(min, max);
        return result;
    }
}
