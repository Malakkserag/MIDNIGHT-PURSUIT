using UnityEngine;

/// <summary>
/// Race version of the minimap (top-right corner). Instead of the whole city it shows only the
/// race area: the start grid and every checkpoint, plus a margin. Also shows the checkpoints
/// (the player's next one blinks) and every racer: player = cyan arrow, rivals = orange.
///
/// Based on the shared Minimap (copied, not changed). Like that one, it renders the map once
/// at startup from a top-down camera, so it costs almost nothing.
/// RaceManager adds it automatically.
/// </summary>
public class RaceMinimap : MonoBehaviour
{
    [Tooltip("Minimap width/height as a fraction of screen height.")]
    [Range(0.1f, 0.5f)][SerializeField] private float sizeOfScreen = 0.28f;
    [SerializeField] private int margin = 16;
    [SerializeField] private int textureSize = 1024;
    [Tooltip("Brightens the dark night map so streets are readable.")]
    [SerializeField] private float mapBrightness = 2.5f;
    [Tooltip("Extra metres shown around the race area.")]
    [SerializeField] private float areaMargin = 60f;

    private Camera mapCamera;
    private RenderTexture mapTexture;
    private int framesRendered;
    private Texture2D white;
    private RaceManager race;

    private void Start()
    {
        race = RaceManager.Instance;
        white = Texture2D.whiteTexture;
        if (race == null) { enabled = false; return; }

        Bounds area = RaceArea();
        float half = Mathf.Max(area.extents.x, area.extents.z) + areaMargin;

        mapTexture = new RenderTexture(textureSize, textureSize, 24) { name = "RaceMinimapRT" };
        var go = new GameObject("RaceMinimapCamera");
        go.transform.SetParent(transform, false);
        mapCamera = go.AddComponent<Camera>();
        mapCamera.orthographic = true;
        mapCamera.orthographicSize = half;
        mapCamera.transform.position = new Vector3(area.center.x, area.center.y + 300f, area.center.z);
        mapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // north (+Z) is up on the map
        mapCamera.nearClipPlane = 1f;
        mapCamera.farClipPlane = 700f;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = new Color(0.02f, 0.02f, 0.05f);
        mapCamera.targetTexture = mapTexture;
        mapCamera.depth = -10;
    }

    /// <summary>The box around the start grid slots and all checkpoints.</summary>
    private Bounds RaceArea()
    {
        bool any = false;
        Bounds b = new Bounds(race.PlayerCar != null ? race.PlayerCar.transform.position : Vector3.zero, Vector3.zero);
        void Add(Vector3 p) { if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }

        if (race.StartGrid != null)
            for (int i = 0; i < race.StartGrid.SlotCount; i++) Add(race.StartGrid.GetSlot(i).position);
        if (race.Route != null)
            foreach (RaceCheckpoint cp in race.Route.Checkpoints) Add(cp.transform.position);
        return b;
    }

    private void LateUpdate()
    {
        // Let the camera render a couple of frames, then switch it off: the map is static.
        if (mapCamera != null && mapCamera.enabled && ++framesRendered > 2) mapCamera.enabled = false;
    }

    private void OnDestroy()
    {
        if (mapTexture != null) mapTexture.Release();
    }

    private void OnGUI()
    {
        if (mapTexture == null || mapCamera == null) return;
        if (GameState.Current == GameState.State.Menu) return; // the start menu has the screen

        float screenSize = Screen.height * sizeOfScreen;
        Rect r = new Rect(Screen.width - screenSize - margin, margin, screenSize, screenSize);

        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), white);
        GUI.color = new Color(mapBrightness, mapBrightness, mapBrightness, 1f);
        GUI.DrawTexture(r, mapTexture, ScaleMode.StretchToFill, false);
        GUI.color = Color.white;

        // Checkpoints: small squares, the player's next one big and blinking, finish = white.
        RaceCheckpoint next = race.PlayerCar != null ? race.Route.NextCheckpoint(race.PlayerCar) : null;
        foreach (RaceCheckpoint cp in race.Route.Checkpoints)
        {
            bool isNext = cp == next;
            if (isNext && Mathf.Repeat(Time.time * 2f, 1f) > 0.6f) continue; // blink
            Color c = cp.IsFinishLine ? Color.white : new Color(0.2f, 0.9f, 1f, isNext ? 1f : 0.5f);
            DrawMarker(MapPoint(cp.transform.position, r), cp.transform.eulerAngles.y, isNext ? 9f : 5f, c, false);
        }

        // Racers: rivals first, player on top.
        foreach (SimpleCarController car in race.Racers)
            if (car != null && car != race.PlayerCar)
                DrawMarker(MapPoint(car.transform.position, r), car.transform.eulerAngles.y, 7f, new Color(1f, 0.55f, 0.1f), false);
        if (race.PlayerCar != null)
            DrawMarker(MapPoint(race.PlayerCar.transform.position, r), race.PlayerCar.transform.eulerAngles.y, 9f, Color.cyan, true);
    }

    private Vector2 MapPoint(Vector3 world, Rect r)
    {
        Vector3 vp = mapCamera.WorldToViewportPoint(world);
        vp.x = Mathf.Clamp01(vp.x); // off the map: stick to the edge
        vp.y = Mathf.Clamp01(vp.y);
        return new Vector2(r.x + vp.x * r.width, r.y + (1f - vp.y) * r.height);
    }

    private void DrawMarker(Vector2 pos, float yaw, float size, Color color, bool withArrow)
    {
        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(yaw, pos);
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(pos.x - size / 2 - 1, pos.y - size / 2 - 1, size + 2, size + 2), white);
        GUI.color = color;
        GUI.DrawTexture(new Rect(pos.x - size / 2, pos.y - size / 2, size, size), white);
        if (withArrow) GUI.DrawTexture(new Rect(pos.x - 1.5f, pos.y - size / 2 - 6, 3, 6), white);
        GUI.color = Color.white;
        GUI.matrix = old;
    }
}
