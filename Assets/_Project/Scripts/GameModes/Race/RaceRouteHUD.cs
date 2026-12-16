using UnityEngine;

/// <summary>
/// Player guidance for the race route: an arrow at the top of the screen pointing to the next
/// checkpoint (with its number and distance), the next gate glowing brighter, and a big red
/// "MISSED CHECKPOINT" message when the player skips one.
/// Put it on the same object as the RaceRoute.
/// </summary>
[RequireComponent(typeof(RaceRoute))]
public class RaceRouteHUD : MonoBehaviour
{
    [Tooltip("The player's car. Leave empty to find it automatically.")]
    [SerializeField] private SimpleCarController playerCar;
    [Tooltip("How long the MISSED CHECKPOINT message stays on screen (seconds).")]
    [SerializeField] private float missedMessageTime = 2.5f;
    [Tooltip("Height of the arrow from the top of the screen (pixels at 1080p).")]
    [SerializeField] private float arrowTop = 150f;

    private RaceRoute route;
    private RaceCheckpoint highlighted;
    private float missedTimer;
    private Texture2D arrowTexture;
    private GUIStyle infoStyle, missedStyle;

    private void Awake()
    {
        route = GetComponent<RaceRoute>();
        route.CheckpointMissed += OnMissed;
    }

    private void OnDestroy()
    {
        if (route != null) route.CheckpointMissed -= OnMissed;
    }

    private void Start()
    {
        if (playerCar == null && RaceManager.Instance != null) playerCar = RaceManager.Instance.PlayerCar;
        if (playerCar == null) playerCar = FindPlayer();
        if (playerCar == null) Debug.LogWarning("RaceRouteHUD: no player car found.", this);
        foreach (RaceCheckpoint cp in route.Checkpoints) cp.SetHighlighted(false);
    }

    /// <summary>The player car is the one driven by the keyboard (not police, traffic or rivals).</summary>
    private static SimpleCarController FindPlayer()
    {
        foreach (SimpleCarController car in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
            if (car.PlayerControlled && car.GetComponent<PoliceChaseAI>() == null && car.GetComponent<RaceRival>() == null)
                return car;
        return null;
    }

    private void OnMissed(SimpleCarController car, RaceCheckpoint checkpoint)
    {
        if (car == playerCar) missedTimer = missedMessageTime;
    }

    private void Update()
    {
        if (missedTimer > 0f) missedTimer -= Time.deltaTime;

        // Make the player's next gate glow.
        RaceCheckpoint next = playerCar != null ? route.NextCheckpoint(playerCar) : null;
        if (next != highlighted)
        {
            if (highlighted != null) highlighted.SetHighlighted(false);
            if (next != null) next.SetHighlighted(true);
            highlighted = next;
        }
    }

    private void OnGUI()
    {
        if (playerCar == null || GameState.Current == GameState.State.Menu) return;
        if (infoStyle == null) CreateStyles();

        float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
        infoStyle.fontSize = Mathf.RoundToInt(22 * s);
        missedStyle.fontSize = Mathf.RoundToInt(64 * s);

        RaceCheckpoint next = route.NextCheckpoint(playerCar);
        if (next != null) DrawArrow(next, s);

        if (missedTimer > 0f)
        {
            // Blink so it grabs attention.
            bool visible = Mathf.Repeat(Time.time * 3f, 1f) < 0.7f;
            if (visible)
            {
                Rect r = new Rect(0f, Screen.height * 0.32f, Screen.width, 90f * s);
                Shadowed(r, "MISSED CHECKPOINT!", missedStyle, new Color(1f, 0.2f, 0.2f), 3f * s);
                Rect r2 = new Rect(0f, r.yMax, Screen.width, 34f * s);
                Shadowed(r2, "Go back and follow the arrow", infoStyle, Color.white, 2f * s);
            }
        }
    }

    private void DrawArrow(RaceCheckpoint next, float s)
    {
        // Angle between where the camera looks and where the checkpoint is (flat on the ground).
        Transform view = Camera.main != null ? Camera.main.transform : playerCar.transform;
        Vector3 forward = view.forward; forward.y = 0f;
        Vector3 toTarget = next.transform.position - playerCar.transform.position; toTarget.y = 0f;
        float angle = Vector3.SignedAngle(forward, toTarget, Vector3.up);

        if (arrowTexture == null) arrowTexture = BuildArrowTexture();
        float size = 70f * s;
        Vector2 centre = new Vector2(Screen.width / 2f, arrowTop * s + size / 2f);
        Rect arrowRect = new Rect(centre.x - size / 2f, centre.y - size / 2f, size, size);

        Matrix4x4 keep = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, centre);
        GUI.color = next.IsFinishLine ? Color.white : new Color(1f, 0.82f, 0.05f); // yellow, white for finish
        GUI.DrawTexture(arrowRect, arrowTexture);
        GUI.color = Color.white;
        GUI.matrix = keep;

        int total = route.Checkpoints.Count;
        string label = next.IsFinishLine ? "FINISH" : $"CHECKPOINT {next.Index + 1}/{total - 1}";
        if (route.Laps > 1) label += $"   LAP {route.CurrentLap(playerCar)}/{route.Laps}";
        label += $"   {toTarget.magnitude:0} m";
        Rect info = new Rect(0f, arrowRect.yMax + 4f * s, Screen.width, 30f * s);
        Shadowed(info, label, infoStyle, Color.white, 2f * s);
    }

    private void CreateStyles()
    {
        Font font = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Arial Black", "Arial" }, 64);
        infoStyle = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        missedStyle = new GUIStyle(infoStyle);
    }

    private static void Shadowed(Rect r, string text, GUIStyle style, Color color, float offset)
    {
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f); style.hover.textColor = style.normal.textColor;
        GUI.Label(new Rect(r.x + offset, r.y + offset, r.width, r.height), text, style);
        style.normal.textColor = color; style.hover.textColor = style.normal.textColor;
        GUI.Label(r, text, style);
    }

    /// <summary>Draws a white arrow pointing up (head + shaft) into a texture.</summary>
    private static Texture2D BuildArrowTexture()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            // y = 0 is the bottom row. Head: triangle from y=30 to the tip at y=62.
            float halfHead = (62f - y) * 0.85f;
            bool head = y >= 30 && y <= 62 && Mathf.Abs(x - 31.5f) <= halfHead;
            bool shaft = y >= 4 && y < 30 && Mathf.Abs(x - 31.5f) <= 8f;
            px[y * n + x] = head || shaft ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
