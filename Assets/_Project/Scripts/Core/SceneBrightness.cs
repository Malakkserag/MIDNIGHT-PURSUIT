using UnityEngine;

/// <summary>
/// Makes the night scene brighter (or darker) from the Brightness setting in OPTIONS → DISPLAY.
/// It scales the scene's ambient light (the light that reaches every surface, even in shadow)
/// and, less strongly, the directional "moon" light. The original values are remembered, so the
/// setting can be changed any time without the light building up.
/// RaceHUD adds this component automatically.
/// </summary>
public class SceneBrightness : MonoBehaviour
{
    private Color ambient, sky, equator, ground;
    private Light[] directional;
    private float[] baseIntensity;
    private float applied = -1f;

    /// <summary>Brightness setting (0..1) → light multiplier (0.7x .. 3.5x, default 2.1x).</summary>
    public static float Factor => Mathf.Lerp(0.7f, 3.5f, GameSettings.Brightness);

    private void Awake()
    {
        ambient = RenderSettings.ambientLight;
        sky = RenderSettings.ambientSkyColor;
        equator = RenderSettings.ambientEquatorColor;
        ground = RenderSettings.ambientGroundColor;

        var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        directional = System.Array.FindAll(lights, l => l.type == LightType.Directional);
        baseIntensity = new float[directional.Length];
        for (int i = 0; i < directional.Length; i++) baseIntensity[i] = directional[i].intensity;
    }

    private void Update()
    {
        float f = Factor;
        if (Mathf.Approximately(f, applied)) return;
        applied = f;

        RenderSettings.ambientLight = ambient * f;
        RenderSettings.ambientSkyColor = sky * f;
        RenderSettings.ambientEquatorColor = equator * f;
        RenderSettings.ambientGroundColor = ground * f;
        // The moon light changes less, so shadows still look like night.
        float moon = Mathf.Lerp(1f, f, 0.5f);
        for (int i = 0; i < directional.Length; i++)
            if (directional[i] != null) directional[i].intensity = baseIntensity[i] * moon;
    }
}
