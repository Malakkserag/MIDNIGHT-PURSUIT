using UnityEngine;

/// <summary>
/// Background music for Police mode. Loops during the round and fades out when the round ends.
/// Put it on the PoliceMode object and drag a music file (mp3/ogg/wav) into "Music".
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class PoliceMusic : MonoBehaviour
{
    [SerializeField] private AudioClip music;
    [Range(0f, 1f)][SerializeField] private float volume = 0.35f;
    [Tooltip("Seconds to fade out at the end of the round.")]
    [SerializeField] private float fadeOutTime = 2f;

    private AudioSource source;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.clip = music;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D: same volume everywhere
        source.volume = volume;
    }

    private void Start()
    {
        if (music != null) source.Play();
        else Debug.LogWarning("PoliceMusic: drag a music file into 'Music'.", this);
    }

    private void Update()
    {
        if (!source.isPlaying) return;
        // Round over: fade out. (Menu/pause just keep playing.)
        if (GameState.Current == GameState.State.Busted)
        {
            source.volume = Mathf.MoveTowards(source.volume, 0f, volume / Mathf.Max(fadeOutTime, 0.01f) * Time.unscaledDeltaTime);
            if (source.volume <= 0f) source.Stop();
        }
    }
}
