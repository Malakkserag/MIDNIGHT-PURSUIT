using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts the AI rivals on the starting grid (slot 2, 3, 4...), each in a different colour.
/// Uses the RivalCar prefab and swaps its 3D model for one of the coloured sports cars in
/// Resources/TrafficCars (red, white, black, yellow, green, grey...).
/// Put it on the RaceManager object.
/// </summary>
public class RaceRivalSpawner : MonoBehaviour
{
    [Tooltip("The RivalCar prefab (Prefabs/Race). Needs SimpleCarController + RaceRival.")]
    [SerializeField] private GameObject rivalPrefab;
    [Tooltip("How many AI rivals (limited by the number of free start slots).")]
    [Range(1, 7)][SerializeField] private int rivalCount = 4;
    [Tooltip("Top speed of the slowest and the fastest rival (m/s). 50 = the player's top speed.")]
    [SerializeField] private Vector2 topSpeedRange = new Vector2(42f, 48f);
    [Tooltip("Keep the race close: rivals far behind speed up, rivals far ahead slow down.")]
    [SerializeField] private bool rubberBanding = true;

    private void Start()
    {
        RaceManager race = RaceManager.Instance;
        if (race == null || race.StartGrid == null) { Debug.LogError("RaceRivalSpawner needs a RaceManager and a RaceStartGrid.", this); return; }
        if (rivalPrefab == null) { Debug.LogError("RaceRivalSpawner: drag the RivalCar prefab into 'Rival Prefab'.", this); return; }

        int free = race.StartGrid.SlotCount - 1; // slot 1 is the player's
        int count = Mathf.Min(rivalCount, free);
        if (count < rivalCount)
            Debug.LogWarning($"Only {free} free start slots for {rivalCount} rivals: add more slots to the StartGrid.", this);

        List<GameObject> models = new List<GameObject>(Resources.LoadAll<GameObject>("TrafficCars"));
        Shuffle(models); // a different colour per rival, in random order each race

        for (int i = 0; i < count; i++)
        {
            GameObject go = Instantiate(rivalPrefab);
            SimpleCarController car = go.GetComponent<SimpleCarController>();
            RaceRival rival = go.GetComponent<RaceRival>();
            if (car == null || rival == null)
            {
                Debug.LogError("The RivalCar prefab needs SimpleCarController and RaceRival components.", rivalPrefab);
                Destroy(go);
                return;
            }

            string colour = "RIVAL " + (i + 1);
            if (models.Count > 0)
            {
                GameObject model = models[i % models.Count];
                SwapModel(go, model);
                colour = ColourName(model.name);
            }
            go.name = "Rival " + colour;
            rival.DisplayName = colour;
            rival.RubberBanding = rubberBanding;

            // Spread the skills: rival 1 is the fastest. Alternate lanes left/right.
            float t = count > 1 ? (float)i / (count - 1) : 0f;
            float lane = (i % 2 == 0 ? -1f : 1f) * 1.5f;
            rival.SetSkill(Mathf.Lerp(topSpeedRange.y, topSpeedRange.x, t), lane);

            race.StartGrid.PlaceCar(car, i + 1);
        }
    }

    /// <summary>Replaces the prefab's "Model" child with a coloured car model (same position/rotation/scale).</summary>
    private static void SwapModel(GameObject car, GameObject modelSource)
    {
        Transform old = car.transform.Find("Model");
        GameObject m = Instantiate(modelSource, car.transform, false);
        m.name = "Model";
        if (old != null)
        {
            m.transform.localPosition = old.localPosition;
            m.transform.localRotation = old.localRotation;
            m.transform.localScale = old.localScale;
            Destroy(old.gameObject);
        }
        // Visual only: physics comes from the car's own BoxCollider + Rigidbody.
        foreach (Collider c in m.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (Rigidbody r in m.GetComponentsInChildren<Rigidbody>()) Destroy(r);
        foreach (Animator a in m.GetComponentsInChildren<Animator>()) Destroy(a);
    }

    /// <summary>"Samurai_RedDark_A" → "DARK RED".</summary>
    private static string ColourName(string modelName)
    {
        string[] parts = modelName.Split('_');
        string c = parts.Length > 1 ? parts[1] : modelName;
        if (c.EndsWith("Dark")) c = "Dark " + c.Substring(0, c.Length - 4);
        return c.ToUpperInvariant();
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
