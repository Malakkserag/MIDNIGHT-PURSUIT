using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Finish screen (in the game's neon style, like the Knockout results). When the player crosses the
/// finish line: a big "FINISH! 2nd" message, then
/// the leaderboard (position, car, time). Rivals still racing show as "racing..." and get their
/// time the moment they finish. The player's best time is saved (per scene) and "NEW RECORD!"
/// appears when it is beaten. Buttons: RESTART (or R) and MAIN MENU.
/// RaceManager adds it automatically.
/// </summary>
public class RaceResults : MonoBehaviour
{
    [Tooltip("Seconds the big FINISH message shows before the leaderboard appears.")]
    [SerializeField] private float leaderboardDelay = 2f;

    /// <summary>True while the full-screen results are up (the race HUD and minimap hide then).</summary>
    public static bool Showing { get; private set; }
    private void OnDisable() => Showing = false;

    private RaceManager race;
    private float finishedAt = -1f;
    private int playerPlace;
    private float playerTime;
    private float previousBest;
    private bool newRecord;
    private GUIStyle title, row, rowBold, button, note;

    /// <summary>Saved best time for this race (0 = none yet). One per scene, so each route has its own record.</summary>
    public static float BestTime => PlayerPrefs.GetFloat(BestKey, 0f);
    private static string BestKey => "MidnightPursuit.RaceBest." + SceneManager.GetActiveScene().name;

    private void Start()
    {
        Showing = false;
        race = RaceManager.Instance;
        if (race != null) race.PlayerFinished += OnPlayerFinished;
    }

    private void OnDestroy()
    {
        if (race != null) race.PlayerFinished -= OnPlayerFinished;
    }

    private void OnPlayerFinished()
    {
        finishedAt = Time.time;
        playerTime = race.RaceTime;
        playerPlace = race.GetPosition(race.PlayerCar);

        // Save the best (lowest) time.
        previousBest = BestTime;
        newRecord = previousBest <= 0f || playerTime < previousBest;
        if (newRecord)
        {
            PlayerPrefs.SetFloat(BestKey, playerTime);
            PlayerPrefs.Save();
        }
    }

    private void Update()
    {
        if (finishedAt < 0f || GameState.Current == GameState.State.Paused) return;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) GameState.Retry();
#else
        if (Input.GetKeyDown(KeyCode.R)) GameState.Retry();
#endif
    }

    private void OnGUI()
    {
        if (race == null || finishedAt < 0f) return;
        if (GameState.Current == GameState.State.Paused) return; // the pause menu has the screen
        GUI.depth = -5; // on top of the race HUD and minimap
        if (title == null) CreateStyles();
        float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);

        Showing = Time.time - finishedAt >= leaderboardDelay;
        if (Time.time - finishedAt < leaderboardDelay) DrawFinishBanner(s);
        else DrawLeaderboard(s);
    }

    // ---------- "FINISH! 2nd" (neon style) ----------
    private void DrawFinishBanner(float s)
    {
        float since = Time.time - finishedAt;
        NeonUI.Title(new Rect(0f, Screen.height * 0.24f, Screen.width, 170 * s), "FINISH!", NeonUI.Yellow, NeonUI.Ease(since / 0.4f), 140f);
        float a = NeonUI.Appear(since, 0.35f, 0.35f);
        Color placeColour = playerPlace == 1 ? NeonUI.Green : NeonUI.Cyan;
        NeonUI.Outlined(new Rect(0f, Screen.height * 0.24f + 170 * s, Screen.width, 80 * s), $"{playerPlace}{Ordinal(playerPlace)} PLACE",
            NeonUI.Head(64), NeonUI.WithA(placeColour, a), 3f);
    }

    // ---------- Results screen (same look as the Knockout results) ----------
    // Full-screen gradient, a podium for the top three (gold / silver / bronze cards of different
    // heights), bars for the other places, the player's entry glowing cyan, everything sliding in.
    private void DrawLeaderboard(float s)
    {
        float t = Time.time - finishedAt - leaderboardDelay;   // seconds since the results appeared
        float W = Screen.width, H = Screen.height, cx = W / 2f;
        NeonUI.Backdrop(NeonUI.Appear(t, 0f, 0.4f));

        // Title: the player's result.
        string titleText = playerPlace == 1 ? "YOU WIN!" : $"{playerPlace}{Ordinal(playerPlace)} PLACE";
        Color titleCol = playerPlace == 1 ? NeonUI.Green : NeonUI.Cyan;
        NeonUI.Title(new Rect(0, H * 0.04f, W, 120 * s), titleText, titleCol, NeonUI.Appear(t, 0.05f, 0.45f), 96f);
        NeonUI.Outlined(new Rect(0, H * 0.04f + 112 * s, W, 34 * s), "RACE  -  RESULTS", NeonUI.Head(24),
            NeonUI.WithA(NeonUI.Muted, NeonUI.Appear(t, 0.2f)), 1.5f);

        // Order: finished cars by finishing place, then the ones still racing.
        var ordered = new System.Collections.Generic.List<SimpleCarController>(race.Racers);
        ordered.RemoveAll(c => c == null);
        ordered.Sort((a, b) => race.GetPosition(a).CompareTo(race.GetPosition(b)));

        // Podium: 2nd (left), 1st (middle, tallest), 3rd (right).
        float cardW = Mathf.Min(260 * s, W * 0.24f), gap = 22 * s, baseY = H * 0.6f;
        int[] slot = { 1, 0, 2 };
        float[] heights = { 300 * s, 250 * s, 220 * s };   // by place: 1st, 2nd, 3rd
        Color[] medal = { NeonUI.Gold, new Color(0.78f, 0.82f, 0.9f), new Color(0.86f, 0.5f, 0.28f) };
        for (int k = 0; k < 3; k++)
        {
            int place = slot[k];
            if (place >= ordered.Count) continue;
            float a = NeonUI.Appear(t, 0.35f + place * 0.18f, 0.35f);
            if (a <= 0f) continue;
            float h = heights[place];
            Rect card = new Rect(cx + (k - 1) * (cardW + gap) - cardW / 2f, baseY - h + (1f - a) * 60 * s, cardW, h);
            DrawPodiumCard(card, ordered[place], place, medal[place], a, s);
        }

        // Places 4+ as bars.
        float barW = cardW * 3 + gap * 2, barH = 46 * s, by = baseY + 18 * s;
        for (int i = 3; i < ordered.Count; i++)
        {
            float a = NeonUI.Appear(t, 0.9f + (i - 3) * 0.12f, 0.3f);
            if (a <= 0f) continue;
            Rect r = new Rect(cx - barW / 2f + (1f - a) * 80 * s, by + (i - 3) * (barH + 8 * s), barW, barH);
            DrawBar(r, ordered[i], i, a, s);
        }
        float after = by + Mathf.Max(0, ordered.Count - 3) * (barH + 8 * s);

        // Your time and the record.
        float ra = NeonUI.Appear(t, 1.2f, 0.3f);
        string best = newRecord ? $"NEW RECORD!   {RaceHUDView.FormatTime(playerTime)}"
                                : $"YOUR TIME  {RaceHUDView.FormatTime(playerTime)}     BEST  {RaceHUDView.FormatTime(previousBest)}";
        float pulse = newRecord ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
        NeonUI.Outlined(new Rect(0, after + 6 * s, W, 40 * s), best, NeonUI.Head(30), NeonUI.WithA(NeonUI.Gold, ra * pulse), 2f);

        // Buttons.
        float bw = 260 * s, bh = 58 * s, byb = Mathf.Min(after + 60 * s, H - bh - 30 * s);
        if (NeonUI.Button(new Rect(cx - bw - 12 * s, byb, bw, bh), "RACE AGAIN", true, NeonUI.Appear(t, 1.35f))) GameState.Retry();
        if (NeonUI.Button(new Rect(cx + 12 * s, byb, bw, bh), "MAIN MENU", false, NeonUI.Appear(t, 1.45f))) GameState.GoToMenu();
        NeonUI.Outlined(new Rect(0, byb + bh + 6 * s, W, 26 * s), "PRESS R TO RACE AGAIN", NeonUI.Head(18),
            NeonUI.WithA(NeonUI.Muted, NeonUI.Appear(t, 1.5f) * 0.7f), 1f);
    }

    private void DrawPodiumCard(Rect r, SimpleCarController car, int place, Color medal, float a, float s)
    {
        bool isPlayer = car == race.PlayerCar;
        if (isPlayer) NeonUI.Glow(r, NeonUI.Cyan, a);
        NeonUI.Card(r, medal, a, isPlayer ? NeonUI.Cyan : NeonUI.Pink);
        NeonUI.Outlined(new Rect(r.x, r.y + 14 * s, r.width, 90 * s), $"{place + 1}{Ordinal(place + 1)}", NeonUI.Head(place == 0 ? 84 : 66),
            NeonUI.WithA(medal, a), 3f);
        NeonUI.Outlined(new Rect(r.x, r.y + 120 * s, r.width, 44 * s), isPlayer ? "YOU" : race.DisplayName(car), NeonUI.Head(30),
            NeonUI.WithA(isPlayer ? NeonUI.Cyan : Color.white, a), 2f);
        float time = FinishTime(car);
        NeonUI.Outlined(new Rect(r.x, r.y + 166 * s, r.width, 30 * s), time >= 0f ? RaceHUDView.FormatTime(time) : "RACING...", NeonUI.Head(22),
            NeonUI.WithA(time >= 0f ? NeonUI.Green : NeonUI.Muted, a), 1.5f);
    }

    private void DrawBar(Rect r, SimpleCarController car, int index, float a, float s)
    {
        bool isPlayer = car == race.PlayerCar;
        if (isPlayer) NeonUI.Glow(r, NeonUI.Cyan, a);
        NeonUI.Fill(r, NeonUI.WithA(NeonUI.CardFill, a));
        NeonUI.Fill(new Rect(r.x, r.y, 8 * s, r.height), NeonUI.WithA(isPlayer ? NeonUI.Cyan : NeonUI.Pink, a));
        NeonUI.Outlined(new Rect(r.x + 24 * s, r.y, 70 * s, r.height), $"{index + 1}{Ordinal(index + 1)}", NeonUI.Head(22, TextAnchor.MiddleLeft),
            NeonUI.WithA(NeonUI.Muted, a), 1f);
        NeonUI.Outlined(new Rect(r.x + 100 * s, r.y, r.width * 0.5f, r.height), isPlayer ? "YOU" : race.DisplayName(car),
            NeonUI.Head(28, TextAnchor.MiddleLeft), NeonUI.WithA(isPlayer ? NeonUI.Cyan : Color.white, a), 1.5f);
        float time = FinishTime(car);
        NeonUI.Outlined(new Rect(r.x, r.y, r.width - 24 * s, r.height), time >= 0f ? RaceHUDView.FormatTime(time) : "RACING...",
            NeonUI.Head(22, TextAnchor.MiddleRight), NeonUI.WithA(time >= 0f ? NeonUI.Green : NeonUI.Muted, a), 1f);
    }

    private float FinishTime(SimpleCarController car)
    {
        foreach (var f in race.FinishTimes)
            if (f.Key == car) return f.Value;
        return -1f;
    }

    private static string Ordinal(int n)
    {
        if (n % 100 >= 11 && n % 100 <= 13) return "th";
        switch (n % 10) { case 1: return "st"; case 2: return "nd"; case 3: return "rd"; default: return "th"; }
    }

    // ---------- Styles ----------
    private void CreateStyles()
    {
        Font font = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 64);
        title = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        row = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleLeft };
        rowBold = new GUIStyle(row);
        note = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter };
        note.normal.textColor = Color.white; note.hover.textColor = note.normal.textColor;

        Texture2D normal = Solid(new Color(0.1f, 0.55f, 0.7f, 0.95f));
        Texture2D hover = Solid(new Color(0.2f, 0.8f, 1f, 1f));
        button = new GUIStyle(GUI.skin.button) { font = font, alignment = TextAnchor.MiddleCenter };
        button.normal.background = normal;
        button.hover.background = hover;
        button.active.background = hover;
        button.normal.textColor = button.hover.textColor = button.active.textColor = Color.white; button.hover.textColor = button.normal.textColor;
    }

    private static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private static void Shadowed(Rect r, string text, GUIStyle style, Color color, float offset)
    {
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f); style.hover.textColor = style.normal.textColor;
        GUI.Label(new Rect(r.x + offset, r.y + offset, r.width, r.height), text, style);
        style.normal.textColor = color; style.hover.textColor = style.normal.textColor;
        GUI.Label(r, text, style);
    }
}
