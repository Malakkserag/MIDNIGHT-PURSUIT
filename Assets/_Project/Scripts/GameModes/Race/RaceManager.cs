using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs the RACE mode in a scene (use it INSTEAD of the chase HUD object):
///   start menu → cars lined up on the grid → 3 - 2 - 1 - GO! → racing → finished.
/// Nobody can drive before GO. It reuses the shared start/pause menu, sounds, minimap and
/// (optionally) civilian traffic, but no police.
///
/// Other race scripts read State / RaceTime / FinishTimes and listen to the events.
/// </summary>
public class RaceManager : MonoBehaviour
{
    public enum RaceState { WaitingToStart, Countdown, Racing, Finished }

    [Header("Scene objects")]
    [SerializeField] private RaceRoute route;
    [SerializeField] private RaceStartGrid startGrid;
    [Tooltip("The player's car. Leave empty to find it automatically.")]
    [SerializeField] private SimpleCarController playerCar;

    [Header("Rules")]
    [Tooltip("Seconds per countdown number (3, 2, 1).")]
    [SerializeField] private float countdownStep = 1f;
    [Tooltip("Civilian traffic driving around the city during the race.")]
    [SerializeField] private bool withTraffic = false;

    /// <summary>The one RaceManager in the scene (handy for other race scripts).</summary>
    public static RaceManager Instance { get; private set; }

    public RaceState State { get; private set; } = RaceState.WaitingToStart;
    /// <summary>Cars may drive: after GO (also after the player finished, so the rivals can finish too).</summary>
    public bool IsRacing => (State == RaceState.Racing || State == RaceState.Finished) && GameState.IsPlaying;
    public RaceRoute Route => route;
    public RaceStartGrid StartGrid => startGrid;
    public SimpleCarController PlayerCar => playerCar;

    /// <summary>Seconds since GO (stops when the player finishes).</summary>
    public float RaceTime => State == RaceState.Finished ? playerFinishTime : clock;

    /// <summary>Seconds since GO, still running after the player finishes (for the rivals' times).</summary>
    public float Clock => clock;

    private float clock;
    private float playerFinishTime;

    /// <summary>Finish time of every car that has crossed the finish line, in finishing order.</summary>
    public IReadOnlyList<KeyValuePair<SimpleCarController, float>> FinishTimes => finishTimes;

    /// <summary>Every car in the race (player first), with the name shown on the leaderboard.</summary>
    public IReadOnlyList<SimpleCarController> Racers => racers;

    public string DisplayName(SimpleCarController car) =>
        car != null && names.TryGetValue(car, out string n) ? n : "?";

    /// <summary>Adds a car to the race (AI rivals call this themselves).</summary>
    public void RegisterRacer(SimpleCarController car, string displayName)
    {
        if (car == null || racers.Contains(car)) return;
        racers.Add(car);
        names[car] = displayName;
    }

    /// <summary>Race position of a car: 1 = leading. Finished cars keep their finishing place.</summary>
    public int GetPosition(SimpleCarController car)
    {
        int finishedIndex = finishTimes.FindIndex(f => f.Key == car);
        if (finishedIndex >= 0) return finishedIndex + 1;

        int position = finishTimes.Count + 1;
        float mine = route != null ? route.RaceProgress(car) : 0f;
        foreach (SimpleCarController other in racers)
        {
            if (other == car || other == null || route == null || route.HasFinished(other)) continue;
            if (route.RaceProgress(other) > mine) position++;
        }
        return position;
    }

    private readonly List<SimpleCarController> racers = new List<SimpleCarController>();
    private readonly Dictionary<SimpleCarController, string> names = new Dictionary<SimpleCarController, string>();

    public event Action CountdownStarted;
    public event Action RaceStarted;
    /// <summary>A car crossed the finish line: car, its time, its finishing position (1 = winner).</summary>
    public event Action<SimpleCarController, float, int> CarFinished;
    /// <summary>The player crossed the finish line.</summary>
    public event Action PlayerFinished;

    private readonly List<KeyValuePair<SimpleCarController, float>> finishTimes = new List<KeyValuePair<SimpleCarController, float>>();
    private float countdownTimer;
    private int lastBeep;
    private AudioSource beepSource;
    private AudioClip beepLow, beepHigh;
    private GUIStyle countStyle;

    private void Awake()
    {
        Instance = this;
        GameState.OnSceneStart();

        if (route == null) route = FindAnyObjectByType<RaceRoute>();
        if (startGrid == null) startGrid = FindAnyObjectByType<RaceStartGrid>();
        if (playerCar == null) playerCar = FindPlayer();
        if (route == null) Debug.LogError("RaceManager: no RaceRoute in the scene.", this);
        if (startGrid == null) Debug.LogError("RaceManager: no RaceStartGrid in the scene.", this);
        if (playerCar == null) Debug.LogError("RaceManager: no player car in the scene.", this);
        if (FindAnyObjectByType<RaceHUD>() != null || FindAnyObjectByType<PoliceChaseAI>() != null)
            Debug.LogWarning("RaceManager: the chase HUD or a police car is still active in this scene. " +
                             "Untick the 'HUD' and 'PoliceCar' objects for the race.", this);

        // Reuse the shared systems (added as components, their code is not changed).
        if (GetComponent<AudioManager>() == null) gameObject.AddComponent<AudioManager>();
        if (GetComponent<MainMenu>() == null) gameObject.AddComponent<MainMenu>();   // start + pause menus
        // The game's shared look (same as the chase): our Blender cars, the neon city with wet roads,
        // brightness + post-processing, glossy reflections, driving effects and speed lines.
        if (GetComponent<SceneBrightness>() == null) gameObject.AddComponent<SceneBrightness>();
        if (GetComponent<CarSkins>() == null) gameObject.AddComponent<CarSkins>();
        if (GetComponent<CarShine>() == null) gameObject.AddComponent<CarShine>();
        if (GetComponent<CityAtmosphere>() == null) gameObject.AddComponent<CityAtmosphere>();
        if (GetComponent<CarEffects>() == null) gameObject.AddComponent<CarEffects>();
        if (GetComponent<CameraShake>() == null) gameObject.AddComponent<CameraShake>();
        if (GetComponent<SpeedLines>() == null) gameObject.AddComponent<SpeedLines>();
        // The game's neon OpenGL minimap, which also draws the race route (replaces RaceMinimap).
        if (GetComponent<GLMinimap>() == null) gameObject.AddComponent<GLMinimap>();
        if (GetComponent<RaceHUDView>() == null) gameObject.AddComponent<RaceHUDView>();         // position, time, speed
        if (GetComponent<RaceResults>() == null) gameObject.AddComponent<RaceResults>();         // finish screen
        if (GetComponent<RaceDebugOverlay>() == null) gameObject.AddComponent<RaceDebugOverlay>(); // F1 testing list
        if (withTraffic &&GetComponent<TrafficManager>() == null) gameObject.AddComponent<TrafficManager>();

        RegisterRacer(playerCar, "YOU");
        if (startGrid != null && playerCar != null) startGrid.PlaceCar(playerCar, 0);
        if (route != null) route.CarFinished += OnCarFinished;

        beepSource = gameObject.AddComponent<AudioSource>();
        beepSource.spatialBlend = 0f;
        beepLow = MakeBeep("BeepLow", 660f, 0.18f);
        beepHigh = MakeBeep("BeepHigh", 1320f, 0.5f);
    }

    private void OnDestroy()
    {
        if (route != null) route.CarFinished -= OnCarFinished;
        if (Instance == this) Instance = null;
    }

    private static SimpleCarController FindPlayer()
    {
        foreach (SimpleCarController car in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
            if (car.PlayerControlled && car.GetComponent<PoliceChaseAI>() == null && car.GetComponent<RaceRival>() == null)
                return car;
        return null;
    }

    private void Update()
    {
        switch (State)
        {
            case RaceState.WaitingToStart:
                // The shared menu's PLAY (or Restart) switches the game to Playing: start the countdown.
                if (GameState.IsPlaying) StartCountdown();
                break;

            case RaceState.Countdown:
                HoldCar(playerCar);
                countdownTimer -= Time.deltaTime; // pauses with the pause menu (timeScale 0)
                int number = Mathf.CeilToInt(countdownTimer / countdownStep);
                if (number != lastBeep && number > 0) { Beep(beepLow); lastBeep = number; }
                if (countdownTimer <= 0f) Go();
                break;

            case RaceState.Racing:
            case RaceState.Finished: // rivals are still racing after the player finishes
                if (GameState.IsPlaying) clock += Time.deltaTime;
                break;
        }
    }

    private void StartCountdown()
    {
        State = RaceState.Countdown;
        countdownTimer = 3f * countdownStep;
        lastBeep = 0;
        if (startGrid != null) startGrid.PlaceCar(playerCar, 0);
        // Take the keyboard away from the player car until GO.
        if (playerCar != null) playerCar.PlayerControlled = false;
        CountdownStarted?.Invoke();
    }

    private void Go()
    {
        State = RaceState.Racing;
        clock = 0f;
        if (playerCar != null) playerCar.PlayerControlled = true;
        goShownUntil = Time.time + 1f;
        Beep(beepHigh);
        RaceStarted?.Invoke();
    }

    private static void HoldCar(SimpleCarController car)
    {
        if (car != null) car.SetInput(0f, 0f, true);
    }

    private void OnCarFinished(SimpleCarController car)
    {
        float time = clock;
        finishTimes.Add(new KeyValuePair<SimpleCarController, float>(car, time));
        CarFinished?.Invoke(car, time, finishTimes.Count);

        if (car == playerCar)
        {
            playerFinishTime = time;
            State = RaceState.Finished;
            // Let the car roll to a stop: no more keyboard control.
            playerCar.PlayerControlled = false;
            playerCar.SetInput(0f, 0f, true);
            PlayerFinished?.Invoke();
        }
    }

    // ---------- Countdown display ----------
    private float goShownUntil;

    private void OnGUI()
    {
        string text = null;
        float pop = 0f; // 0..1 within the current number, for a "punch" animation
        Color color = Color.white;

        if (State == RaceState.Countdown && GameState.Current != GameState.State.Paused)
        {
            int number = Mathf.Max(1, Mathf.CeilToInt(countdownTimer / countdownStep));
            text = number.ToString();
            pop = 1f - Mathf.Repeat(countdownTimer, countdownStep) / countdownStep;
            color = number == 1 ? new Color(1f, 0.82f, 0.05f) : new Color(1f, 0.25f, 0.2f);
        }
        else if (State == RaceState.Racing && Time.time < goShownUntil)
        {
            text = "GO!";
            pop = 1f - (goShownUntil - Time.time);
            color = new Color(0.2f, 1f, 0.35f);
        }
        if (text == null) return;

        if (countStyle == null)
        {
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 160);
            countStyle = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        }
        float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
        // Starts big and shrinks quickly into place.
        float scale = Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(pop * 4f));
        countStyle.fontSize = Mathf.RoundToInt(180 * s * scale);
        Rect r = new Rect(0f, Screen.height * 0.25f, Screen.width, 260f * s);

        countStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f); countStyle.hover.textColor = countStyle.normal.textColor;
        float o = 5f * s;
        GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, countStyle);
        countStyle.normal.textColor = color; countStyle.hover.textColor = countStyle.normal.textColor;
        GUI.Label(r, text, countStyle);
    }

    // ---------- Beeps (generated in code, like the rest of the game's sounds) ----------
    private void Beep(AudioClip clip)
    {
        if (beepSource != null && clip != null) beepSource.PlayOneShot(clip, 0.5f);
    }

    private static AudioClip MakeBeep(string clipName, float frequency, float seconds)
    {
        const int rate = 44100;
        int samples = Mathf.RoundToInt(rate * seconds);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / rate;
            float envelope = Mathf.Min(1f, t * 200f) * Mathf.Clamp01((seconds - t) * 20f); // no clicks
            data[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.6f * envelope;
        }
        AudioClip clip = AudioClip.Create(clipName, samples, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
