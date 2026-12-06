using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CPR.Editor
{
    /// <summary>
    /// Helper for building the Android (PICO 4) release APK from Unity Editor menu or CLI batchmode.
    /// </summary>
    public static class AndroidBuildHelper
    {
        private const string DefaultOutputRelativePath = "Build/VR_CPR_Training.apk";

        [MenuItem("CPR/Build PICO 4 APK")]
        public static void BuildApk()
        {
            EnvConfigSync.SyncFromEnv(refreshAssetDatabase: true);

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outputPath = Path.GetFullPath(Path.Combine(projectRoot ?? ".", DefaultOutputRelativePath));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");

            string[] scenes = GetEnabledBuildScenes();
            if (scenes.Length == 0)
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" };
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[AndroidBuildHelper] Build succeeded: {outputPath} ({summary.totalSize} bytes, {summary.totalTime.TotalSeconds:F1}s)");
                if (Application.isBatchMode)
                    EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"[AndroidBuildHelper] Build failed: {summary.result} (errors: {summary.totalErrors}, warnings: {summary.totalWarnings})");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }

        private static string[] GetEnabledBuildScenes()
        {
            var scenes = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    scenes.Add(scene.path);
            }
            return scenes.ToArray();
        }
    }
}
