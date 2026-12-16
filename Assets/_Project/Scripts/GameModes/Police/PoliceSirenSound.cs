using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Siren SOUND for the player's police car (CarAudio only plays sirens on AI police).
/// Uses the game's generated sounds: WAIL normally, YELP when the fleeing car is close.
/// H toggles the siren on/off. Stops when the round ends.
/// Put it on PlayerPolice (next to PoliceSiren).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class PoliceSirenSound : MonoBehaviour
{
    [Range(0f, 1f)][SerializeField] private float volume = 0.3f;
    [Tooltip("Switch to the fast YELP when the fleeing car is closer than this (m).")]
    [SerializeField] private float yelpDistance = 40f;
    [SerializeField] private bool sirenOn = true;

    private AudioSource source;
    private FleeingCarSpawner spawner;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // the camera follows this car, so play it 2D
        source.volume = volume;
    }

    private void Update()
    {
        if (ToggleKeyPressed()) sirenOn = !sirenOn;

        bool shouldPlay = sirenOn && GameState.IsPlaying;
        if (!shouldPlay)
        {
            if (source.isPlaying) source.Stop();
            return;
        }

        if (spawner == null) spawner = FindAnyObjectByType<FleeingCarSpawner>();
        FleeingCar car = spawner != null ? spawner.CurrentCar : null;
        bool close = car != null && !car.IsArrested
                     && Vector3.Distance(car.transform.position, transform.position) < yelpDistance;

        AudioClip wanted = close ? ProcAudio.SirenYelp : ProcAudio.Siren;
        if (source.clip != wanted || !source.isPlaying)
        {
            source.clip = wanted;
            source.volume = volume;
            source.Play();
        }
    }

    private static bool ToggleKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.H);
#endif
    }
}
