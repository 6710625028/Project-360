using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CPR.Editor
{
    /// <summary>
    /// Syncs project-root .env secrets (ThingsBoard URL and Android Keystore credentials)
    /// automatically when Unity Editor starts or before building an APK, and keeps keystore paths portable.
    /// </summary>
    [InitializeOnLoad]
    public sealed class EnvConfigSync : IPreprocessBuildWithReport
#if UNITY_ANDROID
        , IPostGenerateGradleAndroidProject
#endif
    {
        private const string ResourcesConfigRelativePath = "Assets/Resources/thingsboard_config.json";
        private const string KeystorePassPlaceholder = "YOUR_KEYSTORE_PASSWORD";
        private const string AliasPassPlaceholder = "YOUR_KEYALIAS_PASSWORD";
        private const string DefaultKeystoreFile = "user12.keystore";
        private const string LoggedKeystoreSessionKey = "CPR_AI.LoggedKeystoreSync";
        private const double MaxWaitSeconds = 30.0;

        private static double listenStartTime;

        public int callbackOrder => 0;

        static EnvConfigSync()
        {
            if (Application.isBatchMode) return;

            listenStartTime = EditorApplication.timeSinceStartup;
            EditorApplication.update -= TrySyncOnEditorIdle;
            EditorApplication.update += TrySyncOnEditorIdle;
        }

        private static void TrySyncOnEditorIdle()
        {
            if (Application.isBatchMode)
            {
                EditorApplication.update -= TrySyncOnEditorIdle;
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (EditorApplication.timeSinceStartup - listenStartTime > MaxWaitSeconds)
                {
                    EditorApplication.update -= TrySyncOnEditorIdle;
                }
                return;
            }

            EditorApplication.update -= TrySyncOnEditorIdle;
            SyncFromEnv(refreshAssetDatabase: false);
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            SyncFromEnv(refreshAssetDatabase: true);
        }

        public static void SyncFromEnv(bool refreshAssetDatabase)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            if (string.IsNullOrEmpty(projectRoot)) return;

            string envPath = Path.Combine(projectRoot, ".env");
            Dictionary<string, string> envValues = ThingsBoardBridge.ParseEnvFile(envPath);
            if (envValues.Count == 0) return;

            SyncThingsBoardConfig(envValues, projectRoot, refreshAssetDatabase);
            ApplyAndroidKeystore(envValues, projectRoot);
        }

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            if (string.IsNullOrEmpty(projectRoot) || string.IsNullOrEmpty(unityLibraryPath)) return;

            DirectoryInfo gradleRoot = Directory.GetParent(unityLibraryPath);
            if (gradleRoot == null) return;

            string launcherGradlePath = Path.Combine(gradleRoot.FullName, "launcher", "build.gradle");
            if (!File.Exists(launcherGradlePath)) return;

            Dictionary<string, string> envValues = ThingsBoardBridge.ParseEnvFile(Path.Combine(projectRoot, ".env"));
            string envKeystoreName = envValues.TryGetValue("ANDROID_KEYSTORE_NAME", out string configured) ? configured : null;
            string resolvedKeystorePath = ResolveKeystoreFullPath(projectRoot, envKeystoreName);
            if (string.IsNullOrEmpty(resolvedKeystorePath) || !File.Exists(resolvedKeystorePath)) return;

            string gradleText = File.ReadAllText(launcherGradlePath);
            string normalizedGradlePath = resolvedKeystorePath.Replace('\\', '/');
            string updatedText = Regex.Replace(
                gradleText,
                @"(storeFile\s+file\(['""])([^'""]+)(['""]\))",
                match => match.Groups[1].Value + normalizedGradlePath + match.Groups[3].Value
            );

            if (!string.Equals(gradleText, updatedText, System.StringComparison.Ordinal))
            {
                File.WriteAllText(launcherGradlePath, updatedText);
                Debug.Log($"[EnvConfigSync] Updated Gradle launcher keystore path -> {normalizedGradlePath}");
            }
        }

        private static void SyncThingsBoardConfig(Dictionary<string, string> envValues, string projectRoot, bool refreshAssetDatabase)
        {
            string serverUrl = ThingsBoardBridge.ResolveServerUrlFromEnv(envValues);
            if (string.IsNullOrEmpty(serverUrl)) return;

            string outputPath = Path.Combine(projectRoot, ResourcesConfigRelativePath);
            string escapedUrl = serverUrl.Replace("\\", "\\\\").Replace("\"", "\\\"");
            string expectedJson = "{\n  \"serverUrl\": \"" + escapedUrl + "\"\n}\n";

            if (File.Exists(outputPath) && File.ReadAllText(outputPath) == expectedJson)
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            File.WriteAllText(outputPath, expectedJson);

            if (refreshAssetDatabase)
            {
                AssetDatabase.ImportAsset(ResourcesConfigRelativePath, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static void ApplyAndroidKeystore(Dictionary<string, string> envValues, string projectRoot)
        {
            if (!envValues.TryGetValue("ANDROID_KEYSTORE_PASS", out string keystorePass)
                || string.IsNullOrWhiteSpace(keystorePass)
                || keystorePass.Contains(KeystorePassPlaceholder))
            {
                return;
            }

            string aliasPass = keystorePass;
            if (envValues.TryGetValue("ANDROID_KEYALIAS_PASS", out string customAliasPass)
                && !string.IsNullOrWhiteSpace(customAliasPass)
                && !customAliasPass.Contains(AliasPassPlaceholder))
            {
                aliasPass = customAliasPass.Trim();
            }

            PlayerSettings.Android.useCustomKeystore = true;

            string configuredKeystore = envValues.TryGetValue("ANDROID_KEYSTORE_NAME", out string keystoreName)
                ? keystoreName
                : null;
            string resolvedKeystore = ResolveKeystoreFullPath(projectRoot, configuredKeystore);
            if (!string.IsNullOrEmpty(resolvedKeystore))
            {
                PlayerSettings.Android.keystoreName = resolvedKeystore.Replace('\\', '/');
            }

            if (envValues.TryGetValue("ANDROID_KEYALIAS_NAME", out string keyaliasName)
                && !string.IsNullOrWhiteSpace(keyaliasName))
            {
                PlayerSettings.Android.keyaliasName = keyaliasName.Trim();
            }

            PlayerSettings.Android.keystorePass = keystorePass.Trim();
            PlayerSettings.Android.keyaliasPass = aliasPass;

            if (!SessionState.GetBool(LoggedKeystoreSessionKey, false))
            {
                SessionState.SetBool(LoggedKeystoreSessionKey, true);
                Debug.Log($"[EnvConfigSync] Android Keystore loaded from .env ({PlayerSettings.Android.keystoreName})");
            }
        }

        private static string ResolveKeystoreFullPath(string projectRoot, string preferredName)
        {
            string candidate = !string.IsNullOrWhiteSpace(preferredName)
                ? preferredName.Trim()
                : PlayerSettings.Android.keystoreName;

            if (string.IsNullOrWhiteSpace(candidate))
                candidate = DefaultKeystoreFile;

            if (!Path.IsPathRooted(candidate))
                return Path.GetFullPath(Path.Combine(projectRoot, candidate));

            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);

            string inProjectRoot = Path.GetFullPath(Path.Combine(projectRoot, Path.GetFileName(candidate)));
            return File.Exists(inProjectRoot) ? inProjectRoot : candidate;
        }
    }
}
