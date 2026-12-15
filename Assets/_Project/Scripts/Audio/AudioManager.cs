using UnityEngine;

/// <summary>
/// Sets up game audio at runtime: makes sure the camera has an AudioListener, gives every car a
/// CarAudio (engine / siren / crash + sparks), applies the volume settings and pauses sounds
/// while the game is paused. Also plays UI sounds (menu clicks, pickups).
/// RaceHUD adds this component automatically.
/// </summary>
public class AudioManager : MonoBehaviour
{
    private static AudioSource ui;
    private float nextScan;

    private void Awake()
    {
        ui = gameObject.AddComponent<AudioSource>();
        ui.playOnAwake = false;
        ui.spatialBlend = 0f;
        ui.ignoreListenerPause = true; // menu clicks still work while paused
        // A pause left over from the last run (e.g. stopped while paused) would mute everything.
        AudioListener.pause = false;
        // One-time fix: "Mute all sound" had been switched on by accident through an invisible click
        // area in Options, and the setting is saved, so the whole game stayed silent. Unmute once.
        const string fixKey = "MidnightPursuit.MuteFix1";
        if (PlayerPrefs.GetInt(fixKey, 0) == 0)
        {
            GameSettings.Muted = false;
            PlayerPrefs.SetInt(fixKey, 1);
            PlayerPrefs.Save();
        }
        EnsureListener();
        Debug.Log($"[Audio] Listener on '{(listener != null ? listener.gameObject.name : "NONE")}', " +
                  $"volume {GameSettings.ListenerVolume:0.00} (master {GameSettings.Master:0.00}, muted {GameSettings.Muted})");
    }

    /// <summary>
    /// BUG FIX ("There are no audio listeners in the scene" / no sound): the scene has no
    /// AudioListener of its own and one was only added later, and only if Camera.main was found.
    /// Now one is added straight away: on the main camera, else any active camera, else on this
    /// object; a disabled one is switched back on.
    /// </summary>
    private AudioListener listener;

    private void EnsureListener()
    {
        if (listener != null && listener.isActiveAndEnabled) return;
        foreach (AudioListener l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            if (!l.isActiveAndEnabled) l.enabled = true;
            if (l.isActiveAndEnabled) { listener = l; return; }
        }
        Camera cam = Camera.main;
        if (cam == null)
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c.isActiveAndEnabled && c.targetTexture == null) { cam = c; break; } // not the minimap camera
        listener = (cam != null ? cam.gameObject : gameObject).AddComponent<AudioListener>();
        Debug.Log($"[Audio] No active listener found, added one to '{listener.gameObject.name}'.");
    }

    private void Update()
    {
        EnsureListener();

        AudioListener.volume = GameSettings.ListenerVolume;
        AudioListener.pause = GameState.Current == GameState.State.Paused;

        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 1f;
        foreach (SimpleCarController car in FindObjectsByType<SimpleCarController>(FindObjectsSortMode.None))
            if (car.GetComponent<CarAudio>() == null) car.gameObject.AddComponent<CarAudio>();
    }

    /// <summary>Plays a 2D sound (scaled by the Effects volume).</summary>
    public static void PlayUI(AudioClip clip, float volume = 1f)
    {
        if (ui != null && clip != null) ui.PlayOneShot(clip, volume * GameSettings.Effects);
    }
}
