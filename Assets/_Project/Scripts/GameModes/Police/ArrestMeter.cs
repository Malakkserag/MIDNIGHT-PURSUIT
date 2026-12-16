using System;
using UnityEngine;

/// <summary>
/// The ARREST meter (the reverse of the BUSTING meter in chase mode). Put it on the fleeing car.
/// Fills fast while the player's police car touches/rams this car, slowly while it stays close.
/// Drains when apart, faster when far away. When full: the car is arrested and stops.
///
/// Hooks for the other Police-mode scripts:
///   Progress     - 0..1 for the HUD bar
///   AnyArrested  - static event fired once when any fleeing car is arrested (score +1, spawn the next car)
/// </summary>
[RequireComponent(typeof(FleeingCar))]
public class ArrestMeter : MonoBehaviour
{
    /// <summary>Fired once when any fleeing car gets arrested.</summary>
    public static event Action<FleeingCar> AnyArrested;

    [Header("Filling")]
    [Tooltip("Max gap (m) between the two car bodies that counts as touching.")]
    [SerializeField] private float touchGap = 0.25f;
    [Tooltip("Seconds of contact needed for a full meter.")]
    [SerializeField] private float arrestTime = 0.5f;
    [Tooltip("Gap (m) that counts as 'staying close'.")]
    [SerializeField] private float closeDistance = 8f;
    [Tooltip("Fill speed while close but not touching (0.4 = 40% of the contact speed).")]
    [SerializeField] private float closeFillRate = 0.4f;

    [Header("Draining")]
    [Tooltip("Drain speed when apart (0.35 = a full meter takes ~4 s to empty).")]
    [SerializeField] private float drainRate = 0.35f;
    [Tooltip("Gap (m) beyond which the meter drains fast.")]
    [SerializeField] private float farDistance = 40f;
    [SerializeField] private float farDrainRate = 1.5f;

    [Header("Testing")]
    [Tooltip("Draws a temporary bar and ARRESTED! text. Untick once PoliceModeHUD exists.")]
    [SerializeField] private bool showDebugBar = true;

    /// <summary>0..1: how close this car is to being arrested.</summary>
    public float Progress => Mathf.Clamp01(timer / arrestTime);

    private FleeingCar fleeing;
    private Collider myCollider;
    private Collider targetCollider;
    private float timer;
    private bool touchingTarget;
    private float arrestedAt = -100f;

    private void Awake()
    {
        fleeing = GetComponent<FleeingCar>();
        myCollider = GetComponent<Collider>();
    }

    private void FixedUpdate()
    {
        Transform target = fleeing.Target;
        if (!GameState.IsPlaying || fleeing.IsArrested || target == null)
        {
            touchingTarget = false;
            return;
        }

        float gap = BodyGap(target);
        bool touching = touchingTarget || gap < touchGap;
        touchingTarget = false; // refreshed by OnCollisionStay every physics step

        float dt = Time.fixedDeltaTime;
        if (touching) timer += dt;
        else if (gap < closeDistance) timer += dt * closeFillRate;
        else if (gap > farDistance) timer -= dt * farDrainRate;
        else timer -= dt * drainRate;
        timer = Mathf.Clamp(timer, 0f, arrestTime);

        if (timer >= arrestTime)
        {
            fleeing.Arrest();
            arrestedAt = Time.time;
            AnyArrested?.Invoke(fleeing);
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        Transform target = fleeing != null ? fleeing.Target : null;
        if (target != null && collision.transform.IsChildOf(target)) touchingTarget = true;
    }

    private void OnCollisionEnter(Collision collision) => OnCollisionStay(collision);

    /// <summary>Distance between the surfaces of the two car bodies (0 = touching). Same method as PoliceChaseAI.</summary>
    private float BodyGap(Transform target)
    {
        if (targetCollider == null || targetCollider.transform != target) targetCollider = target.GetComponent<Collider>();
        if (myCollider == null || targetCollider == null)
            return Vector3.Distance(transform.position, target.position);

        Vector3 onMe = myCollider.bounds.center;
        Vector3 onTarget = targetCollider.ClosestPoint(onMe);
        for (int i = 0; i < 4; i++)
        {
            onMe = myCollider.ClosestPoint(onTarget);
            onTarget = targetCollider.ClosestPoint(onMe);
        }
        return Vector3.Distance(onTarget, onMe);
    }

    // ---------- Temporary test display (PoliceModeHUD replaces this in Step 7) ----------
    private void OnGUI()
    {
        // PoliceModeManager draws the neon ARREST bar, so this test bar only shows without it.
        if (!showDebugBar || FindAnyObjectByType<PoliceModeManager>() != null) return;
        const float w = 300f, h = 22f;
        Rect back = new Rect((Screen.width - w) / 2f, 20f, w, h);
        GUI.Box(back, GUIContent.none);
        Color old = GUI.color;
        GUI.color = Color.Lerp(Color.yellow, Color.red, Progress);
        GUI.DrawTexture(new Rect(back.x + 2f, back.y + 2f, (w - 4f) * Progress, h - 4f), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(back.x + 8f, back.y + 2f, w, h), "ARREST");

        if (fleeing.IsArrested && Time.time - arrestedAt < 3f)
        {
            GUIStyle big = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.cyan; big.hover.textColor = big.normal.textColor;
            GUI.Label(new Rect(0f, Screen.height * 0.3f, Screen.width, 80f), "ARRESTED!", big);
        }
    }
}
