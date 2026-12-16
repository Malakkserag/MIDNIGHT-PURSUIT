using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chase-mode gameplay that grows the longer the player escapes:
/// - WANTED LEVEL (1 to 5 stars, one more every 40 s of escape time), shown under the timer. Each
///   level makes every police car 6% faster; at 3 and 5 stars an extra interceptor joins; at 2 stars
///   the police HELICOPTER arrives and follows the player with a spotlight.
/// - NEAR MISS bonus: passing very close to a traffic car at speed without touching it gives +2 s of
///   escape time and a "NEAR MISS!" message.
/// Not active in the Knockout.
/// RaceHUD adds this component automatically.
/// </summary>
public class WantedSystem : MonoBehaviour
{
    [SerializeField] private float secondsPerStar = 25f;
    [SerializeField] private int maxStars = 5;
    [SerializeField] private float speedPerStar = 0.08f;
    [Header("Near miss")]
    [SerializeField] private float nearMissGap = 2.6f;   // metres between the car bodies' centres (side)
    [SerializeField] private float nearMissSpeed = 22f;  // m/s (~80 km/h)
    [SerializeField] private float nearMissBonus = 2f;   // seconds

    private RaceHUD hud;
    private int stars = 1;
    private float starFlash;
    private bool heliSpawned;
    private SimpleCarController player;
    private readonly Dictionary<int, float> passed = new Dictionary<int, float>(); // traffic id → time of last bonus
    private readonly Dictionary<int, bool> touched = new Dictionary<int, bool>();
    private float nextScan;
    private readonly List<TrafficCar> traffic = new List<TrafficCar>();

    private void Awake()
    {
        hud = GetComponent<RaceHUD>();
        PoliceChaseAI.WantedSpeedMultiplier = 1f;
    }

    private void Update()
    {
        if (KnockoutMode.Active || hud == null) { PoliceChaseAI.WantedSpeedMultiplier = 1f; return; }
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 0.5f;
            traffic.Clear();
            traffic.AddRange(FindObjectsByType<TrafficCar>(FindObjectsSortMode.None));
            if (player == null)
                foreach (SimpleCarController c in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
                    if (c.GetComponent<PoliceChaseAI>() == null && c.GetComponent<TrafficCar>() == null && c.GetComponent<KnockoutAI>() == null && c.GetComponent<RaceRival>() == null && c.GetComponent<FleeingCar>() == null) player = c;
        }
        if (!GameState.IsPlaying) return;

        // Wanted level.
        int level = Mathf.Clamp(1 + (int)(hud.EscapeTime / secondsPerStar), 1, maxStars);
        if (level > stars)
        {
            stars = level;
            starFlash = Time.time;
            PickupSpawner.ShowToast(new string('*', stars) + "  WANTED LEVEL " + stars, new Color(1f, 0.78f, 0.2f));
            CameraShake.Add(0.2f);
            // More police with every star after the first: +1 at 2 and 3 stars, +2 at 4 and 5 stars.
            PoliceSpawner spawner = GetComponent<PoliceSpawner>();
            if (spawner != null)
            {
                int extra = stars >= 4 ? 2 : 1;
                for (int i = 0; i < extra; i++) spawner.SpawnExtra();
                PickupSpawner.ShowToast(extra == 1 ? "+1 POLICE CAR" : "+2 POLICE CARS", new Color(1f, 0.3f, 0.3f));
            }
            if (stars >= 2 && !heliSpawned)
            {
                heliSpawned = true;
                PoliceHelicopter.Spawn(player);
                PickupSpawner.ShowToast("POLICE HELICOPTER!", new Color(1f, 0.3f, 0.3f));
            }
        }
        PoliceChaseAI.WantedSpeedMultiplier = 1f + speedPerStar * (stars - 1);

        CheckNearMisses();
    }

    private void CheckNearMisses()
    {
        if (player == null) return;
        Rigidbody prb = player.GetComponent<Rigidbody>();
        if (prb == null || prb.linearVelocity.magnitude < nearMissSpeed) return;
        Vector3 pp = player.transform.position;
        foreach (TrafficCar t in traffic)
        {
            if (t == null) continue;
            int id = t.GetInstanceID();
            Vector3 local = player.transform.InverseTransformPoint(t.transform.position);
            float side = Mathf.Abs(local.x), along = local.z;
            // Touching? Then no bonus for this pass.
            if (side < 2.0f && Mathf.Abs(along) < 4.2f) touched[id] = true;
            // Just passed it (it's now right beside / slightly behind us, very close, and we didn't touch).
            bool besideClose = side < nearMissGap && side > 1.9f && along < 0.5f && along > -3f;
            if (besideClose && !(touched.TryGetValue(id, out bool hit) && hit))
            {
                if (passed.TryGetValue(id, out float last) && Time.time - last < 4f) continue;
                passed[id] = Time.time;
                hud.AddEscapeTime(nearMissBonus);
                PickupSpawner.ShowToast($"NEAR MISS!  +{nearMissBonus:0}s", new Color(0.15f, 0.9f, 1f));
            }
            if ((t.transform.position - pp).sqrMagnitude > 30f * 30f) touched.Remove(id); // reset once far away
        }
    }

    private static Material glMat;

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (KnockoutMode.Active || GameState.Current != GameState.State.Playing) return;
        DrawHelicopterWarning();
        if (glMat == null)
        {
            glMat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            glMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            glMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            glMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        }

        // Stars under the escape timer, drawn with OpenGL (GL.TRIANGLES): gold for the current level,
        // dim for the rest; the newest star pops in bigger and shrinks into place.
        float s = NeonUI.Scale, r = 15 * s, gap = 40 * s;
        float x0 = Screen.width / 2f - (maxStars - 1) * gap / 2f, y = 128 * s;  // GUI pixels: y from the top
        float pop = Mathf.Clamp01((Time.time - starFlash) / 0.4f);
        glMat.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix();
        GL.Begin(GL.TRIANGLES);
        for (int i = 0; i < maxStars; i++)
        {
            bool on = i < stars;
            float k = (on && i == stars - 1) ? Mathf.Lerp(1.6f, 1f, pop) : 1f;
            Vector2 c = new Vector2(x0 + i * gap, y);
            Star(c, r * k + 2.5f * s, new Color(0f, 0f, 0f, 0.8f));                       // dark outline
            Star(c, r * k, on ? new Color(1f, 0.78f, 0.2f) : new Color(1f, 1f, 1f, 0.22f));
        }
        GL.End();
        GL.PopMatrix();
    }

    /// <summary>
    /// While the helicopter is chasing: a warning card that stays in the top-left corner, with a red
    /// edge that pulses, "POLICE HELICOPTER" and how far away it is.
    /// </summary>
    private void DrawHelicopterWarning()
    {
        PoliceHelicopter heli = PoliceHelicopter.Current;
        if (heli == null || player == null) return;
        float s = NeonUI.Scale, pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
        Rect card = new Rect(22 * s, 22 * s, 360 * s, 86 * s);
        NeonUI.Fill(new Rect(card.x - 4 * s, card.y - 4 * s, card.width + 8 * s, card.height + 8 * s), new Color(1f, 0.15f, 0.15f, 0.35f + 0.45f * pulse));
        NeonUI.Card(card, new Color(1f, 0.2f, 0.2f));
        NeonUI.Outlined(new Rect(card.x, card.y + 10 * s, card.width, 38 * s), "! POLICE HELICOPTER !", NeonUI.Head(28),
            Color.Lerp(new Color(1f, 0.25f, 0.2f), Color.white, pulse * 0.5f), 2f);
        float dist = Vector3.Distance(heli.transform.position, player.transform.position);
        NeonUI.Outlined(new Rect(card.x, card.y + 48 * s, card.width, 28 * s), $"TRACKING YOU  -  {dist:0} M", NeonUI.Head(20), NeonUI.Muted, 1.5f);
        DrawHelicopterMarker(heli, pulse, s);
    }

    /// <summary>
    /// A red target bracket drawn over the helicopter on screen. The helicopter's world position is
    /// projected to the screen (the camera's view + projection transform). If it is off screen or
    /// behind the camera, the marker sticks to the nearest screen edge in its direction instead.
    /// </summary>
    private static void DrawHelicopterMarker(PoliceHelicopter heli, float pulse, float s)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(heli.transform.position);
        bool behind = sp.z < 0f;
        Vector2 p = new Vector2(sp.x, Screen.height - sp.y);              // GUI y runs from the top
        if (behind) p = new Vector2(Screen.width - p.x, Screen.height - p.y); // mirror points behind the camera
        float m = 40f * s;
        bool off = behind || p.x < m || p.x > Screen.width - m || p.y < m || p.y > Screen.height - m;
        if (off)
        {
            // Push it to the screen edge along the line from the centre.
            Vector2 c = new Vector2(Screen.width / 2f, Screen.height / 2f), d = p - c;
            float k = Mathf.Min((Screen.width / 2f - m) / Mathf.Max(Mathf.Abs(d.x), 0.01f), (Screen.height / 2f - m) / Mathf.Max(Mathf.Abs(d.y), 0.01f));
            p = c + d * Mathf.Min(k, 1f);
        }

        Color red = Color.Lerp(new Color(1f, 0.15f, 0.15f), Color.white, pulse * 0.4f);
        float size = (off ? 26f : 44f) * s, t = 4f * s, arm = size * 0.35f;
        Rect r = new Rect(p.x - size / 2f, p.y - size / 2f, size, size);
        // Four corner brackets.
        NeonUI.Fill(new Rect(r.x, r.y, arm, t), red); NeonUI.Fill(new Rect(r.x, r.y, t, arm), red);
        NeonUI.Fill(new Rect(r.xMax - arm, r.y, arm, t), red); NeonUI.Fill(new Rect(r.xMax - t, r.y, t, arm), red);
        NeonUI.Fill(new Rect(r.x, r.yMax - t, arm, t), red); NeonUI.Fill(new Rect(r.x, r.yMax - arm, t, arm), red);
        NeonUI.Fill(new Rect(r.xMax - arm, r.yMax - t, arm, t), red); NeonUI.Fill(new Rect(r.xMax - t, r.yMax - arm, t, arm), red);
        NeonUI.Outlined(new Rect(p.x - 80 * s, r.yMax + 2 * s, 160 * s, 26 * s), "HELI", NeonUI.Head(20), red, 1.5f);
    }

    /// <summary>A 5-pointed star as a fan of 10 triangles around its centre; the outline points
    /// alternate between the outer radius and an inner radius (0.45 of it).</summary>
    private static void Star(Vector2 c, float r, Color col)
    {
        GL.Color(col);
        for (int i = 0; i < 10; i++)
        {
            float a0 = (i * 36f - 90f) * Mathf.Deg2Rad, a1 = ((i + 1) * 36f - 90f) * Mathf.Deg2Rad; // -90 = pointing up (y down)
            float r0 = i % 2 == 0 ? r : r * 0.45f, r1 = (i + 1) % 2 == 0 ? r : r * 0.45f;
            GL.Vertex3(c.x, c.y, 0);
            GL.Vertex3(c.x + Mathf.Cos(a0) * r0, c.y + Mathf.Sin(a0) * r0, 0);
            GL.Vertex3(c.x + Mathf.Cos(a1) * r1, c.y + Mathf.Sin(a1) * r1, 0);
        }
    }
}
