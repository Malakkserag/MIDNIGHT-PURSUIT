using System.Collections;
using UnityEngine;

/// <summary>
/// Keeps several fleeing cars (6 by default) driving at the same time, from spawn-point objects in the scene.
/// When one is arrested: counts it, removes it after a short pause, and spawns a new one in its place.
///
/// Setup: put this on an empty object, drag the FleeingCar prefab into "Car Prefab",
/// and drag each spawn-point object into "Spawn Points" (their blue arrow = the way the car faces).
/// </summary>
public class FleeingCarSpawner : MonoBehaviour
{
    [SerializeField] private FleeingCar carPrefab;
    [SerializeField] private Transform[] spawnPoints;

    [Tooltip("Spawn points closer than this to the player are skipped (so a car never appears on top of you).")]
    [SerializeField] private float minSpawnDistance = 50f;
    [Tooltip("Spawn points further than this are only used if no nearer one is free.")]
    [SerializeField] private float maxSpawnDistance = 250f;
    [Tooltip("Seconds the arrested car stays (ARRESTED! moment) before the next one appears.")]
    [SerializeField] private float nextCarDelay = 2.5f;
    [Tooltip("How many cars to arrest are driving at the same time.")]
    [SerializeField] private int carsAtOnce = 6;

    /// <summary>Cars arrested this round.</summary>
    public int CarsCaught { get; private set; }

    /// <summary>All cars still running away.</summary>
    public readonly System.Collections.Generic.List<FleeingCar> Cars = new System.Collections.Generic.List<FleeingCar>();

    /// <summary>The nearest car still running away (the HUD arrow and ARREST bar follow it).</summary>
    public FleeingCar CurrentCar
    {
        get
        {
            FleeingCar best = null; float bestD = float.MaxValue;
            foreach (FleeingCar c in Cars)
            {
                if (c == null || c.IsArrested) continue;
                float d = player != null ? (c.transform.position - player.position).sqrMagnitude : 0f;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }
    }

    private Transform player;

    private void OnEnable() => ArrestMeter.AnyArrested += OnArrested;
    private void OnDisable() => ArrestMeter.AnyArrested -= OnArrested;

    private void Start()
    {
        PoliceSiren siren = FindAnyObjectByType<PoliceSiren>();
        if (siren != null) player = siren.transform;

        if (carPrefab == null || spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("FleeingCarSpawner: assign Car Prefab and at least one Spawn Point.", this);
            return;
        }
        for (int i = 0; i < Mathf.Max(1, carsAtOnce); i++) SpawnNext();
    }

    private void OnArrested(FleeingCar car)
    {
        if (!Cars.Contains(car)) return;
        CarsCaught++;
        StartCoroutine(ReplaceAfterDelay(car));
    }

    private IEnumerator ReplaceAfterDelay(FleeingCar arrested)
    {
        yield return new WaitForSeconds(nextCarDelay);
        Cars.Remove(arrested);
        if (arrested != null) Destroy(arrested.gameObject);
        if (GameState.IsPlaying) SpawnNext();
    }

    private void SpawnNext()
    {
        Transform point = ChooseSpawnPoint();
        if (point == null) return;
        Vector3 pos = point.position; Quaternion rot = point.rotation;
        // More cars than spawn points: put this one further along the road on the NavMesh.
        if (Occupied(point) && !FreeRoadSpot(point, ref pos, ref rot)) return;
        FleeingCar car = Instantiate(carPrefab, pos, rot);
        car.name = "FleeingCar";
        if (player != null) car.Target = player;
        Cars.Add(car);
    }

    /// <summary>A random spawn point at a good distance from the player; else the farthest one.</summary>
    private Transform ChooseSpawnPoint()
    {
        if (player == null) return spawnPoints[Random.Range(0, spawnPoints.Length)];

        int start = Random.Range(0, spawnPoints.Length);
        Transform farthest = null;
        float farthestDist = -1f;
        for (int i = 0; i < spawnPoints.Length; i++)
        {
            Transform p = spawnPoints[(start + i) % spawnPoints.Length];
            if (p == null) continue;
            float d = Vector3.Distance(p.position, player.position);
            if (d >= minSpawnDistance && d <= maxSpawnDistance && !Occupied(p)) return p;
            if (d > farthestDist) { farthestDist = d; farthest = p; }
        }
        return farthest;
    }

    /// <summary>A spawn point another car is still standing on (so two cars don't spawn inside each other).</summary>
    private bool Occupied(Transform p)
    {
        foreach (FleeingCar c in Cars)
            if (c != null && (c.transform.position - p.position).sqrMagnitude < 36f) return true;
        return false;
    }

    /// <summary>A free spot on the NavMesh (the roads) 15-60 m along / around a spawn point.</summary>
    private bool FreeRoadSpot(Transform from, ref Vector3 pos, ref Quaternion rot)
    {
        for (int i = 0; i < 20; i++)
        {
            Vector3 dir = i < 6 ? from.forward * (i % 2 == 0 ? 1f : -1f) : Random.insideUnitSphere;
            dir.y = 0f;
            Vector3 guess = from.position + dir.normalized * (15f + 9f * i % 45f);
            if (!UnityEngine.AI.NavMesh.SamplePosition(guess, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) continue;
            bool free = true;
            foreach (FleeingCar c in Cars)
                if (c != null && (c.transform.position - hit.position).sqrMagnitude < 64f) { free = false; break; }
            if (!free || (player != null && Vector3.Distance(hit.position, player.position) < 20f)) continue;
            pos = hit.position + Vector3.up * 0.5f;
            rot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized) : from.rotation;
            return true;
        }
        return false;
    }

    private void OnDrawGizmos()
    {
        if (spawnPoints == null) return;
        Gizmos.color = Color.magenta;
        foreach (Transform p in spawnPoints)
        {
            if (p == null) continue;
            Gizmos.DrawWireSphere(p.position + Vector3.up, 1.5f);
            Gizmos.DrawLine(p.position + Vector3.up, p.position + Vector3.up + p.forward * 4f);
        }
    }
}
