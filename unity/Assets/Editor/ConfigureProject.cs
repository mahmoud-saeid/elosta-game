// Sets the Android player settings this game needs and saves them into ProjectSettings,
// so a cloud build produces the same APK a local build would. No build is performed.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class ConfigureProject
{
    public static void Apply()
    {
        PlayerSettings.companyName = "Elosta";
        PlayerSettings.productName = "جاتا بالمصري";
        AppIcon.Apply();
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.elosta.game");
        PlayerSettings.bundleVersion = "1.1";
        PlayerSettings.Android.bundleVersionCode = 2;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Android, ApiCompatibilityLevel.NET_Standard);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.Android.useCustomKeystore = false;
        EditorUserBuildSettings.buildAppBundle = false;

        AssetDatabase.SaveAssets();
        Debug.Log("[cfg] arch=" + PlayerSettings.Android.targetArchitectures
            + " backend=" + PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android)
            + " apis=" + string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android))
            + " minSdk=" + PlayerSettings.Android.minSdkVersion
            + " pkg=" + PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)
            + " product=" + PlayerSettings.productName
            + " scenes=" + EditorBuildSettings.scenes.Length);
    }
}
