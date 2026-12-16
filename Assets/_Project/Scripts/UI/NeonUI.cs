using UnityEngine;

/// <summary>
/// The game's shared "neon" UI look, first designed for the Knockout results screen and then used by
/// every menu: colours, the Impact headline font, a violet-to-black gradient backdrop with neon
/// lines, dark cards with a coloured top edge, yellow/violet buttons, outlined text and the ease-out
/// curve used to slide and fade things in. Everything is drawn with Unity's immediate-mode GUI
/// (OnGUI), so no Canvas or prefabs are needed.
/// </summary>
public static class NeonUI
{
    public static readonly Color Pink = new Color(1f, 0.3f, 0.8f);
    public static readonly Color Cyan = new Color(0.15f, 0.9f, 1f);
    public static readonly Color Yellow = new Color(1f, 0.82f, 0.1f);
    public static readonly Color Gold = new Color(1f, 0.78f, 0.2f);
    public static readonly Color Red = new Color(1f, 0.28f, 0.25f);
    public static readonly Color Green = new Color(0.35f, 1f, 0.5f);
    public static readonly Color CardFill = new Color(0.06f, 0.03f, 0.12f, 0.94f);
    public static readonly Color Muted = new Color(1f, 1f, 1f, 0.7f);

    private static Font headline;
    private static Texture2D gradient;
    private static GUIStyle head, text, primary, secondary;

    /// <summary>UI scale for the current window height (1 at 1080p).</summary>
    public static float Scale => Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);

    public static Font Headline =>
        headline != null ? headline : headline = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 64);

    /// <summary>Ease-out cubic: fast at first, gently slowing down. x in 0..1.</summary>
    public static float Ease(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }

    /// <summary>0..1 appear amount for an element that starts 'delay' seconds after the screen opened.</summary>
    public static float Appear(float sinceOpen, float delay, float duration = 0.3f) => Ease((sinceOpen - delay) / duration);

    public static Color WithA(Color c, float a) { c.a *= a; return c; }

    public static void Fill(Rect r, Color c)
    {
        Color keep = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = keep;
    }

    /// <summary>Full-screen gradient (deep violet at the top to near-black) with pink and cyan neon lines.</summary>
    public static void Backdrop(float alpha = 1f)
    {
        if (gradient == null)
        {
            gradient = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++)
                gradient.SetPixel(0, i, Color.Lerp(new Color(0.01f, 0f, 0.03f, 0.92f), new Color(0.16f, 0.03f, 0.22f, 0.8f), i / 63f));
            gradient.Apply();
        }
        float s = Scale;
        Color keep = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), gradient);
        GUI.color = keep;
        Fill(new Rect(0, 0, Screen.width, 4 * s), WithA(Pink, alpha));
        Fill(new Rect(0, Screen.height - 4 * s, Screen.width, 4 * s), WithA(Cyan, alpha));
    }

    /// <summary>A dark card with a coloured top edge (and an optional colour bar at the bottom).</summary>
    public static void Card(Rect r, Color edge, float a = 1f, Color? bottom = null)
    {
        float s = Scale;
        Fill(r, WithA(CardFill, a));
        Fill(new Rect(r.x, r.y, r.width, 6 * s), WithA(edge, a));
        if (bottom.HasValue) Fill(new Rect(r.x, r.yMax - 8 * s, r.width, 8 * s), WithA(bottom.Value, a));
    }

    /// <summary>A pulsing glow around a rectangle (used to highlight the player or the hovered card).</summary>
    public static void Glow(Rect r, Color c, float a = 1f)
    {
        float s = Scale, pulse = 0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 4f);
        Fill(new Rect(r.x - 6 * s, r.y - 6 * s, r.width + 12 * s, r.height + 12 * s), new Color(c.r, c.g, c.b, pulse * a));
    }

    /// <summary>Headline-font style at a given size and alignment.</summary>
    public static GUIStyle Head(float size, TextAnchor align = TextAnchor.MiddleCenter)
    {
        if (head == null) head = new GUIStyle(GUI.skin.label) { font = Headline, clipping = TextClipping.Overflow };
        head.fontSize = Mathf.RoundToInt(size * Scale);
        head.alignment = align;
        head.wordWrap = false;
        return head;
    }

    /// <summary>Plain body-text style (wraps, supports &lt;b&gt; tags).</summary>
    public static GUIStyle Text(float size, TextAnchor align = TextAnchor.UpperLeft)
    {
        if (text == null) text = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true };
        text.fontSize = Mathf.RoundToInt(size * Scale);
        text.alignment = align;
        text.normal.textColor = Color.white; text.hover.textColor = text.normal.textColor;
        return text;
    }

    /// <summary>Text with a dark outline so it stays readable over anything.</summary>
    public static void Outlined(Rect r, string s, GUIStyle style, Color color, float thick = 2f)
    {
        thick *= Scale;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f * color.a); style.hover.textColor = style.normal.textColor;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx * thick, r.y + dy * thick, r.width, r.height), s, style);
        style.normal.textColor = color; style.hover.textColor = style.normal.textColor;
        GUI.Label(r, s, style);
    }

    /// <summary>Big screen title that shrinks into place while fading in.</summary>
    public static void Title(Rect r, string s, Color color, float appear, float size = 96f)
    {
        GUIStyle st = Head(size * Mathf.Lerp(1.35f, 1f, appear));
        Outlined(r, s, st, WithA(color, appear), 5f);
    }

    public static GUIStyle PrimaryButton => primary ?? (primary = MakeButton(Yellow, new Color(1f, 0.92f, 0.45f), Color.black));
    public static GUIStyle SecondaryButton => secondary ?? (secondary = MakeButton(new Color(0.14f, 0.08f, 0.22f), new Color(0.32f, 0.12f, 0.42f), Color.white));

    /// <summary>A button that slides in from the side and fades, and plays the click sound.</summary>
    public static bool Button(Rect r, string label, bool primaryStyle, float appear = 1f, float fontSize = 26f)
    {
        if (appear <= 0f) return false;
        GUIStyle st = primaryStyle ? PrimaryButton : SecondaryButton;
        st.fontSize = Mathf.RoundToInt(fontSize * Scale);
        r.x += (1f - appear) * 60f * Scale;
        Color keep = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, appear);
        bool hover = r.Contains(Event.current.mousePosition);
        if (hover) Fill(new Rect(r.x - 3 * Scale, r.y - 3 * Scale, r.width + 6 * Scale, r.height + 6 * Scale), WithA(primaryStyle ? Yellow : Pink, 0.45f * appear));
        bool clicked = GUI.Button(r, label, st);
        GUI.color = keep;
        if (clicked) AudioManager.PlayUI(ProcAudio.Click, 0.8f);
        return clicked;
    }

    private static GUIStyle MakeButton(Color fill, Color hover, Color txt)
    {
        var st = new GUIStyle(GUI.skin.button) { font = Headline, alignment = TextAnchor.MiddleCenter, border = new RectOffset(0, 0, 0, 0) };
        st.normal.background = Solid(fill);
        st.hover.background = Solid(hover);
        st.active.background = Solid(hover * 0.85f);
        st.focused.background = st.normal.background;
        st.normal.textColor = st.hover.textColor = st.active.textColor = st.focused.textColor = txt; st.hover.textColor = st.normal.textColor;
        return st;
    }

    private static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        c.a = 1f;
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
