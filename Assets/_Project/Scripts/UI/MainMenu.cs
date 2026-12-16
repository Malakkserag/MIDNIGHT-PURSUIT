using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Start menu, mode select, How to Play, Options, pause menu and the BUSTED screen, drawn over the live
/// city in the shared neon style (see NeonUI): gradient backdrop with neon lines, dark cards with
/// coloured edges, yellow/violet buttons, and every screen animating in (titles shrink into place,
/// buttons and cards slide and fade in one after another).
/// While in the menu the camera slowly flies around the city (see ChaseCamera).
/// RaceHUD adds this component automatically — no scene setup needed.
/// </summary>
public class MainMenu : MonoBehaviour
{
    private bool showHowTo, showOptions, showModeSelect, showPauseHowTo;
    private bool newRecord;
    private float lastEscapeTime;
    private bool resultSaved;
    private int optionsTab; // 0 = Sound, 1 = Display, 2 = Controls

    // Animation: the time the current screen opened (unscaled, so it also animates while paused).
    private string screen = "";
    private float openedAt;
    private float Since => Time.unscaledTime - openedAt;

    /// <summary>Called by RaceHUD when the player gets busted.</summary>
    public void OnBusted(float escapeTime)
    {
        if (resultSaved) return;
        resultSaved = true;
        lastEscapeTime = escapeTime;
        newRecord = GameState.SubmitEscapeTime(escapeTime);
        // XP: 10 per second escaped, +300 for a new record.
        xp = new XPReward();
        xp.Add($"ESCAPED {escapeTime:0.0}s", Mathf.RoundToInt(escapeTime * 10f), NeonUI.Cyan);
        if (newRecord) xp.Add("NEW RECORD", 300, NeonUI.Gold);
        xp.Award();
    }
    private XPReward xp;

    private void Update()
    {
        if (!introDone && GameState.Current == GameState.State.Menu) UpdateIntro();
        if (!EscapePressed()) return;
        if (GameState.Current == GameState.State.Playing) GameState.Pause();
        else if (GameState.Current == GameState.State.Paused)
        {
            if (showPauseHowTo || showOptions) { showPauseHowTo = false; showOptions = false; } // Esc backs out first
            else GameState.Resume();
        }
        else if (GameState.Current == GameState.State.Menu) { showHowTo = false; showOptions = false; showModeSelect = false; }
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    private void OnGUI()
    {
        GUI.depth = -10; // draw on top of the HUD
        string now = GameState.Current + (showHowTo ? "/how" : "") + (showOptions ? "/opt" : "") +
                     (showModeSelect ? "/mode" : "") + (showPauseHowTo ? "/phow" : "");
        if (now != screen) { screen = now; openedAt = Time.unscaledTime; }

        if (!introDone && GameState.Current != GameState.State.Menu && !introStateLogged)
        {
            introStateLogged = true;
            Debug.Log($"[Intro] skipped because the game state is {GameState.Current}");
        }
        if (!introDone && GameState.Current == GameState.State.Menu)
        {
            DrawIntro();
            return;
        }

        switch (GameState.Current)
        {
            case GameState.State.Menu: DrawStartMenu(); break;
            case GameState.State.Paused: DrawPauseMenu(); break;
            case GameState.State.Busted: if (!KnockoutMode.Active && !PoliceModeManager.Active) DrawBusted(); break; // Knockout / Police have their own result screens
        }
    }

    // ------------------------------------------------------------------ intro screen
    // Shown once when the game starts (not after Retry / Main Menu): a black screen where neon lines
    // sweep in, the title appears with a glow, then the team's names and "CLICK TO START". Stays on screen
    // until the player clicks or presses a key, then fades into the start menu.

    private static bool introDone;
    private float introStart = -1f, introEndAt = -1f;

    /// <summary>
    /// BUG FIX (intro vanished about a second after pressing Play in Unity): it used to skip on any
    /// key/mouse event the Game view received, and the editor sends the Game view an event of its own
    /// when it takes focus on Play; the clock also started during the heavy first frames (scene load,
    /// shader compiling), before anything was visible. Now the clock only starts once frames are smooth,
    /// and only a REAL key or click from the keyboard/mouse (Input System) can skip, and not in the first
    /// 1.5 seconds.
    /// </summary>
    private void UpdateIntro()
    {
        if (introStart < 0f)
        {
            if (Time.unscaledDeltaTime < 0.1f && ++smoothFrames >= 5)
            {
                introStart = Time.unscaledTime;
                Debug.Log("[Intro] started");
            }
            return;
        }
        if (introEndAt >= 0f || Time.unscaledTime - introStart < 1.5f) return;
        string why = ClickReason();
        if (why != null)
        {
            introEndAt = Time.unscaledTime;
            Debug.Log($"[Intro] closed by {why} at {Time.unscaledTime - introStart:0.00}s");
        }
    }

    private int smoothFrames;
    private bool introStateLogged;

    /// <summary>A real left mouse click on the game screen (the intro waits for this only).</summary>
    private static string ClickReason()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return "left mouse click";
        return null;
#else
        return Input.GetMouseButtonDown(0) ? "left mouse click" : null;
#endif
    }

    private void DrawIntro()
    {
        float s = NeonUI.Scale, W = Screen.width, H = Screen.height;
        // Until the clock has started (see UpdateIntro), just show black.
        if (introStart < 0f)
        {
            NeonUI.Fill(new Rect(0, 0, W, H), new Color(0.01f, 0f, 0.03f, 1f));
            return;
        }
        float t = Time.unscaledTime - introStart;
        // No time limit: it stays until the player clicks or presses a key (see UpdateIntro).
        float fadeOut = introEndAt < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - introEndAt) / 0.5f);
        if (fadeOut >= 1f)
        {
            introDone = true;
            Debug.Log("[Intro] finished fading out");
            openedAt = Time.unscaledTime; // the start menu then animates in
            return;
        }
        float a = 1f - fadeOut;

        // Black background (the city fades in behind it as the intro ends).
        NeonUI.Fill(new Rect(0, 0, W, H), new Color(0.01f, 0f, 0.03f, a));

        // Two neon lines sweep across from opposite sides and meet in the middle.
        float sweep = NeonUI.Ease(t / 1.6f);
        float lineY = H * 0.5f - 90 * s;
        NeonUI.Fill(new Rect(0, lineY, W * 0.5f * sweep, 3 * s), NeonUI.WithA(NeonUI.Pink, a));
        NeonUI.Fill(new Rect(W - W * 0.5f * sweep, lineY + 180 * s, W * 0.5f * sweep, 3 * s), NeonUI.WithA(NeonUI.Cyan, a));

        // Title: shrinks into place with a pulsing glow behind it.
        float titleIn = NeonUI.Appear(t, 1.2f, 1.1f);
        if (titleIn > 0f)
        {
            float glow = 0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
            NeonUI.Fill(new Rect(W * 0.15f, H * 0.5f - 70 * s, W * 0.7f, 140 * s), new Color(1f, 0.3f, 0.8f, glow * titleIn * a * 0.35f));
            float size = Mathf.Min(130f, W / s / 8.5f);
            NeonUI.Title(new Rect(0, H * 0.5f - 75 * s, W, 150 * s), "MIDNIGHT PURSUIT", NeonUI.WithA(Color.white, a), titleIn, size);
        }

        // Team names, centred at the bottom of the screen (like game credits).
        float names = NeonUI.Appear(t, 3.2f, 1.0f) * a;
        NeonUI.Outlined(new Rect(0, H - 150 * s, W, 36 * s), "MALAK  -  CHANTAL  -  HABIBA  -  ADHAM", NeonUI.Head(26),
            NeonUI.WithA(NeonUI.Muted, names), 1.5f);

        // "Press any key", pulsing, under the names.
        float press = NeonUI.Appear(t, 5.0f, 0.8f) * a * (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f));
        NeonUI.Outlined(new Rect(0, H - 90 * s, W, 34 * s), "CLICK TO START", NeonUI.Head(24), NeonUI.WithA(NeonUI.Yellow, press), 1.5f);
    }

    // ------------------------------------------------------------------ start menu

    private void DrawStartMenu()
    {
        float s = NeonUI.Scale, W = Screen.width, H = Screen.height, cx = W / 2f;
        NeonUI.Backdrop(0.75f); // lighter, so the city flying past stays visible

        // Title (scaled to fit the window) and subtitle.
        float titleIn = NeonUI.Appear(Since, 0f, 0.45f);
        float titleSize = Mathf.Min(110f, W / s / 9.5f);
        NeonUI.Title(new Rect(0, H * 0.09f, W, 130 * s), "MIDNIGHT PURSUIT", Color.white, titleIn, titleSize);
        GUIStyle sub = NeonUI.Head(26);
        NeonUI.Outlined(new Rect(0, H * 0.09f + 120 * s, W, 36 * s), "OUTRUN THE POLICE.  SURVIVE THE NIGHT.", sub,
            NeonUI.WithA(NeonUI.Cyan, titleIn), 1.5f);

        float top = H * 0.09f + 190 * s;
        if (showHowTo) { DrawHowTo(top); return; }
        if (showOptions) { DrawOptionsPanel(new Rect(cx - 340 * s, top, 680 * s, Mathf.Min(600 * s, H - top - 30 * s))); return; }
        if (showModeSelect) { DrawModeSelect(top); return; }

        float bw = 460 * s, bh = 86 * s, gap = 18 * s; // big main-menu buttons
        float by = top + 10 * s;
        if (NeonUI.Button(new Rect(cx - bw / 2, by, bw, bh), "PLAY", true, NeonUI.Appear(Since, 0.15f), 40f)) showModeSelect = true;
        if (NeonUI.Button(new Rect(cx - bw / 2, by + (bh + gap), bw, bh), "HOW TO PLAY", false, NeonUI.Appear(Since, 0.22f), 34f)) showHowTo = true;
        if (NeonUI.Button(new Rect(cx - bw / 2, by + 2 * (bh + gap), bw, bh), "OPTIONS", false, NeonUI.Appear(Since, 0.29f), 34f)) showOptions = true;
        if (NeonUI.Button(new Rect(cx - bw / 2, by + 3 * (bh + gap), bw, bh), "QUIT", false, NeonUI.Appear(Since, 0.36f), 34f)) GameState.Quit();

        // Best escape time, in a small gold-edged card.
        float bestIn = NeonUI.Appear(Since, 0.45f);
        Rect bc = new Rect(cx - bw / 2, by + 4 * (bh + gap) + 10 * s, bw, 62 * s);
        NeonUI.Card(bc, NeonUI.Gold, bestIn);
        float best = GameState.BestEscapeTime;
        NeonUI.Outlined(new Rect(bc.x, bc.y + 4 * s, bc.width, bc.height), best > 0f ? $"BEST ESCAPE   {best:0.0}s" : "NO RECORD YET - SET ONE!",
            NeonUI.Head(30), NeonUI.WithA(NeonUI.Gold, bestIn), 1.5f);
    }

    // ------------------------------------------------------------------ mode select

    private void DrawModeSelect(float top)
    {
        float s = NeonUI.Scale, W = Screen.width;
        GameModes.Info[] modes = GameModes.All;
        float gap = 22 * s;
        float cardW = Mathf.Min(300f * s, (W - 80f * s - gap * (modes.Length - 1)) / modes.Length);
        float cardH = Mathf.Min(320f * s, Screen.height - top - 140f * s);
        float k = cardW / (300f * s);

        NeonUI.Outlined(new Rect(0, top - 6 * s, W, 40 * s), "CHOOSE A MODE", NeonUI.Head(30), NeonUI.WithA(NeonUI.Pink, NeonUI.Appear(Since, 0f)), 1.5f);

        float totalW = modes.Length * cardW + (modes.Length - 1) * gap;
        float x0 = (W - totalW) / 2f, y = top + 50 * s;
        for (int i = 0; i < modes.Length; i++)
        {
            GameModes.Info m = modes[i];
            float a = NeonUI.Appear(Since, 0.1f + i * 0.1f, 0.35f);
            if (a <= 0f) continue;
            bool available = GameModes.IsAvailable(m);
            Rect card = new Rect(x0 + i * (cardW + gap), y + (1f - a) * 50 * s, cardW, cardH);
            bool hover = available && card.Contains(Event.current.mousePosition);
            Color accent = available ? m.color : new Color(0.45f, 0.45f, 0.5f);

            if (hover) NeonUI.Glow(card, accent, a);
            NeonUI.Card(card, accent, a, accent);

            NeonUI.Outlined(new Rect(card.x + 10 * s, card.y + 24 * s, card.width - 20 * s, 80 * s), m.title.Replace("YOU ARE THE ", "YOU ARE THE\n"),
                NeonUI.Head(34 * k), NeonUI.WithA(accent, a), 2f);
            GUIStyle body = NeonUI.Text(17 * k, TextAnchor.UpperCenter);
            body.normal.textColor = NeonUI.WithA(new Color(0.85f, 0.88f, 1f), a); body.hover.textColor = body.normal.textColor;
            GUI.Label(new Rect(card.x + 16 * s, card.y + 120 * s * k, card.width - 32 * s, 110 * s), m.description, body);

            string tag = available ? (hover ? ">  PLAY  <" : "PLAY") : "COMING SOON";
            NeonUI.Outlined(new Rect(card.x, card.yMax - 64 * s, card.width, 40 * s), tag, NeonUI.Head(24 * k),
                NeonUI.WithA(available ? Color.white : new Color(1f, 1f, 1f, 0.4f), a), 1.5f);

            if (available && GUI.Button(card, GUIContent.none, GUIStyle.none))
            {
                AudioManager.PlayUI(ProcAudio.Click, 0.8f);
                showModeSelect = false;
                GameModes.Start(m);
            }
        }

        float bw = 220 * s, bh = 54 * s;
        if (NeonUI.Button(new Rect(W / 2f - bw / 2, y + cardH + 26 * s, bw, bh), "BACK", false, NeonUI.Appear(Since, 0.5f))) showModeSelect = false;
    }

    // ------------------------------------------------------------------ how to play

    private static readonly string[,] Keys =
    {
        { "W  /  UP", "Accelerate" }, { "S  /  DOWN", "Brake / reverse" }, { "A  D  /  LEFT RIGHT", "Steer" },
        { "SPACE", "Handbrake drift" }, { "C", "Change camera" }, { "R", "Restart" }, { "ESC", "Pause / back" },
    };

    private void DrawHowTo(float top)
    {
        float s = NeonUI.Scale, cx = Screen.width / 2f;
        float a = NeonUI.Appear(Since, 0.05f, 0.35f);
        Rect panel = new Rect(cx - 360 * s, top + (1f - a) * 40 * s, 720 * s, Mathf.Min(560 * s, Screen.height - top - 30 * s));
        NeonUI.Card(panel, NeonUI.Cyan, a);
        NeonUI.Outlined(new Rect(panel.x, panel.y + 16 * s, panel.width, 44 * s), "HOW TO PLAY", NeonUI.Head(34), NeonUI.WithA(NeonUI.Cyan, a), 1.5f);

        float y = panel.y + 74 * s, rowH = 36 * s, x = panel.x + 40 * s, w = panel.width - 80 * s;
        y = DrawKeyRows(x, y, w, rowH, a);
        GUIStyle body = NeonUI.Text(18);
        body.normal.textColor = NeonUI.WithA(Color.white, a); body.hover.textColor = body.normal.textColor;
        GUI.Label(new Rect(x, y + 10 * s, w, panel.yMax - y - 90 * s),
            "The police are hunting you. Every time they ram you the <b>BUSTING</b> bar fills up; when it's full, it's game over. " +
            "Grab pickups: <b>orange</b> = nitro, <b>green</b> = repair, <b>blue</b> = +5 s. Escape for as long as you can!", body);

        float bw = 220 * s, bh = 54 * s;
        if (NeonUI.Button(new Rect(cx - bw / 2, panel.yMax - bh - 18 * s, bw, bh), "BACK", false, NeonUI.Appear(Since, 0.3f)))
        {
            showHowTo = false;
            showPauseHowTo = false;
        }
    }

    /// <summary>The list of controls: key on the left in cyan, action on the right, alternate rows shaded.</summary>
    private float DrawKeyRows(float x, float y, float w, float rowH, float a)
    {
        float s = NeonUI.Scale;
        for (int i = 0; i < Keys.GetLength(0); i++)
        {
            float ra = a * NeonUI.Appear(Since, 0.1f + i * 0.04f, 0.25f);
            float ry = y + i * rowH;
            if (i % 2 == 0) NeonUI.Fill(new Rect(x, ry, w, rowH), new Color(1f, 1f, 1f, 0.05f * ra));
            NeonUI.Outlined(new Rect(x + 14 * s, ry, w * 0.45f, rowH), Keys[i, 0], NeonUI.Head(20, TextAnchor.MiddleLeft), NeonUI.WithA(NeonUI.Cyan, ra), 1f);
            GUIStyle t = NeonUI.Text(19, TextAnchor.MiddleLeft);
            t.normal.textColor = NeonUI.WithA(Color.white, ra); t.hover.textColor = t.normal.textColor;
            GUI.Label(new Rect(x + w * 0.47f, ry, w * 0.53f, rowH), Keys[i, 1], t);
        }
        return y + Keys.GetLength(0) * rowH;
    }

    // ------------------------------------------------------------------ options

    private void DrawOptionsPanel(Rect panel)
    {
        float s = NeonUI.Scale;
        float a = NeonUI.Appear(Since, 0.05f, 0.35f);
        panel.y += (1f - a) * 40 * s;
        NeonUI.Card(panel, NeonUI.Pink, a);
        NeonUI.Outlined(new Rect(panel.x, panel.y + 14 * s, panel.width, 44 * s), "OPTIONS", NeonUI.Head(34), NeonUI.WithA(NeonUI.Pink, a), 1.5f);

        float x = panel.x + 30 * s, w = panel.width - 60 * s, y = panel.y + 70 * s, row = 50 * s;

        // Tabs.
        string[] tabNames = { "SOUND", "DISPLAY", "CONTROLS" };
        float tabW = w / tabNames.Length, tabH = 44 * s;
        for (int t = 0; t < tabNames.Length; t++)
        {
            Rect tab = new Rect(x + t * tabW, y, tabW, tabH);
            bool selected = optionsTab == t, hover = tab.Contains(Event.current.mousePosition);
            NeonUI.Fill(tab, selected ? new Color(1f, 0.3f, 0.8f, 0.2f * a) : new Color(1f, 1f, 1f, (hover ? 0.08f : 0.03f) * a));
            NeonUI.Fill(new Rect(tab.x, tab.yMax - 3 * s, tab.width, 3 * s), selected ? NeonUI.WithA(NeonUI.Pink, a) : new Color(1f, 1f, 1f, 0.15f * a));
            NeonUI.Outlined(tab, tabNames[t], NeonUI.Head(22), NeonUI.WithA(selected ? NeonUI.Pink : NeonUI.Muted, a), 1f);
            if (!selected && GUI.Button(tab, GUIContent.none, GUIStyle.none))
            {
                optionsTab = t;
                openedAt = Time.unscaledTime - 0.3f; // replay the rows' animation, not the panel's
                AudioManager.PlayUI(ProcAudio.Click, 0.8f);
            }
        }
        y += tabH + 20 * s;

        if (optionsTab == 0)
        {
            GameSettings.Master = VolumeRow(ref y, x, w, row, "Master volume", GameSettings.Master, a);
            GameSettings.Engine = VolumeRow(ref y, x, w, row, "Engine", GameSettings.Engine, a);
            GameSettings.Effects = VolumeRow(ref y, x, w, row, "Crashes & pickups", GameSettings.Effects, a);
            GameSettings.Siren = VolumeRow(ref y, x, w, row, "Police siren", GameSettings.Siren, a);

            // Sound ON/OFF as a clear, visible button (it used to be a small box with a large invisible
            // click area, which made it easy to mute the whole game by accident).
            GUIStyle t = NeonUI.Text(20, TextAnchor.MiddleLeft);
            t.normal.textColor = NeonUI.WithA(Color.white, a); t.hover.textColor = t.normal.textColor;
            GUI.Label(new Rect(x, y, w * 0.4f, row), "All sound", t);
            bool muted = GameSettings.Muted;
            Rect toggle = new Rect(x + w * 0.42f, y + row * 0.12f, 170 * s, row * 0.76f);
            if (NeonUI.Button(toggle, muted ? "OFF (MUTED)" : "ON", !muted, a, 20f)) GameSettings.Muted = !muted;
        }
        else if (optionsTab == 1)
        {
            GameSettings.Brightness = VolumeRow(ref y, x, w, row, "Brightness", GameSettings.Brightness, a);
            GUIStyle t = NeonUI.Text(18, TextAnchor.MiddleLeft);
            t.normal.textColor = NeonUI.WithA(NeonUI.Muted, a); t.hover.textColor = t.normal.textColor;
            GUI.Label(new Rect(x, y, w, row), "Makes the game brighter or darker.", t);
            y += row;
            if (NeonUI.Button(new Rect(x, y + 8 * s, 200 * s, 50 * s), "RESET", false, a)) GameSettings.Brightness = 0.5f;
        }
        else
        {
            DrawKeyRows(x, y, w, 40 * s, a);
        }

        float bw = 220 * s, bh = 54 * s;
        if (NeonUI.Button(new Rect(panel.center.x - bw / 2, panel.yMax - bh - 18 * s, bw, bh), "BACK", true, NeonUI.Appear(Since, 0.3f)))
            showOptions = false;
    }

    private float VolumeRow(ref float y, float x, float w, float row, string label, float value, float a)
    {
        GUIStyle t = NeonUI.Text(20, TextAnchor.MiddleLeft);
        t.normal.textColor = NeonUI.WithA(Color.white, a); t.hover.textColor = t.normal.textColor;
        GUI.Label(new Rect(x, y, w * 0.4f, row), label, t);
        float v = VolumeSlider(new Rect(x + w * 0.42f, y, w * 0.44f, row), value, a);
        NeonUI.Outlined(new Rect(x + w * 0.86f, y, w * 0.14f, row), $"{Mathf.RoundToInt(v * 100)}%", NeonUI.Head(22, TextAnchor.MiddleRight),
            NeonUI.WithA(NeonUI.Cyan, a), 1f);
        y += row;
        return v;
    }

    /// <summary>
    /// Custom slider: dark track, pink-to-cyan fill up to the value, white knob.
    /// Click or drag anywhere on the row to set it; plays a tick on release so you hear the new level.
    /// </summary>
    private static float VolumeSlider(Rect row, float value, float a)
    {
        float s = NeonUI.Scale;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        float trackH = 8f * s;
        Rect track = new Rect(row.x, row.center.y - trackH / 2f, row.width, trackH);
        Event e = Event.current;

        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown:
                if (row.Contains(e.mousePosition))
                {
                    GUIUtility.hotControl = id;
                    value = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
                    e.Use();
                }
                break;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl == id)
                {
                    value = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
                    e.Use();
                }
                break;
            case EventType.MouseUp:
                if (GUIUtility.hotControl == id)
                {
                    GUIUtility.hotControl = 0;
                    AudioManager.PlayUI(ProcAudio.Click, 0.8f);
                    e.Use();
                }
                break;
            case EventType.Repaint:
                bool active = GUIUtility.hotControl == id || row.Contains(e.mousePosition);
                NeonUI.Fill(track, new Color(1f, 1f, 1f, 0.12f * a));
                NeonUI.Fill(new Rect(track.x, track.y, track.width * value, track.height), NeonUI.WithA(Color.Lerp(NeonUI.Pink, NeonUI.Cyan, value), a));
                float k = (active ? 22f : 18f) * s;
                Rect knob = new Rect(track.x + track.width * value - k / 2f, row.center.y - k / 2f, k, k);
                NeonUI.Fill(new Rect(knob.x - 2 * s, knob.y - 2 * s, knob.width + 4 * s, knob.height + 4 * s), new Color(0f, 0f, 0f, 0.5f * a));
                NeonUI.Fill(knob, NeonUI.WithA(Color.white, a));
                break;
        }
        return value;
    }

    // ------------------------------------------------------------------ pause menu
    // A dark side panel slides in from the right; the frozen game stays visible on the left.

    private void DrawPauseMenu()
    {
        float s = NeonUI.Scale, W = Screen.width, H = Screen.height;
        float slide = NeonUI.Appear(Since, 0f, 0.3f);
        NeonUI.Fill(new Rect(0, 0, W, H), new Color(0.03f, 0f, 0.06f, 0.35f * slide));

        float panelW = Mathf.Max(W * 0.32f, 400f * s);
        Rect panel = new Rect(W - panelW * slide, 0, panelW, H);
        NeonUI.Fill(panel, new Color(0.05f, 0.02f, 0.1f, 0.95f));
        NeonUI.Fill(new Rect(panel.x, 0, 4 * s, H), NeonUI.Pink);
        NeonUI.Fill(new Rect(panel.x, H - 4 * s, panelW, 4 * s), NeonUI.Cyan);

        float y = H * 0.07f;
        NeonUI.Title(new Rect(panel.x, y, panelW, 90 * s), "PAUSED", NeonUI.Pink, NeonUI.Appear(Since, 0.1f, 0.35f), 72f);
        NeonUI.Outlined(new Rect(panel.x, y + 80 * s, panelW, 36 * s),
            showPauseHowTo ? "HOW TO PLAY" : (showOptions ? "OPTIONS" : "MENU"), NeonUI.Head(24), NeonUI.Muted, 1f);

        float bw = Mathf.Min(panelW * 0.74f, 330f * s), bh = 64f * s, bx = panel.center.x - bw / 2f;

        if (showOptions)
        {
            DrawOptionsPanel(new Rect(panel.x + 14 * s, y + 130 * s, panelW - 28 * s, H - y - 160 * s));
            return;
        }
        if (showPauseHowTo)
        {
            float ty = y + 140 * s;
            ty = DrawKeyRows(panel.x + 26 * s, ty, panelW - 52 * s, 34 * s, 1f);
            GUIStyle body = NeonUI.Text(17);
            GUI.Label(new Rect(panel.x + 26 * s, ty + 12 * s, panelW - 52 * s, H - ty - 160 * s),
                "Use the minimap (top-right) to see the streets and where the police are coming from. Pickups: <b>orange</b> = nitro, " +
                "<b>green</b> = repair, <b>blue</b> = +5 s. Dodge the traffic and escape for as long as you can!", body);
            if (NeonUI.Button(new Rect(bx, H - 120 * s, bw, bh), "BACK", true, NeonUI.Appear(Since, 0.2f))) showPauseHowTo = false;
            return;
        }

        float by = H * 0.3f, gap = 16f * s;
        if (NeonUI.Button(new Rect(bx, by, bw, bh), "RESUME", true, NeonUI.Appear(Since, 0.15f))) GameState.Resume();
        if (NeonUI.Button(new Rect(bx, by + (bh + gap), bw, bh), "RESTART", false, NeonUI.Appear(Since, 0.21f))) GameState.Retry();
        if (NeonUI.Button(new Rect(bx, by + 2 * (bh + gap), bw, bh), "HOW TO PLAY", false, NeonUI.Appear(Since, 0.27f))) showPauseHowTo = true;
        if (NeonUI.Button(new Rect(bx, by + 3 * (bh + gap), bw, bh), "OPTIONS", false, NeonUI.Appear(Since, 0.33f))) showOptions = true;
        // Extra space before the "leave" button, like a separate group.
        if (NeonUI.Button(new Rect(bx, by + 4 * (bh + gap) + 30 * s, bw, bh), "QUIT RACE", false, NeonUI.Appear(Since, 0.39f)))
        {
            showPauseHowTo = false;
            showOptions = false;
            GameState.GoToMenu();
        }
    }

    // ------------------------------------------------------------------ busted (chase)
    // Same look as the Knockout results: full-screen backdrop, big title, a card with the time.

    private void DrawBusted()
    {
        float s = NeonUI.Scale, W = Screen.width, H = Screen.height, cx = W / 2f;
        NeonUI.Backdrop(NeonUI.Appear(Since, 0f, 0.4f));

        NeonUI.Title(new Rect(0, H * 0.08f, W, 130 * s), "BUSTED!", NeonUI.Red, NeonUI.Appear(Since, 0.1f, 0.45f), 120f);

        float ca = NeonUI.Appear(Since, 0.4f, 0.35f);
        // The time card on the left, the XP card on its right.
        Rect card = new Rect(cx - 500 * s, H * 0.33f + (1f - ca) * 50 * s, 560 * s, 250 * s);
        if (xp != null) xp.DrawPanel(new Rect(card.xMax + 30 * s, H * 0.33f, 410 * s, Mathf.Max(250 * s, xp.Height)), Since, 0.6f);
        if (newRecord) NeonUI.Glow(card, NeonUI.Gold, ca);
        NeonUI.Card(card, newRecord ? NeonUI.Gold : NeonUI.Cyan, ca, NeonUI.Pink);
        NeonUI.Outlined(new Rect(card.x, card.y + 22 * s, card.width, 34 * s), "YOU ESCAPED FOR", NeonUI.Head(26), NeonUI.WithA(NeonUI.Muted, ca), 1.5f);
        int mins = (int)(lastEscapeTime / 60f);
        string time = mins > 0 ? $"{mins}:{lastEscapeTime % 60f:00.0}" : $"{lastEscapeTime:0.0}s";
        NeonUI.Outlined(new Rect(card.x, card.y + 58 * s, card.width, 100 * s), time, NeonUI.Head(88), NeonUI.WithA(NeonUI.Cyan, ca), 4f);
        if (newRecord)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
            NeonUI.Outlined(new Rect(card.x, card.y + 170 * s, card.width, 44 * s), "NEW RECORD!", NeonUI.Head(38),
                NeonUI.WithA(NeonUI.Gold, ca * pulse), 2f);
        }
        else
        {
            NeonUI.Outlined(new Rect(card.x, card.y + 172 * s, card.width, 40 * s), $"BEST   {GameState.BestEscapeTime:0.0}s", NeonUI.Head(30),
                NeonUI.WithA(NeonUI.Gold, ca), 1.5f);
        }

        float bw = 260 * s, bh = 60 * s, by = card.yMax + 40 * s;
        if (NeonUI.Button(new Rect(cx - bw - 12 * s, by, bw, bh), "TRY AGAIN", true, NeonUI.Appear(Since, 0.75f))) GameState.Retry();
        if (NeonUI.Button(new Rect(cx + 12 * s, by, bw, bh), "MAIN MENU", false, NeonUI.Appear(Since, 0.85f))) GameState.GoToMenu();
    }
}
