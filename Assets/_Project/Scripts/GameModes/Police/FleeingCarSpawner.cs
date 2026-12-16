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
        // Spread the cars over the whole city: a random spot on the road NavMesh, at a fair distance
        // from the player and far from the other cars (so they don't bunch up behind each other).
        Vector3 pos; Quaternion rot;
        if (!RandomRoadSpot(out pos, out rot))
        {
            Transform point = ChooseSpawnPoint();
            if (point == null) return;
            pos = point.position; rot = point.rotation;
            if (Occupied(point) && !FreeRoadSpot(point, ref pos, ref rot)) return;
        }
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

    /// <summary>
    /// True if a car can stand here: open sky above (not inside a building or under a roof) and no
    /// wall/object where the car body would be. The NavMesh also covers some building floors, so a
    /// NavMesh point alone is not enough.
    /// </summary>
    public static bool IsOpenRoad(Vector3 p, Quaternion rot)
    {
        if (!IsAsphalt(p)) return false; // not the sidewalk, a plaza or a building floor
        if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.up, 40f, ~0, QueryTriggerInteraction.Ignore)) return false;
        foreach (Collider c in Physics.OverlapBox(p + Vector3.up * 1.1f, new Vector3(1.3f, 0.7f, 2.6f), rot, ~0, QueryTriggerInteraction.Ignore))
            if (c.GetComponentInParent<SimpleCarController>() == null) return false;
        return true;
    }

    /// <summary>
    /// True if the surface right under 'p' is road asphalt: the same rule the NavMesh baker uses
    /// (material name starts with "asphalt", not the "square" paving). The NavMesh reaches a little onto
    /// pavements and some floors, so this keeps cars on the real road.
    /// </summary>
    public static bool IsAsphalt(Vector3 p)
    {
        if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return false;
        Renderer r = hit.collider.GetComponent<Renderer>();
        if (r == null) r = hit.collider.GetComponentInParent<Renderer>();
        if (r == null) return true; // a collider with no visible mesh: can't tell, don't block
        Material[] mats = r.sharedMaterials;
        int sub = -1;
        if (hit.collider is MeshCollider mc && mc.sharedMesh != null && hit.triangleIndex >= 0 && mc.sharedMesh.isReadable)
        {
            Mesh m = mc.sharedMesh;
            int tri = hit.triangleIndex, start = 0;
            for (int i = 0; i < m.subMeshCount; i++)
            {
                int count = (int)m.GetIndexCount(i) / 3;
                if (tri < start + count) { sub = i; break; }
                start += count;
            }
        }
        if (sub >= 0 && sub < mats.Length) return IsAsphaltMaterial(mats[sub]);
        foreach (Material mat in mats) if (IsAsphaltMaterial(mat)) return true; // can't tell the sub-mesh: any asphalt
        return false;
    }

    private static bool IsAsphaltMaterial(Material m)
    {
        if (m == null) return false;
        string n = m.name.ToLowerInvariant();
        return n.StartsWith("asphalt") && !n.Contains("square");
    }

    [Tooltip("Cars to arrest are kept at least this far apart (m).")]
    [SerializeField] private float minGapBetweenCars = 60f;
    private Vector3[] navTriCentres;

    /// <summary>A random triangle of the road NavMesh, 'minSpawnDistance'-'maxSpawnDistance' from the player and away from the other cars.</summary>
    private bool RandomRoadSpot(out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        if (navTriCentres == null)
        {
            UnityEngine.AI.NavMeshTriangulation tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
            navTriCentres = new Vector3[tri.indices.Length / 3];
            for (int i = 0; i < navTriCentres.Length; i++)
                navTriCentres[i] = (tri.vertices[tri.indices[i * 3]] + tri.vertices[tri.indices[i * 3 + 1]] + tri.vertices[tri.indices[i * 3 + 2]]) / 3f;
        }
        if (navTriCentres.Length == 0) return false;
        float minD = Mathf.Max(minSpawnDistance, 60f);
        for (int attempt = 0; attempt < 200; attempt++)
        {
            Vector3 p = navTriCentres[Random.Range(0, navTriCentres.Length)];
            if (player != null)
            {
                float d = Vector3.Distance(p, player.position);
                if (d < minD || d > maxSpawnDistance) continue;
            }
            bool free = true;
            float gap = attempt < 150 ? minGapBetweenCars : minGapBetweenCars * 0.4f; // relax if the map is crowded
            foreach (FleeingCar c in Cars)
                if (c != null && Vector3.Distance(c.transform.position, p) < gap) { free = false; break; }
            if (!free) continue;
            if (!UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
            Vector3 awayDir = player != null ? hit.position - player.position : Vector3.forward; awayDir.y = 0f;
            if (!IsOpenRoad(hit.position, awayDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(awayDir) : Quaternion.identity)) continue;
            pos = hit.position + Vector3.up * 0.5f;
            Vector3 away = player != null ? pos - player.position : Random.insideUnitSphere;
            away.y = 0f;
            rot = away.sqrMagnitude > 0.01f ? Quaternion.LookRotation(away.normalized) : Quaternion.identity;
            return true;
        }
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
            if (!IsOpenRoad(hit.position, Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : from.forward))) continue;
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
