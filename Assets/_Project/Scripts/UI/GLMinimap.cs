using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Neon minimap in the top-right corner, drawn entirely with Unity's low-level GL API
/// (OpenGL-style immediate mode: GL.Begin / GL.Vertex / GL.End). It replaces both the old police
/// radar and the old camera-based minimap.
///
/// - The ROADS come from the real NavMesh: NavMesh.CalculateTriangulation() gives the triangles of
///   every drivable surface. They are drawn filled (GL.TRIANGLES), and the road EDGES (triangle edges
///   used by only one triangle = the outline of the road network) are drawn as neon lines (GL.LINES).
/// - Player-centred and rotating: "up" is always the direction the player faces. Every world point
///   goes through the same transform: world → player-local (InverseTransformPoint) → scaled to pixels.
/// - Police: flashing red/blue blips (GL.QUADS) that stick to the rim when out of range, so you see
///   where they're coming from. Pickups: small dots in their colour. The player: a cyan arrow.
/// - A dark disc with a pink rim, range rings and a rotating "N" marker for north.
/// Drawing happens in OnGUI's Repaint event with GL.LoadPixelMatrix (2D projection in pixels). Inside OnGUI that
/// projection has y = 0 at the TOP of the screen, so "ahead of the player" is drawn towards -y.
/// RaceHUD adds this component automatically.
/// </summary>
public class GLMinimap : MonoBehaviour
{
    [Range(0.08f, 0.3f)][SerializeField] private float radiusOfScreen = 0.19f;
    [SerializeField] private float margin = 22f;
    [Tooltip("World distance (m) from the centre to the rim.")]
    [SerializeField] private float range = 220f;
    [SerializeField] private int circleSegments = 72;

    private static Material glMaterial;
    private Vector3[] navVerts;
    private int[] navTris;
    private Vector2[] triCentres;
    private readonly List<(int a, int b)> edges = new List<(int, int)>();

    private SimpleCarController player;
    private readonly List<SimpleCarController> police = new List<SimpleCarController>();
    private readonly List<Pickup> pickups = new List<Pickup>();
    private readonly List<FleeingCar> fleeing = new List<FleeingCar>(); // Police mode: cars to arrest
    private float nextScan;

    private static readonly Color Disc = new Color(0.05f, 0.02f, 0.1f, 0.82f);
    private static readonly Color RoadFill = new Color(0.1f, 0.45f, 0.6f, 0.45f);
    private static readonly Color RoadEdge = new Color(0.2f, 0.95f, 1f, 0.95f);
    private static readonly Color Rim = new Color(1f, 0.3f, 0.8f, 1f);

    private static void CreateMaterial()
    {
        if (glMaterial != null) return;
        // Unity's built-in shader for vertex-coloured, unlit, alpha-blended GL drawing.
        glMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
        glMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        glMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        glMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        glMaterial.SetInt("_ZWrite", 0);
        glMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
    }

    private void Start()
    {
        // The road network, once: every triangle of the baked NavMesh.
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        navVerts = tri.vertices;
        navTris = tri.indices;
        triCentres = new Vector2[navTris.Length / 3];
        for (int t = 0; t < triCentres.Length; t++)
        {
            Vector3 c = (navVerts[navTris[t * 3]] + navVerts[navTris[t * 3 + 1]] + navVerts[navTris[t * 3 + 2]]) / 3f;
            triCentres[t] = new Vector2(c.x, c.z);
        }

        // Road outline: an edge that belongs to exactly one triangle is on the border of the roads.
        // (Vertices are matched by rounded position, because the triangulation can repeat vertices.)
        var key = new Dictionary<Vector3Int, int>();
        int Id(int i)
        {
            Vector3 v = navVerts[i];
            var k = new Vector3Int(Mathf.RoundToInt(v.x * 10), Mathf.RoundToInt(v.y * 10), Mathf.RoundToInt(v.z * 10));
            if (!key.TryGetValue(k, out int id)) { id = i; key[k] = i; }
            return id;
        }
        var count = new Dictionary<(int, int), int>();
        for (int t = 0; t < navTris.Length; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = Id(navTris[t + e]), b = Id(navTris[t + (e + 1) % 3]);
                var k = a < b ? (a, b) : (b, a);
                count[k] = count.TryGetValue(k, out int n) ? n + 1 : 1;
            }
        foreach (var kv in count) if (kv.Value == 1) edges.Add(kv.Key);
    }

    private void Update()
    {
        if (Time.time < nextScan) return;
        nextScan = Time.time + 0.5f;
        police.Clear();
        pickups.Clear();
        fleeing.Clear();
        fleeing.AddRange(FindObjectsByType<FleeingCar>(FindObjectsSortMode.None));
        player = null;
        foreach (SimpleCarController c in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
        {
            if (c.GetComponent<PoliceChaseAI>() != null) police.Add(c);
            else if (c.GetComponent<TrafficCar>() == null && c.GetComponent<KnockoutAI>() == null && c.GetComponent<RaceRival>() == null && c.GetComponent<FleeingCar>() == null) player = c;
        }
        pickups.AddRange(FindObjectsByType<Pickup>(FindObjectsSortMode.None));
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!GameState.IsPlaying || player == null || KnockoutMode.Active || navVerts == null || RaceResults.Showing) return;
        CreateMaterial();

        float radius = Screen.height * radiusOfScreen;
        // Inside OnGUI, GL.LoadPixelMatrix puts y = 0 at the TOP of the screen (like GUI coordinates),
        // so a small y means near the top. Top-right corner of the screen.
        Vector2 centre = new Vector2(Screen.width - margin - radius, margin + radius);
        Transform pt = player.transform;
        float scale = radius / range;
        Vector2 playerXZ = new Vector2(pt.position.x, pt.position.z);

        glMaterial.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix();

        // 1) Dark disc (triangle fan as GL.TRIANGLES).
        GL.Begin(GL.TRIANGLES);
        GL.Color(Disc);
        for (int i = 0; i < circleSegments; i++)
        {
            GL.Vertex3(centre.x, centre.y, 0);
            GL.Vertex(Point(centre, radius, i * 360f / circleSegments));
            GL.Vertex(Point(centre, radius, (i + 1) * 360f / circleSegments));
        }
        GL.End();

        // 2) Roads, filled. Only triangles fully inside the disc are drawn (a cheap circular clip).
        float r2 = (radius * 0.97f) * (radius * 0.97f);
        GL.Begin(GL.TRIANGLES);
        GL.Color(RoadFill);
        for (int t = 0; t < triCentres.Length; t++)
        {
            if ((triCentres[t] - playerXZ).sqrMagnitude > range * range * 1.1f) continue;
            Vector2 a = Map(pt, navVerts[navTris[t * 3]], scale), b = Map(pt, navVerts[navTris[t * 3 + 1]], scale), c = Map(pt, navVerts[navTris[t * 3 + 2]], scale);
            if (a.sqrMagnitude > r2 || b.sqrMagnitude > r2 || c.sqrMagnitude > r2) continue;
            GL.Vertex3(centre.x + a.x, centre.y + a.y, 0);
            GL.Vertex3(centre.x + b.x, centre.y + b.y, 0);
            GL.Vertex3(centre.x + c.x, centre.y + c.y, 0);
        }
        GL.End();

        // 3) Road edges as neon lines, fading out towards the rim.
        GL.Begin(GL.LINES);
        float rangeSq = range * range;
        foreach (var (ia, ib) in edges)
        {
            Vector3 wa = navVerts[ia];
            float dx = wa.x - playerXZ.x, dz = wa.z - playerXZ.y;
            if (dx * dx + dz * dz > rangeSq) continue; // far away: skip before any maths
            Vector2 a = Map(pt, wa, scale), b = Map(pt, navVerts[ib], scale);
            float da = a.magnitude, db = b.magnitude;
            if (da > radius * 0.97f || db > radius * 0.97f) continue;
            Color col = RoadEdge;
            col.a *= 1f - Mathf.Pow(Mathf.Max(da, db) / radius, 3f);
            GL.Color(col);
            GL.Vertex3(centre.x + a.x, centre.y + a.y, 0);
            GL.Vertex3(centre.x + b.x, centre.y + b.y, 0);
        }
        // Range rings and the rim.
        Circle(centre, radius * 0.5f, new Color(1f, 1f, 1f, 0.12f));
        Circle(centre, radius, Rim);
        Circle(centre, radius + 1.5f, Rim);
        GL.End();

        // 4) "N" marker on the rim (rotates with the map), drawn as a small triangle.
        Vector3 northLocal = pt.InverseTransformDirection(Vector3.forward);
        Vector2 n = new Vector2(northLocal.x, -northLocal.z).normalized * (radius - 9f);
        GL.Begin(GL.TRIANGLES);
        GL.Color(Rim);
        Vector2 tip = centre + n, side = new Vector2(-n.y, n.x).normalized * 6f, back = n.normalized * -10f;
        GL.Vertex3(tip.x, tip.y, 0);
        GL.Vertex3(tip.x + back.x + side.x, tip.y + back.y + side.y, 0);
        GL.Vertex3(tip.x + back.x - side.x, tip.y + back.y - side.y, 0);
        GL.End();

        // 5) Pickups and police (GL.QUADS).
        bool flash = Mathf.Repeat(Time.time * 4f, 2f) < 1f;
        GL.Begin(GL.QUADS);
        foreach (Pickup p in pickups)
        {
            if (p == null || p.Collected) continue;
            Vector2 o = Map(pt, p.transform.position, scale);
            if (o.magnitude > radius * 0.95f) continue;
            Color pc = p.Type == Pickup.Kind.Nitro ? new Color(1f, 0.55f, 0.1f) : p.Type == Pickup.Kind.Repair ? new Color(0.3f, 1f, 0.4f) : new Color(0.3f, 0.6f, 1f);
            Quad(centre + o, 3.5f, pc);
        }
        foreach (SimpleCarController cop in police)
        {
            if (cop == null || !cop.gameObject.activeInHierarchy) continue;
            Vector2 o = Map(pt, cop.transform.position, scale);
            bool outside = o.magnitude > radius - 6f;
            if (outside) o = o.normalized * (radius - 6f);
            Color c = flash ? new Color(1f, 0.15f, 0.15f) : new Color(0.2f, 0.5f, 1f);
            float sz = outside ? 4f : 6f;
            Quad(centre + o, sz + 2f, Color.black);
            Quad(centre + o, sz, c);
        }
        // Police mode: the cars to arrest, pulsing pink (kept on the rim when far away).
        float pulse = 6f + 1.5f * Mathf.Sin(Time.time * 6f);
        foreach (FleeingCar f in fleeing)
        {
            if (f == null || f.IsArrested) continue;
            Vector2 o = Map(pt, f.transform.position, scale);
            bool outside = o.magnitude > radius - 7f;
            if (outside) o = o.normalized * (radius - 7f);
            float sz = outside ? 5f : pulse;
            Quad(centre + o, sz + 2f, Color.black);
            Quad(centre + o, sz, new Color(1f, 0.3f, 0.8f));
        }
        GL.End();

        // 5b) Race mode: the route. A yellow line joins the checkpoints in order (GL.LINES), each
        //     checkpoint is a small square, the next one to drive through pulses bigger, and the race
        //     rivals are small dots in their own colour (GL.QUADS).
        DrawRaceRoute(centre, radius, pt, scale);

        // 6) Player arrow at the centre (always points up), with a dark outline.
        GL.Begin(GL.TRIANGLES);
        GL.Color(Color.black);
        GL.Vertex3(centre.x, centre.y - 13, 0); GL.Vertex3(centre.x - 9, centre.y + 9, 0); GL.Vertex3(centre.x + 9, centre.y + 9, 0);
        GL.Color(new Color(0.15f, 0.9f, 1f));
        GL.Vertex3(centre.x, centre.y - 10, 0); GL.Vertex3(centre.x - 6.5f, centre.y + 7, 0); GL.Vertex3(centre.x + 6.5f, centre.y + 7, 0);
        GL.End();

        GL.PopMatrix();
    }

    private RaceRoute route;
    private bool routeSearched;

    private void DrawRaceRoute(Vector2 centre, float radius, Transform pt, float scale)
    {
        if (!routeSearched) { routeSearched = true; route = FindAnyObjectByType<RaceRoute>(); }
        if (route == null || route.Checkpoints.Count == 0) return;
        RaceManager race = RaceManager.Instance;
        RaceCheckpoint next = race != null && race.PlayerCar != null ? route.NextCheckpoint(race.PlayerCar) : null;
        Color yellow = new Color(1f, 0.82f, 0.1f);
        float rim = radius * 0.95f;

        GL.Begin(GL.LINES);
        for (int i = 0; i + 1 < route.Checkpoints.Count; i++)
        {
            Vector2 a = Map(pt, route.Checkpoints[i].transform.position, scale), b = Map(pt, route.Checkpoints[i + 1].transform.position, scale);
            if (a.magnitude > rim && b.magnitude > rim) continue;
            a = Vector2.ClampMagnitude(a, rim); b = Vector2.ClampMagnitude(b, rim);
            GL.Color(new Color(yellow.r, yellow.g, yellow.b, 0.85f));
            GL.Vertex3(centre.x + a.x, centre.y + a.y, 0);
            GL.Vertex3(centre.x + b.x, centre.y + b.y, 0);
        }
        GL.End();

        GL.Begin(GL.QUADS);
        float pulse = 1f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 5f));
        foreach (RaceCheckpoint c in route.Checkpoints)
        {
            Vector2 o = Map(pt, c.transform.position, scale);
            bool isNext = c == next;
            if (o.magnitude > rim) { if (!isNext) continue; o = o.normalized * rim; } // the next one sticks to the rim
            Color col = c.IsFinishLine ? Color.white : yellow;
            float size = isNext ? 6f * pulse : 3.5f;
            Quad(centre + o, size + 1.5f, Color.black);
            Quad(centre + o, size, col);
        }
        if (race != null)
            foreach (SimpleCarController car in race.Racers)
            {
                if (car == null || car == race.PlayerCar) continue;
                Vector2 o = Map(pt, car.transform.position, scale);
                if (o.magnitude > rim) continue;
                Quad(centre + o, 4.5f, Color.black);
                Quad(centre + o, 3f, new Color(1f, 0.3f, 0.8f)); // rivals in neon pink
            }
        GL.End();
    }

    /// <summary>World point → minimap pixels, relative to the centre (player-local, forward = up).</summary>
    private static Vector2 Map(Transform player, Vector3 world, float scale)
    {
        Vector3 local = player.InverseTransformPoint(world);
        return new Vector2(local.x, -local.z) * scale; // screen y grows downwards, so "ahead" is -y
    }

    // Angle 0 = up, clockwise (like a compass).
    private static Vector3 Point(Vector2 c, float r, float deg)
    {
        float rad = deg * Mathf.Deg2Rad;
        return new Vector3(c.x + Mathf.Sin(rad) * r, c.y + Mathf.Cos(rad) * r, 0);
    }

    private void Circle(Vector2 c, float r, Color col)
    {
        GL.Color(col);
        for (int i = 0; i < circleSegments; i++)
        {
            GL.Vertex(Point(c, r, i * 360f / circleSegments));
            GL.Vertex(Point(c, r, (i + 1) * 360f / circleSegments));
        }
    }

    private static void Quad(Vector2 p, float half, Color col)
    {
        GL.Color(col);
        GL.Vertex3(p.x - half, p.y - half, 0);
        GL.Vertex3(p.x - half, p.y + half, 0);
        GL.Vertex3(p.x + half, p.y + half, 0);
        GL.Vertex3(p.x + half, p.y - half, 0);
    }
}
