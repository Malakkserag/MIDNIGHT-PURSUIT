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
    [SerializeField] private float roundSeconds = 180f;
    [Tooltip("Found automatically if left empty.")]
    [SerializeField] private FleeingCarSpawner spawner;
    [Tooltip("Scene loaded by the Main Menu button. Empty = logs a warning (filled in when the mode is merged).")]
    [SerializeField] private string mainMenuScene = "";
    [Tooltip("Seconds added to the round by the cyan TIME pickup.")]
    [SerializeField] private float timePickupSeconds = 5f;

    [Header("Shared systems to add (RaceHUD used to add these)")]
    [SerializeField] private bool addAudio = true;
    [SerializeField] private bool addMinimap = true;
    [SerializeField] private bool addTraffic = false;

    [Header("Arrow to the fleeing car")]
    [Tooltip("Distance in pixels from the police car on screen.")]
    [SerializeField] private float arrowRadius = 90f;
    [Tooltip("Hide the arrow when the fleeing car is closer than this (m).")]
    [SerializeField] private float hideArrowDistance = 15f;
    [SerializeField] private Color arrowColor = new Color(1f, 0.25f, 0.2f);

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

    private GUIStyle textStyle, bigStyle, titleStyle;

    private void Awake()
    {
        // No menu in this mode: go straight into the round.
        GameState.OnSceneStart();
        GameState.StartGame();
        TimeLeft = roundSeconds;

        if (addAudio && FindAnyObjectByType<AudioManager>() == null) gameObject.AddComponent<AudioManager>();
        if (addMinimap && FindAnyObjectByType<Minimap>() == null) gameObject.AddComponent<Minimap>();
        if (addTraffic && FindAnyObjectByType<TrafficManager>() == null) gameObject.AddComponent<TrafficManager>();

        arrowTex = MakeArrowTexture();
    }

    private void Start()
    {
        // Safety net: the chase mode's menu/HUD must not run in this scene. Start runs after every
        // Awake, so if one of them still put the game back in the menu, switch them off and start again.
        // (MainMenu can be added at runtime by shared code, so this is expected and needs no scene change.)
        foreach (MainMenu m in FindObjectsByType<MainMenu>(FindObjectsSortMode.None)) m.enabled = false;
        foreach (RaceHUD r in FindObjectsByType<RaceHUD>(FindObjectsSortMode.None))
        {
            if (r.enabled) Debug.LogWarning($"PoliceModeManager: RaceHUD on '{r.name}' was enabled. Untick it in the scene.", r);
            r.enabled = false;
        }
        foreach (PoliceSpawner p in FindObjectsByType<PoliceSpawner>(FindObjectsSortMode.None)) p.enabled = false;

        if (!RoundOver) GameState.StartGame();
    }

    private void OnEnable() => ArrestMeter.AnyArrested += OnArrested;
    private void OnDisable() => ArrestMeter.AnyArrested -= OnArrested;

    private void OnArrested(FleeingCar car) => arrestedAt = Time.time;

    private void Update()
    {
        if (player == null)
        {
            PoliceSiren siren = FindAnyObjectByType<PoliceSiren>();
            if (siren != null) { player = siren.transform; playerCar = siren.GetComponent<SimpleCarController>(); }
        }
        if (spawner == null) spawner = FindAnyObjectByType<FleeingCarSpawner>();

        if (RoundOver || !GameState.IsPlaying) return;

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

    private void EndRound()
    {
        RoundOver = true;
        TimeLeft = 0f;
        finalCaught = CarsCaught;
        newBest = PoliceScore.Submit(finalCaught);
        GameState.SetBusted(); // freezes every car (they all check GameState.IsPlaying)
    }

    // ---------- HUD ----------

    private void OnGUI()
    {
        MakeStyles();
        if (RoundOver) { DrawEndScreen(); return; }

        // Top-left: time, cars caught, speed.
        int secs = Mathf.CeilToInt(TimeLeft);
        GUI.Box(new Rect(10f, 10f, 220f, 96f), GUIContent.none);
        textStyle.normal.textColor = TimeLeft <= 10f ? Color.red : Color.white;
        GUI.Label(new Rect(20f, 14f, 200f, 30f), $"TIME  {secs / 60}:{secs % 60:00}", textStyle);
        textStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(20f, 42f, 200f, 30f), $"CAUGHT  {CarsCaught}", textStyle);
        float kmh = playerCar != null ? Mathf.Abs(playerCar.ForwardSpeed) * 3.6f : 0f;
        GUI.Label(new Rect(20f, 70f, 200f, 30f), $"{kmh:0} km/h", textStyle);

        FleeingCar car = spawner != null ? spawner.CurrentCar : null;

        // Bottom-centre: ARREST bar.
        ArrestMeter meter = car != null ? car.GetComponent<ArrestMeter>() : null;
        float progress = meter != null ? meter.Progress : 0f;
        const float w = 360f, h = 26f;
        Rect back = new Rect((Screen.width - w) / 2f, Screen.height - 60f, w, h);
        GUI.Box(back, GUIContent.none);
        Color old = GUI.color;
        GUI.color = Color.Lerp(new Color(0.2f, 0.6f, 1f), Color.cyan, progress);
        GUI.DrawTexture(new Rect(back.x + 2f, back.y + 2f, (w - 4f) * progress, h - 4f), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(back.x + 10f, back.y - 1f, w, h + 4f), "ARREST", textStyle);

        // ARRESTED! message.
        if (Time.time - arrestedAt < 2.5f)
            GUI.Label(new Rect(0f, Screen.height * 0.28f, Screen.width, 80f), "ARRESTED!", bigStyle);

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

        GUI.Label(new Rect(pos.x - 40f, pos.y + 18f, 80f, 24f), $"{dist:0} m", textStyle);
    }

    private void DrawEndScreen()
    {
        const float w = 420f, h = 300f;
        Rect box = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
        GUI.Box(box, GUIContent.none);
        GUI.Box(box, GUIContent.none); // twice = darker

        GUI.Label(new Rect(box.x, box.y + 20f, w, 50f), "TIME'S UP!", titleStyle);
        GUIStyle centred = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(box.x, box.y + 85f, w, 30f), $"Cars caught: {finalCaught}", centred);
        GUI.Label(new Rect(box.x, box.y + 118f, w, 30f), $"Best: {PoliceScore.Best}", centred);
        if (newBest)
        {
            centred.normal.textColor = Color.yellow;
            GUI.Label(new Rect(box.x, box.y + 151f, w, 30f), "NEW RECORD!", centred);
        }

        if (GUI.Button(new Rect(box.x + 40f, box.y + h - 80f, 150f, 50f), "Restart"))
            GameState.Retry();

        if (GUI.Button(new Rect(box.x + w - 190f, box.y + h - 80f, 150f, 50f), "Main Menu"))
        {
            if (string.IsNullOrEmpty(mainMenuScene))
            {
                Debug.LogWarning("PoliceModeManager: set 'Main Menu Scene' in the Inspector.", this);
            }
            else
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(mainMenuScene);
            }
        }
    }

    private void MakeStyles()
    {
        if (textStyle != null) return;
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        textStyle.normal.textColor = Color.white;
        bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 56, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        bigStyle.normal.textColor = Color.cyan;
        titleStyle = new GUIStyle(bigStyle) { fontSize = 40 };
        titleStyle.normal.textColor = Color.white;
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
