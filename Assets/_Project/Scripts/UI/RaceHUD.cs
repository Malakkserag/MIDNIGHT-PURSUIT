using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Prototype HUD: speedometer, escape timer, BUSTED screen. Press R to restart.
/// Uses OnGUI so it needs no Canvas setup — replace with real UI later.
/// </summary>
public class RaceHUD : MonoBehaviour
{
    [SerializeField] private SimpleCarController playerCar;

    private float escapeTime;
    private GUIStyle speedStyle;
    private GUIStyle labelStyle;
    private GUIStyle bigStyle;
    private GUIStyle buttonStyle;
    private Texture2D cameraIcon;

    /// <summary>Draws a simple white camera symbol (body, viewfinder bump, lens ring) into a texture.</summary>
    public static Texture2D BuildCameraIcon()
    {
        const int s = 64;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var px = new Color32[s * s];
        Vector2 lens = new Vector2(32f, 28f);

        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            // y = 0 is the bottom row of the texture.
            bool body = x >= 6 && x <= 57 && y >= 10 && y <= 46 && !CutCorner(x, y, 6, 57, 10, 46, 5);
            bool bump = x >= 20 && x <= 40 && y > 46 && y <= 53;
            float d = Vector2.Distance(new Vector2(x, y), lens);
            bool lensHole = d < 13f && d > 7.5f;   // ring cut out of the body
            bool lensDot = d <= 4.5f;              // glass highlight
            bool flash = x >= 47 && x <= 52 && y >= 38 && y <= 42;

            bool on = ((body || bump) && !lensHole && !flash) || lensDot;
            px[y * s + x] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
        }

        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static bool CutCorner(int x, int y, int x0, int x1, int y0, int y1, int r)
    {
        int cx = x < x0 + r ? x0 + r : (x > x1 - r ? x1 - r : x);
        int cy = y < y0 + r ? y0 + r : (y > y1 - r ? y1 - r : y);
        return (x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r;
    }
    private ChaseCamera chaseCam;

    private ChaseCamera ChaseCam
    {
        get
        {
            if (chaseCam == null && Camera.main != null) chaseCam = Camera.main.GetComponent<ChaseCamera>();
            return chaseCam;
        }
    }

    public SimpleCarController PlayerCar
    {
        get => playerCar;
        set => playerCar = value;
    }

    private MainMenu menu;

    /// <summary>Bonus seconds (TIME pickup).</summary>
    public void AddEscapeTime(float seconds) => escapeTime += seconds;

    /// <summary>Seconds escaped so far in this run (the wanted level grows with it).</summary>
    public float EscapeTime => escapeTime;

    private void Awake()
    {
        // The Police scene still holds the Chase HUD from the work scene it was made from. Its Awake used to
        // reset the game state and add the Chase's systems (wanted stars, traffic, a second countdown),
        // which upset the Police mode's start and its 3-2-1-GO!. There, it does nothing at all.
        if (FindAnyObjectByType<PoliceModeManager>() != null) { enabled = false; return; }
        GameState.OnSceneStart();
        if (GetComponent<GLMinimap>() == null) gameObject.AddComponent<GLMinimap>(); // OpenGL neon minimap (replaces radar + old minimap)
        if (GetComponent<AudioManager>() == null) gameObject.AddComponent<AudioManager>();
        if (GetComponent<PickupSpawner>() == null) gameObject.AddComponent<PickupSpawner>();
        if (GetComponent<TrafficManager>() == null) gameObject.AddComponent<TrafficManager>();
        if (GetComponent<PoliceSpawner>() == null) gameObject.AddComponent<PoliceSpawner>();
        if (GetComponent<KnockoutMode>() == null) gameObject.AddComponent<KnockoutMode>();
        if (GetComponent<SceneBrightness>() == null) gameObject.AddComponent<SceneBrightness>();
        if (GetComponent<CarShine>() == null) gameObject.AddComponent<CarShine>();
        if (GetComponent<CityAtmosphere>() == null) gameObject.AddComponent<CityAtmosphere>();
        if (GetComponent<CarEffects>() == null) gameObject.AddComponent<CarEffects>();   // smoke, skids, nitro flames, police glow
        if (GetComponent<CameraShake>() == null) gameObject.AddComponent<CameraShake>();
        if (GetComponent<SpeedLines>() == null) gameObject.AddComponent<SpeedLines>();
        if (GetComponent<ModeCountdown>() == null) gameObject.AddComponent<ModeCountdown>(); // 3-2-1-GO! like the Race
        if (GetComponent<WantedSystem>() == null) gameObject.AddComponent<WantedSystem>(); // stars, harder police, helicopter, near misses
        if (GetComponent<CarSkins>() == null) gameObject.AddComponent<CarSkins>();
        menu = GetComponent<MainMenu>();
        if (menu == null) menu = gameObject.AddComponent<MainMenu>();
    }

    private void Update()
    {
        if (GameState.IsPlaying) escapeTime += Time.deltaTime;
        if (GameState.Current == GameState.State.Busted && !KnockoutMode.Active) menu.OnBusted(escapeTime);

        if (GameState.IsPlaying && CameraPressed() && ChaseCam != null) ChaseCam.NextView();

        bool inRun = GameState.IsPlaying || GameState.Current == GameState.State.Busted;
        if (inRun && RestartPressed()) GameState.Retry();
    }

    private static bool CameraPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.C);
#endif
    }

    private static bool RestartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }

    // ---------- Escape timer headline (top-centre) ----------
    private GUIStyle timerCaption, timerValue;

    /// <summary>Draws "ESCAPE TIME" + big neon timer at the top centre. Returns its bottom y.</summary>
    private float DrawEscapeTimer()
    {
        float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
        if (timerValue == null)
        {
            // Impact / Arial Black ship with Windows; falls back to Unity's default font elsewhere.
            Font headline = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 64);
            timerCaption = new GUIStyle(GUI.skin.label) { font = headline, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            timerValue = new GUIStyle(timerCaption);
        }
        timerCaption.fontSize = Mathf.RoundToInt(22 * s);
        timerValue.fontSize = Mathf.RoundToInt(64 * s);
        timerCaption.fontStyle = timerValue.fontStyle = FontStyle.Bold; // the escape time is bold
        timerCaption.alignment = timerValue.alignment = TextAnchor.MiddleCenter;

        float w = 600 * s, cx = Screen.width / 2f, y = 14 * s;
        Rect cap = new Rect(cx - w / 2, y, w, 28 * s);
        Rect val = new Rect(cx - w / 2, cap.yMax - 4 * s, w, 72 * s);

        // Turn red and pulse while the police are busting you.
        bool danger = false;
        foreach (PoliceChaseAI p in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None))
            if (p.BustProgress > 0.01f) { danger = true; break; }
        Color main = danger ? Color.Lerp(new Color(1f, 0.25f, 0.2f), Color.white, Mathf.PingPong(Time.time * 4f, 1f))
                            : new Color(0.25f, 0.9f, 1f); // neon cyan

        Outlined(cap, "ESCAPE TIME", timerCaption, new Color(1f, 0.82f, 0.05f), 2f * s); // yellow caption
        int mins = (int)(escapeTime / 60f);
        string text = mins > 0 ? $"{mins}:{escapeTime % 60f:00.0}" : $"{escapeTime:0.0}s";
        Outlined(val, text, timerValue, main, 3f * s);
        return val.yMax;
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

    private void OnGUI()
    {
        if (speedStyle == null)
        {
            speedStyle = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.UpperLeft };
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 80, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            speedStyle.normal.textColor = Color.white; speedStyle.hover.textColor = speedStyle.normal.textColor;
            labelStyle.normal.textColor = Color.white; labelStyle.hover.textColor = labelStyle.normal.textColor;
            bigStyle.normal.textColor = new Color(1f, 0.2f, 0.2f); bigStyle.hover.textColor = bigStyle.normal.textColor;
        }

        // The start menu has the screen to itself.
        if (GameState.Current == GameState.State.Menu) return;
        // The full-screen BUSTED / results screens have the screen to themselves too (the timer used to
        // show through behind the title).
        if (GameState.Current == GameState.State.Busted) return;

        float kmh = playerCar != null ? Mathf.Abs(playerCar.ForwardSpeed) * 3.6f : 0f;
        // Speedometer in the neon style: big number, small cyan unit, and a thin bar that fills with speed.
        float us = NeonUI.Scale;
        Rect sp = new Rect(Screen.width - 330 * us, Screen.height - 110 * us, 300 * us, 80 * us);
        NeonUI.Outlined(new Rect(sp.x, sp.y, sp.width - 80 * us, sp.height), $"{kmh:0}", NeonUI.Head(72, TextAnchor.LowerRight), Color.white, 3f);
        NeonUI.Outlined(new Rect(sp.xMax - 74 * us, sp.y, 74 * us, sp.height - 8 * us), "KM/H", NeonUI.Head(22, TextAnchor.LowerLeft), NeonUI.Cyan, 1.5f);
        float speed01 = Mathf.Clamp01(kmh / 260f);
        NeonUI.Fill(new Rect(sp.x + 60 * us, sp.yMax + 4 * us, sp.width - 60 * us, 5 * us), new Color(1f, 1f, 1f, 0.15f));
        NeonUI.Fill(new Rect(sp.x + 60 * us, sp.yMax + 4 * us, (sp.width - 60 * us) * speed01, 5 * us), Color.Lerp(NeonUI.Cyan, NeonUI.Pink, speed01));
        if (GameSettings.Muted) // never silent without saying so
            NeonUI.Outlined(new Rect(0, Screen.height - 44 * us, Screen.width, 30 * us), "SOUND MUTED  -  OPTIONS > SOUND",
                NeonUI.Head(20), new Color(1f, 0.3f, 0.8f, 0.9f), 1.5f);
        if (KnockoutMode.Active) return; // Knockout draws its own HUD (no escape timer / busting)
        float timerBottom = DrawEscapeTimer();

        // Bust meter: fills while the police is touching you. Centred under the timer.
        float bust = 0f;
        foreach (PoliceChaseAI p in FindObjectsByType<PoliceChaseAI>(FindObjectsSortMode.None))
            bust = Mathf.Max(bust, p.BustProgress);
        if (bust > 0.01f && !PoliceChaseAI.IsBusted)
        {
            // Neon style: dark violet track with a pink edge, a fill that goes orange → red, a pulsing label.
            float bs = NeonUI.Scale;
            Rect bar = new Rect(Screen.width / 2f - 170 * bs, timerBottom + 44 * bs, 340 * bs, 16 * bs); // below the wanted stars
            NeonUI.Fill(new Rect(bar.x - 3 * bs, bar.y - 3 * bs, bar.width + 6 * bs, bar.height + 6 * bs), new Color(1f, 0.3f, 0.8f, 0.8f));
            NeonUI.Fill(bar, new Color(0.06f, 0.03f, 0.12f, 0.95f));
            NeonUI.Fill(new Rect(bar.x, bar.y, bar.width * bust, bar.height), Color.Lerp(new Color(1f, 0.6f, 0f), new Color(1f, 0.15f, 0.15f), bust));
            float pulse = Mathf.PingPong(Time.time * 4f, 1f);
            NeonUI.Outlined(new Rect(0, bar.yMax + 4 * bs, Screen.width, 34 * bs), "BUSTING!", NeonUI.Head(28),
                Color.Lerp(new Color(1f, 0.25f, 0.2f), Color.white, pulse * 0.6f), 2f);
        }

        // Camera view button, bottom-left (it used to crowd the speedometer).
        if (ChaseCam != null)
        {
            if (cameraIcon == null) cameraIcon = BuildCameraIcon();
            if (buttonStyle == null)
            {
                buttonStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.UpperCenter };
                buttonStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f); buttonStyle.hover.textColor = buttonStyle.normal.textColor;
            }

            // Clickable camera symbol (no button box), with the current view name underneath.
            const float iconSize = 56f;
            Rect icon = new Rect(28, Screen.height - iconSize - 52, iconSize, iconSize); // bottom-left, away from the speedometer
            bool hover = icon.Contains(Event.current.mousePosition);
            GUI.color = hover ? Color.white : new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(icon, cameraIcon);
            GUI.color = Color.white;
            if (GUI.Button(icon, GUIContent.none, GUIStyle.none)) ChaseCam.NextView();
            GUI.Label(new Rect(icon.x - 30, icon.yMax + 2, iconSize + 60, 22), ChaseCam.CurrentViewName, buttonStyle);
        }
        // BUSTED / pause screens are drawn by MainMenu.
    }
}
