using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// AI race opponent. Drives to its next checkpoint along the streets (NavMesh), looking a little
/// ahead on the path for smooth steering, slowing down before corners, backing up when stuck and
/// being put back on the road if it gets hopelessly stuck. Waits on the grid until GO.
///
/// Rubber-banding (optional): a rival far behind the player gets a little faster, one far ahead
/// a little slower, so the race stays close.
///
/// Same SimpleCarController physics as the player, so it can crash and be bumped.
/// Steering ideas copied from TrafficCar (shared code is not changed).
/// </summary>
[RequireComponent(typeof(SimpleCarController))]
public class RaceRival : MonoBehaviour
{
    [Header("Skill")]
    [Tooltip("Top speed in m/s on straights (50 = 180 km/h, the player's top speed).")]
    [SerializeField] private float topSpeed = 46f;
    [SerializeField] private float acceleration = 22f;
    [Tooltip("Slowest speed for the tightest corners (m/s).")]
    [SerializeField] private float cornerSpeed = 13f;
    [Tooltip("Metres left/right of the route centre this rival prefers, so rivals don't all drive in one line.")]
    [SerializeField] private float laneOffset = 0f;

    [Header("Rubber-banding")]
    [SerializeField] private bool rubberBanding = true;
    [Tooltip("Extra top speed when far behind the player (0.15 = +15%).")]
    [SerializeField] private float catchUpBoost = 0.15f;
    [Tooltip("Top speed taken away when far ahead of the player (0.12 = -12%).")]
    [SerializeField] private float leadPenalty = 0.12f;
    [Tooltip("Gap in metres at which the boost/penalty is at full strength.")]
    [SerializeField] private float fullEffectGap = 150f;

    /// <summary>Name shown on the leaderboard, e.g. "RED".</summary>
    public string DisplayName { get; set; } = "RIVAL";

    public void SetSkill(float newTopSpeed, float newLaneOffset)
    {
        topSpeed = newTopSpeed;
        laneOffset = newLaneOffset;
    }

    public bool RubberBanding { get => rubberBanding; set => rubberBanding = value; }

    private SimpleCarController car;
    private RaceManager race;
    private NavMeshPath path;
    private RaceCheckpoint target;
    private float nextRepath;
    private float smoothSteer;
    private float speedLimit;
    private float stuckTimer, reverseTimer, stuckSeconds;
    private int stuckCount;

    private void Awake()
    {
        car = GetComponent<SimpleCarController>();
        car.PlayerControlled = false; // before SimpleCarController.Start: this is not a player car
        path = new NavMeshPath();
        speedLimit = topSpeed;
    }

    private void Start()
    {
        race = RaceManager.Instance;
        if (race == null) { Debug.LogError("RaceRival needs a RaceManager in the scene.", this); enabled = false; return; }
        race.RegisterRacer(car, DisplayName);
        car.SetMaxSpeed(topSpeed);
        car.SetAcceleration(acceleration);
        speedLimit = topSpeed;
    }

    private void FixedUpdate()
    {
        if (race == null) return;

        // Before GO, while paused, or after finishing: stay still.
        if (!race.IsRacing || race.Route.HasFinished(car))
        {
            car.SetInput(0f, 0f, true);
            return;
        }

        RaceCheckpoint next = race.Route.NextCheckpoint(car);
        if (next == null) { car.SetInput(0f, 0f, true); return; }

        // Inside the gate's width (at any height)? Count it as passed. The trigger box alone can be
        // missed when a gate floats a little above the road or the car clips its corner.
        if (InsideGate(next))
        {
            race.Route.OnCarEntered(car, next);
            next = race.Route.NextCheckpoint(car);
            if (next == null) { car.SetInput(0f, 0f, true); return; }
        }
        if (next != target || Time.time >= nextRepath) Repath(next);

        if (rubberBanding) UpdateRubberBand();

        float speed = car.ForwardSpeed;

        // ----- Steering: aim at a point a little ahead on the route -----
        // Short look-ahead: a far aim point makes the car cut corners into the inside wall.
        float look = Mathf.Clamp(6f + Mathf.Abs(speed) * 0.35f, 6f, 20f);
        Vector3 aim = PointAlongPath(look);
        aim = ShiftSideways(aim, PointAlongPath(look + 3f), laneOffset + AvoidCarAhead());
        aimPoint = aim;
        Vector3 to = aim - transform.position;
        to.y = 0f;
        float angle = Vector3.SignedAngle(transform.forward, to, Vector3.up);
        float wanted = Mathf.Clamp(angle / 30f, -1f, 1f);
        // Wall sensors: steer away from a wall that is close on one side.
        float wallSteer = WallSensors(speed, out float wallAhead);
        wanted = Mathf.Clamp(wanted + wallSteer, -1f, 1f);
        smoothSteer = Mathf.MoveTowards(smoothSteer, wanted, 5f * Time.fixedDeltaTime);

        // ----- Speed: slow down BEFORE corners. Looks at how much the road turns over the
        // distance needed to brake, and takes the sharpest bend found. -----
        float cornerAngle = 0f;
        float brakeZone = 20f + Mathf.Max(speed, 0f) * 1.6f;
        for (float d = 10f; d <= brakeZone; d += 10f)
        {
            Vector3 p = PointAlongPath(d) - transform.position;
            p.y = 0f;
            if (p.sqrMagnitude > 1f) cornerAngle = Mathf.Max(cornerAngle, Mathf.Abs(Vector3.SignedAngle(transform.forward, p, Vector3.up)));
        }
        float safe = Mathf.Lerp(speedLimit, cornerSpeed, Mathf.InverseLerp(8f, 60f, Mathf.Max(cornerAngle, Mathf.Abs(angle))));
        // Wall straight ahead: slow right down.
        safe = Mathf.Lerp(safe, 5f, wallAhead);
        // Target far off to the side: crawl, or the car just drives in circles around it
        // (its turning circle is bigger than the gap to the target).
        safe = Mathf.Min(safe, Mathf.Lerp(safe, 5f, Mathf.InverseLerp(50f, 100f, Mathf.Abs(angle))));

        // Target behind us and we're slow: three-point turn (reverse with the wheels turned the other way).
        if (Mathf.Abs(angle) > 120f && Mathf.Abs(speed) < 8f && reverseTimer <= 0f && turnAroundCooldown <= 0f)
        {
            reverseTimer = 1.4f;
            turnAroundCooldown = 4f;
        }
        if (turnAroundCooldown > 0f) turnAroundCooldown -= Time.fixedDeltaTime;

        // ----- No progress (circling, wedged...) for 10 s: put back on the road toward the gate. -----
        float gateDistance = FlatDistance(transform.position, next.transform.position);
        if (gateDistance < bestGateDistance - 3f) { bestGateDistance = gateDistance; lastProgressTime = Time.time; }
        if (Time.time - lastProgressTime > 10f) { Respawn(next); return; }

        // ----- Stuck: back up, then try again. Stuck for long: put back on the road. -----
        if (Mathf.Abs(speed) < 1.5f && reverseTimer <= 0f) { stuckTimer += Time.fixedDeltaTime; stuckSeconds += Time.fixedDeltaTime; }
        else stuckTimer = 0f;
        if (Mathf.Abs(speed) > 6f) { stuckCount = 0; stuckSeconds = 0f; }
        if (stuckTimer > 1.5f)
        {
            stuckTimer = 0f;
            reverseTimer = 1.2f;
            stuckCount++;
        }
        if (stuckCount >= 3 || stuckSeconds > 8f) { Respawn(next); return; }

        if (reverseTimer > 0f)
        {
            reverseTimer -= Time.fixedDeltaTime;
            // Reversing with full opposite lock swings the nose toward the target.
            car.SetInput(-0.8f, -Mathf.Sign(angle), false);
            Status = $"Reversing / turning to {next.name}";
        }
        else
        {
            // Full braking when too fast (not the handbrake: that cuts grip and slides into walls).
            float throttle = speed < safe ? 1f : (speed > safe + 2f ? -1f : 0.1f);
            car.SetInput(throttle, smoothSteer, false);
            Status = $"To {next.name} ({gateDistance:0} m) by {(usingGateLine ? "race line" : "road map")}, " +
                     $"angle {angle:0}°, {speed * 3.6f:0}/{safe * 3.6f:0} km/h";
        }
    }

    // ---------- Debug: shown in the Inspector and as lines in the Scene view ----------
    [Header("Debug (read only)")]
    [SerializeField] private string status;
    public string Status { get => status; private set => status = value; }
    private Vector3 aimPoint;
    private float turnAroundCooldown;
    private float bestGateDistance = float.MaxValue;
    private float lastProgressTime;

    /// <summary>
    /// Three "whisker" rays (left, centre, right) looking for walls, kerbs and buildings (anything
    /// solid that is not a car or the ground). Returns a steer correction away from the closer side,
    /// and in wallAhead how close a wall straight ahead is (0 = none, 1 = touching).
    /// </summary>
    private float WallSensors(float speed, out float wallAhead)
    {
        Vector3 origin = transform.position + Vector3.up * 0.6f + transform.forward * 2f;
        // Side whiskers are short: fences and bollards along the road must not push the car
        // into side streets. They only react when a wall is really close.
        float sideLength = Mathf.Clamp(3f + Mathf.Max(speed, 0f) * 0.12f, 3f, 8f);
        float left = Whisker(origin, -30f, sideLength);
        float right = Whisker(origin, 30f, sideLength);
        wallAhead = Whisker(origin, 0f, 5f + Mathf.Max(speed, 0f) * 0.4f);
        // Wall on the right → steer left (negative), and the other way round. Squared, so a far
        // wall barely matters and a close one matters a lot.
        return (left * left - right * right) * 0.6f;
    }

    /// <summary>0 = nothing within reach, 1 = wall right at the bumper.</summary>
    private float Whisker(Vector3 origin, float yaw, float length)
    {
        Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * transform.forward;
        float closest = 0f;
        foreach (RaycastHit h in Physics.RaycastAll(origin, dir, length))
        {
            if (h.collider.isTrigger || h.rigidbody != null) continue; // gates and cars
            if (h.normal.y > 0.6f) continue;                           // the road / a ramp
            closest = Mathf.Max(closest, 1f - h.distance / length);
        }
        return closest;
    }

    /// <summary>True when the car is inside the gate's width and depth, ignoring height.</summary>
    private bool InsideGate(RaceCheckpoint gate)
    {
        BoxCollider box = gate.GetComponent<BoxCollider>();
        Vector3 local = gate.transform.InverseTransformPoint(transform.position) - box.center; // gate's own axes
        float depth = Mathf.Max(box.size.z * 0.5f, 2.5f / Mathf.Max(gate.transform.lossyScale.z, 0.01f));
        return Mathf.Abs(local.x) <= box.size.x * 0.5f && Mathf.Abs(local.z) <= depth;
    }

    [Tooltip("Draw every rival's planned route (cyan) and steering point (pink). In the Game view, turn on the 'Gizmos' button to see them while racing.")]
    [SerializeField] private bool showRouteLines = true;

    private void OnDrawGizmos()
    {
        if (!showRouteLines || points == null || points.Length < 2) return;
        Gizmos.color = Color.cyan;
        for (int i = 1; i < points.Length; i++) Gizmos.DrawLine(points[i - 1] + Vector3.up, points[i] + Vector3.up);
        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(transform.position + Vector3.up, aimPoint + Vector3.up);
        Gizmos.DrawSphere(aimPoint + Vector3.up, 0.6f);
    }

    // ---------- Rubber-banding ----------
    private void UpdateRubberBand()
    {
        SimpleCarController player = race.PlayerCar;
        if (player == null || race.Route.HasFinished(player)) { speedLimit = topSpeed; car.SetMaxSpeed(topSpeed); return; }

        float gap = Vector3.Distance(player.transform.position, transform.position);
        float strength = Mathf.Clamp01(gap / fullEffectGap);
        bool ahead = race.Route.RaceProgress(car) > race.Route.RaceProgress(player);
        float factor = ahead ? 1f - leadPenalty * strength : 1f + catchUpBoost * strength;
        speedLimit = topSpeed * factor;
        car.SetMaxSpeed(speedLimit);
    }

    // ---------- Route following ----------
    private void Repath(RaceCheckpoint next)
    {
        if (next != target)
        {
            // New gate: restart the "is it getting closer?" watch.
            bestGateDistance = float.MaxValue;
            lastProgressTime = Time.time;
        }
        target = next;
        nextRepath = Time.time + 0.5f;

        // 1) Preferred: the RACE LINE, straight from the previous gate through this gate to the
        //    one after it, i.e. the route as it was designed with the gates.
        if (TryGateLine(next)) { usingGateLine = true; return; }
        usingGateLine = false;

        // 2) Otherwise (a wall between the gates, or knocked far off the line): the road map.
        Vector3 goal = next.transform.position;
        if (NavMesh.SamplePosition(goal, out NavMeshHit g, 12f, NavMesh.AllAreas)) goal = g.position;
        bool ok = NavMesh.SamplePosition(transform.position, out NavMeshHit from, 8f, NavMesh.AllAreas)
                  && NavMesh.CalculatePath(from.position, goal, NavMesh.AllAreas, path)
                  && path.corners.Length >= 2;
        if (!ok) { path.ClearCorners(); points = new Vector3[0]; return; } // no road route: aim straight at the gate
        points = AwayFromEdges(path.corners);

        // The road map (NavMesh) may not reach the gate itself (a crosswalk, a median or a square
        // can leave a hole), so the route would end BESIDE the gate and the car would circle there.
        // Finish the route by driving straight into the middle of the gate.
        Vector3 gatePoint = next.transform.position;
        gatePoint.y = goal.y;
        if (FlatDistance(goal, gatePoint) > 2f)
        {
            System.Array.Resize(ref points, points.Length + 1);
            points[points.Length - 1] = gatePoint;
        }
        WarnIfDetour(next, goal);
    }

    [Header("Race line")]
    [Tooltip("Drive the straight line from gate to gate (the designed route). Off = always use the road map.")]
    [SerializeField] private bool followGateLine = true;
    [Tooltip("Further than this (m) from the gate line: use the road map to get back first.")]
    [SerializeField] private float maxOffLine = 18f;

    private bool usingGateLine;
    private Vector3 startPosition;
    private bool hasStartPosition;

    /// <summary>
    /// Builds the route previous gate → next gate → gate after, if the straight line to the next
    /// gate is free of walls and the car is close to that line.
    /// </summary>
    private bool TryGateLine(RaceCheckpoint next)
    {
        if (!followGateLine) return false;
        var gates = race.Route.Checkpoints;
        if (!hasStartPosition) { startPosition = transform.position; hasStartPosition = true; }

        Vector3 from = next.Index > 0 ? gates[next.Index - 1].transform.position : startPosition;
        Vector3 to = next.transform.position;
        if (DistanceToSegment(transform.position, from, to) > maxOffLine) return false;
        if (!LineIsClear(transform.position, to)) return false;

        int count = next.Index + 1 < gates.Count ? 3 : 2;
        points = new Vector3[count];
        points[0] = from;
        points[1] = to;
        if (count == 3) points[2] = gates[next.Index + 1].transform.position;
        return true;
    }

    /// <summary>No wall, building or kerb between a and b at bumper height (the road itself, gates and cars don't count).</summary>
    private static bool LineIsClear(Vector3 a, Vector3 b)
    {
        Vector3 start = a + Vector3.up * 1.2f, end = b + Vector3.up * 1.2f;
        Vector3 dir = end - start;
        foreach (RaycastHit h in Physics.RaycastAll(start, dir.normalized, dir.magnitude))
        {
            if (h.collider.isTrigger || h.rigidbody != null) continue; // gates, cars
            if (h.normal.y > 0.6f) continue;                           // a rise in the road
            return false;
        }
        return true;
    }

    private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        p.y = a.y = b.y = 0f;
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(p, a + ab * t);
    }

    private static readonly System.Collections.Generic.HashSet<int> warnedGates = new System.Collections.Generic.HashSet<int>();

    /// <summary>
    /// If the road route to a gate is much longer than going straight there, the rival will
    /// drive a detour through other streets. Usually the road map (NavMesh) has a gap on the
    /// street you meant, or the gates are far apart with several ways between them.
    /// Warns once per gate in the Console.
    /// </summary>
    private void WarnIfDetour(RaceCheckpoint next, Vector3 goal)
    {
        if (warnedGates.Contains(next.Index)) return;
        RaceCheckpoint previous = next.Index > 0 ? race.Route.Checkpoints[next.Index - 1] : null;
        if (previous == null) return;
        // Measure from the previous gate, so it's about the race route, not where this car is now.
        NavMeshPath p = new NavMeshPath();
        if (!NavMesh.SamplePosition(previous.transform.position, out NavMeshHit a, 12f, NavMesh.AllAreas)) return;
        if (!NavMesh.CalculatePath(a.position, goal, NavMesh.AllAreas, p) || p.corners.Length < 2) return;
        float roadLength = 0f;
        for (int i = 1; i < p.corners.Length; i++) roadLength += Vector3.Distance(p.corners[i - 1], p.corners[i]);
        float straight = Vector3.Distance(a.position, goal);
        if (roadLength > straight * 1.5f + 30f)
        {
            warnedGates.Add(next.Index);
            Debug.LogWarning($"[Race] AI detour: the road route from '{previous.name}' to '{next.name}' is {roadLength:0} m " +
                             $"but they are only {straight:0} m apart, so rivals take other streets. Add a gate in between " +
                             "on the street you want, or check the NavMesh there (blue in the Scene view: Window → AI → Navigation).", next);
        }
    }

    /// <summary>Clears the once-per-gate warnings when a new race starts.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetWarnings() => warnedGates.Clear();

    [Tooltip("How far (m) the route is kept from the edge of the road in corners.")]
    [SerializeField] private float wallClearance = 4.5f;

    /// <summary>The route with its bends pushed off the road edge (see AwayFromEdges).</summary>
    private Vector3[] points = new Vector3[0];

    /// <summary>
    /// A NavMesh route goes around every corner touching the inside edge of the road, i.e. right
    /// along the wall. Push each bend point away from the nearest road edge so the car takes the
    /// corner with room to spare (never pushed off the road).
    /// </summary>
    private Vector3[] AwayFromEdges(Vector3[] corners)
    {
        Vector3[] result = (Vector3[])corners.Clone();
        for (int i = 1; i < result.Length - 1; i++) // first = the car, last = the gate: leave them
        {
            Vector3 p = result[i];
            if (!NavMesh.FindClosestEdge(p, out NavMeshHit edge, NavMesh.AllAreas)) continue;
            if (edge.distance >= wallClearance) continue;

            Vector3 away = p - edge.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = edge.normal; // exactly on the edge
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) continue;

            Vector3 wanted = edge.position + away.normalized * wallClearance;
            // Stop at the other side of the road if it's narrow.
            if (NavMesh.Raycast(p, wanted, out NavMeshHit other, NavMesh.AllAreas))
                wanted = Vector3.Lerp(p, other.position, 0.5f);
            result[i] = wanted;
        }
        return result;
    }

    private Vector3 PointAlongPath(float lookahead)
    {
        Vector3[] c = points;
        if (c.Length < 2)
            return target != null ? target.transform.position : transform.position + transform.forward * 10f;

        Vector3 a = c[0], b = c[1], ab = b - a;
        float t = ab.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(transform.position - a, ab) / ab.sqrMagnitude) : 1f;
        Vector3 cur = a + ab * t;
        float rem = lookahead;
        for (int i = 1; i < c.Length; i++)
        {
            float seg = FlatDistance(cur, c[i]);
            if (seg >= rem) return Vector3.Lerp(cur, c[i], rem / Mathf.Max(seg, 0.001f));
            rem -= seg;
            cur = c[i];
        }
        // Past the end of the path (the gate): keep going through it, toward the gate after it.
        // (Not the gate's own facing: if a gate is rotated the wrong way the car would turn back.)
        return c[c.Length - 1] + DirectionAfterGate(c[c.Length - 1]) * rem;
    }

    private Vector3 DirectionAfterGate(Vector3 gatePoint)
    {
        Vector3 dir = transform.forward;
        if (target != null)
        {
            var gates = race.Route.Checkpoints;
            int after = target.Index + 1;
            if (after < gates.Count) dir = gates[after].transform.position - gatePoint;   // next gate
            else dir = gatePoint - transform.position;                                     // finish: straight on
        }
        dir.y = 0f;
        return dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
    }

    /// <summary>Moves the aim point sideways (right = positive), but never off the road.</summary>
    private static Vector3 ShiftSideways(Vector3 aim, Vector3 further, float metres)
    {
        if (Mathf.Abs(metres) < 0.05f) return aim;
        Vector3 dir = further - aim;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return aim;
        Vector3 wanted = aim + Vector3.Cross(Vector3.up, dir.normalized) * metres;
        if (!NavMesh.SamplePosition(aim, out NavMeshHit start, 3f, NavMesh.AllAreas)) return aim;
        if (NavMesh.Raycast(start.position, wanted, out NavMeshHit edge, NavMesh.AllAreas))
            return Vector3.Lerp(start.position, edge.position, 0.7f);
        return wanted;
    }

    /// <summary>Car close in front: steer a few metres to the side to overtake instead of ramming it.</summary>
    private float AvoidCarAhead()
    {
        float length = 6f + Mathf.Max(car.ForwardSpeed, 0f) * 0.5f;
        Vector3 origin = transform.position + Vector3.up * 0.7f + transform.forward * 2.3f;
        foreach (RaycastHit h in Physics.RaycastAll(origin, transform.forward, length))
        {
            if (h.collider.isTrigger || h.rigidbody == null || h.collider.transform.IsChildOf(transform)) continue;
            // Pass on the side we prefer; centre-lane rivals pass on the left.
            float side = laneOffset >= 0.5f ? 1f : -1f;
            return side * 3.5f * (1f - h.distance / length);
        }
        return 0f;
    }

    /// <summary>Hopelessly stuck: put the car back on the road near where it is, facing its next checkpoint.</summary>
    private void Respawn(RaceCheckpoint next)
    {
        stuckCount = 0;
        stuckSeconds = 0f;
        reverseTimer = 0f;
        bestGateDistance = float.MaxValue;
        lastProgressTime = Time.time;

        // Second time stuck on the same gate: last resort, put the car in the gate itself, facing on.
        respawnsForGate = respawnGate == next ? respawnsForGate + 1 : 1;
        respawnGate = next;
        if (respawnsForGate >= 2)
        {
            Debug.LogWarning($"[Race] {DisplayName} could not reach '{next.name}' twice and was placed in the gate. " +
                             "Check that the gate stands on a road the AI can reach (see the F1 list).", next);
            Vector3 gatePos = next.transform.position;
            if (Physics.Raycast(gatePos + Vector3.up * 5f, Vector3.down, out RaycastHit ground, 15f, ~0, QueryTriggerInteraction.Ignore))
                gatePos = ground.point;
            Vector3 onward = DirectionAfterGateFrom(next, gatePos);
            PlaceAt(gatePos, Quaternion.LookRotation(onward));
            respawnsForGate = 0;
            return;
        }

        // A bit further along the road toward the gate, facing along the road.
        Repath(next);
        Vector3 pos = PointAlongPath(12f);
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 15f, NavMesh.AllAreas)) pos = hit.position;

        Vector3 face = PointAlongPath(20f) - pos;
        if (face.sqrMagnitude < 1f) face = next.transform.position - pos;
        face.y = 0f;
        Quaternion rot = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : transform.rotation;
        PlaceAt(pos, rot);
    }

    private RaceCheckpoint respawnGate;
    private int respawnsForGate;

    private void PlaceAt(Vector3 groundPos, Quaternion rot)
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = groundPos + Vector3.up * 1f;
        rb.rotation = rot;
        transform.SetPositionAndRotation(rb.position, rot);
        nextRepath = 0f;
    }

    /// <summary>Flat direction from a gate toward the gate after it (or the gate's own facing for the finish).</summary>
    private Vector3 DirectionAfterGateFrom(RaceCheckpoint gate, Vector3 from)
    {
        var gates = race.Route.Checkpoints;
        Vector3 dir = gate.Index + 1 < gates.Count ? gates[gate.Index + 1].transform.position - from : gate.transform.forward;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
