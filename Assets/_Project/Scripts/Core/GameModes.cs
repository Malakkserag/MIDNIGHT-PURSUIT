using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The list of game modes shown on the mode select screen.
/// Each mode (except Chase, which runs in the current scene) lives in its own scene.
/// A mode becomes playable automatically once its scene is added to Build Settings
/// (File → Build Profiles → Scene List); until then it shows "COMING SOON".
/// </summary>
public static class GameModes
{
    public enum Mode { Chase, Race, Police, Knockout }

    public struct Info
    {
        public Mode mode;
        public string title;
        public string description;
        public string scene; // null = runs in the current scene
        public Color color;
    }

    /// <summary>The main city scene: the Chase and the Knockout both run in it.</summary>
    public const string CityScene = "City_Chase";

    public static readonly Info[] All =
    {
        new Info
        {
            mode = Mode.Chase, title = "CHASE",
            description = "Three police cars are hunting you.\nEscape for as long as you can.",
            scene = CityScene, color = new Color(1f, 0.25f, 0.25f),
        },
        new Info
        {
            mode = Mode.Race, title = "RACE",
            description = "3 - 2 - 1 - GO! Beat the other\ncars to the finish line.",
            scene = "Mode_Race", color = new Color(1f, 0.82f, 0.05f),
        },
        new Info
        {
            mode = Mode.Police, title = "YOU ARE THE POLICE",
            description = "Turn on the siren and chase\ndown the cars running away.",
            scene = "Mode_Police", color = new Color(0.25f, 0.55f, 1f),
        },
        new Info
        {
            mode = Mode.Knockout, title = "KNOCKOUT",
            description = "Push the other cars off the\nplatform. Last car standing wins.",
            scene = CityScene, color = new Color(1f, 0.3f, 0.8f), // runs in the city scene (KnockoutMode)
        },
    };

    /// <summary>The mode being played right now.</summary>
    public static Mode Current { get; private set; } = Mode.Chase;

    /// <summary>Playable if it runs in the scene we're in, or its scene is in Build Settings.</summary>
    public static bool IsAvailable(Info info) =>
        string.IsNullOrEmpty(info.scene) || info.scene == SceneManager.GetActiveScene().name ||
        Application.CanStreamedLevelBeLoaded(info.scene);

    /// <summary>Starts the chosen mode: in this scene for Chase, otherwise loads the mode's scene.</summary>
    public static void Start(Info info)
    {
        if (!IsAvailable(info)) return;
        Current = info.mode;
        // Already in the right scene (e.g. Chase from the city's menu): just start playing.
        // Otherwise load the mode's scene (e.g. Chase chosen from the race scene's menu goes back to the city).
        if (string.IsNullOrEmpty(info.scene) || info.scene == SceneManager.GetActiveScene().name)
        {
            GameState.StartGame();
            return;
        }
        GameState.StartOnNextLoad();
        Time.timeScale = 1f;
        SceneManager.LoadScene(info.scene);
    }
}
