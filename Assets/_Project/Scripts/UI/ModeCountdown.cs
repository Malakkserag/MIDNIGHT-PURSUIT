using UnityEngine;

/// <summary>
/// The Race's "3 - 2 - 1 - GO!" for every mode: big Impact numbers that punch in (red, red, yellow,
/// then a green GO!) with a low beep on each number and a high beep on GO.
///
/// Two ways to use it:
/// - As a component (Chase, Police): when a run starts it freezes the game (Time.timeScale = 0) for
///   the countdown, so the police, the fleeing cars and the timers all wait for GO. It runs on
///   unscaled time and pauses with the pause menu.
/// - The static Draw / Beep helpers, for a mode with its own countdown logic (Knockout).
/// </summary>
public class ModeCountdown : MonoBehaviour
{
    [SerializeField] private float step = 1f;

    /// <summary>True while a countdown is running (the game is frozen).</summary>
    public static bool Running { get; private set; }

    /// <summary>True during the countdown and while GO! is on screen (other messages wait for it).</summary>
    public static bool Showing => Running || Time.unscaledTime < lastGoUntil;
    private static float lastGoUntil = -1f;

    private float remaining = -1f;
    private float goUntil = -1f;
    private int lastBeep;
    private GameState.State lastState;
    private bool firstFrame = true;

    private void OnDisable()
    {
        if (Running) { Running = false; Time.timeScale = 1f; }
    }

    private void Update()
    {
        GameState.State now = GameState.Current;
        // A run starts: the scene loads straight into Playing (mode select / Retry), or PLAY in the start menu.
        bool started = now == GameState.State.Playing &&
                       (firstFrame || lastState == GameState.State.Menu || lastState == GameState.State.Busted);
        firstFrame = false;
        lastState = now;
        // (Police mode starts it itself with Begin(), once its round is set up.)
        if (started && !PoliceModeManager.Active && GameModes.Current != GameModes.Mode.Knockout && GameModes.Current != GameModes.Mode.Race)
            Begin();

        if (!Running) return;
        if (now == GameState.State.Paused) return;        // the pause menu froze it already
        if (now != GameState.State.Playing) { Running = false; return; }

        Time.timeScale = 0f;                              // hold everything until GO (also after Resume)
        remaining -= Time.unscaledDeltaTime;
        int number = Mathf.CeilToInt(remaining / step);
        if (number != lastBeep && number > 0) { Beep(false); lastBeep = number; }
        if (remaining <= 0f)
        {
            Running = false;
            Time.timeScale = 1f;
            goUntil = Time.unscaledTime + 1f;
            lastGoUntil = goUntil;
            Beep(true);
        }
    }

    /// <summary>Starts a 3-2-1-GO! now (freezes the game until GO).</summary>
    public void Begin()
    {
        remaining = 3f * step;
        lastBeep = 0;
        goUntil = -1f;
        Running = true;
        Time.timeScale = 0f;
    }

    private void OnGUI()
    {
        if (GameState.Current == GameState.State.Paused) return;
        GUI.depth = -6;
        if (Running)
        {
            int number = Mathf.Max(1, Mathf.CeilToInt(remaining / step));
            Draw(number.ToString(), 1f - Mathf.Repeat(remaining, step) / step,
                 number == 1 ? new Color(1f, 0.82f, 0.05f) : new Color(1f, 0.25f, 0.2f));
        }
        else if (Time.unscaledTime < goUntil)
        {
            Draw("GO!", 1f - (goUntil - Time.unscaledTime), new Color(0.2f, 1f, 0.35f));
        }
    }

    // ---------- shared look and sound (same as RaceManager) ----------

    private static GUIStyle style;
    private static AudioClip low, high;

    /// <summary>Draws a countdown word. pop = 0..1 inside the current number (it starts big and shrinks into place).</summary>
    public static void Draw(string text, float pop, Color color)
    {
        if (style == null)
        {
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 160);
            style = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        }
        float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
        float scale = Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(pop * 4f));
        style.fontSize = Mathf.RoundToInt(180 * s * scale);
        Rect r = new Rect(0f, Screen.height * 0.25f, Screen.width, 260f * s);
        float o = 5f * s;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.8f); style.hover.textColor = style.normal.textColor;
        GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, style);
        style.normal.textColor = color; style.hover.textColor = style.normal.textColor;
        GUI.Label(r, text, style);
    }

    /// <summary>Low beep for 3, 2, 1; high beep for GO.</summary>
    public static void Beep(bool go)
    {
        if (low == null) { low = MakeBeep("BeepLow", 660f, 0.18f); high = MakeBeep("BeepHigh", 1320f, 0.5f); }
        AudioManager.PlayUI(go ? high : low, 0.5f);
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
