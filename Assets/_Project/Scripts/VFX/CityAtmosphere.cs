using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Gives the night city the game's neon look, without touching the map itself (roads, NavMesh and AI
/// stay exactly the same):
/// 1. WET ROADS: every asphalt material is replaced by a copy that is darker and much smoother, like
///    asphalt after rain. Smooth surfaces reflect, so the street lights, headlights and neon signs
///    show up as reflections on the road (through the camera-following reflection probe in CarShine).
/// 2. NEON SIGNS: about 95 glowing signs in pink, cyan and violet are placed on building walls along
///    the roads. Spots are found by taking random points on the road network (NavMesh) and casting
///    rays sideways to find a wall; each sign faces the street.
/// 3. FOG: a light violet distance fog that gives the city depth and matches the UI colours.
/// 4. STREET LIGHTS: the city's own lamps are made brighter and reach a little further.
/// The asset materials are never edited: copies are used at runtime.
/// RaceHUD adds this component automatically.
/// </summary>
public class CityAtmosphere : MonoBehaviour
{
    [SerializeField] private int signCount = 95;
    [SerializeField] private float roadSmoothness = 0.8f;

    private static readonly string[] Words =
        { "MOTEL", "24/7", "BAR", "CLUB", "DINER", "OPEN", "GARAGE", "PIZZA", "HOTEL", "ARCADE", "RAMEN", "NEON", "TATTOO", "CINEMA",
          "SUSHI", "LIQUOR", "CAFE", "KARAOKE", "GYM", "PHARMACY", "BURGERS", "NOODLES", "DANCE", "TAXI", "VINYL", "PAWN", "LAUNDRY", "GAMES" };
    private static readonly Color[] Neon =
    {
        new Color(1f, 0.25f, 0.8f), new Color(0.15f, 0.9f, 1f), new Color(0.65f, 0.3f, 1f),
        new Color(1f, 0.45f, 0.2f), new Color(0.3f, 1f, 0.6f),
    };

    private void Start()
    {
        BrightenStreetLights(); // first, so the signs' own lights aren't changed
        WetRoads();
        AddFog();
        PlaceNeonSigns();
    }

    // ------------------------------------------------------------------ 1. wet roads

    private void WetRoads()
    {
        var copies = new Dictionary<Material, Material>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || !m.name.ToLowerInvariant().StartsWith("asphalt")) continue;
                if (!copies.TryGetValue(m, out Material wet))
                {
                    wet = new Material(m) { name = m.name + " (wet)" };
                    // Smoothness normally comes from the texture's alpha; use the slider value instead.
                    wet.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                    if (wet.HasProperty("_Smoothness")) wet.SetFloat("_Smoothness", roadSmoothness);
                    if (wet.HasProperty("_Metallic")) wet.SetFloat("_Metallic", 0f);
                    if (wet.HasProperty("_BaseColor")) wet.SetColor("_BaseColor", wet.GetColor("_BaseColor") * 0.7f); // wet = darker
                    if (wet.HasProperty("_EnvironmentReflections")) wet.SetFloat("_EnvironmentReflections", 1f);
                    wet.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    copies[m] = wet;
                }
                mats[i] = wet;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    // ------------------------------------------------------------------ 2. neon signs

    private void PlaceNeonSigns()
    {
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        if (tri.indices.Length < 3) return;
        var placed = new List<Vector3>();
        var root = new GameObject("NeonSigns").transform;
        Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        var rng = new System.Random(1234); // same signs every time

        for (int attempt = 0; attempt < signCount * 25 && placed.Count < signCount; attempt++)
        {
            int t = rng.Next(tri.indices.Length / 3) * 3;
            Vector3 road = (tri.vertices[tri.indices[t]] + tri.vertices[tri.indices[t + 1]] + tri.vertices[tri.indices[t + 2]]) / 3f;
            float height = 5f + (float)rng.NextDouble() * 6f;
            Vector3 dir = dirs[rng.Next(4)];
            if (!Physics.Raycast(road + Vector3.up * height, dir, out RaycastHit hit, 28f)) continue;
            if (hit.rigidbody != null || Mathf.Abs(hit.normal.y) > 0.2f || hit.distance < 5f) continue; // a wall, not a car or a roof
            bool tooClose = false;
            foreach (Vector3 p in placed) if ((p - hit.point).sqrMagnitude < 17f * 17f) { tooClose = true; break; }
            if (tooClose) continue;

            placed.Add(hit.point);
            Color c = Neon[rng.Next(Neon.Length)];
            BuildSign(root, hit.point + hit.normal * 0.15f, hit.normal, Words[rng.Next(Words.Length)], c, placed.Count % 3 == 0); // a light on every third sign (lights are expensive)
        }
    }

    private static Material Glow(Color c, float strength)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c * 0.3f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", c * strength);
        return m;
    }

    /// <summary>A sign: a glowing word inside a glowing frame on a dark backing panel, plus a light.</summary>
    private static void BuildSign(Transform root, Vector3 pos, Vector3 normal, string word, Color color, bool withLight)
    {
        var sign = new GameObject("Neon_" + word).transform;
        sign.SetParent(root, false);
        sign.position = pos;
        sign.rotation = Quaternion.LookRotation(-normal, Vector3.up); // the sign's back faces the wall

        // The word: 3D text, coloured, facing the street.
        var textGo = new GameObject("Text");
        textGo.transform.SetParent(sign, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, -0.05f); // street side; TextMesh reads correctly from -Z
        var tm = textGo.AddComponent<TextMesh>();
        tm.text = word;
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.fontSize = 96;
        tm.characterSize = 0.075f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = Color.Lerp(color, Color.white, 0.35f);
        var mr = textGo.GetComponent<MeshRenderer>();
        mr.sharedMaterial = tm.font.material;

        // Size the frame around the word.
        float w = Mathf.Max(2.5f, word.Length * 0.7f), h = 1.5f, t = 0.12f;
        var backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(backing.GetComponent<Collider>());
        backing.transform.SetParent(sign, false);
        backing.transform.localPosition = new Vector3(0f, 0f, 0.08f);
        backing.transform.localScale = new Vector3(w + 0.3f, h + 0.3f, 0.08f);
        var dark = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        dark.SetColor("_BaseColor", new Color(0.03f, 0.02f, 0.05f));
        backing.GetComponent<Renderer>().sharedMaterial = dark;

        Material glow = Glow(color, 4f);
        void Bar(Vector3 p, Vector3 size)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(sign, false);
            b.transform.localPosition = p;
            b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = glow;
        }
        Bar(new Vector3(0f, h / 2f, -0.02f), new Vector3(w, t, t));
        Bar(new Vector3(0f, -h / 2f, -0.02f), new Vector3(w, t, t));
        Bar(new Vector3(w / 2f, 0f, -0.02f), new Vector3(t, h, t));
        Bar(new Vector3(-w / 2f, 0f, -0.02f), new Vector3(t, h, t));

        if (withLight) // a third of the signs light up the wall and street around them
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(sign, false);
            l.transform.localPosition = new Vector3(0f, 0f, -1.2f);
            l.type = LightType.Point;
            l.color = color;
            l.range = 12f;
            l.intensity = 3f;
            l.shadows = LightShadows.None;
        }
    }

    // ------------------------------------------------------------------ 3. fog, 4. street lights

    private static void AddFog()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.16f, 0.09f, 0.24f); // violet, like the UI
        RenderSettings.fogStartDistance = 70f;
        RenderSettings.fogEndDistance = 520f;
    }

    private static void BrightenStreetLights()
    {
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type == LightType.Directional) continue;
            if (l.GetComponentInParent<SimpleCarController>() != null) continue; // car lights / sirens stay as they are
            l.intensity *= 1.6f;
            l.range *= 1.2f;
        }
    }
}
