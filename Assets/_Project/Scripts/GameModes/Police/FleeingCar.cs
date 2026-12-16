using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// An AI car that runs away from the player's police car through the streets (NavMesh).
/// Path following is based on TrafficCar / PoliceChaseAI.
///
/// Hooks for the other Police-mode scripts:
///   Target     - the car being fled from (found automatically: the car that has PoliceSiren)
///   IsArrested - true after Arrest() was called; the car then stops
///   Arrest()   - called by the ARREST meter when it fills up
///
/// Debug: select the car during Play and read "Status" in the Inspector.
/// With Gizmos on, the route is drawn in cyan and the destination in yellow.
/// </summary>
[RequireComponent(typeof(SimpleCarController))]
public class FleeingCar : MonoBehaviour
{
    [Header("Speed")]
    [Tooltip("Top speed on straight roads in m/s. The player's is 50, so keep this lower or it can't be caught.")]
    [SerializeField] private float cruiseSpeed = 40f;
    [Tooltip("Acceleration (the player's is 32).")]
    [SerializeField] private float acceleration = 30f;
    [Tooltip("When the player is far behind, the car slows to this fraction of its speed so the chase never dies.")]
    [Range(0.3f, 1f)][SerializeField] private float farSpeedFactor = 0.6f;
    [Tooltip("How fast the AI turns the steering wheel (full lock per second).")]
    [SerializeField] private float steerRate = 3f;

    [Header("Fleeing")]
    [SerializeField] private int candidateCount = 10;
    [SerializeField] private float minDistance = 80f;
    [SerializeField] private float maxDistance = 160f;
    [Tooltip("Seconds between choosing a new escape route.")]
    [SerializeField] private float thinkInterval = 1.5f;
    [Tooltip("Seconds between route refreshes (keeps the route starting where the car is now).")]
    [SerializeField] private float repathInterval = 0.4f;
    [Tooltip("A new destination must score this much better than the current one before the car switches (stops dithering).")]
    [SerializeField] private float switchMargin = 20f;
    [Tooltip("Seconds after PLAY before the car starts driving.")]
    [SerializeField] private float startDelay = 0.5f;

    [Header("Debug (read-only)")]
    [Tooltip("What the car is doing right now. Select the car during Play to watch it.")]
    [SerializeField] private string status = "Waiting";

    /// <summary>The car being fled from. Found automatically (the car with PoliceSiren) if left empty.</summary>
    public Transform Target { get; set; }
    public bool IsArrested { get; private set; }

    /// <summary>Stops the car for good (used by the ARREST meter).</summary>
    public void Arrest() => IsArrested = true;

    private SimpleCarController car;
    private NavMeshPath path;
    private NavMeshPath tmpPath;
    private Vector3 destination;
    private bool hasDestination;
    private float smoothSteer;
    private float stuckTimer;
    private float reverseTimer;
    private float reverseSteer;
    private int stuckCount;
    private float lastStuckTime = -100f;
    private bool anyDirection; // after getting stuck twice: allow routes in any direction (e.g. turn back at the map edge)
    private float blockedTimer;

    // Places where the car got stuck (road blocks etc. that the NavMesh doesn't know about).
    // Routes passing near them are avoided for a while.
    [Header("Road blocks")]
    [Tooltip("Routes passing this close (m) to a place where the car got stuck are avoided.")]
    [SerializeField] private float blockedRadius = 8f;
    [Tooltip("Seconds a stuck place is remembered.")]
    [SerializeField] private float blockedMemory = 30f;
    private readonly System.Collections.Generic.List<Vector3> blockedSpots = new System.Collections.Generic.List<Vector3>();
    private readonly System.Collections.Generic.List<float> blockedTimes = new System.Collections.Generic.List<float>();
    private float nextThink;
    private float nextRepath;
    private float nextFind;
    private float playTime;

    private void Awake()
    {
        car = GetComponent<SimpleCarController>();
        car.PlayerControlled = false; // the AI drives it, not the keyboard
        car.SetMaxSpeed(cruiseSpeed);
        car.SetAcceleration(acceleration);
        path = new NavMeshPath();
        tmpPath = new NavMeshPath();
    }

    private void FixedUpdate()
    {
        // Menu / paused / game over / arrested: stand still.
        if (!GameState.IsPlaying || IsArrested || !FindTarget())
        {
            car.SetInput(0f, 0f, true);
            status = IsArrested ? "ARRESTED"
                   : !GameState.IsPlaying ? "Waiting (" + GameState.Current + ")"
                   : "No player found (needs PoliceSiren)";
            return;
        }

        playTime += Time.fixedDeltaTime;
        if (playTime < startDelay)
        {
            car.SetInput(0f, 0f, true);
            return;
        }

        // Backing up after getting stuck.
        if (reverseTimer > 0f)
        {
            reverseTimer -= Time.fixedDeltaTime;
            car.SetInput(-1f, reverseSteer, false);
            status = "Stuck - backing up";
            if (BlockedBehind()) reverseTimer = 0f;
            return;
        }

        if (Time.time >= nextThink) Think();
        else if (hasDestination && Time.time >= nextRepath)
        {
            nextRepath = Time.time + repathInterval;
            if (!Repath()) { hasDestination = false; nextThink = 0f; }
        }

        float speed = car.ForwardSpeed;
        bool routed = hasDestination && path.corners.Length >= 2;

        // Steer toward a point a little way ahead along the route ("carrot on a stick").
        float look = Mathf.Clamp(10f + Mathf.Abs(speed) * 0.8f, 10f, 30f);
        Vector3 aim = routed ? PointAlongPath(look) : transform.position + transform.forward * 10f;
        Vector3 to = aim - transform.position;
        to.y = 0f;
        float angle = Vector3.SignedAngle(transform.forward, to, Vector3.up);
        float wanted = Mathf.Clamp(angle / 45f, -1f, 1f);
        smoothSteer = Mathf.MoveTowards(smoothSteer, wanted, steerRate * Time.fixedDeltaTime);
        float steer = smoothSteer;

        // Whiskers: steer away from walls and slow down before hitting them.
        float wall = AvoidWalls(ref steer);

        // Rubber band: far ahead of the player = slow down a little.
        float dist = FlatDistance(transform.position, Target.position);
        float top = cruiseSpeed * Mathf.Lerp(1f, farSpeedFactor, Mathf.InverseLerp(60f, 150f, dist));
        car.SetMaxSpeed(top);

        // Slow down for sharp corners, walls and cars right in front.
        float sharp = Mathf.InverseLerp(15f, 80f, Mathf.Abs(angle));
        float safe = Mathf.Lerp(top, 9f, sharp);
        safe = Mathf.Min(safe, Mathf.Lerp(top, 5f, wall));
        float ahead = ObstacleAhead();
        safe = Mathf.Min(safe, Mathf.Lerp(top, 0f, ahead));
        if (!routed) safe = Mathf.Min(safe, 8f); // no route: drive carefully

        float throttle;
        if (ahead > 0.85f)
        {
            throttle = 0f;
            car.SetInput(0f, steer, true); // car right in front: stop
        }
        else
        {
            throttle = speed < safe ? 1f : (speed > safe + 4f ? -0.6f : 0.15f);
            car.SetInput(throttle, steer, false);
        }

        if (routed) status = $"Fleeing ({dist:0} m from player){(anyDirection ? " - turning back" : "")}";
        else status = "No route - searching";

        // Stuck = trying to drive but barely moving for 1.2 s: back up, turning the nose toward the route.
        if (Mathf.Abs(speed) < 1f && throttle > 0.1f) stuckTimer += Time.fixedDeltaTime;
        else stuckTimer = 0f;
        // Also stuck: stopped behind something solid that isn't moving for 2.5 s.
        if (ahead > 0.85f && Mathf.Abs(speed) < 1f) blockedTimer += Time.fixedDeltaTime;
        else blockedTimer = 0f;
        if (stuckTimer > 1.2f || blockedTimer > 2.5f) OnStuck(angle);
    }

    private void OnStuck(float angle)
    {
        stuckTimer = 0f;
        blockedTimer = 0f;
        reverseTimer = 1.5f;

        // Remember what's in front of us as blocked, so the next route goes around it.
        blockedSpots.Add(transform.position + transform.forward * 4f);
        blockedTimes.Add(Time.time);
        if (blockedSpots.Count > 8) { blockedSpots.RemoveAt(0); blockedTimes.RemoveAt(0); }
        // Reversing with the wheel turned the OTHER way swings the nose toward where we want to go.
        reverseSteer = Mathf.Abs(angle) > 5f ? -Mathf.Sign(angle) : (Random.value < 0.5f ? 1f : -1f);
        smoothSteer = 0f;

        // Stuck again soon after = this direction is a dead end (e.g. the edge of the map): allow any direction.
        stuckCount = Time.time - lastStuckTime < 8f ? stuckCount + 1 : 1;
        lastStuckTime = Time.time;
        if (stuckCount >= 2) anyDirection = true;

        hasDestination = false;
        nextThink = 0f; // choose a new route as soon as we've backed up
    }

    // ---------- Choosing where to run ----------

    private bool FindTarget()
    {
        if (Target != null) return true;
        if (Time.time < nextFind) return false;
        nextFind = Time.time + 1f;
        PoliceSiren siren = FindAnyObjectByType<PoliceSiren>();
        if (siren != null) Target = siren.transform;
        return Target != null;
    }

    /// <summary>Looks at a few possible destinations and switches to a clearly better one.</summary>
    private void Think()
    {
        nextThink = Time.time + thinkInterval;
        nextRepath = Time.time + repathInterval;

        // Refresh the route to the current destination; drop it if reached or unreachable.
        float currentScore = float.NegativeInfinity;
        if (hasDestination)
        {
            if (FlatDistance(transform.position, destination) < 15f || !Repath() || PassesBlockedSpot(path)) hasDestination = false;
            else currentScore = Score(destination, path);
        }

        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit from, 10f, NavMesh.AllAreas))
        {
            status = "Not on the NavMesh";
            nextThink = Time.time + 0.3f;
            return;
        }

        Vector3 away = transform.position - Target.position;
        away.y = 0f;
        away = away.sqrMagnitude > 1f ? away.normalized : transform.forward;

        Vector3 bestDest = default;
        float bestScore = float.NegativeInfinity;

        // Pass 1: far away, mostly away from the player (can turn up to 110 degrees, so side streets work).
        if (!anyDirection)
            TryCandidates(from.position, away, 110f, minDistance, maxDistance, ref bestDest, ref bestScore);

        // Pass 2: nothing found (dead end / map edge) or stuck twice: any direction, closer.
        if (float.IsNegativeInfinity(bestScore))
            TryCandidates(from.position, away, 180f, 30f, maxDistance, ref bestDest, ref bestScore);

        if (bestScore > currentScore + switchMargin)
        {
            destination = bestDest;
            hasDestination = Repath();
            if (hasDestination) anyDirection = false;
            else nextThink = Time.time + 0.3f;
        }
        else if (!hasDestination)
        {
            nextThink = Time.time + 0.3f; // found nothing: try again soon
        }
    }

    private void TryCandidates(Vector3 from, Vector3 away, float spread, float minD, float maxD,
                               ref Vector3 bestDest, ref float bestScore)
    {
        for (int i = 0; i < candidateCount; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-spread, spread), 0f) * away;
            Vector3 guess = from + dir * Random.Range(minD, maxD);
            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 25f, NavMesh.AllAreas)) continue;
            if (!NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, tmpPath)
                || tmpPath.status == NavMeshPathStatus.PathInvalid || tmpPath.corners.Length < 2) continue;

            // A partial path still gets us somewhere: use where it really ends.
            Vector3 end = tmpPath.corners[tmpPath.corners.Length - 1];
            if (FlatDistance(from, end) < 25f) continue;        // too close to be worth it
            if (Mathf.Abs(end.y - from.y) > 4f) continue;       // rooftop / different level
            if (PassesBlockedSpot(tmpPath)) continue;           // would drive into a road block again

            float s = Score(end, tmpPath);
            if (s > bestScore) { bestScore = s; bestDest = end; }
        }
    }

    /// <summary>Higher = better escape. Far from the player is good; heading at the player or a U-turn is bad.</summary>
    private float Score(Vector3 dest, NavMeshPath p)
    {
        Vector3 playerPos = Target.position;
        float away = FlatDistance(dest, playerPos);

        Vector3 firstLeg = p.corners[1] - p.corners[0];
        firstLeg.y = 0f;
        if (firstLeg.sqrMagnitude < 0.01f) return away;
        firstLeg.Normalize();

        Vector3 toPlayer = playerPos - transform.position;
        toPlayer.y = 0f;
        float towards = toPlayer.sqrMagnitude > 0.01f ? Vector3.Dot(firstLeg, toPlayer.normalized) : 0f;
        float uTurn = Vector3.Dot(firstLeg, transform.forward) < -0.3f ? 25f : 0f;

        return away - towards * 60f - uTurn;
    }

    /// <summary>True if the route goes near a place where we recently got stuck.</summary>
    private bool PassesBlockedSpot(NavMeshPath p)
    {
        for (int i = blockedSpots.Count - 1; i >= 0; i--)
        {
            if (Time.time - blockedTimes[i] > blockedMemory) { blockedSpots.RemoveAt(i); blockedTimes.RemoveAt(i); }
        }
        if (blockedSpots.Count == 0) return false;

        Vector3[] c = p.corners;
        if (c.Length < 2) return false;
        Vector3 start = c[0];
        start.y = 0f;
        Vector3 early = PointOnPath(c, 10f) - c[0];
        early.y = 0f;

        foreach (Vector3 spot in blockedSpots)
        {
            Vector3 q = spot;
            q.y = 0f;
            // Spot right next to the start (we're still at the road block): reject routes that head toward it.
            if (Vector3.Distance(start, q) < blockedRadius + 6f)
            {
                Vector3 toSpot = q - start;
                if (early.sqrMagnitude > 0.01f && toSpot.sqrMagnitude > 0.01f
                    && Vector3.Dot(early.normalized, toSpot.normalized) > 0.5f) return true;
            }
        }

        for (int s = 0; s < c.Length - 1; s++)
        {
            Vector3 a = c[s], b = c[s + 1];
            a.y = b.y = 0f;
            Vector3 ab = b - a;
            foreach (Vector3 spot in blockedSpots)
            {
                Vector3 q = spot;
                q.y = 0f;
                if (Vector3.Distance(start, q) < blockedRadius + 6f) continue; // handled above
                float t = ab.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
                if (Vector3.Distance(a + ab * t, q) < blockedRadius) return true;
            }
        }
        return false;
    }

    /// <summary>Recalculates the route from where we are now to the current destination.</summary>
    private bool Repath()
    {
        bool ok = NavMesh.SamplePosition(transform.position, out NavMeshHit from, 10f, NavMesh.AllAreas)
               && NavMesh.CalculatePath(from.position, destination, NavMesh.AllAreas, path)
               && path.status != NavMeshPathStatus.PathInvalid && path.corners.Length >= 2;
        if (!ok) path.ClearCorners();
        return ok;
    }

    // ---------- Driving helpers (adapted from TrafficCar / PoliceChaseAI) ----------

    /// <summary>0 = clear road, 1 = another car touching our bumper. The player's car doesn't count.</summary>
    private float ObstacleAhead()
    {
        float length = 5f + Mathf.Max(car.ForwardSpeed, 0f) * 0.6f;
        Vector3 origin = transform.position + Vector3.up * 0.7f + transform.forward * 2.2f;
        float worst = 0f;
        foreach (float yaw in new[] { 0f, -12f, 12f })
        {
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * transform.forward;
            foreach (RaycastHit h in Physics.RaycastAll(origin, dir, length))
            {
                if (h.collider.isTrigger || h.collider.transform.IsChildOf(transform)) continue;
                if (Target != null && h.collider.transform.IsChildOf(Target)) continue;
                if (h.rigidbody == null) continue; // only other cars count
                worst = Mathf.Max(worst, 1f - h.distance / length);
            }
        }
        return worst;
    }

    /// <summary>Three ray "whiskers" ahead: steer away from walls. Returns 0..1 = how hard to slow down.</summary>
    private float AvoidWalls(ref float steer)
    {
        float speed = Mathf.Max(car.ForwardSpeed, 0f);
        if (speed < 2f) return 0f;
        float length = Mathf.Clamp(6f + speed * 0.7f, 6f, 25f);
        Vector3 origin = transform.position + Vector3.up * 0.7f + transform.forward * 2f;

        float centre = WhiskerHit(origin, transform.forward, length);
        float left = WhiskerHit(origin, Quaternion.Euler(0f, -30f, 0f) * transform.forward, length * 0.7f);
        float right = WhiskerHit(origin, Quaternion.Euler(0f, 30f, 0f) * transform.forward, length * 0.7f);

        float push = right - left;
        if (centre > 0f && Mathf.Abs(push) < 0.1f) push = steer >= 0f ? -1f : 1f; // dead ahead: keep turning the way we were
        steer = Mathf.Clamp(steer - push * 0.8f * Mathf.Max(centre, Mathf.Max(left, right)), -1f, 1f);
        return centre;
    }

    /// <summary>0 = nothing within length, 1 = wall right at the origin. Cars and the road are ignored.</summary>
    private float WhiskerHit(Vector3 origin, Vector3 dir, float length)
    {
        foreach (RaycastHit h in Physics.RaycastAll(origin, dir, length))
        {
            if (h.collider.isTrigger || h.collider.transform.IsChildOf(transform)) continue;
            if (h.rigidbody != null) continue;   // cars are handled by ObstacleAhead
            if (h.normal.y > 0.7f) continue;     // road / ramp surface, not a wall
            return 1f - h.distance / length;
        }
        return 0f;
    }

    private bool BlockedBehind()
    {
        Vector3 origin = transform.position + Vector3.up * 0.7f - transform.forward * 2f;
        return WhiskerHit(origin, -transform.forward, 2.5f) > 0f;
    }

    private Vector3 PointAlongPath(float lookahead)
    {
        Vector3[] c = path.corners;
        if (c.Length < 2) return transform.position + transform.forward * 10f;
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
        return c[c.Length - 1];
    }

    /// <summary>The point a given distance along a list of corners, measured from the first one.</summary>
    private static Vector3 PointOnPath(Vector3[] c, float distance)
    {
        for (int i = 0; i < c.Length - 1; i++)
        {
            float seg = FlatDistance(c[i], c[i + 1]);
            if (seg >= distance) return Vector3.Lerp(c[i], c[i + 1], distance / Mathf.Max(seg, 0.001f));
            distance -= seg;
        }
        return c[c.Length - 1];
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // Select the car during Play (with Gizmos on) to see its route in cyan and its destination in yellow.
    private void OnDrawGizmosSelected()
    {
        if (path == null || path.corners.Length < 2) return;
        Gizmos.color = Color.cyan;
        Vector3[] c = path.corners;
        for (int i = 0; i < c.Length - 1; i++) Gizmos.DrawLine(c[i] + Vector3.up, c[i + 1] + Vector3.up);
        if (hasDestination)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(destination + Vector3.up, 1f);
        }
    }
}
