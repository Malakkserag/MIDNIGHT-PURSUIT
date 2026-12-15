using UnityEngine;

/// <summary>
/// The police helicopter (arrives at 3 wanted stars). Built from simple shapes in code: a dark body
/// with a white stripe, a tail boom and fin, landing skids, two spinning rotors and flashing
/// red/blue/white lights. It flies about 28 m up, ahead of the player and off to one side (in view), smoothly follows the
/// car and points a SEARCHLIGHT at it: a real spot light (it lights up the car and the road) plus a
/// see-through light cone mesh so the beam itself is visible in the night air, and a low rotor hum.
/// Created by WantedSystem.
/// </summary>
public class PoliceHelicopter : MonoBehaviour
{
    /// <summary>The helicopter chasing the player right now (null if none): the HUD shows a warning while it exists.</summary>
    public static PoliceHelicopter Current { get; private set; }
    private void Awake() => Current = this;
    private void OnDestroy() { if (Current == this) Current = null; }

    private Transform target;
    private Transform rotor, tailRotor, beam;
    private Light spot, red, blue, strobe;
    private Vector3 velocity;
    private AudioSource hum;

    public static PoliceHelicopter Spawn(SimpleCarController player)
    {
        if (player == null) return null;
        var go = new GameObject("PoliceHelicopter");
        go.transform.position = player.transform.position - player.transform.forward * 120f + Vector3.up * 60f; // flies in from behind
        var h = go.AddComponent<PoliceHelicopter>();
        h.target = player.transform;
        h.Build();
        go.transform.localScale = Vector3.one * 1.6f; // bigger, so it reads clearly from the road
        return h;
    }

    private static Material Mat(Color c, float smooth = 0.6f, float metal = 0.3f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        return m;
    }

    private Transform Part(PrimitiveType type, Vector3 pos, Vector3 scale, Material m, Transform parent = null, Vector3? euler = null)
    {
        var p = GameObject.CreatePrimitive(type);
        Destroy(p.GetComponent<Collider>()); // decoration only: it must never hit the cars
        p.transform.SetParent(parent != null ? parent : transform, false);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        if (euler.HasValue) p.transform.localEulerAngles = euler.Value;
        p.GetComponent<Renderer>().sharedMaterial = m;
        return p.transform;
    }

    private void Build()
    {
        Material body = Mat(new Color(0.05f, 0.06f, 0.12f)), white = Mat(new Color(0.9f, 0.9f, 0.92f)),
                 dark = Mat(new Color(0.03f, 0.03f, 0.03f), 0.3f, 0.6f), glass = Mat(new Color(0.05f, 0.1f, 0.15f), 0.95f, 0.1f);

        Part(PrimitiveType.Sphere, new Vector3(0f, 0f, 0f), new Vector3(2.4f, 2.1f, 4.2f), body);               // cabin
        Part(PrimitiveType.Sphere, new Vector3(0f, 0.25f, 1.35f), new Vector3(1.9f, 1.4f, 1.7f), glass);       // cockpit glass
        Part(PrimitiveType.Cube, new Vector3(0f, -0.15f, 0f), new Vector3(2.45f, 0.18f, 3.2f), white);         // white stripe
        Part(PrimitiveType.Cylinder, new Vector3(0f, 0.25f, -3.6f), new Vector3(0.45f, 2.4f, 0.45f), body, null, new Vector3(90f, 0f, 0f)); // tail boom
        Part(PrimitiveType.Cube, new Vector3(0f, 0.9f, -5.8f), new Vector3(0.15f, 1.5f, 0.9f), body);           // tail fin
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Part(PrimitiveType.Cylinder, new Vector3(sx * 1.05f, -1.35f, 0f), new Vector3(0.12f, 1.9f, 0.12f), dark, null, new Vector3(90f, 0f, 0f)); // skid
            Part(PrimitiveType.Cube, new Vector3(sx * 0.8f, -1.05f, 0.8f), new Vector3(0.08f, 0.6f, 0.08f), dark);  // skid struts
            Part(PrimitiveType.Cube, new Vector3(sx * 0.8f, -1.05f, -0.8f), new Vector3(0.08f, 0.6f, 0.08f), dark);
        }
        Part(PrimitiveType.Cylinder, new Vector3(0f, 1.2f, 0f), new Vector3(0.25f, 0.25f, 0.25f), dark);         // rotor mast
        rotor = new GameObject("Rotor").transform;
        rotor.SetParent(transform, false);
        rotor.localPosition = new Vector3(0f, 1.45f, 0f);
        Part(PrimitiveType.Cube, Vector3.zero, new Vector3(11f, 0.05f, 0.35f), dark, rotor);
        Part(PrimitiveType.Cube, Vector3.zero, new Vector3(0.35f, 0.05f, 11f), dark, rotor);
        tailRotor = new GameObject("TailRotor").transform;
        tailRotor.SetParent(transform, false);
        tailRotor.localPosition = new Vector3(0.2f, 0.9f, -5.8f);
        Part(PrimitiveType.Cube, Vector3.zero, new Vector3(0.05f, 1.8f, 0.2f), dark, tailRotor);

        red = Blinker(new Vector3(-1.2f, -0.4f, 0.5f), new Color(1f, 0.1f, 0.1f));
        blue = Blinker(new Vector3(1.2f, -0.4f, 0.5f), new Color(0.2f, 0.4f, 1f));
        strobe = Blinker(new Vector3(0f, 1.0f, -5.8f), Color.white);
        // Glowing stripe along the body and a soft light underneath, so the helicopter is visible at night.
        var glow = Mat(new Color(1f, 1f, 1f));
        glow.EnableKeyword("_EMISSION");
        glow.SetColor("_EmissionColor", new Color(0.3f, 0.6f, 1f) * 3f);
        Part(PrimitiveType.Cube, new Vector3(0f, -0.15f, 0f), new Vector3(2.5f, 0.08f, 3.25f), glow);
        var under = new GameObject("Underlight").AddComponent<Light>();
        under.transform.SetParent(transform, false);
        under.transform.localPosition = new Vector3(0f, -2.5f, 0f);
        under.type = LightType.Point;
        under.color = new Color(0.6f, 0.75f, 1f);
        under.range = 10f;
        under.intensity = 4f;

        // Searchlight: a real spot light plus a visible cone of light.
        var sl = new GameObject("Searchlight");
        sl.transform.SetParent(transform, false);
        sl.transform.localPosition = new Vector3(0f, -1.2f, 1.6f);
        spot = sl.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(0.9f, 0.95f, 1f);
        spot.intensity = 60f;
        spot.range = 90f;
        spot.spotAngle = 14f;
        spot.shadows = LightShadows.None;
        beam = new GameObject("Beam").transform;
        beam.SetParent(sl.transform, false);
        var mf = beam.gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh = ConeMesh(24);
        var mr = beam.gameObject.AddComponent<MeshRenderer>();
        // Sprites/Default blends by the vertex colours' alpha, so the cone fades from the lamp to the
        // ground (the URP particle shader, created in code, ignored the transparency and looked solid).
        var bm = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.75f, 0.85f, 1f, 1f) };
        bm.renderQueue = 3100;
        mr.sharedMaterial = bm;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        hum = gameObject.AddComponent<AudioSource>();
        hum.clip = ProcAudio.Engine;
        hum.loop = true;
        hum.pitch = 0.32f;          // the engine sound, slowed right down, makes a heavy rotor drone
        hum.spatialBlend = 1f;
        hum.minDistance = 20f;
        hum.maxDistance = 200f;
        hum.rolloffMode = AudioRolloffMode.Linear;
        hum.dopplerLevel = 0f;
        hum.Play();
    }

    private Light Blinker(Vector3 pos, Color c)
    {
        var l = new GameObject("Blinker").AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.transform.localPosition = pos;
        l.type = LightType.Point;
        l.color = c;
        l.range = 18f;
        l.shadows = LightShadows.None;
        return l;
    }

    /// <summary>A cone along +Z: tip at the origin, open end of radius 1 at z = 1 (scaled to the target).</summary>
    private static Mesh ConeMesh(int seg)
    {
        var verts = new Vector3[seg + 1];
        var tris = new int[seg * 3];
        verts[0] = Vector3.zero;
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            verts[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 1f);
            tris[i * 3] = 0;
            tris[i * 3 + 1] = i + 1;
            tris[i * 3 + 2] = (i + 1) % seg + 1;
        }
        var cols = new Color[seg + 1];
        cols[0] = new Color(1f, 1f, 1f, 0.22f);                                  // bright at the lamp
        for (int i = 1; i <= seg; i++) cols[i] = new Color(1f, 1f, 1f, 0.0f);   // faint at the ground
        var m = new Mesh { vertices = verts, triangles = tris, colors = cols };
        m.RecalculateBounds();
        return m;
    }

    private void LateUpdate()
    {
        if (target == null) { Destroy(gameObject); return; }
        bool playing = GameState.IsPlaying;

        // Fly: hold a point above and slightly behind the player, following smoothly.
        Vector3 flatFwd = target.forward; flatFwd.y = 0f; flatFwd.Normalize();
        // Ahead of the car and off to one side: in front of the camera, so the helicopter is in view and
        // its beam comes down diagonally (when it flew behind, the camera sat inside the light cone).
        Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd);
        // Low and close enough to stay inside the camera's view (it used to sit 28 m up, above the
        // top of the screen), and leading the car by its speed so it doesn't fall behind.
        Rigidbody trb = target.GetComponent<Rigidbody>();
        Vector3 lead = trb != null ? Vector3.ProjectOnPlane(trb.linearVelocity, Vector3.up) * 0.35f : Vector3.zero;
        Vector3 goal = target.position + flatFwd * 28f + flatRight * 9f + Vector3.up * 11f + lead; // low and further ahead: sits in the middle of the view
        transform.position = Vector3.SmoothDamp(transform.position, goal, ref velocity, 0.6f, 160f); // faster than any car
        Vector3 look = target.position - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 1f)
        {
            // Lean forward into its speed like a real helicopter.
            float tilt = Mathf.Clamp(velocity.magnitude * 0.4f, 0f, 18f);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look) * Quaternion.Euler(tilt, 0f, 0f), Time.deltaTime * 2f);
        }

        rotor.Rotate(0f, 1400f * Time.deltaTime, 0f, Space.Self);
        tailRotor.Rotate(2000f * Time.deltaTime, 0f, 0f, Space.Self);

        // Searchlight aims at the car, with a slight wander like a pilot tracking it by hand.
        Vector3 aim = target.position + new Vector3(Mathf.Sin(Time.time * 0.7f), 0f, Mathf.Cos(Time.time * 0.9f)) * 1.5f;
        spot.transform.rotation = Quaternion.LookRotation(aim - spot.transform.position);
        float dist = Vector3.Distance(spot.transform.position, aim);
        float rad = Mathf.Tan(spot.spotAngle * 0.5f * Mathf.Deg2Rad) * dist;
        beam.localScale = new Vector3(rad, rad, dist) / transform.lossyScale.x; // undo the helicopter's own scale

        bool phase = Mathf.Repeat(Time.time * 3f, 2f) < 1f;
        red.intensity = phase ? 7f : 0f;
        blue.intensity = phase ? 0f : 7f;
        strobe.intensity = Mathf.Repeat(Time.time, 1.2f) < 0.08f ? 6f : 0f;

        hum.volume = playing ? 0.35f * GameSettings.Effects : 0f;
    }
}
