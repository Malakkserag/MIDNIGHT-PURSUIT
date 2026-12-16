using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// - Adds extra police "interceptors" (copies of the scene's police car with a much higher top speed,
///   default 80 m/s ≈ 288 km/h). They are placed right beside the original police car when the game
///   starts, so all police cars set off together from the same direction.
/// - Shows "POLICE IS COMING!!" every time a police car closes in on the player.
/// RaceHUD adds this component automatically.
/// </summary>
public class PoliceSpawner : MonoBehaviour
{
    [SerializeField] private int extraPolice = 2;
    [Tooltip("Interceptor top speed in m/s (90 = 324 km/h).")]
    [SerializeField] private float interceptorSpeed = 90f;
    [SerializeField] private float interceptorAcceleration = 48f;
    [Tooltip("Sideways gap between police cars in the starting formation (m).")]
    [SerializeField] private float formationSpacing = 4.5f;

    [Header("Warning")]
    [Tooltip("Show the warning when a police car gets closer than this (m).")]
    [SerializeField] private float warnDistance = 45f;
    [Tooltip("The warning can show again once every police car is further than this (m).")]
    [SerializeField] private float rearmDistance = 80f;

    private bool spawned;
    private bool warningArmed = false; // armed once the police have been far away: the warning is for police APPROACHING, not the start line-up
    private float lastWarning = -99f;

    private void Start()
    {
        // Spawn immediately (still in the menu, cars are held still), so everyone starts together.
        TrySpawnFormation();
    }

    [Header("More police over time")]
    [Tooltip("Police cars at the start of the chase.")]
    [SerializeField] private int startPolice = 1;
    [Tooltip("Escape time (s) when the first extra police car joins.")]
    [SerializeField] private float firstExtraAt = 15f;
    [Tooltip("After that, one more police car every this many seconds.")]
    [SerializeField] private float extraEvery = 15f;
    [SerializeField] private int maxPolice = 10;
    private int extrasAdded;
    private bool startPlaced;
    private RaceHUD hud;

    private void Update()
    {
        if (!spawned) TrySpawnFormation();
        if (GameState.IsPlaying) AddPoliceOverTime();
        if (GameState.IsPlaying) UpdateWarning();
    }

    private void TrySpawnFormation()
    {
        PoliceChaseAI original = FindAnyObjectByType<PoliceChaseAI>();
        if (original == null) return;
        spawned = true;

        Transform t = original.transform;
        // Slots: right, left, then further back right/left if more are added.
        var slots = new List<Vector3>();
        for (int i = 0; i < extraPolice; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            int row = i / 2;
            slots.Add(t.position + t.right * side * formationSpacing * (row + 1) - t.forward * row * 6f);
        }

        int n = 0;
        foreach (Vector3 slot in slots)
        {
            Vector3 pos = slot;
            // Keep it on the road (NavMesh); if the side is blocked, line up behind instead.
            if (!NavMesh.SamplePosition(slot, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                Vector3 behind = t.position - t.forward * 7f * (n + 1);
                if (NavMesh.SamplePosition(behind, out hit, 4f, NavMesh.AllAreas)) pos = hit.position;
            }
            else pos = hit.position;
            pos.y = t.position.y; // same height as the original (already sitting on the road)

            GameObject clone = Instantiate(original.gameObject, pos, t.rotation);
            clone.name = "PoliceInterceptor_" + (++n);
            // Runtime-added audio may have been copied too: remove it, AudioManager adds fresh audio.
            foreach (CarAudio a in clone.GetComponents<CarAudio>()) DestroyImmediate(a);
            foreach (AudioSource s in clone.GetComponents<AudioSource>()) DestroyImmediate(s);
            clone.GetComponent<PoliceChaseAI>().MakeInterceptor(interceptorSpeed, interceptorAcceleration);
        }

        // Start with only 'startPolice' cars (the scene may hold more): the rest join over time.
        int count = 0;
        foreach (PoliceChaseAI p in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None))
            if (++count > startPolice && p != original) Destroy(p.gameObject);
    }

    /// <summary>2 police for the first 20 s, then +1 every 12 s (up to maxPolice): the chase keeps getting harder.</summary>
    private void AddPoliceOverTime()
    {
        if (hud == null) hud = GetComponent<RaceHUD>();
        if (hud == null) hud = FindAnyObjectByType<RaceHUD>();
        if (hud == null || KnockoutMode.Active) return;
        // The first police car doesn't wait behind the player: at the start it comes out of a street somewhere ahead/aside.
        if (!startPlaced && !ModeCountdown.Running)
        {
            startPlaced = true;
            foreach (PoliceChaseAI p in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None)) PlaceOnRandomRoad(p.gameObject, 70f, 120f);
        }
        int due = hud.EscapeTime < firstExtraAt ? 0 : 1 + (int)((hud.EscapeTime - firstExtraAt) / extraEvery);
        if (due <= extrasAdded) return;
        extrasAdded = due;
        if (FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None).Length >= maxPolice) return;
        SpawnExtra();
        PickupSpawner.ShowToast("+1 POLICE CAR", new Color(1f, 0.3f, 0.3f));
    }

    /// <summary>Wanted level up: one more interceptor joins, next to an existing police car (out of the
    /// player's way; its own respawn logic brings it behind the player if it is far).</summary>
    public void SpawnExtra()
    {
        PoliceChaseAI original = FindAnyObjectByType<PoliceChaseAI>();
        if (original == null) return;
        Transform t = original.transform;
        GameObject clone = Instantiate(original.gameObject, t.position + t.right * 5f + Vector3.up * 0.5f, t.rotation);
        // It turns up out of a road somewhere around the player (not right behind them).
        PlaceOnRandomRoad(clone, 60f, 110f);
        clone.name = "PoliceInterceptor_Wanted";
        foreach (CarAudio a in clone.GetComponents<CarAudio>()) DestroyImmediate(a);
        foreach (AudioSource src in clone.GetComponents<AudioSource>()) DestroyImmediate(src);
        foreach (Transform child in clone.transform) if (child.name.StartsWith("Body_") || child.name == "UnderglowLight" || child.name == "CarFX") Destroy(child.gameObject);
        clone.GetComponent<PoliceChaseAI>().MakeInterceptor(interceptorSpeed, interceptorAcceleration);
    }

    /// <summary>
    /// Puts a police car on a random road 'min'-'max' m from the player, in any direction (ahead, a side
    /// street, behind), facing the player, so police come "out of the middle of the road" at random.
    /// Only open-road spots connected to the player by road are used.
    /// </summary>
    private void PlaceOnRandomRoad(GameObject police, float min, float max)
    {
        PoliceChaseAI ai = police.GetComponent<PoliceChaseAI>();
        Transform player = ai != null ? ai.Target : null;
        if (player == null) return;
        if (!NavMesh.SamplePosition(player.position, out NavMeshHit onNav, 8f, NavMesh.AllAreas)) return;
        var path = new NavMeshPath();
        for (int i = 0; i < 40; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Vector3 guess = player.position + new Vector3(dir.x, 0f, dir.y) * Random.Range(min, max);
            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, 12f, NavMesh.AllAreas)) continue;
            if (Mathf.Abs(hit.position.y - player.position.y) > 3f) continue;
            float d = Vector3.Distance(hit.position, player.position);
            if (d < min * 0.7f) continue;
            if (!NavMesh.CalculatePath(hit.position, onNav.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            Vector3 face = (path.corners.Length > 1 ? path.corners[1] : player.position) - hit.position; face.y = 0f;
            Quaternion rot = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face.normalized) : police.transform.rotation;
            if (!FleeingCarSpawner.IsOpenRoad(hit.position, rot)) continue;
            bool crowded = false;
            foreach (PoliceChaseAI other in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None))
                if (other.gameObject != police && (other.transform.position - hit.position).sqrMagnitude < 15f * 15f) { crowded = true; break; }
            if (crowded) continue;
            Rigidbody rb = police.GetComponent<Rigidbody>();
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.position = hit.position + Vector3.up * 0.6f; rb.rotation = rot; }
            police.transform.SetPositionAndRotation(hit.position + Vector3.up * 0.6f, rot);
            return;
        }
    }

    private void UpdateWarning()
    {
        float nearest = float.MaxValue;
        foreach (PoliceChaseAI p in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None))
        {
            if (p.Target == null) continue;
            nearest = Mathf.Min(nearest, Vector3.Distance(p.transform.position, p.Target.position));
        }
        if (nearest == float.MaxValue) return;

        if (nearest > rearmDistance) warningArmed = true;
        if (ModeCountdown.Showing) return; // don't cover the 3-2-1-GO!
        if (warningArmed && nearest < warnDistance && Time.time - lastWarning > 6f)
        {
            warningArmed = false;
            lastWarning = Time.time;
            PickupSpawner.ShowToast("POLICE IS COMING!!", new Color(1f, 0.2f, 0.15f));
        }
    }
}
