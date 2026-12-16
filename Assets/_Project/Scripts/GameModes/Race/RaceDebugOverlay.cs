using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Testing aid: press F1 during a race to show a list of every car with its race position,
/// the gate it is driving to, the distance to it, and what the AI is doing.
/// Press F1 again to hide it. RaceManager adds it automatically.
/// </summary>
public class RaceDebugOverlay : MonoBehaviour
{
    [SerializeField] private bool visible = false;

    private RaceManager race;
    private GUIStyle style;

    private void Start() => race = RaceManager.Instance;

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) visible = !visible;
#else
        if (Input.GetKeyDown(KeyCode.F1)) visible = !visible;
#endif
    }

    private void OnGUI()
    {
        if (!visible || race == null || race.Route == null) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
            style.normal.textColor = Color.white; style.hover.textColor = style.normal.textColor;
        }

        var racers = race.Racers;
        float lineHeight = 22f;
        Rect box = new Rect(12f, Screen.height - 40f - lineHeight * (racers.Count + 1), 760f, lineHeight * (racers.Count + 1) + 12f);
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(box.x + 8f, box.y + 4f, box.width, lineHeight), "<b>RACE DEBUG (F1)</b>   pos · car · next gate · distance · AI status", style);
        float y = box.y + 4f + lineHeight;
        foreach (SimpleCarController car in racers)
        {
            if (car == null) continue;
            RaceCheckpoint next = race.Route.NextCheckpoint(car);
            string target = next == null ? "FINISHED" : next.name;
            string dist = next == null ? "" : $"{Vector3.Distance(car.transform.position, next.transform.position):0} m";
            RaceRival ai = car.GetComponent<RaceRival>();
            string status = ai != null ? ai.Status : "(you)";
            string colour = car == race.PlayerCar ? "#40E0FF" : "#FFB040";
            GUI.Label(new Rect(box.x + 8f, y, box.width, lineHeight),
                $"<b>{race.GetPosition(car)}.</b> <color={colour}>{race.DisplayName(car)}</color>  →  {target}  {dist}   <size=13>{status}</size>", style);
            y += lineHeight;
        }
    }
}
