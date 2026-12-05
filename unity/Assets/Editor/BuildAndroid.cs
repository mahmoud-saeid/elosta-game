// Android build entry point for game-ci.
// Sets the player settings this project needs (64-bit ARM, IL2CPP, GLES3 only),
// makes sure the build scene exists, then builds the APK to the path game-ci asks for.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Elosta
{
    public static class BuildAndroid
    {
        const string ScenePath = "Assets/Scenes/Empty.unity";

        public static void Build()
        {
            ConfigurePlayer();
            EnsureScene();
            EnsureTextureFormats();

            // the list of narration moments, so the script can be written against the game itself
            try
            {
                string manifest = NarrationManifest.WriteTo(Path.GetFullPath("narration_events.txt"));
                Console.WriteLine("[elosta] narration manifest " + manifest);
                Console.WriteLine(NarrationManifest.Text());
            }
            catch (Exception ex) { Console.WriteLine("[elosta] narration manifest failed: " + ex.Message); }

            string scenePath = GetArg("-scene") ?? ScenePath;
            if (!File.Exists(scenePath)) throw new Exception("[elosta] scene not found: " + scenePath);
            Console.WriteLine("[elosta] building scene " + scenePath);

            string buildPath = GetArg("-buildPath") ?? GetArg("-customBuildPath") ?? "build/Android/elosta.apk";
            string full = Path.GetFullPath(buildPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = full,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            Console.WriteLine("[elosta] result=" + s.result + " size=" + s.totalSize + " path=" + full);

            if (s.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }

        // Unity will import a texture uncompressed, with no warning, when the requested block
        // format cannot be used (a 6x6 block does not divide 2048, and mips need a power of two).
        // That silently cost 470 MB in an earlier build, so every texture this project owns is
        // checked and re-imported here, and the result of each check is printed.
        static void EnsureTextureFormats()
        {
            string[] roots = { "Assets/Game/v2", "Assets/Game/tex", "Assets/Game/kit", "Assets/Game/trees" };
            int fixedCount = 0, seen = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", roots))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                seen++;
                var want = ModelTextureImport.FormatFor(path);
                int wantMax = ModelTextureImport.MaxFor(path);
                var now = ti.GetPlatformTextureSettings("Android");
                if (!now.overridden || now.format != want || now.maxTextureSize != wantMax)
                {
                    ModelTextureImport.Apply(ti, path);
                    ti.SaveAndReimport();
                    fixedCount++;
                    now = ti.GetPlatformTextureSettings("Android");
                }
                Console.WriteLine("[elosta] tex " + path + " over=" + now.overridden + " fmt=" + now.format
                                  + " max=" + now.maxTextureSize);
            }
            Console.WriteLine("[elosta] texture formats: " + seen + " checked, " + fixedCount + " re-imported");
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Elosta";
            PlayerSettings.productName = "Elosta";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.elosta.game");
            PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_Standard);

            // GLES3 only. This device's PowerVR driver crashes in the Vulkan path, so Vulkan must not be in the list.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.forceInternetPermission = false;
            EditorUserBuildSettings.buildAppBundle = false;
            AssetDatabase.SaveAssets();
        }

        static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) return args[i + 1];
            }
            return null;
        }
    }
}
