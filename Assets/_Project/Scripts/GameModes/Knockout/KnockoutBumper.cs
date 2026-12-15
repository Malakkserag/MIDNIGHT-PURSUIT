using UnityEngine;

/// <summary>
/// Knockout: makes rams actually push cars. When this car drives INTO another knockout car,
/// the other car gets shoved away (stronger the faster we hit) and loses grip for a moment,
/// so it slides toward the edge instead of stopping dead.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class KnockoutBumper : MonoBehaviour
{
    [Tooltip("How hard a hit shoves the other car (x our approach speed).")]
    [SerializeField] private float pushStrength = 0.75f;
    [Tooltip("A little lift so pushed cars hop instead of grinding.")]
    [SerializeField] private float lift = 0.08f;
    [SerializeField] private float stunSeconds = 0.7f;

    private Rigidbody rb;
    private float lastHit;

    private void Awake() => rb = GetComponent<Rigidbody>();

    private void OnCollisionEnter(Collision collision)
    {
        if (Time.time - lastHit < 0.25f) return;
        KnockoutBumper other = collision.rigidbody != null ? collision.rigidbody.GetComponent<KnockoutBumper>() : null;
        if (other == null) return;

        Vector3 dir = other.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        dir.Normalize();

        // Only the car that drives INTO the other one pushes (both get this callback).
        float approach = Vector3.Dot(rb.linearVelocity, dir);
        if (approach < 3f) return;
        lastHit = Time.time;

        Rigidbody otherRb = collision.rigidbody;
        otherRb.AddForce(dir * approach * pushStrength + Vector3.up * approach * lift, ForceMode.VelocityChange);
        SimpleCarController otherCar = otherRb.GetComponent<SimpleCarController>();
        if (otherCar != null) otherCar.Stun(stunSeconds);
    }
}
