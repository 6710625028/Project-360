using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CPR.Editor
{
    /// <summary>
    /// Automatically opens SampleScene when Unity launches into an empty Untitled scene
    /// (such as on a fresh clone without Library/LastSceneManagerSetup.txt) and sets Play Mode start scene.
    /// </summary>
    [InitializeOnLoad]
    public static class DefaultSceneLoader
    {
        private const string DefaultScenePath = "Assets/Scenes/SampleScene.unity";
        private const string SessionKey = "CPR_AI.CheckedDefaultSceneOnStartup";
        private const double MaxWaitSeconds = 30.0;

        private static double listenStartTime;

        static DefaultSceneLoader()
        {
            if (Application.isBatchMode || SessionState.GetBool(SessionKey, false))
            {
                return;
            }

            listenStartTime = EditorApplication.timeSinceStartup;
            EditorApplication.update -= TryOpenDefaultSceneOnStartup;
            EditorApplication.update += TryOpenDefaultSceneOnStartup;
        }

        private static void TryOpenDefaultSceneOnStartup()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.update -= TryOpenDefaultSceneOnStartup;
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (EditorApplication.timeSinceStartup - listenStartTime > MaxWaitSeconds)
                {
                    EditorApplication.update -= TryOpenDefaultSceneOnStartup;
                }
                return;
            }

            EditorApplication.update -= TryOpenDefaultSceneOnStartup;

            if (SessionState.GetBool(SessionKey, false))
            {
                return;
            }

            string scenePath = ResolveStartupScenePath();
            if (string.IsNullOrEmpty(scenePath))
            {
                SessionState.SetBool(SessionKey, true);
                return;
            }

            if (EditorSceneManager.playModeStartScene == null)
            {
                SceneAsset startSceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
                if (startSceneAsset != null)
                {
                    EditorSceneManager.playModeStartScene = startSceneAsset;
                }
            }

            SessionState.SetBool(SessionKey, true);

            if (SceneManager.sceneCount > 1)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(activeScene.path) || activeScene.isDirty)
            {
                return;
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        private static string ResolveStartupScenePath()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;

            if (File.Exists(Path.Combine(projectRoot, DefaultScenePath)))
            {
                return DefaultScenePath;
            }

            foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
            {
                if (buildScene.enabled
                    && !string.IsNullOrEmpty(buildScene.path)
                    && File.Exists(Path.Combine(projectRoot, buildScene.path)))
                {
                    return buildScene.path;
                }
            }

            return null;
        }
    }
}
