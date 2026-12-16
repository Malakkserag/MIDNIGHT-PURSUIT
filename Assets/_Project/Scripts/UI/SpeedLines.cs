using UnityEngine;

/// <summary>
/// Speed lines: thin white streaks rushing outwards around the edges of the screen at high speed,
/// a classic trick to make speed feel faster. Drawn with OpenGL-style immediate mode (GL.LINES) in
/// screen pixels. Each streak has a fixed angle around the screen centre and moves outwards along
/// it; when it leaves the screen it starts again near the middle ring. More speed = more, longer
/// and brighter streaks. The middle of the screen stays clear so the car is never covered.
/// RaceHUD adds this component automatically.
/// </summary>
public class SpeedLines : MonoBehaviour
{
    [SerializeField] private float startKmh = 170f;
    [SerializeField] private float fullKmh = 260f;
    [SerializeField] private int count = 70;

    private float[] angle, dist, speed;
    private SimpleCarController player;
    private float nextScan;
    private static Material mat;

    private void Start()
    {
        angle = new float[count];
        dist = new float[count];
        speed = new float[count];
        for (int i = 0; i < count; i++) Respawn(i, Random.Range(0.55f, 1.1f));
    }

    private void Respawn(int i, float d)
    {
        angle[i] = Random.Range(0f, Mathf.PI * 2f);
        dist[i] = d;
        speed[i] = Random.Range(1.2f, 2.4f);
    }

    private void Update()
    {
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 1f;
            foreach (SimpleCarController c in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
                if (c.GetComponent<PoliceChaseAI>() == null && c.GetComponent<TrafficCar>() == null && c.GetComponent<KnockoutAI>() == null && c.GetComponent<RaceRival>() == null && c.GetComponent<FleeingCar>() == null) player = c;
        }
        for (int i = 0; i < count; i++)
        {
            dist[i] += speed[i] * Time.deltaTime;
            if (dist[i] > 1.15f) Respawn(i, 0.55f);
        }
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || player == null || !GameState.IsPlaying) return;
        float kmh = Mathf.Abs(player.ForwardSpeed) * 3.6f;
        float k = Mathf.InverseLerp(startKmh, fullKmh, kmh);
        if (k <= 0f) return;

        if (mat == null)
        {
            mat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One); // additive: lines glow
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        }
        mat.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix();
        GL.Begin(GL.LINES);
        Vector2 c = new Vector2(Screen.width / 2f, Screen.height / 2f);
        float reach = new Vector2(Screen.width, Screen.height).magnitude / 2f; // centre to corner
        int shown = Mathf.RoundToInt(count * k);
        for (int i = 0; i < shown; i++)
        {
            Vector2 dir = new Vector2(Mathf.Cos(angle[i]), Mathf.Sin(angle[i]));
            float d0 = dist[i] * reach, len = (0.05f + 0.12f * k) * reach;
            Vector2 a = c + dir * d0, b = c + dir * (d0 + len);
            float alpha = 0.35f * k * Mathf.InverseLerp(0.55f, 0.8f, dist[i]); // fade in away from the centre
            GL.Color(new Color(1f, 1f, 1f, 0f));
            GL.Vertex3(a.x, a.y, 0);
            GL.Color(new Color(0.85f, 0.95f, 1f, alpha));
            GL.Vertex3(b.x, b.y, 0);
        }
        GL.End();
        GL.PopMatrix();
    }
}
