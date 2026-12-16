using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// XP for the Chase and the Knockout. A mode builds a list of lines ("ESCAPE TIME 42s  +420 XP"),
/// calls Award() once when the run ends (adds the total to the session's XP), and the
/// result screen draws the lines with DrawPanel(): they slide in one by one, then the TOTAL counts up.
/// </summary>
public class XPReward
{
    /// <summary>All XP earned in this session, in every mode. Kept in memory only: it starts again from
    /// level 1 every time the game starts (every Play in Unity).</summary>
    public static int CareerXP { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnStart()
    {
        CareerXP = 0;
        PlayerPrefs.DeleteKey("MidnightPursuit.CareerXP"); // the old saved value from earlier builds
    }

    /// <summary>Level from career XP: every level needs 500 XP more than the one before.</summary>
    public static int Level(int xp)
    {
        int level = 1, need = 1000;
        while (xp >= need) { xp -= need; level++; need += 500; }
        return level;
    }

    private readonly List<(string label, int xp, Color color)> lines = new List<(string, int, Color)>();
    public int Total { get; private set; }
    private bool awarded;
    private int levelBefore, levelAfter;

    public void Add(string label, int xp, Color color)
    {
        lines.Add((label, xp, color));
        Total += xp;
    }

    /// <summary>Saves the XP once (safe to call again).</summary>
    public void Award()
    {
        if (awarded) return;
        awarded = true;
        levelBefore = Level(CareerXP);
        CareerXP += Total;
        levelAfter = Level(CareerXP);
    }

    /// <summary>The XP card. t = seconds since the result screen opened; start = when the panel begins to appear.</summary>
    public void DrawPanel(Rect card, float t, float start)
    {
        float s = NeonUI.Scale;
        float a = NeonUI.Appear(t, start, 0.35f);
        if (a <= 0f) return;
        NeonUI.Card(card, NeonUI.Green, a);
        float rowH = 34 * s, y = card.y + 16 * s;
        NeonUI.Outlined(new Rect(card.x + 20 * s, y, card.width - 40 * s, 28 * s), "XP EARNED", NeonUI.Head(20, TextAnchor.MiddleLeft), NeonUI.WithA(NeonUI.Muted, a), 1.5f);
        y += 32 * s;
        for (int i = 0; i < lines.Count; i++)
        {
            float ai = NeonUI.Appear(t, start + 0.2f + i * 0.2f);
            Rect row = new Rect(card.x + 20 * s + (1f - ai) * 40 * s, y + i * rowH, card.width - 40 * s, rowH);
            NeonUI.Outlined(row, lines[i].label, NeonUI.Head(22, TextAnchor.MiddleLeft), NeonUI.WithA(Color.white, ai));
            NeonUI.Outlined(row, $"+{lines[i].xp} XP", NeonUI.Head(22, TextAnchor.MiddleRight), NeonUI.WithA(lines[i].color, ai));
        }
        y += lines.Count * rowH + 6 * s;
        float tStart = start + 0.3f + lines.Count * 0.2f;
        float at = NeonUI.Appear(t, tStart, 0.3f);
        NeonUI.Fill(new Rect(card.x + 20 * s, y, card.width - 40 * s, 2 * s), NeonUI.WithA(NeonUI.Muted, at));
        int shown = Mathf.RoundToInt(Total * Mathf.Clamp01((t - tStart) / 0.8f));
        Rect tot = new Rect(card.x + 20 * s, y + 6 * s, card.width - 40 * s, 48 * s);
        NeonUI.Outlined(tot, "TOTAL", NeonUI.Head(32, TextAnchor.MiddleLeft), NeonUI.WithA(Color.white, at), 2f);
        NeonUI.Outlined(tot, $"{shown} XP", NeonUI.Head(38, TextAnchor.MiddleRight), NeonUI.WithA(NeonUI.Green, at), 3f);
        float al = NeonUI.Appear(t, tStart + 0.9f);
        string lvl = levelAfter > levelBefore ? $"LEVEL UP!  LEVEL {levelAfter}" : $"LEVEL {Level(CareerXP)}   -   {CareerXP} XP";
        NeonUI.Outlined(new Rect(card.x, y + 58 * s, card.width, 28 * s), lvl, NeonUI.Head(20),
            NeonUI.WithA(levelAfter > levelBefore ? NeonUI.Gold : NeonUI.Muted, al), 1.5f);
    }

    /// <summary>Height DrawPanel needs for the current lines.</summary>
    public float Height => (16 + 32 + lines.Count * 34 + 6 + 58 + 40) * NeonUI.Scale;
}
