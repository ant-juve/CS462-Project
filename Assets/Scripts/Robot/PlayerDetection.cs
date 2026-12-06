using System.Collections.Generic;
using UnityEngine;

// What a robot can see. The player is seen when they're within range, inside the field of view, and
// nothing blocks the line from the robot's eye to their chest. Doorways with a DoorController block
// sight even while the door is open: the robot has to come through (or the player step into the
// doorway) before it can see them. Otherwise doors that slide open as a robot walks past would let it
// spot the player on the far side.
public class PlayerDetection : MonoBehaviour
{
    [SerializeField] Transform player;
    [SerializeField] float detectionRange = 12f;
    [SerializeField, Range(0, 360)] float fieldOfView = 110f;
    [SerializeField] float eyeHeight = 1.6f;
    [SerializeField] LayerMask obstructionMask;   // walls, props (exclude Player and the mob itself)
    [SerializeField] float checkInterval = 0.2f;  // don't check every frame

    public bool CanSeePlayer { get; private set; }
    float nextCheck;
    readonly RaycastHit[] obstructionHits = new RaycastHit[8];

    // The space each door's panels fill when closed, shared by all robots in the scene
    static List<Bounds> doorways;
    static int doorwaysScene = -1;

    // Update is called once per frame
    void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + checkInterval;
        CanSeePlayer = CheckVisibility();
    }

    bool CheckVisibility()
    {
        if (player == null) return false;

        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * 1.0f; // aim at chest, not feet
        Vector3 toPlayer = target - eye;
        float dist = toPlayer.magnitude;

        Color debugColor = Color.red;
        bool canSee = false;

        // 1. Range (sqrMagnitude version is cheaper if you have many mobs)
        if (dist > detectionRange)
        {
            debugColor = Color.yellow;
        }
        // 2. Field of view
        else if (Vector3.Angle(transform.forward, toPlayer) > fieldOfView * 0.5f)
        {
            debugColor = new Color(1f, 0.5f, 0f);
        }
        // 3. Line of sight
        else
        {
            canSee = !IsObstructed(eye, toPlayer.normalized, dist) && !ThroughDoorway(eye, target);
            debugColor = canSee ? Color.green : Color.red;
        }

        Debug.DrawRay(eye, toPlayer, debugColor, checkInterval);
        return canSee;
    }

    bool IsObstructed(Vector3 origin, Vector3 direction, float distance)
    {
        int count = Physics.RaycastNonAlloc(origin, direction, obstructionHits, distance, obstructionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider hit = obstructionHits[i].collider;
            if (hit == null) continue;
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            return true;
        }
        return false;
    }

    // True if the line from eye to target crosses a doorway, unless either end is in the doorway itself
    bool ThroughDoorway(Vector3 eye, Vector3 target)
    {
        if (doorways == null || doorwaysScene != gameObject.scene.handle)
        {
            doorways = FindDoorways();
            doorwaysScene = gameObject.scene.handle;
        }

        Vector3 toTarget = target - eye;
        float dist = toTarget.magnitude;
        Ray ray = new Ray(eye, toTarget / dist);
        foreach (Bounds doorway in doorways)
        {
            if (doorway.Contains(eye) || doorway.Contains(target))
                continue;
            if (doorway.IntersectRay(ray, out float hitDistance) && hitDistance < dist)
                return true;
        }
        return false;
    }

    // Read once, from where the door panels sit when the scene starts (closed)
    static List<Bounds> FindDoorways()
    {
        var found = new List<Bounds>();
        foreach (DoorController door in FindObjectsByType<DoorController>(FindObjectsSortMode.None))
        {
            Transform[] panels = door.doorType == DoorController.DoorType.Double
                ? new[] { door.leftDoor, door.rightDoor }
                : new[] { door.singleDoor };

            bool any = false;
            Bounds bounds = default;
            foreach (Transform panel in panels)
            {
                if (panel == null)
                    continue;
                foreach (Collider c in panel.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger)
                        continue;
                    if (!any) { bounds = c.bounds; any = true; }
                    else bounds.Encapsulate(c.bounds);
                }
            }
            if (any)
            {
                bounds.Expand(0.1f);
                found.Add(bounds);
            }
        }
        return found;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Vector3 l = Quaternion.Euler(0, -fieldOfView / 2, 0) * transform.forward;
        Vector3 r = Quaternion.Euler(0,  fieldOfView / 2, 0) * transform.forward;
        Gizmos.DrawRay(transform.position, l * detectionRange);
        Gizmos.DrawRay(transform.position, r * detectionRange);
    }
}
