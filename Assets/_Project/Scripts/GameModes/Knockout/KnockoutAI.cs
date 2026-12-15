using UnityEngine;

/// <summary>
/// Knockout rival: picks a car to attack (often the player), rams it, and tries not to drive
/// off the edge itself. Uses the same SimpleCarController physics as every other car.
/// Created by KnockoutMode.
/// </summary>
[RequireComponent(typeof(SimpleCarController))]
public class KnockoutAI : MonoBehaviour
{
    [SerializeField] private float topSpeed = 21f;      // ~76 km/h: fast enough to hurt on a small arena
    [SerializeField] private float accel = 15f;
    [Tooltip("How far ahead (s) the car looks to see if it's about to leave the platform.")]
    [SerializeField] private float edgeLookAhead = 0.75f;
    [Tooltip("Keep this far (m) inside the platform edge.")]
    [SerializeField] private float edgeMargin = 3f;

    public KnockoutMode Mode { get; set; }

    /// <summary>The car this AI is attacking right now.</summary>
    public Transform Target => target;

    private SimpleCarController car;
    private Rigidbody rb;
    private Transform target;
    private float retargetAt;
    private float stuckTimer, reverseTimer;
    private float smoothSteer;

    private void Awake()
    {
        car = GetComponent<SimpleCarController>();
        rb = GetComponent<Rigidbody>();
        car.PlayerControlled = false;
        car.SetMaxSpeed(topSpeed);
        car.SetAcceleration(accel);
        car.RecoverWhenFlying = false;
    }

    private void FixedUpdate()
    {
        if (Mode == null || !Mode.Fighting || !GameState.IsPlaying)
        {
            car.SetInput(0f, 0f, true);
            return;
        }

        // A new victim every few seconds (or when the old one is gone).
        if (target == null || Time.time > retargetAt || !Mode.IsAlive(target))
        {
            target = Mode.PickTarget(transform);
            retargetAt = Time.time + Random.Range(2.5f, 5f);
        }
        if (target == null) { car.SetInput(0f, 0f, true); return; }

        // Just got rammed: like the player, the car has no control for a moment and slides with the
        // hit (it used to keep braking and steering away from the edge, so only the player ever fell).
        if (car.IsStunned && rb.linearVelocity.magnitude > 4f) // only while actually sliding from the hit
        {
            car.SetInput(0f, 0f, false);
            return;
        }

        Vector3 aim = target.position;
        Rigidbody targetRb = target.GetComponent<Rigidbody>();
        if (targetRb != null) aim += targetRb.linearVelocity * 0.3f; // aim where it's going
        // Close to the victim: CHARGE straight at it, faster, to land a real hit.
        bool charging = Vector3.Distance(transform.position, target.position) < 12f;
        car.SetMaxSpeed(charging ? topSpeed * 1.25f : topSpeed);

        // Edge safety: if our path is about to leave the platform, head back to the middle and brake.
        Vector3 predicted = rb.position + rb.linearVelocity * edgeLookAhead;
        bool edgeDanger = !Mode.IsInside(predicted, edgeMargin);
        if (edgeDanger) aim = Mode.Center;

        Vector3 to = aim - transform.position;
        to.y = 0f;
        float angle = Vector3.SignedAngle(transform.forward, to, Vector3.up);
        float targetSteer = Mathf.Clamp(angle / 35f, -1f, 1f);
        smoothSteer = Mathf.MoveTowards(smoothSteer, targetSteer, 6f * Time.fixedDeltaTime);

        float speed = car.ForwardSpeed;

        // Stuck (against another car, flipped back, etc.)? Back up for a moment.
        if (Mathf.Abs(speed) < 1f && reverseTimer <= 0f) stuckTimer += Time.fixedDeltaTime;
        else stuckTimer = 0f;
        if (stuckTimer > 1.5f) { reverseTimer = 0.8f; stuckTimer = 0f; }

        if (reverseTimer > 0f)
        {
            reverseTimer -= Time.fixedDeltaTime;
            car.SetInput(-1f, -smoothSteer, false);
        }
        else if (edgeDanger && Vector3.Dot(rb.linearVelocity, Mode.Center - rb.position) < 0f && speed > 6f)
        {
            car.SetInput(-1f, smoothSteer, false); // moving outward fast: brake hard while turning in
        }
        else if (Mathf.Abs(angle) > 120f && speed < 6f)
        {
            car.SetInput(-1f, -Mathf.Sign(angle), false); // target behind us: quick reverse-turn
        }
        else
        {
            car.SetInput(1f, smoothSteer, false);
        }
    }
}
