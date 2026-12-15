using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// KNOCKOUT mode: the player and several AI cars fight on a platform floating high above the city.
/// Push the others off the edge; the last car still on the platform wins.
///
/// Everything is built at runtime in the city scene: when the Knockout mode is chosen, the police,
/// traffic, pickups, minimap and radar are switched off, a temporary grey platform is built in the
/// sky and the cars are placed on it. The platform is a placeholder: the code only needs its
/// centre, its half-size and its top height, so a real arena model can replace it later.
/// RaceHUD adds this component automatically.
/// </summary>
public class KnockoutMode : MonoBehaviour
{
    /// <summary>True while a Knockout match is running in this scene.</summary>
    public static bool Active { get; private set; }

    [Header("Arena (temporary grey platform)")]
    [SerializeField] private float arenaHeight = 150f;   // above the player's start, in the night sky
    [SerializeField] private float arenaSize = 44f;       // square platform, metres per side (small = harder)
    [SerializeField] private float platformThickness = 3f;
    [Tooltip("A car this far below the platform top is out.")]
    [SerializeField] private float fallOutDepth = 6f;

    [Header("Match")]
    [SerializeField] private int rivals = 5;
    [SerializeField] private float playerTopSpeed = 26f; // ~94 km/h: the arena is small
    [SerializeField] private float countdownTime = 3f;

    private enum Phase { Off, Countdown, Fight, Over }
    private Phase phase = Phase.Off;
    private float phaseTime;

    public bool Fighting => phase == Phase.Fight;
    public Vector3 Center { get; private set; }
    private float topY;

    private class Fighter
    {
        public Transform t;
        public SimpleCarController car;
        public string name;
        public Color color;
        public bool alive = true;
        public bool isPlayer;
        public float outAt = -1f;   // seconds after GO when the car fell (-1 = still in)
    }

    [Header("Match timer")]
    [SerializeField] private float matchLength = 60f;
    private float fightTime;
    private bool timeUp;

    /// <summary>Driver names shown on the leaderboard (made up; shuffled each match).</summary>
    private static readonly string[] DriverNames =
    {
        "Blaze", "Nova", "Drift King", "Shadow", "Turbo Tia", "Rocket", "Ghost", "Rook", "Vex", "Luna",
    };

    private readonly List<Fighter> fighters = new List<Fighter>();
    private Fighter player;
    private int playerPlace;
    private GameObject arena;

    private static readonly (string model, string name, Color color)[] Rivals =
    {
        ("Samurai_Red_A", "RED", new Color(1f, 0.25f, 0.2f)),
        ("Samurai_Yellow_A", "YELLOW", new Color(1f, 0.85f, 0.1f)),
        ("Samurai_Green_A", "GREEN", new Color(0.3f, 0.95f, 0.35f)),
        ("Samurai_White_A", "WHITE", new Color(0.95f, 0.95f, 0.95f)),
        ("Samurai_Grey_A", "GREY", new Color(0.65f, 0.65f, 0.7f)),
        ("Samurai_Black_A", "BLACK", new Color(0.45f, 0.45f, 0.5f)),
    };

    private void Awake() => Active = false;

    private void Update()
    {
        if (phase == Phase.Off)
        {
            if (GameState.IsPlaying && GameModes.Current == GameModes.Mode.Knockout) Begin();
            return;
        }

        phaseTime += Time.deltaTime;
        if (phase == Phase.Countdown && phaseTime >= countdownTime)
        {
            phase = Phase.Fight;
            phaseTime = 0f;
            player.car.PlayerControlled = true;
            Toast("GO!", new Color(0.25f, 0.9f, 1f));
        }
        if (phase == Phase.Fight && GameState.IsPlaying)
        {
            fightTime += Time.deltaTime;
            CheckEliminations();
            if (phase == Phase.Fight && fightTime >= matchLength)
            {
                timeUp = true;
                EndMatch();
            }
        }
    }

    // ---------------------------------------------------------------- setup

    private void Begin()
    {
        Active = true;
        DisableChaseSystems();

        SimpleCarController playerCar = FindPlayerCar();
        if (playerCar == null) { Debug.LogWarning("Knockout: no player car found."); return; }

        Center = playerCar.transform.position + Vector3.up * arenaHeight;
        topY = Center.y;
        BuildArena();
        SetSunsetSky();

        // Spawn points: a ring around the middle, every car facing the centre.
        int count = rivals + 1;
        float ring = arenaSize * 0.33f;
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            Vector3 pos = Center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * ring;
            Quaternion rot = Quaternion.LookRotation(Center - pos, Vector3.up);
            if (i == 0) player = AddPlayer(playerCar, pos, rot);
            else fighters.Add(SpawnRival(playerCar, pos, rot, Rivals[(i - 1) % Rivals.Length]));
        }

        // Give every rival a made-up driver name (shuffled, no repeats).
        var names = new List<string>(DriverNames);
        foreach (Fighter f in fighters)
        {
            if (f.isPlayer) continue;
            int k = Random.Range(0, names.Count);
            f.name = names[k];
            names.RemoveAt(k);
        }

        phase = Phase.Countdown;
        phaseTime = 0f;
        fightTime = 0f;
        timeUp = false;
    }

    private static SimpleCarController FindPlayerCar()
    {
        foreach (SimpleCarController c in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
            if (c.PlayerControlled && c.GetComponent<PoliceChaseAI>() == null) return c;
        return null;
    }

    private void DisableChaseSystems()
    {
        foreach (PoliceChaseAI p in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None)) p.gameObject.SetActive(false);
        foreach (TrafficCar t in FindObjectsByType<TrafficCar>(FindObjectsSortMode.None)) Destroy(t.gameObject);
        foreach (Pickup p in FindObjectsByType<Pickup>(FindObjectsSortMode.None)) Destroy(p.gameObject);
        DisableOnThis<PoliceSpawner>();
        DisableOnThis<TrafficManager>();
        DisableOnThis<PickupSpawner>();
        DisableOnThis<Minimap>();
        DisableOnThis<GLRadar>();
    }

    private void DisableOnThis<T>() where T : Behaviour
    {
        T c = GetComponent<T>();
        if (c != null) c.enabled = false;
    }

    private void BuildArena()
    {
        arena = new GameObject("KnockoutArena (temporary)");
        arena.transform.position = Center;

        // The platform: one big flat box. Its top surface is at Center.y.
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Platform";
        floor.transform.SetParent(arena.transform, false);
        floor.transform.localPosition = new Vector3(0f, -platformThickness / 2f, 0f);
        floor.transform.localScale = new Vector3(arenaSize, platformThickness, arenaSize);
        floor.GetComponent<Renderer>().material.color = new Color(0.22f, 0.22f, 0.26f);

        float h = arenaSize / 2f;
        Color neon = new Color(0.25f, 0.9f, 1f);

        // The arena model made in Blender (Resources/Knockout/KnockoutArena). The grey box stays as the
        // invisible physics floor; the model is only what you see. Its deck top is at its origin.
        GameObject model = Resources.Load<GameObject>("Knockout/KnockoutArena");
        if (model != null)
        {
            GameObject a = Instantiate(model, arena.transform, false);
            a.name = "ArenaModel";
            foreach (Collider c in a.GetComponentsInChildren<Collider>()) Destroy(c);
            ApplyArenaMaterials(a);
            floor.GetComponent<Renderer>().enabled = false;
            AddLight(new Vector3(0f, 30f, 0f), Color.white, 90f, 6f);
            AddLight(new Vector3(h + 1.6f, 7f, h + 1.6f), new Color(1f, 0.3f, 0.8f), 35f, 5f);
            AddLight(new Vector3(-h - 1.6f, 7f, h + 1.6f), neon, 35f, 5f);
            AddLight(new Vector3(h + 1.6f, 7f, -h - 1.6f), neon, 35f, 5f);
            AddLight(new Vector3(-h - 1.6f, 7f, -h - 1.6f), new Color(1f, 0.3f, 0.8f), 35f, 5f);
            AddLight(new Vector3(0f, -16f, 0f), new Color(1f, 0.5f, 0.15f), 25f, 8f); // thruster glow
            return;
        }

        // No model: temporary look. Neon strips along the edges so you can see where the platform ends.
        EdgeStrip(new Vector3(0f, 0.05f, h - 0.3f), new Vector3(arenaSize, 0.1f, 0.6f), neon);
        EdgeStrip(new Vector3(0f, 0.05f, -h + 0.3f), new Vector3(arenaSize, 0.1f, 0.6f), neon);
        EdgeStrip(new Vector3(h - 0.3f, 0.05f, 0f), new Vector3(0.6f, 0.1f, arenaSize), neon);
        EdgeStrip(new Vector3(-h + 0.3f, 0.05f, 0f), new Vector3(0.6f, 0.1f, arenaSize), neon);

        // Lights: one big light above the middle, coloured lights at the corners.
        AddLight(new Vector3(0f, 30f, 0f), Color.white, 90f, 6f);
        AddLight(new Vector3(h, 8f, h), neon, 35f, 4f);
        AddLight(new Vector3(-h, 8f, h), new Color(1f, 0.3f, 0.8f), 35f, 4f);
        AddLight(new Vector3(h, 8f, -h), new Color(1f, 0.3f, 0.8f), 35f, 4f);
        AddLight(new Vector3(-h, 8f, -h), neon, 35f, 4f);
    }

    /// <summary>
    /// The Knockout is fought at SUNSET, high above the city (the chase keeps its midnight sky):
    /// - a procedural sky (Unity's physically based "Skybox/Procedural" shader) with the sun just
    ///   above the horizon, a thick atmosphere for strong orange/red scattering and a warm tint,
    /// - the main directional light becomes a low, orange sun,
    /// - warm fog in the distance and ambient light taken from the new sky,
    /// - the camera draws the skybox instead of a flat colour.
    /// The glossy cars reflect this sky (CarShine's reflection probe), which is what makes them pop.
    /// </summary>
    private static void SetSunsetSky()
    {
        // Our own painted sky (Unity's procedural sky turned green when tinted, so we draw every pixel).
        Shader skyShader = Shader.Find("Skybox/Panoramic");
        if (skyShader != null)
        {
            var sky = new Material(skyShader);
            sky.SetTexture("_MainTex", SunsetSkyTexture());
            sky.SetFloat("_Exposure", 1.0f);
            sky.SetFloat("_Rotation", 0f);
            RenderSettings.skybox = sky;
        }

        // The sun: the brightest directional light, turned low over the horizon and coloured orange.
        Light sun = null;
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && (sun == null || l.intensity > sun.intensity)) sun = l;
        if (sun == null)
        {
            sun = new GameObject("SunsetSun").AddComponent<Light>();
            sun.type = LightType.Directional;
        }
        sun.transform.rotation = Quaternion.Euler(8f, -35f, 0f);  // 8 degrees above the horizon
        sun.color = new Color(1f, 0.55f, 0.28f);
        sun.intensity = 2.6f;
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;

        // Ambient light in three bands that match the painted sky: purple from above, orange from the
        // horizon, dark plum from below.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.75f, 0.6f, 0.95f);
        RenderSettings.ambientEquatorColor = new Color(1.1f, 0.7f, 0.55f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.22f, 0.3f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.98f, 0.55f, 0.35f);
        RenderSettings.fogStartDistance = 120f;
        RenderSettings.fogEndDistance = 900f;
        DynamicGI.UpdateEnvironment(); // recompute ambient light from the new sky

        Camera cam = Camera.main;
        if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
        SceneBrightness.ModeOffsetStops = -0.45f; // the sunlit arena needs less exposure than the night city
    }

    /// <summary>
    /// Paints a sunset into an equirectangular (360° x 180°) texture for the Panoramic skybox.
    /// Each pixel's row is its elevation angle and its column its compass direction.
    /// ABOVE the horizon: a six-colour gradient (night blue → indigo → magenta → coral → orange →
    /// yellow), wispy clouds made from fBm noise (several octaves of Perlin noise added together),
    /// lit orange on the sun's side and violet on the other side, and the sun (a soft glow + a disc).
    /// BELOW the horizon: a sea of clouds seen from above. Noise is sampled on a flat plane under the
    /// viewer (direction / -elevation), so the cloud puffs shrink towards the horizon like real
    /// perspective; the puff tops are lit by the sun and the gaps between them are deep plum shadow.
    /// </summary>
    private static Texture2D SunsetSkyTexture()
    {
        const int W = 2048, H = 1024;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
        var px = new Color[W * H];
        Vector3 sunDir = -(Quaternion.Euler(8f, -35f, 0f) * Vector3.forward); // where the sun light comes from

        Color[] stops = {
            new Color(0.015f, 0.02f, 0.09f), // straight up: deep night blue
            new Color(0.07f, 0.04f, 0.22f),  // indigo
            new Color(0.32f, 0.07f, 0.32f),  // dark magenta
            new Color(0.72f, 0.18f, 0.24f),  // crimson
            new Color(0.95f, 0.38f, 0.14f),  // burnt orange
            new Color(1.0f, 0.6f, 0.26f),    // horizon: deep gold
        };
        float[] at = { 0.42f, 0.27f, 0.16f, 0.085f, 0.035f, 0f }; // sin(elevation): squeezed into the band the game camera sees (0-25°)

        for (int y = 0; y < H; y++)
        {
            float elev = (y / (float)(H - 1) - 0.5f) * Mathf.PI; // -90° .. +90°
            float s = Mathf.Sin(elev), cosE = Mathf.Cos(elev);
            for (int x = 0; x < W; x++)
            {
                float az = (x / (float)W) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Sin(az) * cosE, s, Mathf.Cos(az) * cosE);
                float d = Vector3.Dot(dir, sunDir);
                float sunSide = Mathf.Clamp01(d * 0.5f + 0.5f);
                Color c;
                if (s >= 0f)
                {
                    c = s >= at[0] ? stops[0] : stops[stops.Length - 1]; // above the top stop: night blue
                    for (int i = at.Length - 1; i > 0; i--)
                        if (s <= at[i - 1] && s >= at[i])
                        {
                            float t = Mathf.InverseLerp(at[i], at[i - 1], s);
                            c = Color.Lerp(stops[i], stops[i - 1], Mathf.SmoothStep(0f, 1f, t));
                            break;
                        }
                    // The sky near the sun is warmer and brighter.
                    c = Color.Lerp(c, new Color(1f, 0.6f, 0.35f), Mathf.Pow(Mathf.Max(0f, d), 6f) * 0.35f * (1f - s));

                    // Wispy clouds: fBm stretched sideways, strongest in a band above the horizon.
                    float band = Mathf.Exp(-Mathf.Pow((s - 0.07f) / 0.05f, 2f)) + 0.6f * Mathf.Exp(-Mathf.Pow((s - 0.2f) / 0.06f, 2f));
                    float n = Fbm(az * 6f, s * 45f, 5);
                    float cloud = Mathf.Clamp01((n - 0.48f) * 3.2f) * band;
                    Color lit = Color.Lerp(new Color(0.42f, 0.18f, 0.45f), new Color(1f, 0.62f, 0.38f), Mathf.Pow(sunSide, 1.5f));
                    Color shade = Color.Lerp(new Color(0.22f, 0.08f, 0.28f), new Color(0.75f, 0.32f, 0.35f), sunSide);
                    float rim = Mathf.Clamp01((n - 0.55f) * 6f);
                    c = Color.Lerp(c, Color.Lerp(shade, lit, rim), cloud * 0.85f);
                }
                else
                {
                    // Sea of clouds: noise on a plane below us, seen in perspective.
                    float depth = Mathf.Max(0.02f, -s);
                    float u = dir.x / depth * 0.25f, v = dir.z / depth * 0.25f;
                    float n = Fbm(u + 50f, v + 50f, 5);
                    float tops = Mathf.Clamp01((n - 0.42f) * 2.5f);
                    Color lit = Color.Lerp(new Color(0.3f, 0.1f, 0.28f), new Color(0.85f, 0.4f, 0.25f), Mathf.Pow(sunSide, 1.3f));
                    Color gap = new Color(0.05f, 0.02f, 0.07f);
                    c = Color.Lerp(gap, lit, tops);
                    // Haze: far away (near the horizon) the clouds melt into the glowing horizon colour.
                    float haze = Mathf.Pow(Mathf.Clamp01(1f - depth * 7f), 1.5f); // a glow at the horizon that also hides the stretched noise there
                    c = Color.Lerp(c, Color.Lerp(new Color(0.75f, 0.35f, 0.4f), stops[stops.Length - 1], sunSide * sunSide), haze);
                    // Straight down: darker, deep under the arena.
                    c *= Mathf.Lerp(1f, 0.55f, Mathf.Pow(depth, 1.5f));
                }
                // Sun: a soft halo plus a small disc (kept modest so bloom doesn't turn it into a white blob).
                c += new Color(1f, 0.55f, 0.3f) * Mathf.Pow(Mathf.Max(0f, d), 300f) * 0.35f;
                c += new Color(1f, 0.85f, 0.6f) * Mathf.Pow(Mathf.Max(0f, d), 4000f) * 1.0f;
                c.a = 1f;
                px[y * W + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    /// <summary>Fractal Brownian motion: several layers of Perlin noise, each twice as detailed and half as strong.</summary>
    private static float Fbm(float x, float y, int octaves)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Mathf.PerlinNoise(x, y) * amp;
            norm += amp;
            x = x * 2.03f + 17.1f;
            y = y * 2.03f + 31.7f;
            amp *= 0.5f;
        }
        return sum / norm;
    }

    /// <summary>
    /// Gives the Blender model's materials their real look by NAME (Blender's colours don't carry
    /// over to URP reliably, and emission never does): glossy dark deck, metal, glowing neon.
    /// </summary>
    private static void ApplyArenaMaterials(GameObject model)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i] != null ? mats[i].name : "";
                var m = new Material(lit != null ? lit : mats[i].shader) { name = n };
                (Color color, float smooth, float metal, float glow) look =
                    n.StartsWith("Deck") ? (new Color(0.22f, 0.22f, 0.25f), 0.7f, 0.2f, 0f) :
                    n.StartsWith("Hull") ? (new Color(0.06f, 0.06f, 0.08f), 0.5f, 0.8f, 0f) :
                    n.StartsWith("Metal") ? (new Color(0.45f, 0.47f, 0.52f), 0.75f, 0.9f, 0f) :
                    n.StartsWith("NeonCyan") ? (new Color(0.15f, 0.9f, 1f), 0.5f, 0f, 4f) :
                    n.StartsWith("NeonPink") ? (new Color(1f, 0.25f, 0.8f), 0.5f, 0f, 4f) :
                    n.StartsWith("EmblemCyan") ? (new Color(0.15f, 0.9f, 1f), 0.5f, 0f, 0.9f) :
                    n.StartsWith("Emblem") ? (new Color(1f, 0.25f, 0.8f), 0.5f, 0f, 0.9f) :
                    n.StartsWith("Thruster") ? (new Color(1f, 0.5f, 0.12f), 0.5f, 0f, 6f) :
                    n.StartsWith("StripeYellow") ? (new Color(1f, 0.78f, 0.05f), 0.4f, 0f, 0.15f) :
                    n.StartsWith("StripeBlack") ? (new Color(0.03f, 0.03f, 0.03f), 0.4f, 0f, 0f) :
                    n.StartsWith("PanelLine") ? (new Color(0.02f, 0.02f, 0.025f), 0.3f, 0f, 0f) :
                    (new Color(0.3f, 0.3f, 0.32f), 0.5f, 0f, 0f);
                m.SetColor("_BaseColor", look.color);
                m.SetFloat("_Smoothness", look.smooth);
                m.SetFloat("_Metallic", look.metal);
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

    private void EdgeStrip(Vector3 localPos, Vector3 size, Color color)
    {
        GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(s.GetComponent<Collider>());
        s.transform.SetParent(arena.transform, false);
        s.transform.localPosition = localPos;
        s.transform.localScale = size;
        Material m = s.GetComponent<Renderer>().material;
        m.color = color;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", color * 3f);
    }

    private void AddLight(Vector3 localPos, Color color, float range, float intensity)
    {
        var go = new GameObject("ArenaLight");
        go.transform.SetParent(arena.transform, false);
        go.transform.localPosition = localPos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
    }

    private Fighter AddPlayer(SimpleCarController car, Vector3 pos, Quaternion rot)
    {
        Place(car.GetComponent<Rigidbody>(), car.GetComponent<BoxCollider>(), pos, rot);
        car.SetMaxSpeed(playerTopSpeed);
        car.RecoverWhenFlying = false;
        car.PlayerControlled = false; // held still until GO
        car.SetInput(0f, 0f, true);
        if (car.GetComponent<KnockoutBumper>() == null) car.gameObject.AddComponent<KnockoutBumper>();
        var f = new Fighter { t = car.transform, car = car, name = "YOU", color = Color.white, isPlayer = true };
        fighters.Add(f);
        return f;
    }

    private Fighter SpawnRival(SimpleCarController playerCar, Vector3 pos, Quaternion rot, (string model, string name, Color color) look)
    {
        BoxCollider playerBox = playerCar.GetComponent<BoxCollider>();
        Rigidbody playerRb = playerCar.GetComponent<Rigidbody>();

        var go = new GameObject("Knockout_" + look.name);
        var box = go.AddComponent<BoxCollider>();
        box.center = playerBox != null ? playerBox.center : new Vector3(0f, 0.7f, 0f);
        box.size = playerBox != null ? playerBox.size : new Vector3(1.9f, 1.3f, 4.4f);
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = playerRb != null ? playerRb.mass : 1200f;

        // Model: a colour variant of the sports car, placed like the player's model.
        GameObject source = Resources.Load<GameObject>("TrafficCars/" + look.model);
        Transform playerModel = playerCar.transform.Find("Model");
        if (source != null)
        {
            GameObject m = Instantiate(source, go.transform, false);
            m.name = "Model";
            if (playerModel != null)
            {
                m.transform.localPosition = playerModel.localPosition;
                m.transform.localRotation = playerModel.localRotation;
                m.transform.localScale = playerModel.localScale;
            }
            foreach (Collider c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (Rigidbody r in m.GetComponentsInChildren<Rigidbody>()) Destroy(r);
            foreach (Animator a in m.GetComponentsInChildren<Animator>()) Destroy(a);
        }

        SimpleCarController car = go.AddComponent<SimpleCarController>();
        KnockoutAI ai = go.AddComponent<KnockoutAI>();
        ai.Mode = this;
        go.AddComponent<KnockoutBumper>();
        Place(rb, box, pos, rot);
        return new Fighter { t = go.transform, car = car, name = look.name, color = look.color };
    }

    private static void Place(Rigidbody rb, BoxCollider box, Vector3 pos, Quaternion rot)
    {
        float lift = box != null ? box.size.y * 0.5f - box.center.y + 0.2f : 1f;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = pos + Vector3.up * lift;
        rb.rotation = rot;
        rb.transform.SetPositionAndRotation(rb.position, rot);
    }

    // ---------------------------------------------------------------- queries used by the AI

    /// <summary>Is this point over the platform, at least 'margin' metres in from the edge?</summary>
    public bool IsInside(Vector3 p, float margin)
    {
        float h = arenaSize / 2f - margin;
        return Mathf.Abs(p.x - Center.x) < h && Mathf.Abs(p.z - Center.z) < h;
    }

    public bool IsAlive(Transform t)
    {
        foreach (Fighter f in fighters) if (f.t == t) return f.alive;
        return false;
    }

    /// <summary>
    /// Chooses who to attack: a nearby car, player or AI alike. Cars that are already being chased
    /// by others are less attractive, so the AI spreads out and fights each other too instead of
    /// all ganging up on the player.
    /// </summary>
    public Transform PickTarget(Transform self)
    {
        Transform best = null;
        float bestScore = float.MaxValue;
        foreach (Fighter f in fighters)
        {
            if (!f.alive || f.t == self) continue;
            int attackers = 0;
            foreach (Fighter o in fighters)
            {
                if (!o.alive || o.t == self || o.isPlayer) continue;
                KnockoutAI ai = o.t.GetComponent<KnockoutAI>();
                if (ai != null && ai.Target == f.t) attackers++;
            }
            float score = Vector3.Distance(self.position, f.t.position) + attackers * 15f + Random.Range(0f, 15f);
            if (score < bestScore) { bestScore = score; best = f.t; }
        }
        return best;
    }

    // ---------------------------------------------------------------- match flow

    private int AliveCount()
    {
        int n = 0;
        foreach (Fighter f in fighters) if (f.alive) n++;
        return n;
    }

    private void CheckEliminations()
    {
        foreach (Fighter f in fighters)
        {
            if (!f.alive || f.t == null || f.t.position.y > topY - fallOutDepth) continue;
            f.alive = false;
            f.outAt = fightTime;
            if (f.isPlayer)
            {
                EndMatch();
                return;
            }
            Toast($"{f.name.ToUpperInvariant()} IS OUT!", f.color);
            Destroy(f.t.gameObject, 3f); // let it fall out of view first
        }

        if (player.alive && AliveCount() == 1) EndMatch();
    }

    private readonly List<Fighter> ranking = new List<Fighter>();

    private void EndMatch()
    {
        phase = Phase.Over;
        phaseTime = 0f;
        // Leaderboard order: cars still on the platform first (nearest the centre = safest first),
        // then the fallen ones, the latest to fall placed highest.
        ranking.Clear();
        ranking.AddRange(fighters);
        ranking.Sort((a, b) =>
        {
            if (a.alive != b.alive) return a.alive ? -1 : 1;
            if (a.alive)
                return Vector3.Distance(a.t.position, Center).CompareTo(Vector3.Distance(b.t.position, Center));
            return b.outAt.CompareTo(a.outAt);
        });
        playerPlace = ranking.IndexOf(player) + 1;
        GameState.SetBusted(); // freezes the cars and the player's input; the result screen is drawn below
    }

    // ---------------------------------------------------------------- HUD

    private string toastText;
    private Color toastColor;
    private float toastUntil;
    private GUIStyle big, mid, small, btn;

    private void Toast(string text, Color color)
    {
        toastText = text;
        toastColor = color;
        toastUntil = Time.time + 1.6f;
    }

    private void OnGUI()
    {
        if (phase == Phase.Off) return;
        BuildStyles();
        float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
        big.fontSize = Mathf.RoundToInt(140 * s);
        mid.fontSize = Mathf.RoundToInt(44 * s);
        small.fontSize = Mathf.RoundToInt(26 * s);
        btn.fontSize = Mathf.RoundToInt(26 * s);

        if (phase == Phase.Over)
        {
            DrawResult(s);
            return;
        }
        if (GameState.Current != GameState.State.Playing) return; // paused: the pause menu is drawn by MainMenu

        // Top centre: title and cars left.
        Outlined(new Rect(0, 14 * s, Screen.width, 50 * s), "KNOCKOUT", mid, new Color(1f, 0.3f, 0.8f), 3f * s);
        Outlined(new Rect(0, 62 * s, Screen.width, 34 * s), $"CARS LEFT: {AliveCount()}", small, Color.white, 2f * s);
        // Match clock (counts down from 1:00; red and pulsing in the last 10 seconds).
        float left = Mathf.Max(0f, matchLength - fightTime);
        bool hurry = phase == Phase.Fight && left <= 10f;
        Color clock = hurry ? Color.Lerp(new Color(1f, 0.25f, 0.2f), Color.white, Mathf.PingPong(Time.time * 3f, 1f)) : new Color(0.25f, 0.9f, 1f);
        Outlined(new Rect(0, 96 * s, Screen.width, 50 * s), $"{(int)(left / 60f)}:{left % 60f:00.0}", mid, clock, 3f * s);

        if (phase == Phase.Countdown)
        {
            int n = Mathf.CeilToInt(countdownTime - phaseTime);
            Outlined(new Rect(0, Screen.height * 0.3f, Screen.width, 160 * s), n.ToString(), big, new Color(1f, 0.82f, 0.05f), 5f * s);
            Outlined(new Rect(0, Screen.height * 0.3f + 160 * s, Screen.width, 40 * s), "Push the others off the platform!", small, Color.white, 2f * s);
        }
        else if (toastText != null && Time.time < toastUntil)
        {
            Outlined(new Rect(0, Screen.height * 0.26f, Screen.width, 70 * s), toastText, mid, toastColor, 3f * s);
        }
    }

    private void DrawResult(float s)
    {
        GUI.color = new Color(0f, 0f, 0.02f, 0.55f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        // Title: lost (fell), won (last car standing) or survived the full minute.
        string title; Color tc;
        if (!player.alive) { title = "YOU'RE OUT!"; tc = new Color(1f, 0.25f, 0.2f); }
        else if (playerPlace == 1 && (!timeUp || AliveCount() == 1)) { title = "YOU WIN!"; tc = new Color(0.3f, 1f, 0.45f); }
        else { title = "YOU SURVIVED!"; tc = new Color(0.25f, 0.9f, 1f); }

        float cx = Screen.width / 2f, y = Screen.height * 0.08f;
        big.fontSize = Mathf.RoundToInt(90 * s);
        Outlined(new Rect(0, y, Screen.width, 110 * s), title, big, tc, 5f * s);
        Outlined(new Rect(0, y + 105 * s, Screen.width, 40 * s),
            timeUp ? "TIME UP!" : $"Place: {Ordinal(playerPlace)} of {fighters.Count}", small, Color.white, 2f * s);

        // Leaderboard table.
        float tw = 620 * s, rowH = 44 * s, tx = cx - tw / 2f, ty = y + 160 * s;
        GUI.color = new Color(0.03f, 0.02f, 0.07f, 0.85f);
        GUI.DrawTexture(new Rect(tx, ty, tw, rowH * (ranking.Count + 1) + 12 * s), Texture2D.whiteTexture);
        GUI.color = Color.white;
        small.fontSize = Mathf.RoundToInt(24 * s);
        TextAnchor keep = small.alignment;
        small.alignment = TextAnchor.MiddleLeft;
        Outlined(new Rect(tx + 20 * s, ty + 6 * s, 100 * s, rowH), "POS", small, new Color(1f, 0.3f, 0.8f), 1f);
        Outlined(new Rect(tx + 110 * s, ty + 6 * s, 300 * s, rowH), "DRIVER", small, new Color(1f, 0.3f, 0.8f), 1f);
        Outlined(new Rect(tx + 420 * s, ty + 6 * s, 200 * s, rowH), "RESULT", small, new Color(1f, 0.3f, 0.8f), 1f);
        for (int i = 0; i < ranking.Count; i++)
        {
            Fighter f = ranking[i];
            float ry = ty + 6 * s + rowH * (i + 1);
            if (f.isPlayer)
            {
                GUI.color = new Color(0.25f, 0.9f, 1f, 0.18f);
                GUI.DrawTexture(new Rect(tx + 6 * s, ry + 3 * s, tw - 12 * s, rowH - 6 * s), Texture2D.whiteTexture);
            }
            GUI.color = f.isPlayer ? new Color(0.1f, 0.85f, 1f) : f.color;       // colour chip = the car's colour
            GUI.DrawTexture(new Rect(tx + 82 * s, ry + rowH * 0.3f, 16 * s, rowH * 0.4f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Color tcol = f.isPlayer ? new Color(0.4f, 0.95f, 1f) : Color.white;
            Outlined(new Rect(tx + 20 * s, ry, 60 * s, rowH), Ordinal(i + 1), small, tcol, 1f);
            Outlined(new Rect(tx + 110 * s, ry, 300 * s, rowH), f.isPlayer ? "YOU" : f.name, small, tcol, 1f);
            string result = f.alive ? (timeUp ? "SURVIVED" : AliveCount() == 1 ? "WINNER" : "STILL IN") :$"OUT AT {(int)(f.outAt / 60f)}:{f.outAt % 60f:00.0}";
            Outlined(new Rect(tx + 420 * s, ry, 200 * s, rowH), result, small,
                f.alive ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.45f, 0.4f), 1f);
        }
        small.alignment = keep;

        float bw = 280 * s, bh = 56 * s, by = ty + rowH * (ranking.Count + 1) + 30 * s;
        if (GUI.Button(new Rect(cx - bw - 10 * s, by, bw, bh), "PLAY AGAIN", btn)) Click(GameState.Retry);
        if (GUI.Button(new Rect(cx + 10 * s, by, bw, bh), "MAIN MENU", btn)) Click(GameState.GoToMenu);
    }

    private static void Click(System.Action action)
    {
        AudioManager.PlayUI(ProcAudio.Click, 0.8f);
        action();
    }

    private static string Ordinal(int n) => n == 1 ? "1st" : n == 2 ? "2nd" : n == 3 ? "3rd" : n + "th";

    private void BuildStyles()
    {
        if (big != null) return;
        Font headline = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 64);
        big = new GUIStyle(GUI.skin.label) { font = headline, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        mid = new GUIStyle(big);
        small = new GUIStyle(big);
        btn = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
        btn.normal.textColor = Color.white;
        btn.hover.textColor = new Color(1f, 0.4f, 0.85f);
    }

    private static void Outlined(Rect r, string text, GUIStyle style, Color color, float thick)
    {
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx * thick, r.y + dy * thick, r.width, r.height), text, style);
        style.normal.textColor = color;
        GUI.Label(r, text, style);
    }

    private void OnDestroy() => Active = false;
}
