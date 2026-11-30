using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AeroForge.Editor
{
    /// <summary>Exports an iPhone Xcode project. Signing and TestFlight upload happen in Xcode.</summary>
    public static class IOSBuild
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string OutputPath = "build/iOS/AeroForge-iOS";
        private const string BundleIdentifier = "com.aeroforge.game";

        public static void Build()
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

            string buildNumber = Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER");
            if (string.IsNullOrWhiteSpace(buildNumber))
                buildNumber = version.Replace(".", string.Empty);

            PlayerSettings.productName = "AeroForge";
            PlayerSettings.companyName = "AeroForge";
            PlayerSettings.bundleVersion = version;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, BundleIdentifier);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.iOS.applicationDisplayName = "AeroForge";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.buildNumber = buildNumber;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;

            string output = Path.GetFullPath(OutputPath);
            if (Directory.Exists(output)) Directory.Delete(output, true);
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None
            });

            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("iOS Xcode export failed: " + report.summary.result);

            string projectFile = Path.Combine(output, "Unity-iPhone.xcodeproj", "project.pbxproj");
            if (!File.Exists(projectFile))
                throw new Exception("Unity did not create an Xcode project: " + projectFile);

            Debug.Log("AeroForge iOS Xcode project exported: " + output);
            Debug.Log("Bundle ID: " + BundleIdentifier + " | Version: " + version +
                      " | Build: " + buildNumber);
        }
    }
}