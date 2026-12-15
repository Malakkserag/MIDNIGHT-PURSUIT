using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Brightness setting (OPTIONS → DISPLAY) for the whole picture.
///
/// It works like a camera's exposure: a global URP post-processing Volume with a Color Adjustments
/// "Post Exposure" override brightens or darkens every pixel on screen. The first version changed
/// the scene's ambient light colours instead, but that had no visible effect: URP uses the ambient
/// light that was baked into the scene, so changing the colours at runtime did nothing.
/// RaceHUD adds this component automatically.
/// </summary>
public class SceneBrightness : MonoBehaviour
{
    private ColorAdjustments adjust;
    private float applied = -1f;

    /// <summary>Brightness setting (0..1) → exposure in stops (-0.6 .. +3, default about +1.2 = 2.3x, which makes up for the tone mapping).</summary>
    public static float ExposureStops => Mathf.Lerp(-0.6f, 3.0f, GameSettings.Brightness) + ModeOffsetStops;

    /// <summary>
    /// Extra exposure for the current mode. The tone mapping and contrast below darken mid-tones, so the
    /// default exposure is raised to keep the night city as bright as before; the sunlit Knockout is
    /// already bright, so it sets this to a negative value.
    /// </summary>
    public static float ModeOffsetStops { get; set; }

    private void Awake()
    {
        ModeOffsetStops = 0f; // each scene load starts at the normal (city) brightness
        var go = new GameObject("BrightnessVolume");
        go.transform.SetParent(transform, false);
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f; // wins over any other volume in the scene
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        adjust = volume.profile.Add<ColorAdjustments>(true);
        adjust.postExposure.overrideState = true;
        // A little more contrast and colour so the scene doesn't look washed out and flat.
        adjust.contrast.Override(8f);
        adjust.saturation.Override(12f);

        // Bloom: bright things (headlights, street lights, sirens, neon, glossy highlights) glow softly.
        Bloom bloom = volume.profile.Add<Bloom>(true);
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(0.7f);
        bloom.scatter.Override(0.65f);

        // Tone mapping keeps very bright highlights from turning into flat white patches.
        Tonemapping tone = volume.profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.Neutral);

        // Slightly darker screen edges draw the eye to the car in the middle.
        Vignette vignette = volume.profile.Add<Vignette>(true);
        vignette.intensity.Override(0.18f);
        vignette.smoothness.Override(0.45f);
    }

    private void Update()
    {
        // Post-processing must be on for the camera, or volumes have no effect.
        Camera cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null && !data.renderPostProcessing) data.renderPostProcessing = true;
        }

        float stops = ExposureStops;
        if (Mathf.Approximately(stops, applied)) return;
        applied = stops;
        adjust.postExposure.value = stops;
    }
}
