using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gives EVERY car in the game one of our own Blender-made car bodies (Resources/Cars/*.fbx):
/// - the player: the open-top supercar "Spider" (only the player gets it),
/// - the police: the big four-door "Sedan" in black,
/// - traffic and Knockout rivals: a random one of the other styles, in their own colour.
/// The old Asset Store model is only hidden (its renderers are switched off), so physics, colliders,
/// siren lights and scripts stay exactly the same. Each body is turned to face forward
/// automatically (by finding the headlights), scaled to the car's collider, given its materials by
/// NAME (glossy paint, glass, glowing lights...) and its four wheels spin with the car's speed.
/// RaceHUD adds this component automatically.
/// </summary>
public class CarSkins : MonoBehaviour
{
    private const string PlayerStyle = "Spider";
    private const string PoliceStyle = "Sedan";
    private static readonly string[] OtherStyles = { "GT", "RS", "Roadster", "Muscle", "Viper", "Light" };

    [SerializeField] private Color playerPaint = new Color(0.85f, 0.04f, 0.04f);  // supercar red
    [SerializeField] private Color policePaint = new Color(0.03f, 0.03f, 0.035f);

    private static readonly Color[] TrafficPaints =
    {
        new Color(0.95f, 0.95f, 0.95f), new Color(0.1f, 0.1f, 0.1f), new Color(0.95f, 0.75f, 0.1f),
        new Color(0.15f, 0.55f, 0.2f), new Color(0.55f, 0.55f, 0.6f), new Color(0.9f, 0.45f, 0.1f),
        new Color(0.1f, 0.3f, 0.85f), new Color(0.5f, 0.1f, 0.6f), new Color(0.8f, 0.1f, 0.1f),
    };

    private class Skinned
    {
        public SimpleCarController car;
        public readonly List<Transform> wheels = new List<Transform>();
        public float radius = 0.36f;
    }

    private readonly Dictionary<int, Skinned> skinned = new Dictionary<int, Skinned>();
    private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    private float nextScan;
    private Shader lit, complexLit;

    private void Update()
    {
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.25f;
            foreach (SimpleCarController c in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
                if (!skinned.ContainsKey(c.GetInstanceID())) Skin(c);
        }

        // Spin every car's wheels: distance travelled / radius = angle turned.
        foreach (Skinned s in skinned.Values)
        {
            if (s.car == null || s.wheels.Count == 0) continue;
            float angle = s.car.ForwardSpeed * Time.deltaTime / s.radius * Mathf.Rad2Deg;
            foreach (Transform w in s.wheels) if (w != null) w.Rotate(s.car.transform.right, angle, Space.World);
        }
    }

    private void Skin(SimpleCarController car)
    {
        var s = new Skinned { car = car };
        skinned[car.GetInstanceID()] = s;

        // Police look: the chasing AI, or the player's own police car in Police mode (PoliceSiren).
        bool police = car.GetComponent<PoliceChaseAI>() != null || car.GetComponent<PoliceSiren>() != null;
        // (Not PlayerControlled: the Knockout switches it off during the countdown.)
        bool player = car.GetComponent<PoliceChaseAI>() == null && car.GetComponent<TrafficCar>() == null && car.GetComponent<KnockoutAI>() == null && car.GetComponent<RaceRival>() == null && car.GetComponent<FleeingCar>() == null;
        string style = police ? PoliceStyle : player ? PlayerStyle : OtherStyles[Random.Range(0, OtherStyles.Length)];
        Color paint = police ? policePaint : player ? playerPaint : PaintFor(car);

        GameObject prefab = LoadStyle(style);
        if (prefab == null) return;

        // Hide the old model's meshes (keep lights, colliders and scripts).
        foreach (Renderer r in car.GetComponentsInChildren<Renderer>())
            if (!IsEffect(r)) r.enabled = false;

        GameObject model = Instantiate(prefab, car.transform, false);
        model.name = "Body_" + style;
        foreach (Collider c in model.GetComponentsInChildren<Collider>()) Destroy(c);
        // Neon underglow: the player gets cyan (it stands out against the red paint), Knockout rivals glow
        // in their own colour, police and traffic get none (a city full of glowing cars looks cheap).
        bool knockout = car.GetComponent<KnockoutAI>() != null;
        Color glow = player ? new Color(0.1f, 0.85f, 1f) : knockout ? Saturated(paint) : Color.black;
        ApplyMaterials(model, paint, glow, Resources.Load<Texture2D>("Cars/" + style + "_AO"));
        if (glow != Color.black)
        {
            var l = new GameObject("UnderglowLight").AddComponent<Light>();
            l.transform.SetParent(car.transform, false);
            l.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            l.type = LightType.Point;
            l.color = glow;
            l.range = 6f;
            l.intensity = 4f;
            l.shadows = LightShadows.None;
        }

        // Face forward: the headlights must be in front of the tail lights (the car's +Z).
        if (MaterialCentre(car, model, "HeadLight", out Vector3 head) && MaterialCentre(car, model, "TailLight", out Vector3 tail)
            && head.z < tail.z)
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;

        // Fit to the collider: same length, sitting on its bottom, centred.
        BoxCollider box = car.GetComponent<BoxCollider>();
        Bounds b = LocalBounds(car, model);
        if (box != null && b.size.z > 0.01f)
        {
            float scale = box.size.z / b.size.z;
            model.transform.localScale *= scale;
            b = LocalBounds(car, model);
            model.transform.localPosition += new Vector3(box.center.x - b.center.x,
                (box.center.y - box.size.y / 2f) - b.min.y, box.center.z - b.center.z);
            s.radius = Mathf.Max(0.1f, 0.36f * scale);
        }

        foreach (Transform t in model.GetComponentsInChildren<Transform>())
            if (t.name.StartsWith("Wheel_")) s.wheels.Add(t);
    }

    /// <summary>Smoke, flames and skid marks (CarEffects) must stay visible when the old model is hidden.</summary>
    private static bool IsEffect(Renderer r) => r is ParticleSystemRenderer || r is TrailRenderer;

    private GameObject LoadStyle(string style)
    {
        if (!prefabs.TryGetValue(style, out GameObject p))
        {
            p = Resources.Load<GameObject>("Cars/" + style);
            prefabs[style] = p;
        }
        return p;
    }

    /// <summary>Knockout rivals keep their colour (their name says it); traffic gets a random paint.</summary>
    private static Color PaintFor(SimpleCarController car)
    {
        string n = car.name.ToUpperInvariant();
        if (n.Contains("RED")) return new Color(0.85f, 0.08f, 0.06f);
        if (n.Contains("YELLOW")) return new Color(1f, 0.78f, 0.05f);
        if (n.Contains("GREEN")) return new Color(0.15f, 0.7f, 0.2f);
        if (n.Contains("WHITE")) return new Color(0.95f, 0.95f, 0.95f);
        if (n.Contains("GREY")) return new Color(0.5f, 0.5f, 0.55f);
        if (n.Contains("BLACK")) return new Color(0.08f, 0.08f, 0.09f);
        return TrafficPaints[Random.Range(0, TrafficPaints.Length)];
    }

    private static bool MaterialCentre(SimpleCarController car, GameObject model, string material, out Vector3 centre)
    {
        foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>())
        {
            MeshFilter f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) continue;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length && i < f.sharedMesh.subMeshCount; i++)
            {
                if (mats[i] == null || !mats[i].name.StartsWith(material)) continue;
                centre = car.transform.InverseTransformPoint(r.transform.TransformPoint(f.sharedMesh.GetSubMesh(i).bounds.center));
                return true;
            }
        }
        centre = Vector3.zero;
        return false;
    }

    private static Bounds LocalBounds(SimpleCarController car, GameObject model)
    {
        bool any = false;
        Bounds result = new Bounds();
        foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            Bounds mb = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = car.transform.InverseTransformPoint(f.transform.TransformPoint(corner));
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    private static Texture2D flakes;

    /// <summary>
    /// A 256x256 normal map of random tiny "flakes": each texel gets a slightly tilted normal, so the
    /// paint's highlights break into small sparkles, like the aluminium flakes in real metallic paint.
    /// Normal maps store a direction per pixel (x, y, z packed into r, g, b around 0.5).
    /// </summary>
    private static Texture2D FlakeNormals()
    {
        if (flakes != null) return flakes;
        const int N = 256;
        flakes = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color[N * N];
        var rng = new System.Random(42);
        for (int i = 0; i < px.Length; i++)
        {
            float nx = (float)(rng.NextDouble() * 2 - 1) * 0.35f;
            float ny = (float)(rng.NextDouble() * 2 - 1) * 0.35f;
            float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx - ny * ny));
            px[i] = new Color(nx * 0.5f + 0.5f, ny * 0.5f + 0.5f, nz * 0.5f + 0.5f, 1f);
        }
        flakes.SetPixels(px);
        flakes.Apply(true);
        return flakes;
    }

    // ------------------------------------------------------------------ procedural surface textures

    private static Texture2D carbonAlbedo, carbonNormal, grainNormal, brushedNormal;

    /// <summary>Height (0..1) of a 2x2 twill carbon weave: strands alternate direction in a checker
    /// pattern, and each strand is rounded across its width.</summary>
    private static float CarbonHeight(int x, int y, int n)
    {
        int cell = n / 8;                                   // 8x8 tows across the tile
        int cx = x / cell, cy = y / cell;
        bool horizontal = ((cx + cy) & 1) == 0;            // twill: direction alternates diagonally
        float u = (horizontal ? y % cell : x % cell) / (float)cell;
        return Mathf.Sin(u * Mathf.PI) * (horizontal ? 1f : 0.85f);
    }

    private static Texture2D CarbonAlbedo()
    {
        if (carbonAlbedo != null) return carbonAlbedo;
        const int N = 128;
        carbonAlbedo = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float h = CarbonHeight(x, y, N);
                float g = Mathf.Lerp(0.03f, 0.16f, h);
                carbonAlbedo.SetPixel(x, y, new Color(g, g, g * 1.08f, 1f));
            }
        carbonAlbedo.Apply(true);
        return carbonAlbedo;
    }

    private static Texture2D CarbonNormal() =>
        carbonNormal != null ? carbonNormal : carbonNormal = NormalFromHeight(128, (x, y) => CarbonHeight(x, y, 128), 3f);

    private static Texture2D GrainNormal()
    {
        if (grainNormal != null) return grainNormal;
        var rnd = new System.Random(7);
        var h = new float[128, 128];
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) h[x, y] = (float)rnd.NextDouble();
        return grainNormal = NormalFromHeight(128, (x, y) => h[x, y], 1.5f);
    }

    private static Texture2D BrushedNormal()
    {
        if (brushedNormal != null) return brushedNormal;
        var rnd = new System.Random(11);
        var row = new float[256];
        for (int y = 0; y < 256; y++) row[y] = (float)rnd.NextDouble(); // one random value per line = streaks
        return brushedNormal = NormalFromHeight(256, (x, y) => row[y] * 0.8f + Mathf.PerlinNoise(x * 0.02f, y * 0.4f) * 0.2f, 2f);
    }

    /// <summary>
    /// Builds a tangent-space normal map from a height function: the surface slope in x and y is the
    /// difference between neighbouring heights, and the normal (-dx, -dy, 1) is packed into RGB.
    /// </summary>
    private static Texture2D NormalFromHeight(int n, System.Func<int, int, float> height, float strength)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (height((x + 1) % n, y) - height((x - 1 + n) % n, y)) * strength;
                float dy = (height(x, (y + 1) % n) - height(x, (y - 1 + n) % n)) * strength;
                Vector3 nn = new Vector3(-dx, -dy, 1f).normalized;
                tex.SetPixel(x, y, new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f));
            }
        tex.Apply(true);
        return tex;
    }

    private static Color Saturated(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out _);
        return s < 0.2f ? new Color(0.7f, 0.85f, 1f) : Color.HSVToRGB(h, 1f, 1f); // white/grey cars glow ice-blue
    }

    private void ApplyMaterials(GameObject model, Color paint, Color underglow, Texture2D ao)
    {
        if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
        if (complexLit == null) complexLit = Shader.Find("Universal Render Pipeline/Complex Lit");
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            r.enabled = true;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i] != null ? mats[i].name : "";
                bool isPaint = n.StartsWith("Paint");
                Shader shader = isPaint && complexLit != null ? complexLit : lit;
                var m = new Material(shader != null ? shader : mats[i].shader) { name = n };
                (Color color, float smooth, float metal, float glow) look =
                    isPaint ? (paint, 0.8f, 0.55f, 0f) :
                    n.StartsWith("LED") ? (new Color(0.8f, 0.92f, 1f), 0.9f, 0f, 6f) :
                    n.StartsWith("Underglow") ? (underglow == Color.black ? new Color(0.02f, 0.02f, 0.02f) : underglow, 0.3f, 0f,
                                                 underglow == Color.black ? 0f : 4f) :
                    n.StartsWith("Caliper") ? (new Color(0.85f, 0.05f, 0.04f), 0.6f, 0.2f, 0f) :
                    n.StartsWith("Chrome") ? (new Color(0.9f, 0.9f, 0.92f), 0.95f, 1f, 0f) :
                    n.StartsWith("Glass") ? (new Color(0.02f, 0.03f, 0.05f), 0.95f, 0.2f, 0f) :
                    n.StartsWith("Trim") ? (new Color(0.04f, 0.04f, 0.045f), 0.5f, 0.3f, 0f) :
                    n.StartsWith("Tyre") ? (new Color(0.02f, 0.02f, 0.02f), 0.15f, 0f, 0f) :
                    n.StartsWith("Rim") ? (new Color(0.75f, 0.77f, 0.8f), 0.85f, 1f, 0f) :
                    n.StartsWith("Seat") ? (new Color(0.15f, 0.06f, 0.04f), 0.35f, 0f, 0f) :
                    n.StartsWith("HeadLight") ? (new Color(1f, 0.96f, 0.85f), 0.9f, 0f, 3f) :
                    n.StartsWith("TailLight") ? (new Color(1f, 0.05f, 0.05f), 0.9f, 0f, 3f) :
                    (new Color(0.3f, 0.3f, 0.32f), 0.5f, 0f, 0f);
                m.SetColor("_BaseColor", look.color);
                m.SetFloat("_Smoothness", look.smooth);
                m.SetFloat("_Metallic", look.metal);
                // Baked ambient occlusion (Blender): soft contact shadows in gaps, under the arches and
                // along the lower body. Only the Body mesh has the matching UVs; wheels skip it.
                if (ao != null && r.name.StartsWith("Body") && look.glow <= 0f)
                {
                    m.SetTexture("_OcclusionMap", ao);
                    m.SetFloat("_OcclusionStrength", 1f);
                }
                if (isPaint)
                {
                    // Metallic flakes: a fine, sparkly normal map so highlights glitter like real metallic paint.
                    m.SetTexture("_BumpMap", FlakeNormals());
                    m.SetTextureScale("_BumpMap", new Vector2(18f, 18f));
                    m.SetFloat("_BumpScale", 0.12f);
                    m.EnableKeyword("_NORMALMAP");
                }
                // Surface textures for the parts that used to be flat colours (all generated in code):
                if (n.StartsWith("Trim"))
                {
                    // Carbon fibre: a woven twill pattern, with a matching normal map so the weave catches light.
                    m.SetColor("_BaseColor", Color.white);
                    m.SetTexture("_BaseMap", CarbonAlbedo());
                    m.SetTextureScale("_BaseMap", new Vector2(14f, 14f));
                    m.SetTexture("_BumpMap", CarbonNormal());
                    m.SetTextureScale("_BumpMap", new Vector2(14f, 14f));
                    m.SetFloat("_BumpScale", 0.6f);
                    m.EnableKeyword("_NORMALMAP");
                    m.SetFloat("_Smoothness", 0.78f);
                }
                else if (n.StartsWith("Tyre"))
                {
                    // Rubber: fine grain bumps and a matte, slightly lighter black so the shape reads.
                    m.SetColor("_BaseColor", new Color(0.045f, 0.045f, 0.05f));
                    m.SetTexture("_BumpMap", GrainNormal());
                    m.SetTextureScale("_BumpMap", new Vector2(6f, 6f));
                    m.SetFloat("_BumpScale", 0.5f);
                    m.EnableKeyword("_NORMALMAP");
                    m.SetFloat("_Smoothness", 0.22f);
                }
                else if (n.StartsWith("Rim"))
                {
                    // Brushed metal: fine parallel scratches that stretch the highlights, like machined alloy.
                    m.SetTexture("_BumpMap", BrushedNormal());
                    m.SetTextureScale("_BumpMap", new Vector2(3f, 3f));
                    m.SetFloat("_BumpScale", 0.35f);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (isPaint && shader == complexLit)
                {
                    // Clear coat: a second, perfectly glossy transparent layer over the metallic colour,
                    // like the lacquer on real car paint. It adds sharp reflections on top of the soft ones.
                    m.EnableKeyword("_CLEARCOAT");
                    m.SetFloat("_ClearCoatMask", 1f);
                    m.SetFloat("_ClearCoatSmoothness", 0.97f);
                }
                if (look.glow > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    m.SetColor("_EmissionColor", look.color * look.glow);
                }
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }
}
