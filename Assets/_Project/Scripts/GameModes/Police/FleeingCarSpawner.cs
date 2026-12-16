using System.Collections;
using UnityEngine;

/// <summary>
/// Spawns ONE fleeing car at a time from spawn-point objects in the scene.
/// When it's arrested: counts it, removes it after a short pause, and spawns the next one.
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

    /// <summary>Cars arrested this round.</summary>
    public int CarsCaught { get; private set; }

    /// <summary>The car currently being chased (null between cars).</summary>
    public FleeingCar CurrentCar { get; private set; }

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
        SpawnNext();
    }

    private void OnArrested(FleeingCar car)
    {
        if (car != CurrentCar) return;
        CarsCaught++;
        StartCoroutine(ReplaceAfterDelay(car));
    }

    private IEnumerator ReplaceAfterDelay(FleeingCar arrested)
    {
        yield return new WaitForSeconds(nextCarDelay);
        if (arrested != null) Destroy(arrested.gameObject);
        CurrentCar = null;
        if (GameState.IsPlaying) SpawnNext();
    }

    private void SpawnNext()
    {
        Transform point = ChooseSpawnPoint();
        if (point == null) return;
        CurrentCar = Instantiate(carPrefab, point.position, point.rotation);
        CurrentCar.name = "FleeingCar";
        if (player != null) CurrentCar.Target = player;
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
            if (d >= minSpawnDistance && d <= maxSpawnDistance) return p;
            if (d > farthestDist) { farthestDist = d; farthest = p; }
        }
        return farthest;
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
