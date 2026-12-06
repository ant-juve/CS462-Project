using System.Collections.Generic;
using UnityEngine;

// A patrolling robot.
//   Patrol       wanders the waypoint graph (Waypoint.neighbors), not doubling back if it can help it.
//                Fill in Patrol Area to keep it to part of the graph (one wing of the station)
//   Pursue       can see the player: goes for them
//   Search       lost sight of the player: goes to where it last saw them, looks around (first the way
//                they were heading), then goes back to patrolling from the nearest waypoint
//   Investigate  heard a noise (PlayerNoise): goes there and looks around the same way
//
// Getting around: it walks straight at its goal when the way is clear. When something's in the way
// (a wall, a corner, a closed door, a crate) it takes the waypoint graph instead, using A* and skipping
// links that are blocked right now. The route is re-planned twice a second, so it shortcuts as soon as
// it has a clear line again. If it stops making progress it re-plans, then gives up on that goal.
//
// Doors: a door with a RobotDoorTrigger opens by itself as the robot comes up to it, so it counts as
// open, but only for a path through the middle of the doorway (the robot only just fits through a
// double door). Other doors are walls to it.
// Off the graph: it drops a breadcrumb every couple of meters while it's away from the waypoints (say,
// chasing the player into a side room). If it can't see any waypoint from where it ends up, it follows
// its own trail back.
public class RobotController : MonoBehaviour
{
    public enum State {Patrol, Pursue, Investigate, Search};
    private State currentState = State.Patrol;
    [SerializeField] float moveSpeed = 3f;
    [SerializeField] float turnSpeed = 360f;
    [SerializeField] Transform player;
    [Header("Hearing")]
    [Tooltip("Multiplies how far away this robot hears noises (PlayerNoise). 0 is deaf")]
    [SerializeField] float hearing = 1f;
    [Tooltip("Gives up walking to a noise after this many seconds (it also gives up sooner if it gets stuck)")]
    [SerializeField] float investigateTimeout = 20f;
    [Header("Searching")]
    [Tooltip("Gives up walking to where it last saw the player after this many seconds")]
    [SerializeField] float searchTimeout = 15f;
    [Tooltip("Seconds spent looking around once it gets where it was going")]
    [SerializeField] float lookAroundTime = 3f;
    [Tooltip("How far it turns each way while looking around, in degrees")]
    [SerializeField] float lookAroundAngle = 75f;
    [Header("Navigation")]
    [Tooltip("Layers that block the robot: walls, doors, props")]
    [SerializeField] LayerMask obstacleMask = 1;
    [Tooltip("Half-width of the path that must be clear to walk straight somewhere, in meters. A bit " +
             "narrower than the robot, so doorways still count as clear")]
    [SerializeField] float clearance = 0.5f;
    [Tooltip("Height above the robot's pivot to check paths at, in meters (above low floor clutter, below crate tops)")]
    [SerializeField] float pathHeight = 0.6f;
    [Tooltip("Seconds between re-planning the route")]
    [SerializeField] float replanInterval = 0.5f;
    [Header("Patrol")]
    public Waypoint startWaypoint;
    [Tooltip("Waypoints this robot patrols. Leave empty to patrol the whole graph. It can still leave the " +
             "area chasing or searching for the player, and finds its way back afterwards")]
    public List<Waypoint> patrolArea = new List<Waypoint>();
    private Waypoint previousWaypoint;
    private Waypoint currentWaypoint;
    private CharacterController controller;
    private float verticalVelocity;
    private PlayerDetection detection;

    // Search / Investigate
    private Vector3 seekTarget;
    private Vector3 seekLookDirection;
    private float seekUntil;
    private float lookAroundStart = -1f;
    private float lookBaseYaw;

    // Last sighting of the player
    private Vector3 lastSeenPosition;
    private Vector3 lastSeenVelocity;

    // Route to the current goal: straight to it, or through waypoints
    private readonly List<Vector3> route = new List<Vector3>();
    private int routeIndex;
    private Vector3 routeGoal;
    private float nextReplan;

    // Stuck detection
    private Vector3 progressCheckPosition;
    private float progressCheckTime;
    private int stuckStrikes;
    private int lastTravelFrame = -10;

    // Breadcrumbs since it last stood at a waypoint, oldest first
    private readonly List<Vector3> trail = new List<Vector3>();
    private bool retracing;
    private const float CrumbSpacing = 1.5f;
    private const int MaxCrumbs = 300;

    private float bodyRadius = 1.25f; // the CharacterController's real radius, after the robot's scale

    // Doors that open for the robot (they have a RobotDoorTrigger)
    private class RobotDoor
    {
        public HashSet<Collider> panels = new HashSet<Collider>();
        public Vector3 center;   // middle of the doorway
        public Vector3 across;   // flat direction along the doorway, side to side
        public float halfGap;    // half the doorway's width when open
    }
    private static List<RobotDoor> robotDoors;

    private static Waypoint[] allWaypoints;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    private enum TravelResult { Moving, Arrived, Stuck }

    public State CurrentState => currentState;
    public float MoveSpeed => moveSpeed;

    void Awake()
    {
        // Every robot gets its synthesized hum and alert without editing each scene instance
        if (GetComponent<RobotAudio>() == null)
            gameObject.AddComponent<RobotAudio>();
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        currentWaypoint = startWaypoint;
        detection = GetComponent<PlayerDetection>();
        controller = GetComponent<CharacterController>();
        if (allWaypoints == null || allWaypoints.Length == 0 || allWaypoints[0] == null)
            allWaypoints = FindObjectsByType<Waypoint>(FindObjectsSortMode.None);
        if (robotDoors == null || robotDoors.Exists(d => d.panels.Count == 0 || d.panels.Contains(null)))
            robotDoors = FindRobotDoors();
        bodyRadius = controller.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
        trail.Add(transform.position);
    }

    static List<RobotDoor> FindRobotDoors()
    {
        var doors = new List<RobotDoor>();
        foreach (RobotDoorTrigger trigger in FindObjectsByType<RobotDoorTrigger>(FindObjectsSortMode.None))
        {
            DoorController door = trigger.door;
            if (door == null)
                continue;

            var info = new RobotDoor();
            foreach (Collider c in door.GetComponentsInChildren<Collider>())
                if (!c.isTrigger)
                    info.panels.Add(c);
            if (door.doorType == DoorController.DoorType.Double && door.leftDoor != null && door.rightDoor != null)
            {
                // The panels slide apart evenly, so the middle between them is always the doorway's middle
                Collider left = door.leftDoor.GetComponentInChildren<Collider>();
                Collider right = door.rightDoor.GetComponentInChildren<Collider>();
                Vector3 l = left != null ? left.bounds.center : door.leftDoor.position;
                Vector3 r = right != null ? right.bounds.center : door.rightDoor.position;
                info.center = (l + r) * 0.5f;
                info.across = r - l;
                info.halfGap = door.slideDistance;
            }
            else if (door.singleDoor != null)
            {
                // Slides out of the way completely: the doorway is as wide as the door
                Collider panel = door.singleDoor.GetComponentInChildren<Collider>();
                Bounds b = panel != null ? panel.bounds : new Bounds(door.singleDoor.position, Vector3.one * 2f);
                info.center = b.center;
                info.across = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
                info.halfGap = Mathf.Max(b.size.x, b.size.z) * 0.5f;
            }
            info.across.y = 0f;
            if (info.across.sqrMagnitude < 0.0001f)
                info.across = Vector3.right;
            info.across.Normalize();
            if (info.panels.Count > 0)
                doors.Add(info);
        }
        return doors;
    }

    void OnEnable() => PlayerNoise.Made += OnNoise;
    void OnDisable() => PlayerNoise.Made -= OnNoise;

    // Heard the player (a loud cough, say): go and look where it came from
    void OnNoise(Vector3 position, float radius)
    {
        if (currentState == State.Pursue)
            return;
        float reach = radius * hearing;
        if ((position - transform.position).sqrMagnitude > reach * reach)
            return;

        BeginSeek(State.Investigate, position, position - transform.position, investigateTimeout);
    }

    // Update is called once per frame
    void Update()
    {
        if (detection.CanSeePlayer)
        {
            currentState = State.Pursue;
        }
        else if (currentState == State.Pursue)
        {
            // Lost sight: check where they were last seen, looking the way they were heading
            BeginSeek(State.Search, lastSeenPosition, lastSeenVelocity, searchTimeout);
        }

        switch(currentState)
        {
            case State.Patrol:
                PatrolBehavior();
                break;
            case State.Pursue:
                PursueBehavior();
                break;
            case State.Investigate:
            case State.Search:
                SeekBehavior();
                break;
        }

        UpdateTrail();
    }

    // Drops breadcrumbs as it goes, or picks them back up while following them home
    void UpdateTrail()
    {
        Vector3 position = transform.position;
        if (retracing)
        {
            while (trail.Count > 1 && FlatDistance(position, trail[trail.Count - 1]) < CrumbSpacing)
                trail.RemoveAt(trail.Count - 1);
            return;
        }
        if (trail.Count == 0 || FlatDistance(position, trail[trail.Count - 1]) >= CrumbSpacing)
        {
            trail.Add(position);
            if (trail.Count > MaxCrumbs)
                trail.RemoveAt(0);
        }
    }

    // ---------- States ----------

    void PatrolBehavior()
    {
        if (currentWaypoint == null)
        {
            currentWaypoint = PatrolReturnPoint();
            if (currentWaypoint == null)
            {
                Debug.LogWarning($"{name} has no waypoint", this);
                ApplyGravityOnly();
                return;
            }
        }

        TravelResult result = Travel(currentWaypoint.transform.position, 0.5f);
        if (result == TravelResult.Arrived)
        {
            // Back on the graph: start a fresh trail from here
            trail.Clear();
            trail.Add(transform.position);
            retracing = false;

            Waypoint next = PickNextWaypoint();
            previousWaypoint = currentWaypoint;
            currentWaypoint = next;
        }
        else if (result == TravelResult.Stuck)
        {
            // Can't get to this one: head for whichever waypoint it can reach from here instead
            Waypoint nearest = NearestReachableWaypoint(transform.position, true);
            previousWaypoint = currentWaypoint;
            currentWaypoint = nearest != null && nearest != currentWaypoint ? nearest : PickNextWaypoint();
        }
    }

    Waypoint PickNextWaypoint()
    {
        List<Waypoint> options = new List<Waypoint>();
        foreach (Waypoint neighbor in currentWaypoint.neighbors)
        {
            // Skip broken links, ones outside its patrol area, and ones blocked right now (a closed door)
            if (neighbor != null && neighbor != currentWaypoint && InPatrolArea(neighbor)
                && IsClear(currentWaypoint.transform.position, neighbor.transform.position))
                options.Add(neighbor);
        }

        // Remove the last visited waypoint, but only if there's another choice
        if (options.Count > 1)
            options.Remove(previousWaypoint);

        if (options.Count == 0)
            return previousWaypoint != null ? previousWaypoint : currentWaypoint; // dead end: turn back

        return options[Random.Range(0, options.Count)];
    }

    void PursueBehavior()
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 velocity = (player.position - lastSeenPosition) / dt;
        velocity.y = 0f;
        if (velocity.sqrMagnitude > 0.25f && velocity.sqrMagnitude < 400f)
            lastSeenVelocity = Vector3.Lerp(lastSeenVelocity, velocity, 0.2f);
        lastSeenPosition = player.position;

        Travel(player.position, 0f);
    }

    void BeginSeek(State state, Vector3 target, Vector3 lookDirection, float timeout)
    {
        currentState = state;
        seekTarget = target;
        lookDirection.y = 0f;
        seekLookDirection = lookDirection.sqrMagnitude > 0.01f ? lookDirection.normalized : transform.forward;
        seekUntil = Time.time + timeout;
        lookAroundStart = -1f;
        nextReplan = 0f;
    }

    // Search and Investigate: go to the spot, then look around, then back to patrolling
    void SeekBehavior()
    {
        if (lookAroundStart < 0f)
        {
            TravelResult result = Travel(seekTarget, 1f);
            if (result != TravelResult.Moving || Time.time > seekUntil)
            {
                // Got there, or as close as it's going to get
                lookAroundStart = Time.time;
                lookBaseYaw = Quaternion.LookRotation(seekLookDirection).eulerAngles.y;
            }
            return;
        }

        // Turn toward where the player was heading, then sweep one way and the other
        float t = (Time.time - lookAroundStart) / Mathf.Max(lookAroundTime, 0.1f);
        float yaw = lookBaseYaw + lookAroundAngle * Mathf.Sin(t * 2f * Mathf.PI);
        Quaternion look = Quaternion.Euler(0f, yaw, 0f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * 0.4f * Time.deltaTime);
        ApplyGravityOnly();

        if (t >= 1f)
            ReturnToPatrol();
    }

    void ReturnToPatrol()
    {
        currentState = State.Patrol;
        Waypoint back = PatrolReturnPoint();
        if (back != null)
        {
            currentWaypoint = back;
            previousWaypoint = null;
        }
        nextReplan = 0f;
    }

    bool InPatrolArea(Waypoint waypoint) => patrolArea == null || patrolArea.Count == 0 || patrolArea.Contains(waypoint);

    // Where to pick up patrolling: the nearest patrol waypoint it can walk straight to, or failing
    // that the nearest one at all (Travel finds the way there through the graph)
    Waypoint PatrolReturnPoint()
    {
        Waypoint reachable = NearestReachableWaypoint(transform.position, true);
        if (reachable != null || patrolArea == null || patrolArea.Count == 0)
            return reachable;

        Waypoint best = null;
        float bestDistance = float.MaxValue;
        foreach (Waypoint waypoint in patrolArea)
        {
            if (waypoint == null)
                continue;
            float distance = FlatDistance(waypoint.transform.position, transform.position);
            if (distance < bestDistance)
            {
                best = waypoint;
                bestDistance = distance;
            }
        }
        return best;
    }

    // ---------- Getting around ----------

    // Moves toward `goal`, straight if the way is clear, otherwise along the waypoint graph
    TravelResult Travel(Vector3 goal, float arriveDistance)
    {
        if (FlatDistance(transform.position, goal) <= arriveDistance)
        {
            ApplyGravityOnly();
            return TravelResult.Arrived;
        }

        // Just started travelling (or came back to it): reset the progress check and plan fresh
        if (Time.frameCount - lastTravelFrame > 1)
        {
            ResetProgressCheck();
            nextReplan = 0f;
        }
        lastTravelFrame = Time.frameCount;

        if (Time.time >= nextReplan || FlatDistance(goal, routeGoal) > 1.5f)
        {
            PlanRoute(goal);
            nextReplan = Time.time + replanInterval;
        }

        // Reached a waypoint on the way: on to the next one
        while (routeIndex < route.Count - 1 && FlatDistance(transform.position, route[routeIndex]) < 0.75f)
            routeIndex++;
        if (route.Count > 0 && !retracing)
            route[route.Count - 1] = goal; // the goal itself may be moving (the player)

        MoveTowardsPosition(route.Count > 0 ? route[routeIndex] : goal);
        return CheckProgress() ? TravelResult.Moving : TravelResult.Stuck;
    }

    void PlanRoute(Vector3 goal)
    {
        route.Clear();
        routeIndex = 0;
        routeGoal = goal;
        retracing = false;

        if (!IsClear(transform.position, goal))
        {
            Waypoint start = NearestReachableWaypoint(transform.position);
            if (start == null && trail.Count > 1 && currentState == State.Patrol)
            {
                // Lost on the way back to patrolling: no waypoint in sight. Walk back the way it came until
                // one is. (Searching, it keeps trying for its goal instead, and gives up if it can't get there)
                retracing = true;
                for (int i = trail.Count - 1; i >= 0; i--)
                    route.Add(trail[i]);
                SkipAhead();
                return;
            }

            Waypoint end = NearestReachableWaypoint(goal);
            List<Waypoint> path = start != null && end != null ? FindPath(start, end) : null;
            if (path != null)
                foreach (Waypoint waypoint in path)
                    route.Add(waypoint.transform.position);
        }
        route.Add(goal);
        SkipAhead();
    }

    void SkipAhead()
    {
        // Skip ahead to the furthest point it can already walk straight to
        routeIndex = 0;
        for (int i = route.Count - 1; i > 0; i--)
        {
            if (IsClear(transform.position, route[i]))
            {
                routeIndex = i;
                break;
            }
        }
    }

    // A* over the waypoint graph, only along links that are clear right now
    List<Waypoint> FindPath(Waypoint start, Waypoint end)
    {
        var open = new List<Waypoint> { start };
        var cameFrom = new Dictionary<Waypoint, Waypoint>();
        var cost = new Dictionary<Waypoint, float> { [start] = 0f };
        var closed = new HashSet<Waypoint>();

        while (open.Count > 0)
        {
            Waypoint current = open[0];
            float best = cost[current] + Vector3.Distance(current.transform.position, end.transform.position);
            for (int i = 1; i < open.Count; i++)
            {
                float f = cost[open[i]] + Vector3.Distance(open[i].transform.position, end.transform.position);
                if (f < best) { best = f; current = open[i]; }
            }

            if (current == end)
            {
                var path = new List<Waypoint> { end };
                while (cameFrom.TryGetValue(path[0], out Waypoint previous))
                    path.Insert(0, previous);
                return path;
            }

            open.Remove(current);
            closed.Add(current);
            foreach (Waypoint neighbor in current.neighbors)
            {
                if (neighbor == null || closed.Contains(neighbor))
                    continue;
                if (!IsClear(current.transform.position, neighbor.transform.position))
                    continue;

                float newCost = cost[current] + Vector3.Distance(current.transform.position, neighbor.transform.position);
                if (cost.TryGetValue(neighbor, out float oldCost) && newCost >= oldCost)
                    continue;
                cost[neighbor] = newCost;
                cameFrom[neighbor] = current;
                if (!open.Contains(neighbor))
                    open.Add(neighbor);
            }
        }
        return null;
    }

    // The closest waypoint on the same floor with a clear straight line to `point`; only ones in its
    // patrol area if `patrolOnly`
    Waypoint NearestReachableWaypoint(Vector3 point, bool patrolOnly = false)
    {
        if (allWaypoints == null)
            return null;

        Waypoint best = null;
        float bestDistance = float.MaxValue;
        foreach (Waypoint waypoint in allWaypoints)
        {
            if (waypoint == null || (patrolOnly && !InPatrolArea(waypoint)))
                continue;
            Vector3 p = waypoint.transform.position;
            if (Mathf.Abs(p.y - point.y) > 2.5f)
                continue; // a different floor
            float distance = FlatDistance(p, point);
            if (distance < bestDistance && IsClear(point, p))
            {
                best = waypoint;
                bestDistance = distance;
            }
        }
        return best;
    }

    // Whether the robot could walk straight from a to b: a sweep at path height, ignoring itself and the player
    bool IsClear(Vector3 a, Vector3 b)
    {
        float height = transform.position.y + pathHeight;
        Vector3 from = new Vector3(a.x, height, a.z);
        Vector3 to = new Vector3(b.x, height, b.z);
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance < 0.01f)
            return true;

        int count = Physics.SphereCastNonAlloc(from, clearance, delta / distance, hits, distance, obstacleMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform hit = hits[i].collider.transform;
            if (hits[i].distance <= 0f)
                continue; // already touching it at the start (brushing a wall): not in the way
            if (hit == transform || hit.IsChildOf(transform))
                continue;
            if (player != null && (hit == player || hit.IsChildOf(player)))
                continue;
            if (ThroughRobotDoor(hits[i].collider, from + delta / distance * hits[i].distance))
                continue;
            return false;
        }
        return true;
    }

    // True if `panel` belongs to a door that opens for the robot and `crossing` (where the path meets it)
    // is close enough to the middle of the doorway for the robot to fit through once it's open
    bool ThroughRobotDoor(Collider panel, Vector3 crossing)
    {
        if (robotDoors == null)
            return false;
        foreach (RobotDoor door in robotDoors)
        {
            if (!door.panels.Contains(panel))
                continue;
            Vector3 offset = crossing - door.center;
            offset.y = 0f;
            float sideways = Mathf.Abs(Vector3.Dot(offset, door.across));
            float slack = Mathf.Max(0.3f, door.halfGap - bodyRadius + 0.15f);
            return sideways <= slack;
        }
        return false;
    }

    // Returns false once it has been trying to move without getting anywhere for a few seconds
    bool CheckProgress()
    {
        if (Time.time < progressCheckTime)
            return true;

        bool moved = FlatDistance(transform.position, progressCheckPosition) > moveSpeed * 0.15f;
        progressCheckPosition = transform.position;
        progressCheckTime = Time.time + 0.75f;
        if (moved)
        {
            stuckStrikes = 0;
            return true;
        }

        // Pinned against something: re-plan now, and skip the route point it's failing to reach
        stuckStrikes++;
        nextReplan = 0f;
        if (routeIndex < route.Count - 1)
            routeIndex++;

        if (stuckStrikes >= 3)
        {
            stuckStrikes = 0;
            return false;
        }
        return true;
    }

    void ResetProgressCheck()
    {
        progressCheckPosition = transform.position;
        progressCheckTime = Time.time + 0.75f;
        stuckStrikes = 0;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void MoveTowardsPosition(Vector3 target)
    {
        Vector3 direction = (target - transform.position);
        direction.y = 0f;
        direction.Normalize();

        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
        }

        if (controller.isGrounded)
            verticalVelocity = -1f;
        else
            verticalVelocity += Physics.gravity.y * Time.deltaTime;

        Vector3 move = direction * moveSpeed;
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);
    }

    // Stands still but keeps falling if it's off the ground
    void ApplyGravityOnly()
    {
        if (controller.isGrounded)
            verticalVelocity = -1f;
        else
            verticalVelocity += Physics.gravity.y * Time.deltaTime;
        controller.Move(new Vector3(0f, verticalVelocity, 0f) * Time.deltaTime);
    }

    void OnDrawGizmosSelected()
    {
        if (route.Count == 0)
            return;
        Gizmos.color = Color.magenta;
        Vector3 from = transform.position;
        for (int i = routeIndex; i < route.Count; i++)
        {
            Gizmos.DrawLine(from, route[i]);
            from = route[i];
        }
    }
}
