using UnityEngine;

/// <summary>
/// Camera shake on crashes and police rams. Uses the common "trauma" model: every hit adds trauma
/// (0..1), the shake strength is trauma squared (small hits barely shake, big hits shake a lot), and
/// trauma fades away over time. Runs after the chase camera has positioned itself each frame.
/// RaceHUD adds this component automatically; CarAudio calls Add() when the player crashes.
/// </summary>
[DefaultExecutionOrder(10000)]
public class CameraShake : MonoBehaviour
{
    private static float trauma;
    [SerializeField] private float maxOffset = 0.45f;   // metres
    [SerializeField] private float maxTilt = 2.5f;      // degrees
    [SerializeField] private float recovery = 1.6f;     // trauma lost per second

    /// <summary>Adds a shake. amount 0..1 (0.2 = small bump, 1 = huge crash).</summary>
    public static void Add(float amount) => trauma = Mathf.Clamp01(trauma + amount);

    private void LateUpdate()
    {
        if (trauma <= 0f) return;
        Camera cam = Camera.main;
        if (cam != null && GameState.IsPlaying)
        {
            float shake = trauma * trauma;
            float t = Time.time * 25f;
            // Perlin noise instead of pure random: smooth, natural-looking shaking.
            Vector3 offset = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * 2f * maxOffset * shake;
            cam.transform.position += cam.transform.rotation * offset;
            cam.transform.rotation *= Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, t) - 0.5f) * 2f * maxTilt * shake);
        }
        trauma = Mathf.Max(0f, trauma - recovery * Time.deltaTime);
    }
}
