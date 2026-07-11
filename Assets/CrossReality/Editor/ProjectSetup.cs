using System.IO;
using CrossReality.AI;
using CrossReality.App;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrossReality.Editor
{
    /// <summary>Creates the starter scene and makes the desktop build, from the menu or from CI.</summary>
    public static class ProjectSetup
    {
        private const string ScenePath = "Assets/CrossReality/Scenes/Arena.unity";

        [MenuItem("Cross Reality/Create starter scene")]
        public static void CreateStarterScene()
        {
            if (File.Exists(ScenePath))
            {
                Debug.Log($"{ScenePath} already exists, so it was left alone.");
                return;
            }

            // Default objects are a camera tagged MainCamera and a directional light.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Arena floor";
            floor.transform.localScale = new Vector3(12f, 0.05f, 12f);
            floor.transform.position = new Vector3(0f, -0.05f, 0f);

            var match = new GameObject("Match");
            match.AddComponent<MatchDriver>();
            floor.transform.SetParent(match.transform, true);

            var camera = Camera.main.transform;
            camera.position = new Vector3(0f, 7f, -10f);
            camera.LookAt(Vector3.zero);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"Created {ScenePath}. Press Play.");
        }

        [MenuItem("Cross Reality/Create training scene")]
        public static void CreateTrainingScene()
        {
            const string path = "Assets/CrossReality/Scenes/Training.unity";
            if (File.Exists(path))
            {
                Debug.Log($"{path} already exists, so it was left alone.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Training").AddComponent<TrainingRunner>();
            EditorSceneManager.SaveScene(scene, path);
        }

        /// <summary>Called by CI. GameCI passes the target and output path as command line arguments.</summary>
        public static void BuildFromCommandLine()
        {
            CreateStarterScene();

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Argument("-customBuildPath"),
                target = (BuildTarget)System.Enum.Parse(typeof(BuildTarget), Argument("-buildTarget")),
                options = BuildOptions.StrictMode,
            };

            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException($"Build failed with {report.summary.totalErrors} errors.");
            }
        }

        private static string Argument(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            var index = System.Array.IndexOf(args, name);
            if (index < 0 || index + 1 >= args.Length) throw new BuildFailedException($"Missing argument {name}.");
            return args[index + 1];
        }
    }
}
