using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Driving effects, all built in code:
/// - SKID MARKS: two dark trails on the road behind the rear wheels while the tyres slide (drifting
///   with the handbrake, sliding sideways, or braking hard). A TrailRenderer lies flat on the road
///   and leaves a ribbon that fades after a few seconds.
/// - TYRE SMOKE: a particle cloud from each rear wheel while sliding; more slide = more smoke.
/// - NITRO FLAMES: short, fast orange-to-blue flame particles and a flickering light from the
///   exhaust while nitro is active.
/// - POLICE LIGHT GLOW: two coloured lights low on each police car flash red/blue onto the (wet) road.
/// The player and the police get smoke and skid marks; traffic doesn't (to keep it light).
/// RaceHUD adds this component automatically.
/// </summary>
public class CarEffects : MonoBehaviour
{
    private readonly HashSet<int> done = new HashSet<int>();
    private float nextScan;
    private static Material skidMat, smokeMat, flameMat;
    private static Texture2D softDot;

    private void Update()
    {
        if (Time.time < nextScan) return;
        nextScan = Time.time + 0.5f;
        foreach (SimpleCarController c in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
        {
            if (!done.Add(c.GetInstanceID())) continue;
            if (c.GetComponent<TrafficCar>() != null) continue;
            Transform old = c.transform.Find("CarFX");
            if (old != null) Destroy(old.gameObject); // copied from another car by Instantiate
            c.gameObject.AddComponent<CarFx>().Setup(c);
        }
    }

    // ------------------------------------------------------------------ shared materials

    /// <summary>A soft round dot (white in the middle, transparent at the edge) for smoke and flames.</summary>
    public static Texture2D SoftDot()
    {
        if (softDot != null) return softDot;
        const int N = 64;
        softDot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                float a = Mathf.Clamp01(1f - d);
                softDot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        softDot.Apply();
        return softDot;
    }

    private static Material ParticleMat(bool additive)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = new Material(sh);
        m.SetTexture("_BaseMap", SoftDot());
        m.SetFloat("_Surface", 1f);                          // transparent
        m.SetFloat("_Blend", additive ? 2f : 0f);            // 2 = additive, 0 = alpha
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        return m;
    }

    public static Material SkidMat => skidMat != null ? skidMat : skidMat = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.02f, 0.02f, 0.02f, 0.65f) };
    public static Material SmokeMat => smokeMat != null ? smokeMat : smokeMat = ParticleMat(false);
    public static Material FlameMat => flameMat != null ? flameMat : flameMat = ParticleMat(true);
}
