using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AeroForge.Editor
{
    /// <summary>Creates a directly installable ARM64 APK for Android testing.</summary>
    public static class AndroidBuild
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string OutputPath = "build/Android/AeroForge.apk";
        private const string ApplicationIdentifier = "com.aeroforge.game";

        public static void BuildApk()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Scene scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            bool hasBootstrap = false;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.GetComponent<AeroForge.GameBootstrap>() != null)
                {
                    hasBootstrap = true;
                    break;
                }

            if (!hasBootstrap)
                new GameObject("AeroForge Bootstrap").AddComponent<AeroForge.GameBootstrap>();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new Exception("Could not save startup scene: " + ScenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            string versionPath = Path.GetFullPath("VERSION");
            if (!File.Exists(versionPath)) throw new Exception("VERSION file is missing.");
            string version = File.ReadAllText(versionPath).Trim();
            if (string.IsNullOrEmpty(version)) throw new Exception("VERSION file is empty.");

            string[] parts = version.Split('.');
            int major, minor, patch;
            if (parts.Length != 3 ||
                !int.TryParse(parts[0], out major) ||
                !int.TryParse(parts[1], out minor) ||
                !int.TryParse(parts[2], out patch))
                throw new Exception("VERSION must use MAJOR.MINOR.PATCH format.");

            int versionCode = major * 100000 + minor * 1000 + patch;
            PlayerSettings.productName = "AeroForge";
            PlayerSettings.companyName = "AeroForge";
            PlayerSettings.bundleVersion = version;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, ApplicationIdentifier);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.bundleVersionCode = versionCode;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { GraphicsDeviceType.OpenGLES3 });

            // APK is used for direct device installation. The default Unity debug
            // keystore signs this build; Play Store releases need a private upload key.
            EditorUserBuildSettings.buildAppBundle = false;

            string output = Path.GetFullPath(OutputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            });

            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Android APK build failed: " + report.summary.result);
            if (!File.Exists(output))
                throw new Exception("APK was not created: " + output);

            Debug.Log("AeroForge Android APK created: " + output +
                      " | Version: " + version + " | Version code: " + versionCode);
        }
    }
}