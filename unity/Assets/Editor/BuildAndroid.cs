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
            PlayerSettings.productName = "جاتا بالمصري";
            AppIcon.Apply();
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.elosta.game");
            PlayerSettings.bundleVersion = "1.5";
            PlayerSettings.Android.bundleVersionCode = 6;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_Standard);

            // GLES3 only. This device's PowerVR driver crashes in the Vulkan path, so Vulkan must not be in the list.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            ConfigureSigning();
            PlayerSettings.Android.forceInternetPermission = true;   // 1.5: the update check
            EditorUserBuildSettings.buildAppBundle = false;
            AssetDatabase.SaveAssets();
        }

        // One fixed signing key for every build.
        //
        // Until now the build ran with useCustomKeystore = false, so Unity signed each APK with a
        // debug keystore the runner generated on the spot: the certificate changed from build to
        // build (f107bbd 02:CF:32, c88a7cd 3D:92:32, 7aedb7e 9F:E6:25). Android then refused to
        // install a new APK over the previous one. The key now lives in ci/ and is used for every
        // build, so an update installs over an earlier install.
        static void ConfigureSigning()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string keystore = Environment.GetEnvironmentVariable("ELOSTA_KEYSTORE");
            if (string.IsNullOrEmpty(keystore)) keystore = Path.Combine(projectRoot, "ci", "elosta-signing.keystore");
            if (!Path.IsPathRooted(keystore)) keystore = Path.GetFullPath(keystore);
            string alias = Environment.GetEnvironmentVariable("ELOSTA_KEYALIAS");
            if (string.IsNullOrEmpty(alias)) alias = "elosta";
            string pass = Environment.GetEnvironmentVariable("ELOSTA_KEYSTORE_PASS");
            if (string.IsNullOrEmpty(pass)) pass = "ElostaCiSign2026!";

            if (!File.Exists(keystore))
            {
                Console.WriteLine("[elosta] signing: NO KEYSTORE at " + keystore
                                  + ", the build would fall back to a throwaway debug key");
                return;
            }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keystorePass = pass;
            PlayerSettings.Android.keyaliasPass = pass;
            Console.WriteLine("[elosta] signing: keystore " + keystore + " alias " + alias);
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
