using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

// When the project is opened for the first time (no Library folder yet) Unity shows an empty
// "Untitled" scene with a blue background. This opens our arena scene instead.
[InitializeOnLoad]
public static class OpenArenaOnStart
{
    private const string Arena = "Assets/Game/Arena.unity";

    static OpenArenaOnStart()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Arena)) return;
            var active = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty) EditorSceneManager.OpenScene(Arena);
        };
    }
}
