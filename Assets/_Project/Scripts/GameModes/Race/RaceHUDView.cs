using UnityEngine;

/// <summary>
/// The race HUD (used instead of the chase HUD):
///   top-left:   race position "2nd / 5" (pops when it changes) and "LAP 1/3" on circuits
///   top-centre: race time (the arrow to the next checkpoint sits under it)
///   bottom-right: speed in km/h
/// Called RaceHUDView because the shared chase HUD is already called RaceHUD.
/// RaceManager adds it automatically.
/// </summary>
public class RaceHUDView : MonoBehaviour
{
    [SerializeField] private Color positionColour = new Color(1f, 0.82f, 0.05f);   // yellow
    [SerializeField] private Color timeColour = new Color(0.25f, 0.9f, 1f);        // neon cyan

    private RaceManager race;
    private GUIStyle big, small, medium;
    private int lastPosition;
    private float positionPopTime = -10f;

    private void Start() => race = RaceManager.Instance;

    private void Update()
    {
        if (race == null || race.PlayerCar == null) return;
        int position = race.GetPosition(race.PlayerCar);
        if (position != lastPosition)
        {
            if (lastPosition != 0 && race.State == RaceManager.RaceState.Racing) positionPopTime = Time.time;
            lastPosition = position;
        }
    }

    private void OnGUI()
    {
        if (race == null || race.PlayerCar == null) return;
        if (GameState.Current == GameState.State.Menu) return;
        if (RaceResults.Showing) return; // the results screen has the screen to itself
        if (big == null) CreateStyles();

        float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
        DrawPosition(s);
        DrawTime(s);
        DrawSpeed(s);
    }

    // ---------- Position (top-left) ----------
    private void DrawPosition(float s)
    {
        int position = Mathf.Max(1, lastPosition);
        int total = Mathf.Max(1, race.Racers.Count);

        // "Pop": a bit bigger for a moment when the position changes.
        float pop = Mathf.Clamp01(1f - (Time.time - positionPopTime) / 0.4f);
        big.fontSize = Mathf.RoundToInt(78 * s * (1f + 0.35f * pop));
        small.fontSize = Mathf.RoundToInt(30 * s);

        float x = 28 * s, y = 14 * s;
        NeonUI.Card(new Rect(x - 10 * s, y, 200 * s, (race.Route != null && race.Route.Laps > 1 ? 138 : 104) * s), NeonUI.Yellow, 1f, NeonUI.Pink);
        string number = position.ToString();
        Vector2 numberSize = big.CalcSize(new GUIContent(number));
        Outlined(new Rect(x, y, numberSize.x + 10, 90 * s), number, big, positionColour, 3f * s);

        // Suffix (st/nd/rd/th) and "/ 5" next to the number.
        Rect suffix = new Rect(x + numberSize.x + 2 * s, y + 14 * s, 200 * s, 40 * s);
        Outlined(suffix, Ordinal(position), small, positionColour, 2f * s);
        Rect outOf = new Rect(suffix.x, suffix.y + 34 * s, 200 * s, 40 * s);
        Outlined(outOf, $"/ {total}", small, Color.white, 2f * s);

        if (race.Route != null && race.Route.Laps > 1)
        {
            Rect lap = new Rect(x, y + 90 * s, 300 * s, 40 * s);
            Outlined(lap, $"LAP {race.Route.CurrentLap(race.PlayerCar)}/{race.Route.Laps}", small, Color.white, 2f * s);
        }
    }

    private static string Ordinal(int n)
    {
        if (n % 100 >= 11 && n % 100 <= 13) return "th";
        switch (n % 10) { case 1: return "st"; case 2: return "nd"; case 3: return "rd"; default: return "th"; }
    }

    // ---------- Race time (top-centre) ----------
    private void DrawTime(float s)
    {
        medium.fontSize = Mathf.RoundToInt(22 * s);
        big.fontSize = Mathf.RoundToInt(56 * s);
        float w = 600 * s, cx = Screen.width / 2f;
        Rect caption = new Rect(cx - w / 2, 10 * s, w, 28 * s);
        Rect value = new Rect(cx - w / 2, caption.yMax - 6 * s, w, 64 * s);
        TextAnchor keep = big.alignment;
        big.alignment = TextAnchor.MiddleCenter;
        Outlined(caption, "RACE TIME", medium, positionColour, 2f * s);
        Outlined(value, FormatTime(race.RaceTime), big, timeColour, 3f * s);
        big.alignment = keep;
    }

    /// <summary>0:42.37</summary>
    public static string FormatTime(float seconds)
    {
        int minutes = (int)(seconds / 60f);
        return $"{minutes}:{seconds % 60f:00.00}";
    }

    // ---------- Speed (bottom-right), same neon speedometer as the chase ----------
    private void DrawSpeed(float s)
    {
        float kmh = Mathf.Abs(race.PlayerCar.ForwardSpeed) * 3.6f;
        float us = NeonUI.Scale;
        Rect sp = new Rect(Screen.width - 330 * us, Screen.height - 110 * us, 300 * us, 80 * us);
        NeonUI.Outlined(new Rect(sp.x, sp.y, sp.width - 80 * us, sp.height), $"{kmh:0}", NeonUI.Head(72, TextAnchor.LowerRight), Color.white, 3f);
        NeonUI.Outlined(new Rect(sp.xMax - 74 * us, sp.y, 74 * us, sp.height - 8 * us), "KM/H", NeonUI.Head(22, TextAnchor.LowerLeft), NeonUI.Cyan, 1.5f);
        float speed01 = Mathf.Clamp01(kmh / 260f);
        NeonUI.Fill(new Rect(sp.x + 60 * us, sp.yMax + 4 * us, sp.width - 60 * us, 5 * us), new Color(1f, 1f, 1f, 0.15f));
        NeonUI.Fill(new Rect(sp.x + 60 * us, sp.yMax + 4 * us, (sp.width - 60 * us) * speed01, 5 * us), Color.Lerp(NeonUI.Cyan, NeonUI.Pink, speed01));
    }

    // ---------- Drawing helpers ----------
    private void CreateStyles()
    {
        Font font = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 64);
        big = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Overflow };
        small = new GUIStyle(big);
        medium = new GUIStyle(big) { alignment = TextAnchor.MiddleCenter };
    }

    private static void Outlined(Rect r, string text, GUIStyle style, Color color, float thick)
    {
        Color keep = style.normal.textColor;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f); style.hover.textColor = style.normal.textColor;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx * thick, r.y + dy * thick, r.width, r.height), text, style);
        style.normal.textColor = color; style.hover.textColor = style.normal.textColor;
        GUI.Label(r, text, style);
        style.normal.textColor = keep; style.hover.textColor = style.normal.textColor;
    }
}
