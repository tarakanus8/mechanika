using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Lumen.Editor
{
    static class LumenScene
    {
        const string Path = "Assets/Lumen/Scenes/Lumen.unity";

        [InitializeOnLoadMethod]
        static void UseExpeditionWhenEmpty()
        {
            if (UnityEngine.Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                var scene = SceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(scene.path) && !scene.isDirty && !EditorApplication.isPlayingOrWillChangePlaymode)
                    EditorSceneManager.OpenScene(Path);
            };
        }

        [MenuItem("Lumen/Открыть сцену экспедиции")]
        static void Open()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(Path);
        }
    }
}
