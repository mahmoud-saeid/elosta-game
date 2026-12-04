using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildTest
{
    public static void Apk()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.15f);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Empty.unity");
        EditorBuildSettings.scenes = new EditorBuildSettingsScene[] { new EditorBuildSettingsScene("Assets/Scenes/Empty.unity", true) };
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.elosta.test");
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.Mono2x);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        string ap = System.Environment.GetEnvironmentVariable("HOME") + "/unity-editor/Editor/Data/PlaybackEngines/AndroidPlayer";
        EditorPrefs.SetString("AndroidSdkRoot", ap + "/SDK");
        EditorPrefs.SetString("AndroidNdkRoot", ap + "/NDK");
        EditorPrefs.SetString("AndroidJdkRoot", ap + "/OpenJDK");
        Debug.Log("BUILD tools sdk=" + ap + "/SDK ndk=" + ap + "/NDK");
        Debug.Log("BUILD start " + DateTime.Now.ToString("HH:mm:ss"));
        var opts = new BuildPlayerOptions
        {
            scenes = new string[] { "Assets/Scenes/Empty.unity" },
            locationPathName = "/tmp/test.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var t0 = DateTime.Now;
        var rep = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD result=" + rep.summary.result + " bytes=" + rep.summary.totalSize + " secs=" + (DateTime.Now - t0).TotalSeconds + " errors=" + rep.summary.totalErrors);
    }
}
