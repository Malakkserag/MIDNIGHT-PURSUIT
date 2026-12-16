using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Best score for Police mode (cars caught). Own PlayerPrefs key, separate from the chase mode's best time.</summary>
public static class PoliceScore
{
    private const string BestKey = "MidnightPursuit.Police.BestCarsCaught";

    public static int Best => PlayerPrefs.GetInt(BestKey, 0);

    /// <summary>Saves the score if it's a new record. Returns true when it is.</summary>
    public static bool Submit(int carsCaught)
    {
        if (carsCaught <= Best) return false;
        PlayerPrefs.SetInt(BestKey, carsCaught);
        PlayerPrefs.Save();
        return true;
    }
}

/// <summary>
/// Runs Police mode (replaces RaceHUD in this scene): starts the round straight away (no menu),
/// counts down the round timer, and draws the HUD: speed, time left, cars caught, ARREST bar,
/// "ARRESTED!", an arrow around the police car pointing at the fleeing car, and the end screen
/// (cars caught, best score, Restart, Main Menu).
/// </summary>
public class PoliceModeManager : MonoBehaviour
{
    [Header("Round")]
    [SerializeField] private float roundSeconds = 60f;
    [Tooltip("Found automatically if left empty.")]
    [SerializeField] private FleeingCarSpawner spawner;
    [Tooltip("Scene loaded by the Main Menu button. Empty = logs a warning (filled in when the mode is merged).")]
    [SerializeField] private string mainMenuScene = GameModes.CityScene;
    [Tooltip("Seconds added to the round by the cyan TIME pickup.")]
    [SerializeField] private float timePickupSeconds = 5f;
    [Tooltip("Cars to arrest to complete the mission. Catching more after that still counts (bonus).")]
    [SerializeField] private int targetCars = 5;
    [Header("Police car")]
    [Tooltip("Top speed of the player's police car in km/h (the other modes' cars: 180).")]
    [SerializeField] private float policeTopSpeedKmh = 310f;
    [Tooltip("After an arrest, the police car is moved behind the next car to arrest after this many seconds.")]
    [SerializeField] private float respawnDelay = 1.5f;
    [Tooltip("How far behind the next car the police car appears (m).")]
    [SerializeField] private float respawnBehind = 25f;

    [Header("Shared systems to add (RaceHUD used to add these)")]
    [SerializeField] private bool addAudio = true;
    [SerializeField] private bool addMinimap = true;
    [SerializeField] private bool addTraffic = false;

    [Header("Arrow to the fleeing car")]
    [Tooltip("Distance in pixels from the police car on screen.")]
    [SerializeField] private float arrowRadius = 90f;
    [Tooltip("Hide the arrow when the fleeing car is closer than this (m).")]
    [SerializeField] private float hideArrowDistance = 15f;
    [SerializeField] private Color arrowColor = new Color(1f, 0.3f, 0.8f); // NeonUI.Pink

    public float TimeLeft { get; private set; }
    public bool RoundOver { get; private set; }
    public int CarsCaught => spawner != null ? spawner.CarsCaught : 0;

    private Transform player;
    private SimpleCarController playerCar;
    private Camera cam;
    private Texture2D arrowTex;
    private float arrestedAt = -100f;
    private int finalCaught;
    private bool newBest;
    private float endedAt;
    private Texture2D cameraIcon;
    private ChaseCamera chaseCam;
    private ChaseCamera Cam
    {
        get
        {
            if (chaseCam == null && Camera.main != null) chaseCam = Camera.main.GetComponent<ChaseCamera>();
            return chaseCam;
        }
    }

    private static bool CameraKey()
    {
#if ENABLE_INPUT_SYSTEM
        return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.cKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.C);
#endif
    }


    private void Awake()
    {
        // No menu in this mode: go straight into the round.
        GameState.OnSceneStart();
        GameState.StartGame();
        TimeLeft = roundSeconds;

        // The shared MainMenu gives Esc = pause menu (Resume / Options / Main Menu / Quit), like the other modes.
        if (FindAnyObjectByType<MainMenu>() == null) gameObject.AddComponent<MainMenu>();
        if (FindAnyObjectByType<ModeCountdown>() == null) gameObject.AddComponent<ModeCountdown>(); // 3-2-1-GO! like the Race
        if (addAudio && FindAnyObjectByType<AudioManager>() == null) gameObject.AddComponent<AudioManager>();
        if (addMinimap && FindAnyObjectByType<GLMinimap>() == null) gameObject.AddComponent<GLMinimap>(); // our OpenGL minimap
        // The game's shared look (same as the Chase and the Race): our Blender cars, the neon city with
        // wet roads, brightness + post-processing, glossy reflections, driving effects and speed lines.
        if (FindAnyObjectByType<SceneBrightness>() == null) gameObject.AddComponent<SceneBrightness>();
        if (FindAnyObjectByType<CarSkins>() == null) gameObject.AddComponent<CarSkins>();
        if (FindAnyObjectByType<CarShine>() == null) gameObject.AddComponent<CarShine>();
        if (FindAnyObjectByType<CityAtmosphere>() == null) gameObject.AddComponent<CityAtmosphere>();
        if (FindAnyObjectByType<CarEffects>() == null) gameObject.AddComponent<CarEffects>();
        if (FindAnyObjectByType<CameraShake>() == null) gameObject.AddComponent<CameraShake>();
        if (FindAnyObjectByType<SpeedLines>() == null) gameObject.AddComponent<SpeedLines>();
        if (addTraffic && FindAnyObjectByType<TrafficManager>() == null) gameObject.AddComponent<TrafficManager>();

        arrowTex = MakeArrowTexture();
    }

    private void Start()
    {
        // Safety net: the chase mode's menu/HUD must not run in this scene. Start runs after every
        // Awake, so if one of them still put the game back in the menu, switch them off and start again.
        // (MainMenu can be added at runtime by shared code, so this is expected and needs no scene change.)
        foreach (RaceHUD r in FindObjectsByType<RaceHUD>(FindObjectsSortMode.None))
        {
            if (r.enabled) Debug.LogWarning($"PoliceModeManager: RaceHUD on '{r.name}' was enabled. Untick it in the scene.", r);
            r.enabled = false;
        }
        foreach (PoliceSpawner p in FindObjectsByType<PoliceSpawner>(FindObjectsSortMode.None)) p.enabled = false;
        // Only the cars to arrest drive in this mode: no traffic (it was hard to tell which car to chase)
        // and no wanted stars (they belong to the Chase).
        if (!addTraffic)
        {
            foreach (TrafficManager t in FindObjectsByType<TrafficManager>(FindObjectsSortMode.None)) Destroy(t);
            foreach (TrafficCar t in FindObjectsByType<TrafficCar>(FindObjectsSortMode.None)) Destroy(t.gameObject);
        }
        foreach (WantedSystem w in FindObjectsByType<WantedSystem>(FindObjectsSortMode.None)) Destroy(w);

        if (!RoundOver) GameState.StartGame();
        // 3-2-1-GO! (started here, after everything above, so nothing resets it).
        ModeCountdown countdown = FindAnyObjectByType<ModeCountdown>();
        if (countdown != null) countdown.Begin();
    }

    /// <summary>True while Police mode runs (MainMenu then skips the Chase's BUSTED screen).</summary>
    public static bool Active { get; private set; }

    private void OnEnable() { Active = true; ArrestMeter.AnyArrested += OnArrested; }
    private void OnDisable() { Active = false; ArrestMeter.AnyArrested -= OnArrested; }

    private float targetReachedAt = -100f;
    private void OnArrested(FleeingCar car)
    {
        arrestedAt = Time.time;
        StartCoroutine(RespawnBehindNextCar(car));
    }

    /// <summary>After an arrest, put the police car behind the nearest car still running (on the road NavMesh), facing it.</summary>
    private System.Collections.IEnumerator RespawnBehindNextCar(FleeingCar arrested)
    {
        yield return new WaitForSeconds(respawnDelay);
        MoveBehindNearestCar(arrested);
    }

    /// <summary>Puts the police car behind the nearest car still running (on its trail, on open road).</summary>
    private void MoveBehindNearestCar(FleeingCar arrested)
    {
        if (RoundOver || player == null || spawner == null) return;
        FleeingCar next = null; float best = float.MaxValue;
        foreach (FleeingCar c in spawner.Cars)
        {
            if (c == null || c == arrested || c.IsArrested) continue;
            float d = (c.transform.position - player.position).sqrMagnitude;
            if (d < best) { best = d; next = c; }
        }
        if (next == null) return;
        // Use a spot the fleeing car itself drove through (so it is on the road for sure), about
        // 'respawnBehind' metres back along its trail, and only if the car body fits there in the open.
        Vector3 target = next.transform.position;
        Vector3 spot = Vector3.zero; Quaternion rot = Quaternion.identity; bool found = false;
        if (trails.TryGetValue(next, out List<Vector3> trail))
        {
            for (int i = trail.Count - 1; i >= 0; i--)
            {
                float d = Vector3.Distance(trail[i], target);
                if (d < respawnBehind * 0.6f) continue;
                Vector3 look = target - trail[i]; look.y = 0f;
                Quaternion r = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look.normalized) : next.transform.rotation;
                if (!FleeingCarSpawner.IsOpenRoad(trail[i], r)) continue;
                spot = trail[i]; rot = r; found = true;
                if (d >= respawnBehind) break;
            }
        }
        if (!found) return; // nowhere safe yet: stay where we are rather than land inside a building
        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            rb.position = spot + Vector3.up * 0.6f; rb.rotation = rot;
        }
        player.SetPositionAndRotation(spot + Vector3.up * 0.6f, rot);
    }
    private bool targetAnnounced;
    private bool TargetReached => CarsCaught >= targetCars;

    private void Update()
    {
        if (player == null)
        {
            PoliceSiren siren = FindAnyObjectByType<PoliceSiren>();
            if (siren != null)
            {
                player = siren.transform; playerCar = siren.GetComponent<SimpleCarController>();
                // A fast police car: ~310 km/h, with a stronger launch so it gets there quickly.
                if (playerCar != null) playerCar.SetPlayerSpeed(policeTopSpeedKmh / 3.6f, 30f);
            }
        }
        if (spawner == null) spawner = FindAnyObjectByType<FleeingCarSpawner>();

        // "Main Menu" in the pause menu reloads this scene in the menu state: go to the city's menu instead.
        if (GameState.Current == GameState.State.Menu && Time.timeSinceLevelLoad > 0.2f)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(mainMenuScene);
            return;
        }
        if (GameState.IsPlaying && CameraKey() && Cam != null) Cam.NextView();
        if (RoundOver || !GameState.IsPlaying) return;

        if (!targetAnnounced && TargetReached) { targetAnnounced = true; targetReachedAt = Time.time; }
        RecordTrails();
        CheckAlone();
        CheckTimePickups();
        TimeLeft -= Time.deltaTime;
        if (TimeLeft <= 0f) EndRound();
    }

    // The shared TIME pickup adds its +5 s to RaceHUD (the chase timer), which is off in this mode.
    // Without editing shared code: remember where every TIME pickup is. When one disappears while the
    // player is right next to it, the player collected it, so add the time to OUR timer.
    // (Pickups the spawner removes are 240 m+ away, so they never count.)
    private readonly Dictionary<Pickup, Vector3> timePickups = new Dictionary<Pickup, Vector3>();
    private readonly List<Pickup> goneScratch = new List<Pickup>();

    private void CheckTimePickups()
    {
        // 1) Tracked pickups that are gone (or marked collected) near the player = collected.
        goneScratch.Clear();
        foreach (KeyValuePair<Pickup, Vector3> kv in timePickups)
        {
            bool gone = kv.Key == null || kv.Key.Collected;
            if (!gone) continue;
            goneScratch.Add(kv.Key);
            if (player != null && Vector3.Distance(player.position, kv.Value) < 8f)
                TimeLeft += timePickupSeconds;
        }
        foreach (Pickup p in goneScratch) timePickups.Remove(p);

        // 2) Track all current TIME pickups and their latest position.
        foreach (Pickup p in FindObjectsByType<Pickup>(FindObjectsSortMode.None))
        {
            if (p.Type == Pickup.Kind.Time && !p.Collected) timePickups[p] = p.transform.position;
        }
    }

    // Where each fleeing car has been (one point every 0.25 s, last ~15 s): respawn spots that are surely on the road.
    private readonly Dictionary<FleeingCar, List<Vector3>> trails = new Dictionary<FleeingCar, List<Vector3>>();
    private float nextTrailSample;

    private void RecordTrails()
    {
        if (spawner == null || Time.time < nextTrailSample) return;
        nextTrailSample = Time.time + 0.25f;
        foreach (FleeingCar c in spawner.Cars)
        {
            if (c == null || c.IsArrested) continue;
            if (!trails.TryGetValue(c, out List<Vector3> t)) trails[c] = t = new List<Vector3>();
            Vector3 p = c.transform.position;
            if (t.Count > 0 && (t[t.Count - 1] - p).sqrMagnitude < 4f) continue; // only when it moved 2 m+
            t.Add(p);
            if (t.Count > 60) t.RemoveAt(0);
        }
    }

    // Alone for 12 s (no car to arrest within 100 m and no ARREST in progress): move behind the nearest car.
    private float aloneTimer;

    private void CheckAlone()
    {
        if (player == null || spawner == null) return;
        bool near = false;
        foreach (FleeingCar c in spawner.Cars)
        {
            if (c == null || c.IsArrested) continue;
            ArrestMeter m = c.GetComponent<ArrestMeter>();
            if ((c.transform.position - player.position).sqrMagnitude < 100f * 100f || (m != null && m.Progress > 0f)) { near = true; break; }
        }
        aloneTimer = near ? 0f : aloneTimer + Time.deltaTime;
        if (aloneTimer > 12f)
        {
            aloneTimer = 0f;
            MoveBehindNearestCar(null);
        }
    }

    private void EndRound()
    {
        RoundOver = true;
        endedAt = Time.unscaledTime;
        TimeLeft = 0f;
        finalCaught = CarsCaught;
        newBest = PoliceScore.Submit(finalCaught);
        GameState.SetBusted(); // freezes every car (they all check GameState.IsPlaying)
    }

    // ---------- HUD ----------

    private void OnGUI()
    {
        if (GameState.Current == GameState.State.Paused) return;
        if (RoundOver) { DrawEndScreen(); return; }
        float sc = NeonUI.Scale;

        // Top centre: "TIME LEFT" + big neon timer, like the Chase and the Race (red + pulsing in the last 10 s).
        float cx = Screen.width / 2f, tw = 600 * sc;
        NeonUI.Outlined(new Rect(cx - tw / 2, 14 * sc, tw, 28 * sc), "TIME LEFT", NeonUI.Head(22), NeonUI.Yellow, 2f);
        Color timeCol = TimeLeft <= 10f ? Color.Lerp(NeonUI.Red, Color.white, Mathf.PingPong(Time.time * 4f, 1f)) : NeonUI.Cyan;
        string timeText = TimeLeft >= 60f ? $"{(int)(TimeLeft / 60f)}:{TimeLeft % 60f:00.0}" : $"{TimeLeft:0.0}s";
        NeonUI.Outlined(new Rect(cx - tw / 2, 38 * sc, tw, 72 * sc), timeText, NeonUI.Head(64), timeCol, 3f);

        // Top-left neon card: the wanted cars as 4 boxes (filled green when arrested) + the extra cars.
        Rect card = new Rect(20 * sc, 20 * sc, 300 * sc, 132 * sc);
        NeonUI.Card(card, TargetReached ? NeonUI.Green : NeonUI.Pink);
        int wantedDone = Mathf.Min(CarsCaught, targetCars), extra = Mathf.Max(0, CarsCaught - targetCars);
        NeonUI.Outlined(new Rect(card.x + 18 * sc, card.y + 12 * sc, 270 * sc, 28 * sc), TargetReached ? "WANTED CARS - DONE!" : "WANTED CARS",
            NeonUI.Head(20, TextAnchor.MiddleLeft), TargetReached ? NeonUI.Green : NeonUI.Muted, 1.5f);
        float box = 34 * sc, gap = 8 * sc, bx = card.x + 18 * sc, by = card.y + 44 * sc;
        for (int i = 0; i < targetCars; i++)
        {
            Rect b = new Rect(bx + i * (box + gap), by, box, box);
            bool done = i < wantedDone;
            NeonUI.Fill(b, done ? NeonUI.Green : NeonUI.WithA(NeonUI.Pink, 0.35f));
            NeonUI.Fill(new Rect(b.x + 3 * sc, b.y + 3 * sc, b.width - 6 * sc, b.height - 6 * sc), done ? NeonUI.Green : NeonUI.CardFill);
        }
        NeonUI.Outlined(new Rect(bx + targetCars * (box + gap) + 4 * sc, by, 90 * sc, box), $"{wantedDone} / {targetCars}",
            NeonUI.Head(28, TextAnchor.MiddleLeft), TargetReached ? NeonUI.Green : NeonUI.Yellow);
        NeonUI.Outlined(new Rect(card.x + 18 * sc, card.y + 88 * sc, 270 * sc, 32 * sc), $"EXTRA CAUGHT:  {extra}",
            NeonUI.Head(24, TextAnchor.MiddleLeft), TargetReached ? NeonUI.Cyan : NeonUI.WithA(NeonUI.Cyan, 0.45f));

        // Camera view button bottom-left (C key too), the same as the Chase.
        if (Cam != null)
        {
            if (cameraIcon == null) cameraIcon = RaceHUD.BuildCameraIcon();
            const float iconSize = 56f;
            Rect icon = new Rect(28, Screen.height - iconSize - 52, iconSize, iconSize);
            GUI.color = icon.Contains(Event.current.mousePosition) ? Color.white : new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(icon, cameraIcon);
            GUI.color = Color.white;
            if (GUI.Button(icon, GUIContent.none, GUIStyle.none)) Cam.NextView();
            NeonUI.Outlined(new Rect(icon.x - 30, icon.yMax + 2, iconSize + 60, 22), Cam.CurrentViewName, NeonUI.Text(14, TextAnchor.UpperCenter), Color.white, 1f);
        }

        // Speedometer bottom-right, the same as the Chase / Race / Knockout.
        float kmh = playerCar != null ? Mathf.Abs(playerCar.ForwardSpeed) * 3.6f : 0f;
        Rect sp = new Rect(Screen.width - 330 * sc, Screen.height - 110 * sc, 300 * sc, 80 * sc);
        NeonUI.Outlined(new Rect(sp.x, sp.y, sp.width - 80 * sc, sp.height), $"{kmh:0}", NeonUI.Head(72, TextAnchor.LowerRight), Color.white, 3f);
        NeonUI.Outlined(new Rect(sp.xMax - 74 * sc, sp.y, 74 * sc, sp.height - 8 * sc), "KM/H", NeonUI.Head(22, TextAnchor.LowerLeft), NeonUI.Cyan, 1.5f);
        float speed01 = Mathf.Clamp01(kmh / 260f);
        NeonUI.Fill(new Rect(sp.x + 60 * sc, sp.yMax + 4 * sc, sp.width - 60 * sc, 5 * sc), new Color(1f, 1f, 1f, 0.15f));
        NeonUI.Fill(new Rect(sp.x + 60 * sc, sp.yMax + 4 * sc, (sp.width - 60 * sc) * speed01, 5 * sc), Color.Lerp(NeonUI.Cyan, NeonUI.Pink, speed01));

        FleeingCar car = spawner != null ? spawner.CurrentCar : null;

        // Bottom-centre: ARREST bar (cyan -> pink as it fills).
        ArrestMeter meter = car != null ? car.GetComponent<ArrestMeter>() : null;
        float progress = meter != null ? meter.Progress : 0f;
        float w = 420f * sc, h = 30f * sc;
        Rect back = new Rect((Screen.width - w) / 2f, Screen.height - 80f * sc, w, h);
        if (progress > 0.6f) NeonUI.Glow(back, NeonUI.Pink);
        NeonUI.Fill(back, NeonUI.CardFill);
        NeonUI.Fill(new Rect(back.x + 3 * sc, back.y + 3 * sc, (w - 6 * sc) * progress, h - 6 * sc), Color.Lerp(NeonUI.Cyan, NeonUI.Pink, progress));
        NeonUI.Outlined(new Rect(back.x, back.y - 34 * sc, w, 30 * sc), "ARREST", NeonUI.Head(24), Color.white);

        // ARRESTED! message.
        float since = Time.time - arrestedAt;
        if (Time.time - targetReachedAt < 3f)
            NeonUI.Title(new Rect(0f, Screen.height * 0.24f, Screen.width, 150 * sc), "TARGET REACHED!", NeonUI.Yellow, NeonUI.Ease((Time.time - targetReachedAt) / 0.4f), 100f);
        else if (since < 2.5f)
            NeonUI.Title(new Rect(0f, Screen.height * 0.24f, Screen.width, 150 * sc), "ARRESTED!", NeonUI.Green, NeonUI.Ease(since / 0.4f), 110f);

        // Arrow around the police car pointing at the fleeing car.
        if (car != null && !car.IsArrested) DrawArrow(car.transform);
    }

    private void DrawArrow(Transform target)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || player == null) return;

        Vector3 to = target.position - player.position;
        to.y = 0f;
        float dist = to.magnitude;
        if (dist < hideArrowDistance) return;

        // Screen "up" = the camera's forward direction on the ground.
        Vector3 fwd = cam.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) { fwd = cam.transform.up; fwd.y = 0f; }
        float angle = Vector3.SignedAngle(fwd, to, Vector3.up); // + = to the right

        Vector3 sp = cam.WorldToScreenPoint(player.position);
        if (sp.z < 0f) return;
        Vector2 centre = new Vector2(sp.x, Screen.height - sp.y);
        float rad = angle * Mathf.Deg2Rad;
        Vector2 pos = centre + new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)) * arrowRadius;

        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        GUIUtility.RotateAroundPivot(angle, pos);
        GUI.color = arrowColor;
        GUI.DrawTexture(new Rect(pos.x - 20f, pos.y - 20f, 40f, 40f), arrowTex);
        GUI.matrix = oldMatrix;
        GUI.color = oldColor;

        NeonUI.Outlined(new Rect(pos.x - 50f, pos.y + 18f, 100f, 26f), $"{dist:0} M", NeonUI.Head(20), NeonUI.Pink);
    }

    private void DrawEndScreen()
    {
        // Same look as the Race / Knockout results: gradient backdrop, big title, neon card, buttons.
        float t = Time.unscaledTime - endedAt, sc = NeonUI.Scale, W = Screen.width, H = Screen.height;
        NeonUI.Backdrop(NeonUI.Appear(t, 0f, 0.4f));
        bool won = finalCaught >= targetCars;
        NeonUI.Title(new Rect(0, H * 0.12f, W, 130 * sc), won ? "MISSION COMPLETE!" : "MISSION FAILED", won ? NeonUI.Green : NeonUI.Red, NeonUI.Appear(t, 0.05f, 0.45f), 96f);
        NeonUI.Outlined(new Rect(0, H * 0.12f + 124 * sc, W, 34 * sc), "YOU ARE THE POLICE  -  RESULTS", NeonUI.Head(24),
            NeonUI.WithA(NeonUI.Muted, NeonUI.Appear(t, 0.2f)), 1.5f);

        // Results: wanted cars, extra cars, total, best.
        int wanted = Mathf.Min(finalCaught, targetCars), extra = Mathf.Max(0, finalCaught - targetCars);
        Rect card = new Rect((W - 520 * sc) / 2f, H * 0.34f, 520 * sc, 250 * sc);
        float a = NeonUI.Appear(t, 0.3f, 0.35f);
        if (newBest) NeonUI.Glow(card, NeonUI.Yellow, a);
        NeonUI.Card(card, won ? NeonUI.Green : NeonUI.Pink, a);
        string[] labels = { "WANTED CARS", "EXTRA CAUGHT" };
        string[] values = { $"{wanted} / {targetCars}", $"{extra}" };
        Color[] colors = { won ? NeonUI.Green : NeonUI.Yellow, NeonUI.Cyan };
        for (int i = 0; i < 2; i++)
        {
            float ai = NeonUI.Appear(t, 0.5f + i * 0.25f);
            Rect row = new Rect(card.x + 30 * sc, card.y + (26 + i * 50) * sc, card.width - 60 * sc, 44 * sc);
            NeonUI.Outlined(row, labels[i], NeonUI.Head(30, TextAnchor.MiddleLeft), NeonUI.WithA(Color.white, ai));
            NeonUI.Outlined(row, values[i], NeonUI.Head(34, TextAnchor.MiddleRight), NeonUI.WithA(colors[i], ai), 2f);
        }
        float at = NeonUI.Appear(t, 1.0f, 0.4f);
        NeonUI.Fill(new Rect(card.x + 30 * sc, card.y + 130 * sc, card.width - 60 * sc, 2 * sc), NeonUI.WithA(NeonUI.Muted, at));
        Rect tot = new Rect(card.x + 30 * sc, card.y + 140 * sc, card.width - 60 * sc, 56 * sc);
        NeonUI.Outlined(tot, "CARS CAUGHT", NeonUI.Head(36, TextAnchor.MiddleLeft), NeonUI.WithA(Color.white, at), 2f);
        NeonUI.Outlined(tot, $"{finalCaught}", NeonUI.Head(48, TextAnchor.MiddleRight), NeonUI.WithA(NeonUI.Yellow, at), 3f);
        float ab = NeonUI.Appear(t, 1.3f);
        NeonUI.Outlined(new Rect(card.x, card.y + 202 * sc, card.width, 36 * sc), newBest ? $"NEW RECORD!  BEST {PoliceScore.Best} CARS" : $"BEST  {PoliceScore.Best} CARS",
            NeonUI.Head(24), NeonUI.WithA(newBest ? NeonUI.Green : NeonUI.Muted, ab));

        float bw = 220 * sc, bh = 64 * sc, by = card.yMax + 40 * sc;
        if (NeonUI.Button(new Rect(W / 2f - bw - 15 * sc, by, bw, bh), "RESTART", true, NeonUI.Appear(t, 0.5f)))
            GameState.Retry();
        if (NeonUI.Button(new Rect(W / 2f + 15 * sc, by, bw, bh), "MAIN MENU", false, NeonUI.Appear(t, 0.6f)))
        {
            if (string.IsNullOrEmpty(mainMenuScene))
                Debug.LogWarning("PoliceModeManager: set 'Main Menu Scene' in the Inspector.", this);
            else
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(mainMenuScene);
            }
        }
    }

    /// <summary>A white triangle pointing up, drawn in code (no image asset needed).</summary>
    private static Texture2D MakeArrowTexture()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color clear = new Color(1f, 1f, 1f, 0f);
        for (int y = 0; y < size; y++)
        {
            // Texture row 0 is the bottom: wide at the bottom, point at the top.
            float halfWidth = (1f - y / (float)(size - 1)) * 28f;
            for (int x = 0; x < size; x++)
            {
                bool inside = y >= 6 && Mathf.Abs(x - size / 2f) <= halfWidth;
                tex.SetPixel(x, y, inside ? Color.white : clear);
            }
        }
        tex.Apply();
        return tex;
    }
}
