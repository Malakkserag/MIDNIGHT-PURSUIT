using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Drives a SimpleCarController toward a target car. Busts the player if it stays close long enough.
/// Optionally flashes red/blue siren lights.
/// </summary>
[RequireComponent(typeof(SimpleCarController))]
public class PoliceChaseAI : MonoBehaviour
{
    /// <summary>Fired once when any police car catches the target.</summary>
    public static event Action Busted;
    public static bool IsBusted { get; private set; }

    [SerializeField] private Transform target;
    [SerializeField] private float maxSpeed = 26f;
    [SerializeField] private float startDelay = 3f;
    [Tooltip("Minimum top speed of every police car in m/s (85 = 306 km/h, faster than the player's nitro).")]
    [SerializeField] private float policeTopSpeed = 85f;
    [SerializeField] private float policeAcceleration = 45f;

    [Header("Pathfinding (needs a baked NavMesh)")]
    [Tooltip("Closer than this, drive straight at the player instead of following the path.")]
    [SerializeField] private float directChaseDistance = 28f;
    [SerializeField] private float cornerReachDistance = 6f;
    [Tooltip("How fast the police turns its steering wheel (full lock per second).")]
    [SerializeField] private float steerRate = 5f;
    private float smoothSteer;
    private bool turningAround;
    private float turnAroundTimer;
    [Tooltip("Top-speed multiplier when far behind the player (rubber-banding).")]
    [SerializeField] private float catchUpBoost = 1.35f;
    [Tooltip("Seconds without getting closer before the police respawns on the road behind the player.")]
    [SerializeField] private float respawnAfter = 4f;
    [Tooltip("Closer than this (m) the police is still in the chase and never respawns.")]
    [SerializeField] private float keepChasingDistance = 40f;
    [Tooltip("Only respawn when further than this (m) from the player.")]
    [SerializeField] private float respawnMinDistance = 70f;

    [Header("Catching")]
    [Tooltip("Max gap (m) between the two car bodies that counts as touching. Works on any side.")]
    [SerializeField] private float touchGap = 0.1f;
    [Tooltip("Seconds of contact needed to bust the player.")]
    [SerializeField] private float bustContactTime = 0.5f;
    [Tooltip("How fast the contact meter empties when not touching (0.35 = takes ~3.4 s to fully empty).")]
    [SerializeField] private float contactDrainRate = 0.35f;

    /// <summary>0..1: how close the player is to being busted (for a HUD bar).</summary>
    public float BustProgress => Mathf.Clamp01(closeTimer / bustContactTime);

    [Header("Siren (optional)")]
    [SerializeField] private Light redLight;
    [SerializeField] private Light blueLight;
    [SerializeField] private float flashRate = 6f;

    private SimpleCarController car;
    private float stuckTimer;
    private float reverseTimer;
    private float closeTimer;
    private float timeAlive;

    /// <summary>Set by WantedSystem: police top speed grows with the wanted level (1 = normal).</summary>
    public static float WantedSpeedMultiplier = 1f;

    public Transform Target
    {
        get => target;
        set => target = value;
    }

    /// <summary>Turns this police car into an interceptor (used by PoliceSpawner for the extra cars).</summary>
    public void MakeInterceptor(float topSpeed, float accel)
    {
        maxSpeed = topSpeed;
        catchUpBoost = 1.05f; // already fast enough
        if (car == null) car = GetComponent<SimpleCarController>();
        car.SetMaxSpeed(topSpeed);
        car.SetAcceleration(accel);
    }

    /// <summary>Empties the BUSTING meter of every police car (Repair pickup).</summary>
    public static void ClearAllBustProgress()
    {
        foreach (PoliceChaseAI p in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None)) p.closeTimer = 0f;
    }

    public void SetSirenLights(Light red, Light blue)
    {
        redLight = red;
        blueLight = blue;
    }

    private void Awake()
    {
        startDelay = Mathf.Min(startDelay, 0.5f); // the 3-2-1-GO! countdown is the head start now
        car = GetComponent<SimpleCarController>();
        car.PlayerControlled = false;
        // Every police car is faster than the player, even with nitro (player: 180 km/h, ~260 with nitro).
        maxSpeed = Mathf.Max(maxSpeed, policeTopSpeed);
        catchUpBoost = Mathf.Min(catchUpBoost, 1.1f); // already faster than the player
        car.SetMaxSpeed(maxSpeed);
        car.SetAcceleration(policeAcceleration);
        IsBusted = false;
    }

    private void Update()
    {
        FlashSiren();
    }

    private void FixedUpdate()
    {
        if (!GameState.IsPlaying)
        {
            car.SetInput(0f, 0f, true); // wait in the menu; start delay counts from PLAY
            Status = GameState.Current.ToString();
            return;
        }

        timeAlive += Time.fixedDeltaTime;
        if (target == null || IsBusted || timeAlive < startDelay)
        {
            car.SetInput(0f, 0f, true);
            return;
        }

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        // On another level (a bridge or flyover above/below the player)? Then the police is NOT close,
        // even if it is right under them on the map: count the height gap heavily. Before, police on the
        // road under the highway sat "next to" the player for ages and were never brought back.
        float heightGap = Mathf.Abs(target.position.y - transform.position.y);
        float reachDistance = distance + Mathf.Max(0f, heightGap - 2f) * 15f;

        // Follow the streets: aim at the next corner of the NavMesh path (straight at the player if close
        // or if the scene has no NavMesh baked).
        // Close up: aim where the player is GOING (a little ahead of them), so the police cuts in
        // and rams instead of chasing its tail around them.
        Rigidbody targetRb = target.GetComponent<Rigidbody>();
        Vector3 lead = targetRb != null ? targetRb.linearVelocity * Mathf.Clamp(distance / 20f, 0f, 0.6f) : Vector3.zero;
        // Only drive straight at the player when nothing is in between. A wall/hedge between us
        // means: follow the road path around it instead of pushing into the wall forever.
        bool closeRange = heightGap < 3f && (distance < 15f || (distance < Mathf.Max(directChaseDistance, 60f) && HasLineOfSight()));
        // Two kinds of police (by car): "rammers" drive straight into the player, "cutters" aim further
        // ahead to get in front and block. Without this they all matched the player's speed and
        // drove in a neat line next to them.
        bool cutter = (GetInstanceID() & 1) == 0;
        // Cut in front only when driving the same way as the player; head-on (e.g. a roadblock), aim
        // straight at them. (A big lead head-on made the police steer AWAY from the player.)
        bool sameWay = targetRb != null && Vector3.Dot(targetRb.linearVelocity, transform.forward) > 0f;
        if (closeRange) lead *= cutter && sameWay ? 1.6f : 0f;
        Vector3 aimPoint = closeRange ? target.position + lead : NextPathPoint();
        Vector3 toAim = aimPoint - transform.position;
        toAim.y = 0f;
        float angle = Vector3.SignedAngle(transform.forward, toAim, Vector3.up);
        // Smooth steering: turn the wheel gradually instead of snapping left/right every frame
        // (the snapping caused the zig-zag "weird" driving).
        float targetSteer = Mathf.Clamp(angle / 45f, -1f, 1f);
        smoothSteer = Mathf.MoveTowards(smoothSteer, targetSteer, steerRate * Time.fixedDeltaTime);
        float steer = smoothSteer;

        // BUG FIX (police driving into buildings): "whiskers" look ahead for walls and steer away.
        float wallBrake = AvoidWalls(ref steer);

        // Catch-up: the further behind, the faster (up to catchUpBoost x normal top speed).
        float boost = Mathf.Lerp(1f, Mathf.Max(catchUpBoost, 1.6f), Mathf.InverseLerp(20f, 100f, distance));
        car.SetMaxSpeed(maxSpeed * boost * WantedSpeedMultiplier);

        float gap = BodyGap();
        bool nearTarget = gap < touchGap + 2f;

        // Stuck against a wall? Back up for a moment.
        // (Not when pushing against the player â€” that's the police doing its job.)
        if (Mathf.Abs(car.ForwardSpeed) < 1f && !nearTarget) stuckTimer += Time.fixedDeltaTime;
        else stuckTimer = 0f;
        if (stuckTimer > 1.2f)
        {
            reverseTimer = 1f;
            stuckTimer = 0f;
            nextRepath = 0f; // pick a fresh route after backing off
        }

        // Not getting any closer for a long time (stuck, lost, or hopelessly behind)?
        // Respawn on the road behind the player, out of the player's sight.
        // Progress = getting closer, or actually touching the player. Merely being near
        // (e.g. stuck behind a wall next to them) is NOT progress.
        // BUG FIX (police comes close, then "gives up" and vanishes): tailing the player at close range
        // never beat the old best distance, so after a few seconds the police was teleported 30-80 m
        // BACK. Staying close now counts as progress, and respawning only happens when actually far away.
        if (reachDistance < keepChasingDistance || reachDistance < bestDistance - 5f || BustProgress > 0f)
        {
            bestDistance = reachDistance;
            noProgressTimer = 0f;
        }
        else
        {
            noProgressTimer += Time.fixedDeltaTime;
        }
        // PRESSURE: a police car that is far away for a few seconds is brought back behind the player,
        // so the chase never goes quiet (before, nobody came near the player for 30 s at the start).
        farTimer = reachDistance > 60f ? farTimer + Time.fixedDeltaTime : 0f;
        if (farTimer > 2f && TryRespawnBehindTarget(farTimer > 5f))
        {
            farTimer = 0f; noProgressTimer = 0f; bestDistance = float.MaxValue;
            Status = "Back on the player's tail";
            return;
        }
        if (noProgressTimer > Mathf.Min(respawnAfter, 2.5f) && distance > 50f && TryRespawnBehindTarget(false))
        {
            noProgressTimer = 0f;
            bestDistance = float.MaxValue;
            Status = "Respawned behind player";
            return;
        }

        // Player beside/behind us at close range and we're slow? Circling won't work (a car can't turn
        // on the spot). Do a quick reverse-turn to point the nose at the player, like a 3-point turn.
        // HIT-AND-RUN FIX: after ramming, the police used to fly past and keep going (or circle wide).
        // Now, if the player ends up behind us nearby, we brake hard, then reverse-turn until our nose
        // points back at them, then ram again.
        Vector3 toPlayer = target.position - transform.position;
        toPlayer.y = 0f;
        float playerAngle = Vector3.SignedAngle(transform.forward, toPlayer, Vector3.up);
        turnAroundCooldown -= Time.fixedDeltaTime;
        bool playerBehind = distance < 40f && Mathf.Abs(playerAngle) > 100f && turnAroundCooldown <= 0f && HasLineOfSight();

        if (turningAround)
        {
            // Reverse with the wheel turned AWAY from the player: the nose swings toward them.
            car.SetInput(-1f, -Mathf.Sign(playerAngle), false);
            turnAroundTimer -= Time.fixedDeltaTime;
            Status = "Turning around";
            // BUG FIX (police wiggling back and forth forever): stop when facing the player, when time
            // is up, or when backing into something — then wait before trying another turn-around.
            if (Mathf.Abs(playerAngle) < 50f || turnAroundTimer <= 0f || BlockedBehind())
            {
                turningAround = false;
                turnAroundCooldown = 1.5f;
            }
        }
        else if (playerBehind && !nearTarget)
        {
            if (car.ForwardSpeed > 4f)
            {
                car.SetInput(-1f, 0f, false); // brake first (negative throttle while rolling forward)
                Status = "Braking to turn around";
            }
            else
            {
                turningAround = true;
                turnAroundTimer = 2f;
            }
        }
        else if (reverseTimer > 0f)
        {
            reverseTimer -= Time.fixedDeltaTime;
            car.SetInput(-1f, -steer, false); // reverse and turn the other way
            Status = "Stuck - reversing";
        }
        else if (closeRange)
        {
            // Ram: full throttle at the player, no corner braking, and a little faster than the
            // player so it can actually hit them instead of sitting next to them.
            car.SetMaxSpeed(maxSpeed * Mathf.Max(boost, 1.35f) * WantedSpeedMultiplier);
            // Within 35 m: stay ON the player instead of flying past. Aim straight at them and don't
            // go much faster than them, so the police keep hitting and pushing again and again.
            // PURSUIT ASSIST (a classic arcade-racer trick): close up, a pull towards the player is added
            // on top of the car physics, so the police really reach the player and hit them.
            Rigidbody myRb = car.GetComponent<Rigidbody>();
            if (distance < 50f && myRb != null)
            {
                Vector3 pull = toTarget.normalized * Mathf.Lerp(28f, 12f, distance / 50f);
                myRb.AddForce(pull, ForceMode.Acceleration);
            }
            if (distance < 35f && targetRb != null)
            {
                float playerSpeed = targetRb.linearVelocity.magnitude;
                car.SetMaxSpeed(Mathf.Max(playerSpeed + 12f, 25f));
                if (!(distance < 12f && Mathf.Abs(playerAngle) > 25f && Mathf.Abs(playerAngle) < 110f))
                    steer = Mathf.Clamp(playerAngle / 35f, -1f, 1f);
            }
            // Side by side (player at our side, close)? Slam the wheel towards them.
            if (distance < 12f && Mathf.Abs(playerAngle) > 25f && Mathf.Abs(playerAngle) < 110f)
            {
                steer = Mathf.Sign(playerAngle);
                Status = "Side slam";
            }
            else Status = cutter ? "Cutting in front" : "Ramming player";
            car.SetInput(1f, steer, false);
        }
        else
        {
            // Slow down for corners like a real driver: the sharper the turn ahead and the closer it is,
            // the lower the safe speed. Over it â†’ lift off / brake instead of slamming into buildings.
            float cornerDist = FlatDistance(transform.position, aimPoint);
            float sharpness = Mathf.InverseLerp(15f, 90f, Mathf.Abs(angle));
            float nearness = Mathf.InverseLerp(40f, 8f, cornerDist);
            float safeSpeed = Mathf.Lerp(maxSpeed * boost, 20f, sharpness * Mathf.Max(nearness, sharpness > 0.8f ? 1f : 0f));
            float speed = car.ForwardSpeed;
            safeSpeed = Mathf.Min(safeSpeed, Mathf.Lerp(maxSpeed * boost, 6f, wallBrake));
            float throttle = speed < safeSpeed ? 1f : (speed > safeSpeed + 4f ? -0.6f : 0.2f);
            car.SetInput(throttle, steer, false);
            Status = distance < directChaseDistance ? "Ramming player"
                   : HasPath ? $"Following streets ({distance:0} m)"
                   : $"NO PATH - driving straight ({distance:0} m)";
        }

        // Catch check: the physics engine reports the two car bodies actually colliding
        // (any side, any speed), or they are within a hair of each other.
        bool touching = touchingTarget || gap < touchGap;
        touchingTarget = false; // refreshed by OnCollisionStay every physics step
        // Contact meter: fills while touching and drains slowly between hits, so repeated
        // rams add up (cars bounce apart on every hit, which used to reset the timer).
        // Boxed in: police right next to a player who is slow/stuck also counts (more slowly), so
        // sitting next to the police is no longer safe.
        Rigidbody trb = target.GetComponent<Rigidbody>();
        bool boxedIn = !touching && gap < 2.5f && trb != null && trb.linearVelocity.magnitude < 8f;
        if (touching) closeTimer += Time.fixedDeltaTime;
        else if (boxedIn) closeTimer += Time.fixedDeltaTime * 0.6f;
        else closeTimer = Mathf.Max(0f, closeTimer - Time.fixedDeltaTime * Mathf.Min(contactDrainRate, 0.2f));
        if (closeTimer >= bustContactTime)
        {
            IsBusted = true;
            GameState.SetBusted();
            Busted?.Invoke();
        }
    }

    [Header("Debug (read-only)")]
    [Tooltip("What the police is doing right now. Select PoliceCar during Play to watch it.")]
    [SerializeField] private string status = "Waiting";
    public string Status { get => status; private set => status = value; }

    private float bestDistance = float.MaxValue;
    private float noProgressTimer;

    private bool HasLineOfSight()
    {
        // Cast at roof height (1.6 m): kerbs, low rails, hedges and road bumps used to "block the view",
        // so the police never switched to ramming and kept following the road path with corner braking.
        Vector3 from = transform.position + Vector3.up * 1.6f;
        Vector3 to = target.position + Vector3.up * 1.6f;
        foreach (RaycastHit h in Physics.RaycastAll(from, (to - from).normalized, Vector3.Distance(from, to)))
        {
            if (h.collider.isTrigger || h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(target)) continue;
            if (h.normal.y > 0.5f) continue; // ground / ramps
            if (h.rigidbody != null) continue; // other cars (traffic) don't block the view of the player
            return false;
        }
        return true;
    }

    private float turnAroundCooldown;

    /// <summary>
    /// Three short ray "whiskers" (centre, left, right) in front of the car. A wall ahead nudges the
    /// steering away from it. Returns 0..1: how hard to slow down (1 = wall right in front).
    /// The player car and the ground are ignored.
    /// </summary>
    private float AvoidWalls(ref float steer)
    {
        float speed = Mathf.Max(car.ForwardSpeed, 0f);
        if (speed < 2f) return 0f;
        float length = Mathf.Clamp(6f + speed * 0.7f, 6f, 25f);
        Vector3 origin = transform.position + Vector3.up * 1.2f + transform.forward * 2f; // above kerbs and guard rails

        float centre = WhiskerHit(origin, transform.forward, length);
        float left = WhiskerHit(origin, Quaternion.Euler(0f, -30f, 0f) * transform.forward, length * 0.7f);
        float right = WhiskerHit(origin, Quaternion.Euler(0f, 30f, 0f) * transform.forward, length * 0.7f);

        // Closer hit on one side → steer to the other side.
        float push = right - left;
        if (centre > 0f && Mathf.Abs(push) < 0.1f) push = steer >= 0f ? 1f : -1f; // dead ahead: keep turning the way we were
        steer = Mathf.Clamp(steer - push * 0.8f * Mathf.Max(centre, Mathf.Max(left, right)), -1f, 1f);
        return centre;
    }

    /// <summary>0 = nothing within length, 1 = obstacle right at the origin.</summary>
    private float WhiskerHit(Vector3 origin, Vector3 dir, float length)
    {
        foreach (RaycastHit h in Physics.RaycastAll(origin, dir, length))
        {
            if (h.collider.isTrigger || h.collider.transform.IsChildOf(transform)) continue;
            if (target != null && h.collider.transform.IsChildOf(target)) continue; // ramming the player is fine
            if (h.normal.y > 0.7f) continue; // road / ramp surface, not a wall
            return 1f - h.distance / length;
        }
        return 0f;
    }

    private bool BlockedBehind()
    {
        Vector3 origin = transform.position + Vector3.up * 0.7f - transform.forward * 2f;
        return WhiskerHit(origin, -transform.forward, 2.5f) > 0f;
    }

    private bool HasPath =>path != null && path.corners.Length >= 2;

    private float farTimer;
    private static float lastAnyRespawn = -99f;

    /// <param name="anywhere">Waited too long: also accept spots the camera can see and partial road paths.</param>
    private bool TryRespawnBehindTarget(bool anywhere = false)
    {
        // "Cutters" come back AHEAD of the player (a roadblock coming at them), "rammers" behind.
        // Ahead uses the player's velocity so it lands on the road they are really driving on.
        bool ahead = (GetInstanceID() & 1) == 0;
        Rigidbody prb = target.GetComponent<Rigidbody>();
        Vector3 travel = prb != null && prb.linearVelocity.sqrMagnitude > 25f ? prb.linearVelocity.normalized : target.forward;
        // One police car respawns at a time (5 of them used to land on the same spot, on top of each
        // other, then fly apart), each at its own random distance and lane.
        if (Time.time - lastAnyRespawn < 1.2f) return false;
        foreach (float baseBack in new[] { 40f, 30f, 55f, 70f, 25f, 45f })
        {
            float back = baseBack + UnityEngine.Random.Range(-8f, 8f);
            Vector3 side = Vector3.Cross(Vector3.up, travel) * UnityEngine.Random.Range(-4f, 4f);
            Vector3 guess = (ahead ? target.position + travel * (back + 20f) : target.position - target.forward * back) + side;
            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 15f, NavMesh.AllAreas)) continue;

            // Must be on the same road level as the player (not a rooftop or a plaza above/below)
            // and actually connected to the player by road.
            if (Mathf.Abs(hit.position.y - target.position.y) > 2f) continue;
            if (!NavMesh.SamplePosition(target.position, out NavMeshHit playerOnNav, 8f, NavMesh.AllAreas)) continue;
            var check = new NavMeshPath();
            if (!NavMesh.CalculatePath(hit.position, playerOnNav.position, NavMesh.AllAreas, check)
                || (check.status != NavMeshPathStatus.PathComplete && !anywhere)) continue;

            // Don't pop into existence where the player can see it.
            Camera cam = Camera.main;
            if (cam != null && !anywhere && !ahead) // a roadblock far ahead may appear in view
            {
                Vector3 vp = cam.WorldToViewportPoint(hit.position);
                if (vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f) continue;
            }

            Vector3 face = target.position - hit.position;
            face.y = 0f;
            Quaternion faceRot = Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : target.forward, Vector3.up);
            // Real road only (no pavement, no building floor), room for the car, and no other police there.
            if (!FleeingCarSpawner.IsOpenRoad(hit.position, faceRot)) continue;
            bool crowded = false;
            foreach (PoliceChaseAI other in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None))
                if (other != this && (other.transform.position - hit.position).sqrMagnitude < 15f * 15f) { crowded = true; break; }
            if (crowded) continue;
            lastAnyRespawn = Time.time;
            Rigidbody rb = GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = hit.position + Vector3.up * 1f;
            rb.rotation = Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : target.forward, Vector3.up);
            nextRepath = 0f;
            return true;
        }
        // FALLBACK that always works: a point the player drove through 30-70 m ago (it is road for sure).
        // Before, when every check above failed (road under a lamp arm, odd meshes...), the police were
        // never brought back at all and the player drove alone.
        if (PoliceSpawner.TryTrailSpot(30f, 70f, this, out Vector3 tp, out Quaternion tr))
        {
            lastAnyRespawn = Time.time;
            Rigidbody rb = GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = tp + Vector3.up * 0.8f;
            rb.rotation = tr;
            nextRepath = 0f;
            return true;
        }
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        if (path == null || path.corners.Length < 2) return;
        Gizmos.color = Color.cyan;
        Vector3[] c = path.corners;
        for (int i = 0; i < c.Length - 1; i++) Gizmos.DrawLine(c[i] + Vector3.up, c[i + 1] + Vector3.up);
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(c[Mathf.Min(cornerIndex, c.Length - 1)] + Vector3.up, 0.6f);
    }

    private NavMeshPath path;
    private float nextRepath;
    private int cornerIndex;

    /// <summary>Next point to drive toward along the street path to the player.</summary>
    private Vector3 NextPathPoint()
    {
        if (path == null) path = new NavMeshPath();

        if (Time.time >= nextRepath)
        {
            nextRepath = Time.time + 0.5f;
            cornerIndex = 1;
            bool ok = NavMesh.SamplePosition(transform.position, out NavMeshHit from, 8f, NavMesh.AllAreas)
                   && NavMesh.SamplePosition(target.position, out NavMeshHit to, 8f, NavMesh.AllAreas)
                   && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
            // A partial path ends somewhere unreachable (e.g. player on a sidewalk island): still use it
            // to get as close as possible, but an invalid one is dropped.
            if (!ok || path.status == NavMeshPathStatus.PathInvalid) path.ClearCorners();
        }

        Vector3[] corners = path.corners;
        if (corners.Length < 2) return target.position; // no NavMesh: old straight-line behaviour

        // "Carrot on a stick": aim at a point a fixed distance AHEAD along the route (further at speed),
        // not at the next corner itself. Gives smooth, wide turns instead of jerky corner-to-corner driving.
        float lookahead = Mathf.Clamp(8f + Mathf.Abs(car.ForwardSpeed) * 0.6f, 8f, 30f);
        return PointAlongPath(corners, lookahead);
    }

    private Vector3 PointAlongPath(Vector3[] corners, float lookahead)
    {
        // Start from the point on the path closest to us (projected onto the first segment).
        Vector3 pos = transform.position;
        Vector3 a = corners[0], b = corners[1];
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(pos - a, ab) / ab.sqrMagnitude) : 1f;
        Vector3 current = a + ab * t;
        float remaining = lookahead;

        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 next = corners[i];
            float seg = FlatDistance(current, next);
            if (seg >= remaining) return Vector3.Lerp(current, next, remaining / Mathf.Max(seg, 0.001f));
            remaining -= seg;
            current = next;
        }
        cornerIndex = corners.Length - 1;
        return corners[corners.Length - 1];
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private bool touchingTarget;

    private void OnCollisionStay(Collision collision)
    {
        if (target != null && collision.transform.IsChildOf(target)) touchingTarget = true;
    }

    private void OnCollisionEnter(Collision collision) => OnCollisionStay(collision);

    private Collider myCollider;
    private Collider targetCollider;

    /// <summary>Distance between the surfaces of the two car bodies (0 = touching), on any side.</summary>
    private float BodyGap()
    {
        if (myCollider == null) myCollider = GetComponent<Collider>();
        if (targetCollider == null || targetCollider.transform != target) targetCollider = target.GetComponent<Collider>();
        if (myCollider == null || targetCollider == null)
            return Vector3.Distance(transform.position, target.position); // fallback

        // Bounce between the two bodies a few times to find the true closest pair of points.
        Vector3 onMe = myCollider.bounds.center;
        Vector3 onTarget = targetCollider.ClosestPoint(onMe);
        for (int i = 0; i < 4; i++)
        {
            onMe = myCollider.ClosestPoint(onTarget);
            onTarget = targetCollider.ClosestPoint(onMe);
        }
        return Vector3.Distance(onTarget, onMe);
    }

    private void FlashSiren()
    {
        if (redLight == null || blueLight == null) return;
        bool red = Mathf.Repeat(Time.time * flashRate, 2f) < 1f;
        redLight.enabled = red;
        blueLight.enabled = !red;
    }
}
