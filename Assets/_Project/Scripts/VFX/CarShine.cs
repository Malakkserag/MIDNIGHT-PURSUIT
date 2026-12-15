using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Makes the cars look 3D instead of flat:
/// - Glossy paint: the car models use one matte material (smoothness 0.3, not metallic), so light
///   spread evenly over the body and the cars looked like flat 2D cut-outs. Every car body gets a
///   per-car copy of its material with high smoothness and some metallic, like real car paint, so
///   it shows sharp highlights from the street lights and headlights.
/// - Reflections: glossy paint needs something to reflect. A realtime reflection probe follows the
///   camera and captures the city around it a few times per second (low resolution, one face at a
///   time, to keep it cheap), so the cars reflect the actual street lights and buildings.
/// RaceHUD adds this component automatically.
/// </summary>
public class CarShine : MonoBehaviour
{
    [Range(0f, 1f)][SerializeField] private float paintSmoothness = 0.82f;
    [Range(0f, 1f)][SerializeField] private float paintMetallic = 0.45f;
    [SerializeField] private int probeResolution = 256;
    [SerializeField] private float probeSize = 220f;

    private ReflectionProbe probe;
    private float nextScan;
    private readonly System.Collections.Generic.HashSet<int> polished = new System.Collections.Generic.HashSet<int>();

    private void Start()
    {
        var go = new GameObject("CarReflectionProbe");
        probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces; // one cube face per frame
        probe.resolution = probeResolution;
        probe.size = Vector3.one * probeSize;
        probe.boxProjection = false;
        probe.importance = 100;          // wins over any baked probes near the player
        probe.intensity = 1.2f;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (probe != null && cam != null) probe.transform.position = cam.transform.position;

        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 1f;
        foreach (SimpleCarController car in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
        {
            if (!polished.Add(car.GetInstanceID())) continue;
            Polish(car.gameObject);
        }
    }

    private void Polish(GameObject car)
    {
        foreach (Renderer r in car.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            Material[] mats = r.materials; // per-car copies, the asset materials stay untouched
            foreach (Material m in mats)
            {
                string n = m.name.ToLowerInvariant();
                // Tyres and lights should not become shiny metal.
                if (n.Contains("wheel") || n.Contains("tyre") || n.Contains("tire") || n.Contains("light") || n.Contains("glass")) continue;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Max(m.GetFloat("_Smoothness"), paintSmoothness));
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", Mathf.Max(m.GetFloat("_Metallic"), paintMetallic));
                if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 1f);
                if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
                m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            r.materials = mats;
        }
    }
}
