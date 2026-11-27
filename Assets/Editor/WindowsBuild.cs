using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AeroForge.Editor
{
    /// <summary>Creates a startup scene with the game bootstrap and builds the Windows x64 player.</summary>
    public static class WindowsBuild
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string OutputPath = "build/StandaloneWindows64/AeroForge.exe";

        public static void Build()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Scene scene;
            if (File.Exists(ScenePath))
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            bool hasBootstrap = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<AeroForge.GameBootstrap>() != null)
                {
                    hasBootstrap = true;
                    break;
                }
            }

            if (!hasBootstrap)
            {
                GameObject bootstrap = new GameObject("AeroForge Bootstrap");
                bootstrap.AddComponent<AeroForge.GameBootstrap>();
            }

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new Exception("Could not save startup scene: " + ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "AeroForge";
            PlayerSettings.companyName = "AeroForge";
            string versionPath = Path.GetFullPath("VERSION");
            if (!File.Exists(versionPath))
                throw new Exception("VERSION file is missing: " + versionPath);
            string version = File.ReadAllText(versionPath).Trim();
            if (string.IsNullOrEmpty(version))
                throw new Exception("VERSION file is empty.");
            PlayerSettings.bundleVersion = version;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;

            string absoluteOutputPath = Path.GetFullPath(OutputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(absoluteOutputPath));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = absoluteOutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Windows build failed: " + report.summary.result +
                                    ". See the Unity build log for details.");
            Debug.Log("AeroForge Windows build created: " + absoluteOutputPath);
        }
    }
}