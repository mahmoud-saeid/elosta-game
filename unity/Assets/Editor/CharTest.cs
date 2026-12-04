using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class CharTest
{
    public static void Shot()
    {
        string path = "Assets/Game/c/casual_2.glb";
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (go == null) { Debug.LogError("CHAR load failed"); return; }
        var clips = new List<AnimationClip>();
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path)) if (a is AnimationClip) clips.Add((AnimationClip)a);
        var inst = (GameObject)Object.Instantiate(go);
        inst.transform.rotation = Quaternion.Euler(0, -25f, 0);
        AnimationClip idle = null;
        foreach (var c in clips) if (c.name == "Idle_Neutral") idle = c;
        if (idle == null && clips.Count > 0) idle = clips[0];
        if (idle != null) idle.SampleAnimation(inst, 0.3f);
        Debug.Log("CHAR ready clips=" + clips.Count + " idle=" + (idle != null ? idle.name : "none"));

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.93f, 0.8f); sun.intensity = 0.9f; sun.shadows = LightShadows.Soft;
        sunGo.transform.rotation = Quaternion.Euler(35, -35, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.55f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 28f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.65f, 0.8f);
        camGo.transform.position = new Vector3(0, 1.1f, 5.2f);
        camGo.transform.LookAt(new Vector3(0, 0.95f, 0));
        Debug.Log("CHAR cam ok");

        var rt = new RenderTexture(384, 384, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(384, 384, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 384, 384), 0, 0); tex.Apply();
        File.WriteAllBytes("/tmp/unity_hero.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Debug.Log("SHOT saved /tmp/unity_hero.png");
    }
}
