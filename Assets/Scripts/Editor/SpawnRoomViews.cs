using UnityEditor;
using UnityEngine;

// Tools > Decor > View > ...
// Points the Scene view camera at parts of the spawn room so the layout can be checked from
// fixed angles. Editor-only; it doesn't change the scene. Also hides the MiniMap layer in the
// Scene view (the cyan minimap wall cubes cover everything from above).
public static class SpawnRoomViews
{
    static readonly Vector3 Center = new Vector3(-42f, -10f, 27.5f);

    [MenuItem("Tools/Decor/View/Overview (top down)")]
    static void Overview() => Look(Center, Quaternion.Euler(90f, 0f, 0f), 11f);

    [MenuItem("Tools/Decor/View/From spawn (looking south)")]
    static void FromSpawn() => Look(new Vector3(-43.4f, -8.4f, 27.5f), Quaternion.Euler(15f, 180f, 0f), 4f);

    [MenuItem("Tools/Decor/View/Ceiling pipes (from below)")]
    static void CeilingPipes() => Look(new Vector3(-41f, -7f, 29f), Quaternion.Euler(-20f, -60f, 0f), 4f);

    [MenuItem("Tools/Decor/View/Storage (west wall)")]
    static void Storage() => Look(new Vector3(-48.8f, -9f, 29.5f), Quaternion.Euler(25f, -90f, 0f), 4f);

    [MenuItem("Tools/Decor/View/Checkpoint (east wall)")]
    static void Checkpoint() => Look(new Vector3(-35.5f, -9f, 30f), Quaternion.Euler(25f, 90f, 0f), 4f);

    [MenuItem("Tools/Decor/View/Intercom (north wall)")]
    static void Intercom() => Look(new Vector3(-43.2f, -8.0f, 34.5f), Quaternion.Euler(5f, 0f, 0f), 4.5f);

    [MenuItem("Tools/Decor/View/Lab bench and spill (south)")]
    static void South() => Look(new Vector3(-42f, -9.2f, 23f), Quaternion.Euler(30f, 180f, 0f), 7f);

    [MenuItem("Tools/Decor/View/Exit signs (south wall)")]
    static void ExitSigns() => Look(new Vector3(-43.5f, -8.3f, 20.5f), Quaternion.Euler(5f, 180f, 0f), 4f);

    // Writes every decor prop's bounds to Temp/decor_report.txt (Temp isn't committed)
    [MenuItem("Tools/Decor/Write Layout Report")]
    static void Report()
    {
        GameObject root = GameObject.Find("Decor_SpawnRoom");
        if (root == null)
        {
            Debug.LogWarning("No Decor_SpawnRoom in the scene.");
            return;
        }

        var sb = new System.Text.StringBuilder();
        foreach (Transform group in root.transform)
        {
            foreach (Transform t in group)
            {
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0)
                {
                    sb.AppendLine($"{group.name}/{t.name}\tpos={t.position}\t(no renderers)");
                    continue;
                }
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                int lights = t.GetComponentsInChildren<Light>(true).Length;
                int colliders = t.GetComponentsInChildren<Collider>(true).Length;
                sb.AppendLine($"{group.name}/{t.name}\tpos={t.position:F2}\trot={t.eulerAngles:F0}\tscale={t.localScale:F2}" +
                              $"\tmin={b.min:F2}\tmax={b.max:F2}\tsize={b.size:F2}\tlights={lights}\tcolliders={colliders}");
            }
        }

        string path = System.IO.Path.Combine(Application.dataPath, "../Temp/decor_report.txt");
        System.IO.File.WriteAllText(path, sb.ToString());
        Debug.Log("Decor report written to " + System.IO.Path.GetFullPath(path));
    }

    static void Look(Vector3 point, Quaternion rotation, float size)
    {
        // lastActiveSceneView is null after a recompile until the editor is focused
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null && SceneView.sceneViews.Count > 0)
            view = (SceneView)SceneView.sceneViews[0];
        if (view == null)
        {
            Debug.LogWarning("Open a Scene view first.");
            return;
        }

        int minimap = LayerMask.NameToLayer("MiniMap");
        if (minimap >= 0)
            Tools.visibleLayers &= ~(1 << minimap);

        // Clean view: no gizmo icons or selection outline
        view.drawGizmos = false;
        Selection.activeObject = null;

        view.orthographic = rotation.eulerAngles.x > 80f;
        view.LookAt(point, rotation, size, view.orthographic, true);
        view.Repaint();
        // Unity throttles redraws while it's in the background; force every view to redraw
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }
}
