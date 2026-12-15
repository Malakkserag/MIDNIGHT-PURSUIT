using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only helper: when a .cs file in the Race folder changes on disk (for example edited by
/// Claude or in Visual Studio), Unity recompiles right away, even while the Unity window is in the
/// background. Normally Unity only notices changes when you click back into it.
/// Never recompiles during Play mode (that would reset the game): it waits until you press Stop.
/// Turn it off with: Tools → Race → Auto Compile.
/// </summary>
[InitializeOnLoad]
public static class RaceAutoCompile
{
    private const string FolderPath = "Assets/_Project/Scripts/GameModes/Race";
    private const string MenuPath = "Tools/Race/Auto Compile";
    private const string PrefKey = "MidnightPursuit.RaceAutoCompile";

    private static FileSystemWatcher watcher;
    private static volatile bool changed;
    private static double refreshAt;

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    static RaceAutoCompile()
    {
        string fullPath = Path.GetFullPath(FolderPath);
        if (!Directory.Exists(fullPath)) return;

        watcher = new FileSystemWatcher(fullPath, "*.cs") { IncludeSubdirectories = true };
        watcher.Changed += OnFileEvent;
        watcher.Created += OnFileEvent;
        watcher.Deleted += OnFileEvent;
        watcher.Renamed += (s, e) => changed = true;
        watcher.EnableRaisingEvents = true;

        EditorApplication.update += Tick;
        AssemblyReloadEvents.beforeAssemblyReload += Dispose;
    }

    // Runs on a background thread: only set a flag, Unity APIs are used in Tick.
    private static void OnFileEvent(object sender, FileSystemEventArgs e) => changed = true;

    private static void Tick()
    {
        if (!changed || !Enabled) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;

        // Wait half a second after the last change, so a file being saved in pieces compiles once.
        double now = EditorApplication.timeSinceStartup;
        if (refreshAt <= 0) { refreshAt = now + 0.5; return; }
        if (now < refreshAt) return;

        changed = false;
        refreshAt = 0;
        Debug.Log("[Race] Script changed on disk → recompiling.");
        AssetDatabase.Refresh();
    }

    private static void Dispose()
    {
        EditorApplication.update -= Tick;
        if (watcher == null) return;
        watcher.EnableRaisingEvents = false;
        watcher.Dispose();
        watcher = null;
    }

    [MenuItem(MenuPath)]
    private static void Toggle() => Enabled = !Enabled;

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }
}
