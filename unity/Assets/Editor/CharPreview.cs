using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Elosta;

// Character preview: realistic candidates for the cast (Microsoft Rocketbox avatars, MIT licence)
// stood on the street's pavement and photographed from three sides, so the user can pick who joins
// the game before anything is wired in. Nothing here touches the game scene that ships.
public static class CharPreview
{
    const string Root = "Assets/Preview/RB";
    static readonly Vector3 Hub = new Vector3(7.4f, 0f, -48f);

    static void Log(string s) { Debug.Log("CP " + s); }

    public static void Shot()
    {
        PrepareImports();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Street.unity", OpenSceneMode.Single);
        Log("scene " + scene.name);
        var cam = Camera.main;
        if (cam == null)
        {
            var cg = new GameObject("PreviewCam");
            cam = cg.AddComponent<Camera>();
            Log("no main camera, made one");
        }
        cam.nearClipPlane = 0.05f;

        AnimationClip idleM = LoadClip(Root + "/_anim/m_idle_neutral_01.fbx");
        AnimationClip idleF = LoadClip(Root + "/_anim/f_idle_neutral_01.fbx");
        Log("clips m=" + (idleM != null ? idleM.name + " " + idleM.length.ToString("F1") : "none") + " f=" + (idleF != null ? idleF.name : "none"));

        var names = new List<string>();
        foreach (var d in Directory.GetDirectories(Root))
        {
            string n = Path.GetFileName(d);
            if (n.StartsWith("_")) continue;
            names.Add(n);
        }
        names.Sort();

        var made = new List<GameObject>();
        foreach (var n in names)
        {
            GameObject go = null;
            try { go = Make(n, n.StartsWith("Female") ? idleF : idleM); }
            catch (System.Exception e) { Log("make " + n + " failed: " + e.Message); }
            if (go == null) continue;
            made.Add(go);
        }

        // one at a time on the pavement by the hub, facing the street
        float ground = GroundAt(new Vector3(Hub.x + 0.8f, 0f, Hub.z));
        Vector3 spot = new Vector3(Hub.x + 0.8f, ground, Hub.z);
        foreach (var go in made) go.SetActive(false);
        foreach (var go in made)
        {
            go.SetActive(true);
            Face(go, spot, Vector3.left);
            Transform head = Bone(go.transform, "Bip01 Head");
            float headY = head != null ? head.position.y : spot.y + 1.6f;
            float tall = headY - spot.y + 0.14f;
            // a portrait for a post: the whole figure, a little from the front-left, centred
            Vector3 mid = spot + Vector3.up * (tall * 0.5f);
            Vector3 dirP = Quaternion.Euler(0f, 14f, 0f) * Vector3.left;
            Render(cam, mid + dirP * 4.9f + Vector3.up * 0.35f, mid, 30f, "/tmp/cp_" + go.name + "_p.jpg", 1080, 1350);
            // the face up close
            Vector3 face = new Vector3(spot.x, headY + 0.03f, spot.z);
            Vector3 dirF = Quaternion.Euler(0f, 18f, 0f) * Vector3.left;
            Render(cam, face + dirF * 1.05f + Vector3.up * 0.04f, face, 26f, "/tmp/cp_" + go.name + "_f.jpg", 1080, 1080);
            go.SetActive(false);
        }

        // everyone in a row on the pavement, seen from the road
        int half = made.Count;
        for (int part = 0; part < 1; part++)
        {
            int from = part * half;
            int to = Mathf.Min(made.Count, from + half);
            if (from >= to) break;
            float z0 = Hub.z + 6.0f;
            for (int i = from; i < to; i++)
            {
                var go = made[i];
                go.SetActive(true);
                Vector3 p = new Vector3(Hub.x + 0.8f, 0f, z0 - (i - from) * 0.95f);
                p.y = GroundAt(p);
                Face(go, p, Vector3.left);
            }
            float midZ = z0 - (to - from - 1) * 0.475f;
            Vector3 look = new Vector3(Hub.x + 0.8f, ground + 0.95f, midZ);
            Render(cam, look + new Vector3(-8.6f, 0.5f, 0f), look, 44f, "/tmp/cp_lineup_" + (part + 1) + ".jpg", 1920, 1080);
            for (int i = from; i < to; i++) made[i].SetActive(false);
        }
        Log("done " + made.Count);
    }

    static void PrepareImports()
    {
        AssetDatabase.Refresh();
        foreach (var f in Directory.GetFiles(Root, "*.fbx", SearchOption.AllDirectories))
        {
            string p = f.Replace("\\", "/");
            var mi = AssetImporter.GetAtPath(p) as ModelImporter;
            if (mi == null) continue;
            bool anim = p.Contains("/_anim/");
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = anim;
            mi.importBlendShapes = false;
            mi.SaveAndReimport();
        }
        foreach (var f in Directory.GetFiles(Root, "*.*", SearchOption.AllDirectories))
        {
            string p = f.Replace("\\", "/");
            if (!(p.EndsWith(".jpg") || p.EndsWith(".png"))) continue;
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            ti.maxTextureSize = 2048;
            if (p.Contains("_normal")) ti.textureType = TextureImporterType.NormalMap;
            if (p.Contains("_opacity")) ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
        }
        Log("imports ready");
    }

    static AnimationClip LoadClip(string path)
    {
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            var c = a as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview__")) return c;
        }
        return null;
    }

    static GameObject Make(string n, AnimationClip idle)
    {
        string dir = Root + "/" + n;
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "/" + n + ".fbx");
        if (src == null) { Log(n + " no model"); return null; }
        var go = (GameObject)Object.Instantiate(src);
        go.name = n;
        go.transform.position = new Vector3(0f, -80f, 0f);

        var hero = Shader.Find("Game/Hero");
        var std = Shader.Find("Standard");
        int keep = 0;
        var matNames = new List<string>();
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.gameObject.name.Contains("hipoly")) { r.gameObject.SetActive(false); continue; }
            keep++;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string mn = mats[i] != null ? mats[i].name : "none";
                matNames.Add(mn);
                mats[i] = MakeMat(dir, mn, hero, std);
            }
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            var sk = r as SkinnedMeshRenderer;
            if (sk != null) sk.updateWhenOffscreen = true;
        }

        if (idle != null)
        {
            var pelvis = Bone(go.transform, "Bip01 Pelvis");
            Quaternion before = pelvis != null ? pelvis.localRotation : Quaternion.identity;
            idle.SampleAnimation(go, Mathf.Min(1.0f, idle.length * 0.3f));
            float moved = pelvis != null ? Quaternion.Angle(before, pelvis.localRotation) : -1f;
            Log(n + " idle sampled, pelvis turned " + moved.ToString("F1"));
        }

        Bounds b = Measure(go);
        Log(n + " renderers=" + keep + " mats=" + string.Join("|", matNames.ToArray()) + " height=" + b.size.y.ToString("F2"));
        if (b.size.y < 1.4f || b.size.y > 2.2f)
        {
            float want = n.StartsWith("Female") ? 1.66f : 1.77f;
            go.transform.localScale *= want / Mathf.Max(0.01f, b.size.y);
            Log(n + " rescaled to " + want);
        }
        return go;
    }

    static Material MakeMat(string dir, string matName, Shader hero, Shader std)
    {
        string m = matName.Replace(" (Instance)", "");
        int us = m.IndexOf('_');
        string pre = us > 0 ? m.Substring(0, us) : m;
        string part = us > 0 ? m.Substring(us + 1) : "body";
        if (part == "equpiment") part = "equipment";
        if (part == "opacity")
        {
            var mat = new Material(std);
            mat.name = m + "_cp";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + pre + "_opacity_color.png");
            mat.SetTexture("_MainTex", t);
            mat.SetFloat("_Mode", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.SetFloat("_Glossiness", 0.15f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = 2450;
            mat.SetInt("_Cull", 0);
            return mat;
        }
        var col = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + pre + "_" + part + "_color.jpg");
        var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + pre + "_" + part + "_normal.jpg");
        var dst = new Material(hero != null ? hero : std);
        dst.name = m + "_cp";
        if (col != null) dst.SetTexture("_MainTex", col);
        else { dst.SetColor("_Color", new Color(0.12f, 0.12f, 0.13f)); Log("no colour for " + m); }
        if (nor != null && dst.HasProperty("_BumpMap")) dst.SetTexture("_BumpMap", nor);
        return dst;
    }

    static Bounds Measure(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static Transform Bone(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // stand the figure with its feet on the ground at p, toes towards dir
    static void Face(GameObject go, Vector3 p, Vector3 dir)
    {
        go.transform.rotation = Quaternion.identity;
        Transform foot = Bone(go.transform, "Bip01 L Foot");
        Transform toe = Bone(go.transform, "Bip01 L Toe0");
        Vector3 fwd = Vector3.forward;
        if (foot != null && toe != null)
        {
            fwd = toe.position - foot.position; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        }
        float turn = Vector3.SignedAngle(fwd.normalized, dir, Vector3.up);
        go.transform.rotation = Quaternion.Euler(0f, turn, 0f);
        go.transform.position = Vector3.zero;
        Bounds b = Measure(go);
        go.transform.position = new Vector3(p.x - b.center.x, p.y - b.min.y, p.z - b.center.z);
    }

    static float GroundAt(Vector3 p)
    {
        RaycastHit hit;
        if (Physics.Raycast(new Vector3(p.x, 6f, p.z), Vector3.down, out hit, 12f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return 0.16f;
    }

    static void Render(Camera cam, Vector3 at, Vector3 look, float fov, string path, int w, int h)
    {
        cam.transform.position = at;
        cam.transform.LookAt(look);
        cam.fieldOfView = fov;
        cam.ResetProjectionMatrix();
        cam.usePhysicalProperties = false;
        cam.lensShift = Vector2.zero;
        cam.rect = new Rect(0f, 0f, 1f, 1f);
        cam.aspect = w / (float)h;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        var post = cam.GetComponent<PostFX>();
        bool usePost = post != null && post.enabled && post.mat != null;
        if (usePost) cam.depthTextureMode |= DepthTextureMode.Depth;
        cam.targetTexture = rt;
        cam.Render();
        if (usePost)
        {
            var rt2 = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            post.Process(rt, rt2);
            Graphics.Blit(rt2, rt);
            RenderTexture.ReleaseTemporary(rt2);
        }
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToJPG(90));
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Log("saved " + path);
    }
}
