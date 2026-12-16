using UnityEngine;

/// <summary>
/// Flashes the red/blue siren lights on the player's police car.
/// (The original flashing code lives inside PoliceChaseAI, which the player's car doesn't use.)
/// Put this on the player's police car and drag Siren_Red / Siren_Blue into the two slots.
/// </summary>
public class PoliceSiren : MonoBehaviour
{
    [SerializeField] private Light redLight;
    [SerializeField] private Light blueLight;
    [SerializeField] private float flashRate = 6f;

    private void Update()
    {
        if (redLight == null || blueLight == null) return;
        bool red = Mathf.Repeat(Time.time * flashRate, 2f) < 1f;
        redLight.enabled = red;
        blueLight.enabled = !red;
    }
}
