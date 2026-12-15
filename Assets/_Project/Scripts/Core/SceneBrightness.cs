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

    /// <summary>Brightness setting (0..1) → exposure in stops (-1 .. +2.5, default about +0.75 = 1.7x).</summary>
    public static float ExposureStops => Mathf.Lerp(-1f, 2.5f, GameSettings.Brightness);

    private void Awake()
    {
        var go = new GameObject("BrightnessVolume");
        go.transform.SetParent(transform, false);
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f; // wins over any other volume in the scene
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        adjust = volume.profile.Add<ColorAdjustments>(true);
        adjust.postExposure.overrideState = true;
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
