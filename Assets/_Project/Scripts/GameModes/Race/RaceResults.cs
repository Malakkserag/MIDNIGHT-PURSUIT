using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Finish screen. When the player crosses the finish line: a big "FINISH! 2nd" message, then
/// the leaderboard (position, car, time). Rivals still racing show as "racing..." and get their
/// time the moment they finish. The player's best time is saved (per scene) and "NEW RECORD!"
/// appears when it is beaten. Buttons: RESTART (or R) and MAIN MENU.
/// RaceManager adds it automatically.
/// </summary>
public class RaceResults : MonoBehaviour
{
    [Tooltip("Seconds the big FINISH message shows before the leaderboard appears.")]
    [SerializeField] private float leaderboardDelay = 2f;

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
        if (title == null) CreateStyles();
        float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);

        if (Time.time - finishedAt < leaderboardDelay) DrawFinishBanner(s);
        else DrawLeaderboard(s);
    }

    // ---------- "FINISH! 2nd" ----------
    private void DrawFinishBanner(float s)
    {
        float t = Mathf.Clamp01((Time.time - finishedAt) / 0.3f);
        title.fontSize = Mathf.RoundToInt(130 * s * Mathf.Lerp(1.5f, 1f, t));
        Rect r = new Rect(0f, Screen.height * 0.22f, Screen.width, 170 * s);
        Shadowed(r, "FINISH!", title, new Color(1f, 0.82f, 0.05f), 5f * s);

        title.fontSize = Mathf.RoundToInt(64 * s);
        Color placeColour = playerPlace == 1 ? new Color(0.2f, 1f, 0.35f) : Color.white;
        Shadowed(new Rect(0f, r.yMax, Screen.width, 90 * s), $"{playerPlace}{Ordinal(playerPlace)} PLACE", title, placeColour, 3f * s);
    }

    // ---------- Leaderboard ----------
    private void DrawLeaderboard(float s)
    {
        int count = race.Racers.Count;
        float w = 640 * s, rowH = 46 * s;
        float h = 150 * s + rowH * count + 190 * s;
        Rect panel = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);

        // Dim the game behind, then the panel.
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = new Color(0.03f, 0.05f, 0.1f, 0.92f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = new Color(0.25f, 0.9f, 1f, 1f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 4 * s), Texture2D.whiteTexture); // neon top edge
        GUI.color = Color.white;

        title.fontSize = Mathf.RoundToInt(54 * s);
        row.fontSize = rowBold.fontSize = Mathf.RoundToInt(28 * s);
        note.fontSize = Mathf.RoundToInt(22 * s);
        button.fontSize = Mathf.RoundToInt(26 * s);

        float y = panel.y + 18 * s;
        Shadowed(new Rect(panel.x, y, panel.width, 64 * s), "RACE RESULTS", title, new Color(1f, 0.82f, 0.05f), 3f * s);
        y += 74 * s;

        // Column headers
        float colPos = panel.x + 40 * s, colCar = panel.x + 130 * s, colTime = panel.x + panel.width - 220 * s;
        GUI.color = new Color(1f, 1f, 1f, 0.6f);
        GUI.Label(new Rect(colPos, y, 90 * s, rowH), "POS", note);
        GUI.Label(new Rect(colCar, y, 300 * s, rowH), "CAR", note);
        GUI.Label(new Rect(colTime, y, 200 * s, rowH), "TIME", note);
        GUI.color = Color.white;
        y += 36 * s;

        // Finished cars in finishing order, then the ones still racing in race order.
        var ordered = new System.Collections.Generic.List<SimpleCarController>(race.Racers);
        ordered.RemoveAll(c => c == null);
        ordered.Sort((a, b) => race.GetPosition(a).CompareTo(race.GetPosition(b)));

        foreach (SimpleCarController car in ordered)
        {
            bool isPlayer = car == race.PlayerCar;
            int place = race.GetPosition(car);
            float time = FinishTime(car);
            if (isPlayer)
            {
                GUI.color = new Color(0.25f, 0.9f, 1f, 0.18f); // highlight your row
                GUI.DrawTexture(new Rect(panel.x + 16 * s, y - 2 * s, panel.width - 32 * s, rowH), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            GUIStyle st = isPlayer ? rowBold : row;
            st.normal.textColor = place == 1 ? new Color(1f, 0.82f, 0.05f) : Color.white;
            GUI.Label(new Rect(colPos, y, 90 * s, rowH), $"{place}{Ordinal(place)}", st);
            st.normal.textColor = isPlayer ? new Color(0.25f, 0.9f, 1f) : Color.white;
            GUI.Label(new Rect(colCar, y, 320 * s, rowH), race.DisplayName(car), st);
            st.normal.textColor = time >= 0f ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            GUI.Label(new Rect(colTime, y, 200 * s, rowH), time >= 0f ? RaceHUDView.FormatTime(time) : "racing...", st);
            y += rowH;
        }

        // Best time
        y += 14 * s;
        string best = newRecord
            ? $"NEW RECORD!  {RaceHUDView.FormatTime(playerTime)}"
            : $"Your time {RaceHUDView.FormatTime(playerTime)}   ·   Best {RaceHUDView.FormatTime(previousBest)}";
        note.fontSize = Mathf.RoundToInt(26 * s);
        Shadowed(new Rect(panel.x, y, panel.width, 40 * s), best, note,
                 newRecord ? new Color(0.2f, 1f, 0.35f) : Color.white, 2f * s);
        y += 60 * s;

        // Buttons
        float bw = 240 * s, bh = 62 * s, gap = 24 * s;
        float bx = panel.x + (panel.width - (bw * 2 + gap)) / 2f;
        if (GUI.Button(new Rect(bx, y, bw, bh), "RESTART", button)) GameState.Retry();
        if (GUI.Button(new Rect(bx + bw + gap, y, bw, bh), "MAIN MENU", button)) GameState.GoToMenu();
        note.fontSize = Mathf.RoundToInt(18 * s);
        GUI.color = new Color(1f, 1f, 1f, 0.5f);
        GUI.Label(new Rect(panel.x, y + bh + 6 * s, panel.width, 28 * s), "Press R to race again", note);
        GUI.color = Color.white;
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
        note.normal.textColor = Color.white;

        Texture2D normal = Solid(new Color(0.1f, 0.55f, 0.7f, 0.95f));
        Texture2D hover = Solid(new Color(0.2f, 0.8f, 1f, 1f));
        button = new GUIStyle(GUI.skin.button) { font = font, alignment = TextAnchor.MiddleCenter };
        button.normal.background = normal;
        button.hover.background = hover;
        button.active.background = hover;
        button.normal.textColor = button.hover.textColor = button.active.textColor = Color.white;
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
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(r.x + offset, r.y + offset, r.width, r.height), text, style);
        style.normal.textColor = color;
        GUI.Label(r, text, style);
    }
}
