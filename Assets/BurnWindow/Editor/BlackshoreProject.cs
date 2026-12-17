using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BurnWindow.Editor
{
    public static class BlackshoreProject
    {
        private const string ScenePath = "Assets/BurnWindow/Scenes/BlackshoreRun.unity";
        private const string BuildPath = "Builds/RingRunners OSR/RingRunners OSR.exe";
        private const string MenuScene = "Assets/BurnWindow/Scenes/CourseSelection.unity";
        private const string CityScene = "Assets/BurnWindow/Scenes/VesperDome.unity";
        private const string ProvingGroundScene = "Assets/BurnWindow/Scenes/Proving Ground.unity";
        private const string GroundScene = "Assets/BurnWindow/Scenes/CopperRidgeRun.unity";
        private const string SwitchyardScene = "Assets/BurnWindow/Scenes/SwitchyardCut.unity";
        private const string KestrelScene = "Assets/BurnWindow/Scenes/KestrelTransferLoop.unity";
        private const string BreakwaterScene = "Assets/BurnWindow/Scenes/BreakwaterCircuit.unity";
        private const string OrbitalScene = "Assets/BurnWindow/Scenes/RedMeridianSprint.unity";
        [MenuItem(GameProfile.Title + "/Open Course Selection")]
        public static void OpenCourseSelection()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(MenuScene);
        }

        [MenuItem(GameProfile.Title + "/Open Red Meridian Sprint")]
        public static void OpenRedMeridianSprint()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(OrbitalScene);
        }

        [MenuItem(GameProfile.Title + "/Open Blackshore Run")]
        public static void OpenBlackshoreRun()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        private static void SetUpSurface()
        {
            const string folder = "Assets/BurnWindow/Resources";
            const string path = folder + "/BlackshoreSurface.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                return;

            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/BurnWindow", "Resources");
            var material = new Material(Shader.Find("Standard"));
            material.SetFloat("_Glossiness", .14f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.black);
            AssetDatabase.CreateAsset(material, path);
        }

        [MenuItem(GameProfile.Title + "/Build Windows Game")]
        public static void PrepareAndBuild()
        {
            GraphicsSettings.defaultRenderPipeline = null;
            PlayerSettings.productName = GameProfile.Title;
            PlayerSettings.companyName = "Lift and Beyond";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            SetUpSurface();

            EnsureScene(MenuScene, "Course Selection", typeof(CourseSelectionMenu));
            EnsureScene(ScenePath, "Blackshore Run", typeof(BlackshoreTimeTrial));
            EnsureScene(OrbitalScene, "Red Meridian Sprint", typeof(RedMeridianTimeTrial));
            EnsureScene(BreakwaterScene, "Breakwater Circuit", typeof(BreakwaterRace));
            EnsureScene(KestrelScene, "Kestrel Transfer Loop", typeof(BreakwaterRace));
            EnsureScene(SwitchyardScene, "Switchyard Cut", typeof(BreakwaterRace));
            EnsureScene(GroundScene, "Copper Ridge Run", typeof(GroundTimeTrial));
            EnsureScene(CityScene, "Vesper Dome", typeof(VesperFreeRoam));
            EnsureScene(ProvingGroundScene, "Proving Ground", typeof(ProvingGround));
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScene, true),
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(OrbitalScene, true),
                new EditorBuildSettingsScene(BreakwaterScene, true),
                new EditorBuildSettingsScene(KestrelScene, true),
                new EditorBuildSettingsScene(SwitchyardScene, true),
                new EditorBuildSettingsScene(GroundScene, true),
                new EditorBuildSettingsScene(CityScene, true),
                new EditorBuildSettingsScene(ProvingGroundScene, true)
            };

            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { MenuScene, ScenePath, OrbitalScene, BreakwaterScene, KestrelScene, SwitchyardScene,
                    GroundScene, CityScene, ProvingGroundScene },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build result for {BuildPath}: {report.summary.result}.");
            string notices = Path.Combine(Path.GetDirectoryName(BuildPath), "Notices");
            Directory.CreateDirectory(notices);
            File.Copy("ThirdParty/Fonts/ds_digital.zip", Path.Combine(notices, "ds_digital.zip"), true);
            Debug.Log($"RINGRUNNERS OSR BUILD PASSED: {BuildPath}, {report.summary.totalSize} bytes.");
        }

        private static void EnsureScene(string path, string title, Type controller)
        {
            if (File.Exists(path))
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject(title, controller);
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException($"Could not save {path}.");
        }
    }
}
