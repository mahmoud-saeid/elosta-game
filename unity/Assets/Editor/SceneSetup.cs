// Puts the player, the traffic, the third person camera rig, the touch pad and the
// game root into the Street scene, and renders a frame so it can be checked without
// a device. Everything here mirrors main.gd, with the Godot to Unity z flip done once.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Elosta
{
    public static class SceneSetup
    {
        const string ScenePath = "Assets/Scenes/Street.unity";
        const string ModelPath = "Assets/Game/mike/Mike.glb";   // 2.0: the scanned man (Mike Alger, CC BY 4.0); James was "Assets/Game/james/Jg.glb"
        const string CtrlPath = "Assets/Scenes/JgController.controller";
        static readonly string[] ClipNames = { "Idle", "Walk", "Run", "Punch", "Kick" };

        [MenuItem("Elosta/Setup Player")]
        public static void Setup() { Build(true); }

        public static void Shot() { shotMode = true; Build(false); }
        static bool shotMode;

        // The street's reflection probe is rendered by Tod.Start on the phone, which never runs in an
        // editor frame, so the cars reflected an empty probe there. Render it for the frames too.
        static void RenderProbeForShot(string when)
        {
            // only for the frames: the saved game keeps its live probe, which Tod renders on the phone
            if (!shotMode) return;
            var rp = Object.FindFirstObjectByType<ReflectionProbe>();
            if (rp == null) { Debug.Log("SETUP probe none (" + when + ")"); return; }
            // RenderProbe does nothing in the editor (it returned -1), so capture the street into a
            // cube with a camera at the probe and hand it to the probe as its picture
            var go = new GameObject("probe_cam");
            var pc = go.AddComponent<Camera>();
            go.transform.position = rp.transform.position + Vector3.up * 1.0f;
            pc.nearClipPlane = 0.3f; pc.farClipPlane = 220f;
            pc.cullingMask = ~(1 << 5);
            pc.clearFlags = CameraClearFlags.Skybox;
            pc.allowHDR = false;
            var cube = new Cubemap(128, TextureFormat.RGBA32, false);
            bool ok = pc.RenderToCubemap(cube);
            Object.DestroyImmediate(go);
            rp.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            rp.customBakedTexture = cube;
            Debug.Log("SETUP probe " + when + " cube=" + ok + " at=" + rp.transform.position + " tex=" + (rp.texture != null));
        }

        // glTFast brings animations in as generic clips, which a legacy Animation
        // component cannot play, so the five clips go into a real AnimatorController.
        static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(CtrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
            foreach (var n in ClipNames)
            {
                string path = "Assets/Game/c/c/A_" + n + ".glb";
                AnimationClip clip = null;
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path)) if (a is AnimationClip) { clip = (AnimationClip)a; break; }
                if (clip == null) { Debug.LogWarning("SETUP missing clip " + n + " at " + path); continue; }
                // his loop_mode: Idle, Walk and Run loop, the punch and the kick play once
                bool loop = n == "Idle" || n == "Walk" || n == "Run";
                var baked = BakeClip(clip, "Jg_" + n, loop, true);
                if (baked != null) clip = baked;
                else clip.wrapMode = WrapMode.Loop;
                ctrl.AddMotion(clip);
                var states = ctrl.layers[0].stateMachine.states;
                states[states.Length - 1].state.name = n;
                Debug.Log("SETUP clip " + n + " " + clip.length.ToString("F2") + "s");
            }
            // the cafe's sitting take, from his sit.tres (see sit_pose.txt): state "Sit", looping
            var sit = SitClip();
            if (sit != null)
            {
                ctrl.AddMotion(sit);
                var st2 = ctrl.layers[0].stateMachine.states;
                st2[st2.Length - 1].state.name = "Sit";
            }
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        // sit_pose.txt: one line a bone, "rot|pos <TAB> path <TAB> t,x,y,z[,w];..." in Unity space
        static AnimationClip SitClip()
        {
            string file = "Assets/Editor/sit_pose.txt";
            if (!System.IO.File.Exists(file)) { Debug.LogWarning("SETUP no sit_pose.txt"); return null; }
            var clip = new AnimationClip { name = "Jg_Sit", frameRate = 30f };
            int n = 0;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var line in System.IO.File.ReadAllLines(file))
            {
                if (line.StartsWith("#") || line.Trim() == "") continue;
                var parts = line.Split('\t');
                if (parts.Length < 3) continue;
                bool isRot = parts[0] == "rot";
                string[] comps = isRot ? new[] { "x", "y", "z", "w" } : new[] { "x", "y", "z" };
                var curves = new AnimationCurve[comps.Length];
                for (int c = 0; c < comps.Length; c++) curves[c] = new AnimationCurve();
                foreach (var key in parts[2].Split(';'))
                {
                    var v = key.Split(',');
                    if (v.Length < comps.Length + 1) continue;
                    float t = float.Parse(v[0], inv);
                    for (int c = 0; c < comps.Length; c++) curves[c].AddKey(new Keyframe(t, float.Parse(v[c + 1], inv)));
                }
                string prop = isRot ? "localRotation." : "localPosition.";
                for (int c = 0; c < comps.Length; c++) clip.SetCurve(parts[1], typeof(Transform), prop + comps[c], curves[c]);
                n++;
            }
            clip.EnsureQuaternionContinuity();
            var cs = AnimationUtility.GetAnimationClipSettings(clip);
            cs.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, cs);
            string path = "Assets/Scenes/Clip_Jg_Sit.anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            Debug.Log("SETUP sit clip tracks=" + n + " len=" + clip.length.ToString("F2"));
            return clip;
        }


        // Which model file each car kind uses. The kinds with a modern model (made in Blender by
        // script, see tools/blender) point at it; the rest still use the 1990s Grab3D cars. Point a
        // kind back at "Assets/Game/v2/<kind>.gltf" to go back to the old model.
        static readonly Dictionary<string, string> modernCars = new Dictionary<string, string>
        {
            { "sedan", "modern-sedan" },
            { "taxi", "modern-taxi" },
            { "police", "egy-police" },   // 1.1: his own Egyptian police car (tools/models)
            { "hatch", "modern-hatch" },
            { "compact", "modern-compact" },
            { "microbus", "modern-microbus" },
            { "tuktuk", "modern-tuktuk" },
            { "sport", "nsx" },   // 2.0: Honda NSX 1990 by Lexyc16, CC BY 4.0 (tools/convert_nsx.py)
        };
        // 1.1: the hero's body and clothes on Game/Hero (no metal, skin sheen, rim light, solid
        // so he casts a shadow). The eyelashes stay as they are: his export has them see-through.
        static void HeroLook(GameObject model)
        {
            var sh = Shader.Find("Game/Hero");
            if (sh == null) { Debug.LogWarning("SETUP hero shader missing"); return; }
            int n = 0;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null || src.name.ToLowerInvariant().Contains("eyelash")) continue;
                    var dst = new Material(sh);
                    dst.name = src.name + "_hero";
                    Texture t = null, nt = null;
                    foreach (var p in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                        if (t == null && src.HasProperty(p)) t = src.GetTexture(p);
                    foreach (var p in new[] { "normalTexture", "_BumpMap" })
                        if (nt == null && src.HasProperty(p)) nt = src.GetTexture(p);
                    dst.SetTexture("_MainTex", t);
                    if (nt != null) dst.SetTexture("_BumpMap", nt);
                    mats[i] = dst; n++;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            Debug.Log("SETUP hero look mats=" + n);
        }

        // the first bone whose name ends in ":<bare>" (mixamorig9:Hips and the like)
        static Transform SkinBoneByName(Transform root, string bare)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(":" + bare)) return t;
            return null;
        }

        // the hips' height at the start of the idle take, in the take's own units
        static float HipsHeightInTakes()
        {
            var src = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Game/c/c/A_Idle.glb");
            if (src == null) return -1f;
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                if (!b.path.EndsWith("Hips") || b.propertyName != "m_LocalPosition.y") continue;
                var c = AnimationUtility.GetEditorCurve(src, b);
                if (c != null && c.length > 0) return c.Evaluate(0f);
            }
            return -1f;
        }

        public static string CarModel(string kind)
        {
            string f;
            return "Assets/Game/v2/" + (modernCars.TryGetValue(kind, out f) ? f : kind) + ".gltf";
        }

        // Exact port of _paint_for in main.gd.
        static Color CarPaint(string kind, int i)
        {
            if (kind == "taxi") return new Color(0.96f, 0.96f, 0.94f);
            if (kind == "microbus") return (i % 2 == 0) ? new Color(0.93f, 0.93f, 0.9f) : new Color(0.9f, 0.9f, 0.88f);
            if (kind == "tuktuk") return (i % 2 == 0) ? new Color(0.55f, 0.1f, 0.09f) : new Color(0.15f, 0.3f, 0.5f);
            if (kind == "police") return new Color(0.96f, 0.96f, 0.95f);
            if (kind == "sport") return new Color(0.62f, 0.04f, 0.04f);
            Color[] pal = {
                new Color(0.95f, 0.95f, 0.93f), new Color(0.62f, 0.64f, 0.66f), new Color(0.85f, 0.78f, 0.6f),
                new Color(0.42f, 0.09f, 0.08f), new Color(0.13f, 0.13f, 0.14f), new Color(0.16f, 0.2f, 0.3f)
            };
            return pal[i % pal.Length];
        }

        // glTFast materials are PBR shaders: the tint property is _BaseColor, not _Color.
        static readonly HashSet<string> DumpedShaders = new HashSet<string>();

        // glTFast builds its own materials, and the colour property differs between its
        // shader variants. Set every name it might use and dump the real property list once.
        static void PaintColour(Material mat, Color c)
        {
            // glTFast's built-in shader names its properties in glTF style, with no
            // leading underscore: baseColorFactor is the one that actually tints the body.
            if (mat.HasProperty("baseColorFactor")) mat.SetColor("baseColorFactor", c);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_BaseColorFactor")) mat.SetColor("_BaseColorFactor", c);
            if (DumpedShaders.Add(mat.shader.name))
            {
                var sb = new System.Text.StringBuilder();
                int n = UnityEditor.ShaderUtil.GetPropertyCount(mat.shader);
                for (int k = 0; k < n; k++)
                    sb.Append(UnityEditor.ShaderUtil.GetPropertyName(mat.shader, k)).Append(" ");
                Debug.Log("SETUP shader " + mat.shader.name + " props: " + sb);
            }
        }

        static void SetColor(Material mat, Color c)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        static void SetGloss(Material mat, float v)
        {
            if (mat.HasProperty("roughnessFactor")) mat.SetFloat("roughnessFactor", 1f - v);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", v);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", v);
        }

        static void SetMetallic(Material mat, float v)
        {
            if (mat.HasProperty("metallicFactor")) mat.SetFloat("metallicFactor", v);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", v);
        }


        // Each pedestrian model carries its own walk take, so it gets its own controller.
        static AnimatorController BuildWalkController(string name, AnimationClip walk, Dictionary<string, AnimationClip> extra = null)
        {
            string ctrlPath = "Assets/Scenes/" + name + "Controller.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

            if (walk == null) { Debug.LogWarning("SETUP no walk clip for " + name); return ctrl; }
            ctrl.AddMotion(walk);
            var states = ctrl.layers[0].stateMachine.states;
            states[states.Length - 1].state.name = "Walk";
            Debug.Log("SETUP walk " + name + " clip " + walk.name + " " + walk.length.ToString("F2") + "s");
            // the rest of a walker's moves, for the fights and the running away: Idle, Run, Punch
            if (extra != null)
                foreach (var kv in extra)
                {
                    if (kv.Value == null) continue;
                    ctrl.AddMotion(kv.Value);
                    var st3 = ctrl.layers[0].stateMachine.states;
                    st3[st3.Length - 1].state.name = kv.Key;
                }
            AssetDatabase.SaveAssets();
            return ctrl;
        }


        static bool IsHipsPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            int k = path.LastIndexOf('/');
            return (k >= 0 ? path.Substring(k + 1) : path).EndsWith("Hips");
        }

        // A saved copy of a take, made the way his _setup_anims (main.gd 1305-1311) makes every take:
        // the Hips position keeps its height but its x and z are pinned to the first key. His mixamo
        // walk carries the hips 1.68 m forward over one cycle and the run 3.44 m, so with root motion
        // off the body slid ahead of the capsule and snapped back every loop: the broken walk and the
        // run that looked backwards. Looping is set on the clip itself, because an Animator reads
        // loopTime and not wrapMode; a clip made in code has loopTime off and freezes after one cycle.
        static AnimationClip BakeClip(AnimationClip src, string assetName, bool loop, bool pinHips)
        {
            if (src == null) return null;
            var dst = new AnimationClip { name = assetName, frameRate = src.frameRate };
            int curves = 0, pinned = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var curve = AnimationUtility.GetEditorCurve(src, b);
                if (curve == null) continue;
                if (pinHips && curve.length > 0 && IsHipsPath(b.path)
                    && (b.propertyName.EndsWith("Position.x") || b.propertyName.EndsWith("Position.z")))
                {
                    var keys = curve.keys;
                    float v0 = keys[0].value;
                    for (int k = 0; k < keys.Length; k++) { keys[k].value = v0; keys[k].inTangent = 0f; keys[k].outTangent = 0f; }
                    curve.keys = keys;
                    pinned++;
                }
                AnimationUtility.SetEditorCurve(dst, b, curve);
                curves++;
            }
            var cs = AnimationUtility.GetAnimationClipSettings(dst);
            cs.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(dst, cs);
            dst.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            string p = "Assets/Scenes/Clip_" + assetName + ".anim";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(dst, p);
            Debug.Log("SETUP bake " + assetName + " from " + src.name + " curves=" + curves + " hipsPinned=" + pinned
                + " loop=" + loop + " len=" + dst.length.ToString("F2"));
            return dst;
        }


        // A model's own animation, straight out of its glb. It is a real asset, so an
        // AnimatorController can hold a reference to it and it survives the save.
        static AnimationClip OwnClip(string path, string name)
        {
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var c = a as AnimationClip;
                if (c != null && string.Equals(c.name, name, System.StringComparison.OrdinalIgnoreCase)) return c;
            }
            return null;
        }


        // Does the clip actually address this model? A curve whose path does not resolve on the
        // object binds nothing and leaves that bone in bind pose, which is what arms out means.
        static int CheckBindings(GameObject modelRoot, AnimationClip clip, string tag)
        {
            if (clip == null) { Debug.Log("SETUP bind " + tag + " clip=none"); return -1; }
            int curves = 0, unresolved = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                curves++;
                if (!string.IsNullOrEmpty(b.path) && modelRoot.transform.Find(b.path) == null) unresolved++;
            }
            Debug.Log("SETUP bind " + tag + " clip=" + clip.name + " len=" + clip.length.ToString("F2")
                      + " curves=" + curves + " unresolved=" + unresolved);
            return unresolved;
        }


        // glTFast generates an Avatar next to the model. Without it the Animator cannot
        // bind a generic clip and the character stays in bind pose, arms out.
        static Avatar AvatarFor(string path)
        {
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
                if (a is Avatar) return (Avatar)a;
            return null;
        }


        // _setup_anims in main.gd: the walk lives in A_Walk.glb, whose bones are named
        // mixamorig9:* while the people use mixamorig:*. Rewrite the curve paths onto the
        // pedestrian skeleton and keep only rotations, so the walk plays in place.
        static string BonePath(Transform root, Transform t)
        {
            var parts = new List<string>();
            while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts);
        }

        static string Bare(string name)
        {
            int i = name.IndexOf(':');
            return i >= 0 ? name.Substring(i + 1) : name;
        }

        // his other takes (A_Idle, A_Run, A_Punch) put on a walker's rig the same way as the walk
        static Dictionary<string, AnimationClip> RetargetMoves(GameObject npc, string name)
        {
            var d = new Dictionary<string, AnimationClip>();
            d["Idle"] = RetargetWalk(npc, name, "Idle", true);
            d["Run"] = RetargetWalk(npc, name, "Run", true);
            d["Punch"] = RetargetWalk(npc, name, "Punch", false);
            d["Kick"] = RetargetWalk(npc, name, "Kick", false);
            return d;
        }

        // a crowd model's own takes, saved looping or not
        static Dictionary<string, AnimationClip> OwnMoves(string glb, string name)
        {
            var d = new Dictionary<string, AnimationClip>();
            d["Idle"] = BakeClip(OwnClip(glb, "Idle"), name + "_OwnIdle", true, true);
            d["Run"] = BakeClip(OwnClip(glb, "Run"), name + "_OwnRun", true, true);
            d["Punch"] = BakeClip(OwnClip(glb, "Punch_Right"), name + "_OwnPunch", false, true);
            return d;
        }

        static AnimationClip RetargetWalk(GameObject npc, string name, string take = "Walk", bool loop = true)
        {
            var src = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Game/c/c/A_" + take + ".glb");
            if (src == null) { Debug.LogWarning("SETUP no A_Walk clip"); return null; }
            var map = new Dictionary<string, string>();
            foreach (var t in npc.GetComponentsInChildren<Transform>())
            {
                string leaf = Bare(t.name);
                if (!map.ContainsKey(leaf)) map[leaf] = BonePath(npc.transform, t);
            }
            var dst = new AnimationClip { name = name + "_" + take, frameRate = src.frameRate };
            int made = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                if (b.propertyName.StartsWith("m_LocalPosition") || b.propertyName.StartsWith("m_LocalScale")) continue;
                var segs = b.path.Split('/');
                string leafBone = Bare(segs[segs.Length - 1]);
                string full;
                if (!map.TryGetValue(leafBone, out full)) continue;
                var curve = AnimationUtility.GetEditorCurve(src, b);
                if (curve == null) continue;
                AnimationUtility.SetEditorCurve(dst, new EditorCurveBinding { path = full, type = b.type, propertyName = b.propertyName }, curve);
                made++;
            }
            dst.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            // an Animator loops by loopTime, which a clip made in code has off: without this the
            // street walkers took one step and then slid along the pavement frozen mid-stride
            var rs = AnimationUtility.GetAnimationClipSettings(dst);
            rs.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(dst, rs);
            // A clip made in memory does not survive the controller asset being saved: the state ends
            // up with no motion and the character stands in bind pose. Every pedestrian built from
            // this path had that fault, which is why they walked with their arms out.
            string clipPath = "Assets/Scenes/" + name + "_" + take + ".asset";
            AssetDatabase.DeleteAsset(clipPath);
            AssetDatabase.CreateAsset(dst, clipPath);
            Debug.Log("SETUP retarget " + name + " curves " + made + " len " + dst.length.ToString("F2") + " saved " + clipPath);
            return made > 0 ? dst : null;
        }


        // Which object is the pale band along the shopfronts? Name it from the frame instead of
        // guessing: cast a few rays through the pixels the band occupies and log the nearest
        // renderer, its parent, its material and its bounds.
        static void ProbeBand(Camera cam)
        {
            // Three narrower attempts missed the band, so this lists every object the rays touch at
            // all, with no filter on parent or layer beyond the HUD. If something is visible in the
            // lower half of the frame it appears here, and the band has to be one of these lines.
            var all = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var objs = new Dictionary<int, MeshRenderer>();
            var dist = new Dictionary<int, float>();
            var at = new Dictionary<int, string>();
            int rays = 0;
            for (int iy = 0; iy <= 20; iy++)
            {
                float py = 0.28f + 0.50f * iy / 20f;
                for (int ix = 0; ix <= 32; ix++)
                {
                    float px = 0.02f + 0.96f * ix / 32f;
                    rays++;
                    Ray r = cam.ViewportPointToRay(new Vector3(px, py, 0f));
                    foreach (var mr in all)
                    {
                        if (mr == null || mr.gameObject.layer == 5) continue;
                        if (mr.bounds.IntersectRay(r, out float d) == false || d > 80f) continue;
                        int id = mr.GetInstanceID();
                        if (!dist.ContainsKey(id) || d < dist[id])
                        {
                            objs[id] = mr; dist[id] = d;
                            at[id] = px.ToString("F2") + "," + py.ToString("F2");
                        }
                    }
                }
            }
            var order = new List<int>(objs.Keys);
            order.Sort((a, b) => dist[a].CompareTo(dist[b]));
            foreach (int id in order)
            {
                var mr = objs[id];
                Debug.Log("PROBE " + at[id] + " -> " + mr.transform.name
                    + " | parent " + (mr.transform.parent != null ? mr.transform.parent.name : "-")
                    + " | mat " + (mr.sharedMaterial != null ? mr.sharedMaterial.name : "-")
                    + " | size " + mr.bounds.size.ToString("F2")
                    + " | centre " + mr.bounds.center.ToString("F2")
                    + " | d " + dist[id].ToString("F1")
                    + " | layer " + mr.gameObject.layer);
            }
            Debug.Log("PROBE rays=" + rays + " distinct objects=" + order.Count);
        }

        // Every shader the scene actually uses, and whether it can cast at all. A hand-written or
        // derived shader with no ShadowCaster pass casts nothing while the light and the quality
        // settings look perfect, so this names the culprit instead of guessing at it again.
        static void DumpShadowMaterials()
        {
            var seen = new HashSet<int>();
            int n = 0;
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null || mr.gameObject.layer == 5) continue;
                foreach (var m in mr.sharedMaterials)
                {
                    if (m == null || m.shader == null) continue;
                    if (!seen.Add(m.shader.GetInstanceID())) continue;
                    n++;
                    Debug.Log("SETUP shadowmat " + m.shader.name
                        + " | pass=" + m.FindPass("ShadowCaster")
                        + " | supported=" + m.shader.isSupported
                        + " | mat=" + m.name
                        + " | cast=" + mr.shadowCastingMode
                        + " | recv=" + mr.receiveShadows);
                }
            }
            Debug.Log("SETUP shadowmat total shaders=" + n);
        }

        static GameObject Build(bool save)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("SETUP no main camera"); return null; }

            foreach (var old in Object.FindObjectsOfType<Transform>())
                if (old != null && (old.name == "Player" || old.name == "Game" || old.name == "Controls" || old.name.StartsWith("car_")))
                    Object.DestroyImmediate(old.gameObject);

            var hud = Object.FindObjectOfType<Hud>();

            // ---- player ----
            var playerGo = new GameObject("Player");
            playerGo.transform.position = new Vector3(0f, 0.05f, -58f);   // Godot (0, 0.05, 58)
            var cc = playerGo.AddComponent<CharacterController>();
            cc.radius = 0.35f; cc.height = 1.8f; cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f; cc.stepOffset = 0.4f;

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            GameObject model = null;
            if (src == null) Debug.LogError("SETUP model load failed " + ModelPath);
            else
            {
                model = (GameObject)Object.Instantiate(src);
                model.name = "Jg";
                model.transform.SetParent(playerGo.transform, false);
                // the takes address the bones as "RootNode/mixamorig9:Hips/...", which is how James's
                // file comes in; glTFast drops the scan's single root node, so put one back
                if (model.transform.Find("RootNode") == null)
                {
                    var heroRootNode = new GameObject("RootNode").transform;
                    heroRootNode.SetParent(model.transform, false);
                    var heroKids = new List<Transform>();
                    foreach (Transform heroKid in model.transform) if (heroKid != heroRootNode) heroKids.Add(heroKid);
                    foreach (var heroKid in heroKids) heroKid.SetParent(heroRootNode, false);
                    Debug.Log("SETUP hero wrapped " + heroKids.Count + " nodes in RootNode");
                }

                var animator = model.GetComponentInChildren<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = BuildController();
                Debug.Log("SETUP animator " + (animator.runtimeAnimatorController != null ? "ok" : "MISSING"));
                CheckBindings(model, AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Scenes/Clip_Jg_Idle.anim"), "hero idle");

                var rends = model.GetComponentsInChildren<Renderer>();
                HeroLook(model);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    foreach (var r in rends) b.Encapsulate(r.bounds);
                    float h = b.size.y;
                    if (h > 0.01f)
                    {
                        float s = 1.78f / h;
                        model.transform.localScale = Vector3.one * s;
                        model.transform.localPosition = new Vector3(0f, -b.min.y * s, 0f);
                        // the takes put the hips at James's height; the scan's legs are a little longer,
                        // so lift him by the difference or his shoes sink into the ground
                        var heroHips = SkinBoneByName(model.transform, "Hips");
                        float clipHipsY = HipsHeightInTakes();
                        if (heroHips != null && clipHipsY > 0f)
                        {
                            float hipsLift = heroHips.localPosition.y - clipHipsY;
                            if (hipsLift > 0.003f) model.transform.localPosition += new Vector3(0f, hipsLift * s, 0f);
                            Debug.Log("SETUP hero hips rest " + heroHips.localPosition.y.ToString("F3") + " takes " + clipHipsY.ToString("F3") + " lift " + hipsLift.ToString("F3"));
                        }
                    }
                    Debug.Log("SETUP model height " + h.ToString("F2") + " renderers " + rends.Length);
                }
            }

            // ---- traffic ----
            string[] kinds = { "taxi", "sedan", "microbus", "hatch", "compact", "tuktuk", "sport" };
            Color[] pal = {
                new Color(0.95f, 0.95f, 0.93f), new Color(0.62f, 0.64f, 0.66f), new Color(0.85f, 0.78f, 0.6f),
                new Color(0.42f, 0.09f, 0.08f), new Color(0.13f, 0.13f, 0.14f), new Color(0.16f, 0.2f, 0.3f)
            };
            for (int i = 0; i < kinds.Length; i++)
            {
                var srcCar = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel(kinds[i]));
                if (srcCar == null) { Debug.LogWarning("SETUP missing car " + kinds[i]); continue; }
                var car = (GameObject)Object.Instantiate(srcCar);
                car.name = "car_" + kinds[i] + "_" + i;
                float dir = (i % 2 == 0) ? 1f : -1f;
                car.transform.position = new Vector3(-2.6f * dir, 0f, -(-60f + i * 22f));
                car.transform.rotation = Quaternion.Euler(0f, dir > 0f ? 180f : 0f, 0f);

                Color paint = CarPaint(kinds[i], i);
                var carRends = car.GetComponentsInChildren<Renderer>();
                if (carRends.Length > 0)
                {
                    Bounds cb = carRends[0].bounds;
                    foreach (var r in carRends) cb.Encapsulate(r.bounds);
                    car.transform.position += new Vector3(0f, -cb.min.y, 0f);
                    foreach (var r in carRends)
                    {
                        foreach (var mat in r.materials)
                        {
                            if (mat == null) continue;
                            string mn = mat.name.ToLower();
                            if (mn.Contains("body_black"))
                            {
                                SetColor(mat, new Color(0.11f, 0.11f, 0.12f));
                                SetGloss(mat, 0.55f); SetMetallic(mat, 0.35f);
                            }
                            else if (mn.Contains("body_pbr") || mn.Contains("_paint"))
                            {
                                Color paintCol = Color.Lerp(paint, new Color(0.8f, 0.74f, 0.62f), 0.08f);
                                PaintColour(mat, paintCol);
                                Debug.Log("SETUP paint " + kinds[i] + " mat " + mat.name + " want " + paintCol.ToString("F2")
                                    + " now " + (mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString("F2") : "n/a")
                                    + " tex " + (mat.HasProperty("_BaseMap") ? (mat.GetTexture("_BaseMap") != null ? "BaseMap" : "-") : (mat.mainTexture != null ? "main" : "-")));
                                SetGloss(mat, 0.4f); SetMetallic(mat, 0.28f);
                            }
                            else if (mn.Contains("glass"))
                            {
                                SetColor(mat, new Color(0.3f, 0.36f, 0.38f, 0.2f));
                                SetGloss(mat, 0.08f); SetMetallic(mat, 0.35f);
                            }
                            else if (mn.Contains("glow") || mn.Contains("lightbar"))
                            {
                                if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.55f)); }
                                if (mat.HasProperty("_EmissiveColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissiveColor", new Color(1f, 0.9f, 0.55f)); }
                            }
                            else if (mn.Contains("trim_white") && kinds[i] == "taxi")
                            {
                                SetColor(mat, new Color(0.07f, 0.07f, 0.08f));
                            }
                            else if (mn.Contains("tire"))
                            {
                                SetGloss(mat, 0.05f);
                            }
                        }
                    }
                }
                var carC = car.AddComponent<Car>();
                carC.dir = dir;
                CarLook.Apply(car);
                DriverSeat.Seat(car, kinds[i], i);
                Debug.Log("SETUP car " + kinds[i] + " dir " + dir + " renderers " + carRends.Length);
            }

            // ---- pedestrians ----
            Random.InitState(7);
            string[] people = { "Remy", "Kate", "Megan", "Alex" };
            var walkClips = new Dictionary<string, AnimationClip>();
            var walkCtrls = new Dictionary<string, AnimatorController>();
            for (int i = 0; i < 14; i++)
            {
                string nm = people[i % people.Length];
                var srcP = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/h/" + nm + ".glb");
                if (srcP == null) { Debug.LogWarning("SETUP missing person " + nm); continue; }
                var npc = (GameObject)Object.Instantiate(srcP);
                npc.name = "npc_" + nm + "_" + i;
                float side = (i % 2 == 0) ? 1f : -1f;
                float gx = side * Random.Range(7.0f, 8.2f);
                float gz = Random.Range(-72f + 4f, 72f - 4f);
                npc.transform.position = new Vector3(gx, 0.16f, -gz);

                var rendsP = npc.GetComponentsInChildren<Renderer>();
                if (rendsP.Length > 0)
                {
                    Bounds pb = rendsP[0].bounds;
                    foreach (var r in rendsP) pb.Encapsulate(r.bounds);
                    bool female = nm == "Kate" || nm == "Megan";
                    float target = female ? Random.Range(1.58f, 1.68f) : Random.Range(1.68f, 1.84f);
                    if (pb.size.y > 0.01f)
                    {
                        float sc = target / pb.size.y;
                        npc.transform.localScale = Vector3.one * sc;
                        npc.transform.position += new Vector3(0f, -pb.min.y * sc + 0.16f, 0f);
                    }
                }

                var an = npc.GetComponentInChildren<Animator>();
                if (an == null) an = npc.AddComponent<Animator>();
                if (an.avatar == null) an.avatar = AvatarFor("Assets/Game/h/" + nm + ".glb");
                if (an.avatar == null)
                {
                    // glTFast leaves the avatar null, so build a generic one from the rig
                    // and save it, otherwise the walk clip has nothing to bind to.
                    var av = AvatarBuilder.BuildGenericAvatar(npc, "");
                    if (av != null)
                    {
                        string ap = "Assets/Scenes/" + nm + "Avatar_" + i + ".asset";
                        AssetDatabase.DeleteAsset(ap);
                        AssetDatabase.CreateAsset(av, ap);
                        an.avatar = av;
                        Debug.Log("SETUP avatar built for " + nm + " valid=" + av.isValid + " human=" + av.isHuman);
                    }
                    else Debug.LogWarning("SETUP avatar build failed for " + nm);
                }
                an.applyRootMotion = false;
                // one controller per model, built once: rebuilding it per pedestrian
                // deletes the asset the earlier ones point at and drops them to bind pose
                if (!walkClips.ContainsKey(nm))
                {
                    // the model's own take first: every crowd glb carries a Walk and a Run, and those
                    // are real assets, so the controller can keep them. The retarget of A_Walk is the
                    // fallback for the hero models whose only clip is one mixamo take.
                    var ownWalk = BakeClip(OwnClip("Assets/Game/h/" + nm + ".glb", "Walk"), nm + "_OwnWalk", true, true);
                    walkClips[nm] = ownWalk != null ? ownWalk : RetargetWalk(npc, nm);
                    Debug.Log("SETUP walkclip " + nm + " own=" + (ownWalk != null));
                }
                if (!walkCtrls.ContainsKey(nm)) walkCtrls[nm] = BuildWalkController(nm, walkClips[nm], RetargetMoves(npc, nm));
                an.runtimeAnimatorController = walkCtrls[nm];
                CheckBindings(npc, walkClips[nm], nm);
                Debug.Log("SETUP anim " + nm + " animator=" + (an != null) + " avatar=" + (an.avatar != null)
                    + " ctrl=" + (an.runtimeAnimatorController != null)
                    + " skinned=" + (npc.GetComponentInChildren<SkinnedMeshRenderer>() != null));

                var n = npc.AddComponent<Npc>();
                n.dir = Random.value < 0.5f ? 1f : -1f;
                n.ring = Random.value * Mathf.PI * 2f;
                n.rad = 3f + Random.value * 1.6f;
                n.animator = an;
                n.player = playerGo.transform;
                npc.transform.rotation = Quaternion.Euler(0f, n.dir > 0f ? 180f : 0f, 0f);
                Debug.Log("SETUP npc " + nm + " at " + npc.transform.position.ToString("F1"));
            }

            // ---- camera rig ----
            var rig = cam.GetComponent<CameraRig>();
            if (rig == null) rig = cam.gameObject.AddComponent<CameraRig>();
            rig.target = playerGo.transform;
            rig.yaw = 0f; rig.pitch = 0.30f; rig.dist = 5.2f;

            // ---- controls ----
            var pad = Object.FindObjectOfType<TouchPad>();
            if (pad == null)
            {
                var mgr = new GameObject("Controls");
                pad = mgr.AddComponent<TouchPad>();
            }
            pad.rig = rig;

            var rootGo = new GameObject("Game");
            var root = rootGo.AddComponent<GameRoot>();
            root.hud = hud;
            hud.root = root;
            root.rig = rig;
            root.pad = pad;

            // ---- mission giver at the hub, with his beam and ring ----
            var peopleTpl = new Dictionary<string, GameObject>();
            foreach (var pn in new[] { "Remy", "Kate", "Megan", "Alex" })
                peopleTpl[pn] = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/h/" + pn + ".glb");
            Transform giverT = null;
            if (peopleTpl["Remy"] != null)
            {
                var gv = (GameObject)Object.Instantiate(peopleTpl["Remy"]);
                gv.name = "giver";
                gv.transform.position = new Vector3(MissionSystem.Hub.x, 0.16f, MissionSystem.Hub.z);
                gv.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var gr = gv.GetComponentInChildren<Renderer>();
                if (gr != null)
                {
                    Bounds gb = gr.bounds;
                    foreach (var r in gv.GetComponentsInChildren<Renderer>()) gb.Encapsulate(r.bounds);
                    if (gb.size.y > 0.01f)
                    {
                        float sc = 1.76f / gb.size.y;
                        gv.transform.localScale = Vector3.one * sc;
                        gv.transform.position += new Vector3(0f, -gb.min.y * sc + 0.16f, 0f);
                    }
                }
                var gan = gv.GetComponentInChildren<Animator>();
                if (gan == null) gan = gv.AddComponent<Animator>();
                if (gan.avatar == null) gan.avatar = AvatarBuilder.BuildGenericAvatar(gv, "");
                gan.applyRootMotion = false;
                if (!walkClips.ContainsKey("Remy")) walkClips["Remy"] = RetargetWalk(gv, "Remy");
                if (!walkCtrls.ContainsKey("Remy")) walkCtrls["Remy"] = BuildWalkController("Remy", walkClips["Remy"]);
                gan.runtimeAnimatorController = walkCtrls["Remy"];
                gan.Play("Walk", 0, 0.5f);
                gan.Update(0f);
                giverT = gv.transform;
            }

            GameObject beamGo = null, ringGo = null;
            // his beam and ring are one unshaded emissive material (missions.gd _build_giver):
            // albedo (1, 0.8, 0.2, 0.28), emission (1, 0.72, 0.12) at energy 2, cull disabled
            var glow = Shader.Find("Game/Glow");
            if (glow == null) glow = Shader.Find("Sprites/Default");
            if (glow != null)
            {
                beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beamGo.name = "giver_beam";
                Object.DestroyImmediate(beamGo.GetComponent<Collider>());
                beamGo.transform.position = new Vector3(MissionSystem.Hub.x, 8f, MissionSystem.Hub.z);
                beamGo.transform.localScale = new Vector3(1.8f, 8f, 1.8f);
                var bm = new Material(glow); bm.color = new Color(1f, 0.8f, 0.2f, 0.28f);
                if (bm.HasProperty("_Emission")) { bm.SetColor("_Emission", new Color(1f, 0.72f, 0.12f)); bm.SetFloat("_Energy", 1.3f); }
                beamGo.GetComponent<MeshRenderer>().material = bm;
                beamGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ringGo.name = "giver_ring";
                Object.DestroyImmediate(ringGo.GetComponent<Collider>());
                ringGo.transform.position = new Vector3(MissionSystem.Hub.x, 0.09f, MissionSystem.Hub.z);
                ringGo.transform.localScale = new Vector3(3.8f, 0.025f, 3.8f);
                var rm2 = new Material(glow); rm2.color = new Color(1f, 0.8f, 0.2f, 0.5f);
                if (rm2.HasProperty("_Emission")) { rm2.SetColor("_Emission", new Color(1f, 0.72f, 0.12f)); rm2.SetFloat("_Energy", 1.3f); }
                ringGo.GetComponent<MeshRenderer>().material = rm2;
                ringGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // the crowd models the missions spawn (the thief and the gang) ship as hidden
            // templates, each playing its own walk take
            foreach (var fn in new[] { "Remy", "Kate", "Megan", "Alex", "punk", "worker", "casual_hoodie", "casual_2", "suit" })
            {
                var srcF = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/h/" + fn + ".glb");
                if (srcF == null) { Debug.LogWarning("SETUP missing crowd model " + fn); continue; }
                var wrap = new GameObject("Tpl_" + fn);
                var fo = (GameObject)Object.Instantiate(srcF);
                fo.name = fn;
                fo.transform.SetParent(wrap.transform, false);
                var fr = fo.GetComponentsInChildren<Renderer>();
                if (fr.Length > 0)
                {
                    Bounds fb = fr[0].bounds;
                    foreach (var r in fr) fb.Encapsulate(r.bounds);
                    float fsc = fb.size.y > 0.01f ? 1.76f / fb.size.y : 1f;
                    fo.transform.localScale = Vector3.one * fsc;
                    fo.transform.localPosition = new Vector3(0f, -fb.min.y * fsc, 0f);
                }
                var fan = fo.GetComponentInChildren<Animator>();
                if (fan == null) fan = fo.AddComponent<Animator>();
                if (fan.avatar == null)
                {
                    var fav = AvatarBuilder.BuildGenericAvatar(fo, "");
                    if (fav != null)
                    {
                        // saved as an asset, or the scene drops it and every clone stands in bind pose
                        string fap = "Assets/Scenes/TplAvatar_" + fn + ".asset";
                        AssetDatabase.DeleteAsset(fap);
                        AssetDatabase.CreateAsset(fav, fap);
                        fan.avatar = fav;
                    }
                }
                fan.applyRootMotion = false;
                // the crowd models carry their own walk take; the four hero models get
                // his A_Walk retargeted onto them, the same clip the street pedestrians use
                AnimationClip fwalk = walkClips.ContainsKey(fn) ? walkClips[fn] : null;
                if (fwalk == null)
                {
                    foreach (var a in AssetDatabase.LoadAllAssetsAtPath("Assets/Game/h/" + fn + ".glb"))
                        if (a is AnimationClip && a.name == "Walk") { fwalk = (AnimationClip)a; break; }
                    // a saved, looping copy: the imported take's own loop flag is the importer's choice
                    if (fwalk != null) fwalk = BakeClip(fwalk, "Tpl" + fn + "_Walk", true, true);
                }
                if (fwalk == null) fwalk = RetargetWalk(fo, fn);
                if (fwalk != null)
                {
                    // its own controller name, so it never rebuilds the street pedestrians'
                    var moves = walkClips.ContainsKey(fn) ? RetargetMoves(fo, "Tpl" + fn) : OwnMoves("Assets/Game/h/" + fn + ".glb", "Tpl" + fn);
                    if (moves["Idle"] == null || moves["Run"] == null) moves = RetargetMoves(fo, "Tpl" + fn);
                    if (!moves.ContainsKey("Kick") || moves["Kick"] == null) moves["Kick"] = RetargetWalk(fo, "Tpl" + fn, "Kick", false);
                    fan.runtimeAnimatorController = BuildWalkController("Tpl" + fn, fwalk, moves);
                    CheckBindings(fo, fwalk, "Tpl" + fn);
                    fan.Play("Walk", 0, 0f);
                }
                else Debug.LogWarning("SETUP no walk take in " + fn);
                wrap.transform.position = new Vector3(0f, -60f, 0f);
                wrap.SetActive(false);
                peopleTpl[fn] = wrap;
                Debug.Log("SETUP crowd template " + fn + " walk=" + (fwalk != null));
            }

            // the mission sedan is cloned at runtime too, and painted per spawn
            GameObject sedanTpl = null;
            var sedanSrc = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel("sedan"));
            if (sedanSrc != null)
            {
                sedanTpl = (GameObject)Object.Instantiate(sedanSrc);
                sedanTpl.name = "SedanTemplate";
                var sr = sedanTpl.GetComponentsInChildren<Renderer>();
                float sy = -60f;
                if (sr.Length > 0)
                {
                    Bounds sb = sr[0].bounds;
                    foreach (var r in sr) sb.Encapsulate(r.bounds);
                    sy = -60f - sb.min.y;
                }
                sedanTpl.transform.position = new Vector3(0f, sy, 0f);
                CarLook.Apply(sedanTpl);
                DriverSeat.Seat(sedanTpl, "sedan", 3);
                sedanTpl.SetActive(false);
                Debug.Log("SETUP sedan template ready");
            }

            GameObject hatchTpl = null;
            var hatchSrc = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel("hatch"));
            if (hatchSrc != null)
            {
                hatchTpl = (GameObject)Object.Instantiate(hatchSrc);
                hatchTpl.name = "HatchTemplate";
                var hr = hatchTpl.GetComponentsInChildren<Renderer>();
                float hy = -60f;
                if (hr.Length > 0)
                {
                    Bounds hb = hr[0].bounds;
                    foreach (var r in hr) hb.Encapsulate(r.bounds);
                    hy = -60f - hb.min.y;
                }
                hatchTpl.transform.position = new Vector3(0f, hy, 0f);
                CarLook.Apply(hatchTpl);
                DriverSeat.Seat(hatchTpl, "hatch", 2);
                hatchTpl.SetActive(false);
                Debug.Log("SETUP hatch template ready");
            }

            // the mission bus is cloned at runtime, so it ships as a hidden template
            GameObject busTpl = null;
            var busSrc = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel("microbus"));
            if (busSrc != null)
            {
                busTpl = (GameObject)Object.Instantiate(busSrc);
                busTpl.name = "BusTemplate";
                foreach (var r in busTpl.GetComponentsInChildren<Renderer>())
                {
                    foreach (var mat in r.materials)
                    {
                        if (mat == null) continue;
                        if (mat.name.ToLower().Contains("body_pbr")) PaintColour(mat, new Color(0.93f, 0.93f, 0.9f));
                    }
                }
                var rb2 = busTpl.GetComponentsInChildren<Renderer>();
                float by = -60f;
                if (rb2.Length > 0)
                {
                    Bounds bb = rb2[0].bounds;
                    foreach (var r in rb2) bb.Encapsulate(r.bounds);
                    by = -60f - bb.min.y;
                }
                busTpl.transform.position = new Vector3(0f, by, 0f);
                CarLook.Apply(busTpl);
                DriverSeat.Seat(busTpl, "microbus", 2);
                DriverSeat.Riders(busTpl, new[] { "Kate", "Remy", "Megan" });
                // lighter glass on the microbus, so the fares he picks up show inside it
                {
                    var clear = new Dictionary<Material, Material>();
                    foreach (var br in busTpl.GetComponentsInChildren<Renderer>(true))
                    {
                        var bms = br.sharedMaterials;
                        bool changed = false;
                        for (int i = 0; i < bms.Length; i++)
                        {
                            var bm = bms[i];
                            if (bm == null || !bm.name.ToLowerInvariant().Contains("glass")) continue;
                            Material cm;
                            if (!clear.TryGetValue(bm, out cm))
                            {
                                cm = new Material(bm);
                                cm.name = bm.name + "_clear";
                                cm.color = new Color(0.05f, 0.07f, 0.08f, 0.22f);
                                clear[bm] = cm;
                            }
                            bms[i] = cm;
                            changed = true;
                        }
                        if (changed) br.sharedMaterials = bms;
                    }
                    // the cabin tub was near black, so through the glass the bus read as solid; a
                    // grey-brown upholstery colour lets the riders show against it
                    foreach (var br in busTpl.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!br.gameObject.name.Contains("cabin")) continue;
                        var cms = br.sharedMaterials;
                        for (int i = 0; i < cms.Length; i++)
                        {
                            if (cms[i] == null) continue;
                            // a plain Standard material, culling its back faces: the tub's faces point inward,
                            // and the model's own material is double sided, which drew the near wall too
                            var up = new Material(Shader.Find("Standard"));
                            up.name = cms[i].name + "_seats";
                            up.color = new Color(0.30f, 0.27f, 0.24f);
                            up.SetFloat("_Glossiness", 0.15f);
                            cms[i] = up;
                        }
                        br.sharedMaterials = cms;
                    }
                    Debug.Log("SETUP microbus clear glass " + clear.Count);
                }
                busTpl.SetActive(false);
                Debug.Log("SETUP bus template ready");
            }

            // the taxi the phone calls: the modern white Cairo taxi, a hidden template like the others
            GameObject taxiTpl = null;
            var taxiSrc = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel("taxi"));
            if (taxiSrc != null)
            {
                taxiTpl = (GameObject)Object.Instantiate(taxiSrc);
                taxiTpl.name = "TaxiTemplate";
                foreach (var r in taxiTpl.GetComponentsInChildren<Renderer>())
                    foreach (var mat in r.materials)
                        if (mat != null && mat.name.ToLower().Contains("body_pbr")) PaintColour(mat, CarPaint("taxi", 0));
                var tr2 = taxiTpl.GetComponentsInChildren<Renderer>();
                float ty = -60f;
                if (tr2.Length > 0)
                {
                    Bounds tb2 = tr2[0].bounds;
                    foreach (var r in tr2) tb2.Encapsulate(r.bounds);
                    ty = -60f - tb2.min.y;
                }
                taxiTpl.transform.position = new Vector3(0f, ty, 0f);
                CarLook.Apply(taxiTpl);
                DriverSeat.Seat(taxiTpl, "taxi", 0);
                taxiTpl.SetActive(false);
                Debug.Log("SETUP taxi template ready");
            }

            var pc = playerGo.AddComponent<PlayerController>();
            pc.model = model != null ? model.transform : null;
            pc.rig = rig;
            pc.pad = pad;
            root.player = pc;
            root.playerModel = model != null ? model.transform : null;

            var ms = rootGo.AddComponent<MissionSystem>();
            ms.root = root;
            ms.hud = hud;
            ms.giver = giverT;
            ms.beam = beamGo;
            ms.ring = ringGo;
            ms.microbusTemplate = busTpl;
            ms.sedanTemplate = sedanTpl;
            ms.hatchTemplate = hatchTpl;
            ms.people = peopleTpl;
            ms.peopleNames = new List<string>(peopleTpl.Keys);
            ms.peopleTemplates = new List<GameObject>(peopleTpl.Values);
            root.missions = ms;
            root.sedanTemplate = sedanTpl;
            root.taxiTemplate = taxiTpl;
            Debug.Log("SETUP missions wired giver=" + (giverT != null) + " beam=" + (beamGo != null) + " bus=" + (busTpl != null));

            // day and night, from main.gd's _tod_apply
            var todGo = new GameObject("Tod");
            var todC = todGo.AddComponent<Tod>();
            var sunGo = GameObject.Find("Sun");
            if (sunGo != null) todC.sun = sunGo.GetComponent<Light>();
            todC.skyDay = RenderSettings.skybox;
            if (todC.skyDay != null)
            {
                // his night sky is a plain gradient, so no panorama and no sun disc
                AssetDatabase.DeleteAsset("Assets/Scenes/SkyNight.mat");
                // a real CC0 night panorama instead of the flat gradient, through the same sky shader
                var nightMat = new Material(Shader.Find("Game/GodotSky"));
                var nightTex = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Game/sky/sky_night.hdr");
                if (nightTex != null) nightMat.SetTexture("_MainTex", nightTex);
                nightMat.SetColor("_HorizonCol", new Color(0.11f, 0.11f, 0.22f));
                // 1.1: a blue night with a violet city glow on the skyline, not a brown-grey one
                nightMat.SetColor("_Tint", new Color(0.62f, 0.74f, 1.35f));
                nightMat.SetColor("_Glow", new Color(0.20f, 0.13f, 0.30f));
                nightMat.SetFloat("_Soft", 0.14f);
                nightMat.SetFloat("_Exposure", 0.85f);
                AssetDatabase.CreateAsset(nightMat, "Assets/Scenes/SkyNight.mat");
                todC.skyNight = nightMat;
            }
            foreach (var pl in Object.FindObjectsOfType<Light>())
            {
                if (pl.type != LightType.Point) continue;
                todC.lamps.Add(pl);
                todC.lampBase.Add(pl.intensity);
            }
            todC.Apply();
            ms.tod = todC;
            RenderProbeForShot("day");
            // the shot renders in one Unity session and the world in another, so the shadow quality
            // set during the world build does not survive into the frame: set it here as well
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowDistance = 70f;
            QualitySettings.antiAliasing = 2;
            if (todC.sun != null) { todC.sun.shadows = LightShadows.Soft; todC.sun.shadowStrength = 0.95f; todC.sun.renderMode = LightRenderMode.ForcePixel; }
            // shadows are on in the settings and on the light, and no frame has ever shown one.
            // Count what is actually casting near the camera and print the light's own direction.
            int casters = 0, total = 0;
            var camPos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr == null) continue;
                total++;
                if (mr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off
                    && Vector3.Distance(mr.bounds.center, camPos) < 80f) casters++;
            }
            Debug.Log("SETUP shadowcasters near=" + casters + " of " + total
                + " sunShadows=" + (todC.sun != null ? todC.sun.shadows.ToString() : "-")
                + " renderMode=" + (todC.sun != null ? todC.sun.renderMode.ToString() : "-")
                + " fwd=" + (todC.sun != null ? todC.sun.transform.forward.ToString("F2") : "-")
                + " qsShadows=" + QualitySettings.shadows
                + " cascades=" + QualitySettings.shadowCascades
                + " shadowDist=" + QualitySettings.shadowDistance
                + " pixelLights=" + QualitySettings.pixelLightCount
                + " device=" + SystemInfo.graphicsDeviceName
                + " gfxApi=" + SystemInfo.graphicsDeviceType
                + " supportsShadows=" + SystemInfo.supportsShadows
                + " maxTexSize=" + SystemInfo.maxTextureSize);
            Debug.Log("SETUP tod wired lamps=" + todC.lamps.Count + " sun=" + (todC.sun != null)
                + " shadowQuality=" + QualitySettings.shadows + " strength=" + (todC.sun != null ? todC.sun.shadowStrength : -1f)
                + " dist=" + QualitySettings.shadowDistance + " azimuth=" + todC.sunAzimuth + " sunI=" + (todC.sun != null ? todC.sun.intensity : -1f)
                + " amb=" + RenderSettings.ambientIntensity + " fog=" + RenderSettings.fogDensity);
            pc.Play("Idle");

            // combat wiring: every pedestrian reports to the game root
            foreach (var n in Object.FindObjectsOfType<Npc>())
            {
                n.root = root;
                if (n.player == null) n.player = playerGo.transform;
                root.npcs.Add(n);
            }
            Debug.Log("SETUP npcs wired " + root.npcs.Count);

            // police cars are cloned at runtime, so the model ships in the scene as a
            // hidden template rather than a prefab the build cannot see.
            var policeSrc = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel("police"));
            if (policeSrc != null)
            {
                var tpl = (GameObject)Object.Instantiate(policeSrc);
                tpl.name = "CopTemplate";
                foreach (var r in tpl.GetComponentsInChildren<Renderer>())
                {
                    foreach (var mat in r.materials)
                    {
                        if (mat == null) continue;
                        string mn = mat.name.ToLower();
                        if (mn.Contains("body_pbr"))
                        {
                            PaintColour(mat, new Color(0.96f, 0.96f, 0.95f));
                            SetGloss(mat, 0.4f); SetMetallic(mat, 0.28f);
                        }
                        else if (mn.Contains("glass")) SetColor(mat, new Color(0.3f, 0.36f, 0.38f, 0.2f));
                    }
                }
                var rb = tpl.GetComponentsInChildren<Renderer>();
                float y0 = -60f;
                if (rb.Length > 0)
                {
                    Bounds b = rb[0].bounds;
                    foreach (var r in rb) b.Encapsulate(r.bounds);
                    y0 = -60f - b.min.y;
                }
                tpl.transform.position = new Vector3(0f, y0, 0f);
                CarLook.Apply(tpl);
                DriverSeat.Seat(tpl, "police", 1);
                tpl.AddComponent<Lightbar>();
                tpl.SetActive(false);
                root.copTemplate = tpl;
                Debug.Log("SETUP cop template ready at y " + y0.ToString("F2"));
            }

            // The sound object and the diagnostic box have to be part of the scene BEFORE it is saved:
            // objects created after SaveScene live only in this editor session, so the built scene had
            // neither and the APK shipped no audio at all. They are created here, then the scene is saved.
            // all of his sound: the clips are referenced from this object so they ship in the build
            var sfxGo = new GameObject("Sfx");
            var sfx = sfxGo.AddComponent<Sfx>();
            var clipList = new System.Collections.Generic.List<AudioClip>();
            foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Game/sfx" }))
            {
                var ac = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g));
                if (ac != null) clipList.Add(ac);
            }
            sfx.clips = clipList.ToArray();
            sfx.root = Object.FindObjectOfType<GameRoot>();
            Debug.Log("SETUP sfx clips=" + clipList.Count);
            var diagGo = new GameObject("Diag");
            var diag = diagGo.AddComponent<Diag>();
            diag.gameCam = cam;
            diag.player = pc;

            // 1.2: the soft contact shadow under cars and people. The material is an asset so its
            // shader ships; GameRoot keeps it for the cars and people made while playing.
            {
                const string blobPath = "Assets/Game/blob_shadow.mat";
                var blobMat = AssetDatabase.LoadAssetAtPath<Material>(blobPath);
                var blobSh = Shader.Find("Game/BlobShadow");
                if (blobMat == null && blobSh != null)
                {
                    blobMat = new Material(blobSh);
                    blobMat.name = "blob_shadow";
                    blobMat.renderQueue = 2940;
                    AssetDatabase.CreateAsset(blobMat, blobPath);
                    AssetDatabase.SaveAssets();
                }
                Blob.Mat = blobMat;
                if (root != null) root.blobMat = blobMat;
                Blob.AttachAll();
                Debug.Log("SETUP blob shadows mat=" + (blobMat != null) + " shader=" + (blobSh != null));
            }

            if (save)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("SETUP saved " + ScenePath);
            }

            // ---- frame check ----
            var uiCamGo = GameObject.Find("UI Camera");
            var ui = uiCamGo != null ? uiCamGo.GetComponent<Camera>() : null;
            var rigT = rig.transform;
            rigT.position = playerGo.transform.position + new Vector3(0f, 1.5f, 0f)
                + new Vector3(0f, Mathf.Sin(0.30f), -Mathf.Cos(0.30f)) * 5.2f;
            rigT.LookAt(playerGo.transform.position + new Vector3(0f, 1.5f, 0f));
            if (model != null)
            {
                var an = model.GetComponent<Animator>();
                if (an != null && an.runtimeAnimatorController != null)
                {
                    // combat stage check: a pedestrian in front, the player mid punch,
                    // and two stars on the HUD so the hit path is visible in one frame.
                    if (root.npcs.Count > 0)
                    {
                        var near = root.npcs[0];
                        Vector3 fwd = playerGo.transform.forward;
                        near.transform.position = playerGo.transform.position + fwd * 1.7f;
                        near.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(-fwd.x, -fwd.z) * Mathf.Rad2Deg, 0f);
                        near.st = "fight";
                    }
                    // A still frame renders whatever pose the animators are in, and the
                    // animators have not been stepped yet, so put the crowd mid stride.
                    foreach (var n2 in root.npcs)
                    {
                        var a2 = n2.GetComponentInChildren<Animator>();
                        if (a2 == null || a2.runtimeAnimatorController == null) continue;
                        a2.Play("Walk", 0, Random.Range(0f, 1f));
                        a2.Update(0f);
                    }
                    hud.st.stars = 2;
                    hud.st.health = 88f;
                    pc.Attack("Punch");
                    an.Play("Punch", 0, 0f);
                    an.Update(0.16f);
                    Debug.Log("SETUP combat frame: npc in front " + root.npcs.Count + ", punch at 0.16s, stars 2");
                }
            }
            DumpShadowMaterials();
            WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_player.png", 1280, 720);
            ProbeBand(cam);

            // One plain cube on the road, casting. If this casts nothing the fault is global, and
            // if it casts while the street does not the fault is in the kit's own materials.
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "ShadowTestCube";
                Vector3 fp = cam.transform.position + cam.transform.forward * 10f + Vector3.up * 2f;
                cube.transform.position = fp;
                cube.transform.localScale = new Vector3(2f, 2f, 2f);
                var cr = cube.GetComponent<MeshRenderer>();
                cr.sharedMaterial = new Material(Shader.Find("Standard"));
                cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                cr.receiveShadows = true;
                // The engine reads RenderSettings.sun for the directional sun, not whatever light we
                // happen to hold a reference to. Log both, and every directional light in the scene,
                // so the whole lighting-settings class is either named or eliminated in one line.
                Debug.Log("SETUP suncheck renderSettingsSun=" + (RenderSettings.sun != null ? RenderSettings.sun.name : "null")
                    + " sameAsTodSun=" + (todC.sun != null && RenderSettings.sun == todC.sun)
                    + " rsSunShadows=" + (RenderSettings.sun != null ? RenderSettings.sun.shadows.ToString() : "-")
                    + " todShadows=" + (todC.sun != null ? todC.sun.shadows.ToString() : "-")
                    + " camPath=" + cam.renderingPath + " actual=" + cam.actualRenderingPath
                    + " shadowDist=" + QualitySettings.shadowDistance + " cascades=" + QualitySettings.shadowCascades
                    + " shadows=" + QualitySettings.shadows + " ambientMode=" + RenderSettings.ambientMode
                    + " ambient=" + RenderSettings.ambientIntensity + " fog=" + RenderSettings.fog);
                foreach (var dl in Object.FindObjectsOfType<Light>())
                {
                    if (dl.type != LightType.Directional) continue;
                    Debug.Log("SETUP dirlight " + dl.name + " shadows=" + dl.shadows
                        + " strength=" + dl.shadowStrength + " intensity=" + dl.intensity
                        + " rot=" + dl.transform.rotation.eulerAngles.ToString("F1")
                        + " enabled=" + dl.enabled + " active=" + dl.gameObject.activeInHierarchy
                        + " isSun=" + (RenderSettings.sun == dl) + " cullingMask=" + dl.cullingMask);
                }
                if (RenderSettings.sun == null && todC.sun != null) RenderSettings.sun = todC.sun;
                Debug.Log("SETUP shadowtest cube at " + fp.ToString("F1")
                    + " cam " + cam.transform.position.ToString("F1")
                    + " fwd " + cam.transform.forward.ToString("F2")
                    + " viewport " + cam.WorldToViewportPoint(fp).ToString("F2")
                    + " shader=" + cr.sharedMaterial.shader.name
                    + " pass=" + cr.sharedMaterial.FindPass("ShadowCaster"));
                WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_shadowtest.png", 640, 360);
                QualitySettings.shadowCascades = 1;
                QualitySettings.shadowDistance = 30f;
                WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_shadowtest_b.png", 640, 360);
                // PCF filtering is the part a software GL driver is most likely to get wrong, so
                // the third frame drops it entirely: hard shadows, one cascade, twenty-five metres.
                QualitySettings.shadowDistance = 25f;
                if (todC.sun != null) todC.sun.shadows = LightShadows.Hard;
                WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_shadowtest_c.png", 640, 360);
                if (todC.sun != null) todC.sun.shadows = LightShadows.Soft;
                QualitySettings.shadowCascades = 2;
                QualitySettings.shadowDistance = 70f;
                Object.DestroyImmediate(cube);
            }

            // The pale band sits where the strip between the pavement edge and the building line
            // projects. If that strip has no ground under it, the band is the background showing
            // through a hole. Clear to magenta with no skybox and no HUD: whatever turns magenta is
            // a gap in the world rather than a wall.
            {
                var sky = RenderSettings.skybox;
                var cf = cam.clearFlags; var bg = cam.backgroundColor;
                RenderSettings.skybox = null;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(1f, 0f, 1f, 1f);
                WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_hole.png", 640, 360);
                cam.clearFlags = cf; cam.backgroundColor = bg; RenderSettings.skybox = sky;
            }

            // driving check: the same street with the player behind the wheel of a car.
            // Only for the frame pass, never saved into the scene the build ships.
            if (!save)
            {
                var carNear = root.NearestCar();
                if (carNear == null)
                {
                    var byName = GameObject.Find("car_taxi_0");
                    if (byName != null) carNear = byName.GetComponent<Car>();
                }
                Debug.Log("SETUP drive pick: registry=" + Car.All.Count + " car=" + (carNear != null));
                if (carNear != null)
                {
                    root.EnterCar(carNear);
                    carNear.transform.position = new Vector3(-2.6f, carNear.transform.position.y, -50f);
                    carNear.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    hud.st.prompt = "انزل";
                    hud.st.mode = "car";
                    hud.st.car_hp = 74f;
                    hud.st.car_speed = 12f;
                    rigT.position = carNear.transform.position + new Vector3(0f, 3.6f, 7.4f);
                    rigT.LookAt(carNear.transform.position + new Vector3(0f, 1.0f, -6f));
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_drive.png", 1280, 720);
                    Debug.Log("SETUP drive frame: car " + carNear.name + " speed " + root.carSpeed.ToString("F1"));
                    // 1.2: what stands at the end of the street (the brown block in this frame)
                    foreach (var seZ in new[] { -1f, 1f })
                    {
                        var seRay = new Ray(new Vector3(0f, 6f, carNear.transform.position.z), new Vector3(0f, 0.02f, seZ));
                        var seHits = new System.Collections.Generic.List<KeyValuePair<float, string>>();
                        foreach (var seR in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        {
                            if (!seR.enabled || !seR.gameObject.activeInHierarchy) continue;
                            float seHd;
                            if (seR.bounds.IntersectRay(seRay, out seHd) && seHd > 20f)
                            {
                                var seMt = seR.sharedMaterial;
                                seHits.Add(new KeyValuePair<float, string>(seHd, seR.name + "<" + (seR.transform.parent != null ? seR.transform.parent.name : "-") + "> mat=" + (seMt != null ? seMt.name + "/" + seMt.shader.name : "none") + " size=" + seR.bounds.size.ToString("F0") + " at=" + seR.bounds.center.ToString("F0")));
                            }
                        }
                        seHits.Sort((x1, x2) => x1.Key.CompareTo(x2.Key));
                        for (int seI = 0; seI < Mathf.Min(6, seHits.Count); seI++)
                            Debug.Log("SETUP streetend z" + (seZ > 0f ? "+" : "-") + " d=" + seHits[seI].Key.ToString("F0") + " " + seHits[seI].Value);
                    }
                    // 1.2: the view down the avenue to its south end, from the pavement
                    rigT.position = new Vector3(-4.2f, 2.0f, -28f);
                    rigT.LookAt(new Vector3(-0.5f, 5f, -110f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_street_end.png", 1280, 720);
                    // 1.2: shadows as the phone draws them at the top setting, before (1024 px, 40 m,
                    // no contact shadows) and after (2048 px, 45 m, soft patch under cars and people)
                    {
                        var shKeepRes = QualitySettings.shadowResolution;
                        float shKeepDist = QualitySettings.shadowDistance;
                        rigT.position = carNear.transform.position + new Vector3(5.6f, 2.4f, -1.5f);
                        rigT.LookAt(carNear.transform.position + new Vector3(-2.2f, 0.2f, -7f));
                        var shBlobs = new System.Collections.Generic.List<Renderer>();
                        foreach (var shR in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (shR.name == "blob") shBlobs.Add(shR);
                        foreach (var shR in shBlobs) shR.enabled = false;
                        QualitySettings.shadowResolution = ShadowResolution.Medium;
                        QualitySettings.shadowDistance = 40f;
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_shadow_before.png", 1280, 720);
                        foreach (var shR in shBlobs) shR.enabled = true;
                        QualitySettings.shadowResolution = ShadowResolution.High;
                        QualitySettings.shadowDistance = 45f;
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_shadow_after.png", 1280, 720);
                        QualitySettings.shadowResolution = shKeepRes;
                        QualitySettings.shadowDistance = shKeepDist;
                        Debug.Log("SETUP shadow frames blobs=" + shBlobs.Count);
                    }
                    // 1.1: the horn. A traffic car put 12 m ahead in his lane has to hear it and pull over.
                    {
                        Car ahead = null;
                        foreach (var oc in Car.All)
                            if (oc != null && oc != carNear && !oc.parked && !oc.external && !oc.blown && oc.GetComponent<Cop>() == null) { ahead = oc; break; }
                        if (ahead != null)
                        {
                            Vector3 keepP = ahead.transform.position;
                            Quaternion keepR = ahead.transform.rotation;
                            ahead.transform.position = carNear.transform.position + carNear.transform.forward * 12f;
                            root.Honk();
                            Debug.Log("SETUP horn test ahead=" + ahead.name + " yieldT=" + ahead.yieldT.ToString("F1") + (ahead.yieldT > 0f ? " ok" : " NO YIELD"));
                            ahead.transform.position = keepP;
                            ahead.transform.rotation = keepR;
                            ahead.yieldT = 0f;
                        }
                        else Debug.Log("SETUP horn test: no traffic car to try");
                    }
                    // 1.2: the smarter police. Two stars, he drives up the street for 4 s: chasers come
                    // from both sides and two cars close the road ahead of him.
                    {
                        Vector3 polKeepP = carNear.transform.position;
                        carNear.transform.position = new Vector3(-1.2f, polKeepP.y, 40f);
                        carNear.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                        string polRes = root.PursuitTestForShot(carNear, 4f);
                        Debug.Log("SETUP police test " + polRes);
                        hud.st.stars = 2;
                        hud.st.mode = "car";
                        rigT.position = carNear.transform.position + new Vector3(0f, 6.5f, 11f);
                        rigT.LookAt(carNear.transform.position + new Vector3(0f, 0.5f, -26f));
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_police_chase.png", 1280, 720);
                        rigT.position = carNear.transform.position + new Vector3(0f, 34f, -14f);
                        rigT.LookAt(carNear.transform.position + new Vector3(0f, 0f, -16f));
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_police_top.png", 960, 720);
                        root.PursuitClearForShot();
                        hud.st.stars = 0;
                        carNear.transform.position = polKeepP;
                    }
                    root.ExitCar();
                }
            }
            if (!save)
            {
                playerGo.transform.position = new Vector3(MissionSystem.Hub.x - 3.0f, 0.05f, MissionSystem.Hub.z + 2.0f);
                hud.st.prompt = "مهمة ١: يوم أول في الحارة";
                hud.st.msg = "";
                hud.st.msg_t = 0f;
                hud.st.mode = "foot";
                hud.st.stars = 0;
                hud.st.car_hp = -1f;
                rigT.position = new Vector3(MissionSystem.Hub.x - 6.4f, 3.2f, MissionSystem.Hub.z + 7.6f);
                rigT.LookAt(new Vector3(MissionSystem.Hub.x, 1.4f, MissionSystem.Hub.z));
                WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_mission.png", 1280, 720);
                Debug.Log("SETUP mission frame: giver at hub, prompt " + hud.st.prompt);

                // the two mission zones are raised at runtime, so raise them here and look
                if (ms != null)
                {
                    hud.st.prompt = "";
                    ms.BuildZoneForShot(3);
                    playerGo.transform.position = new Vector3(100f, 0.05f, 236f);
                    rigT.position = new Vector3(100f, 3.6f, 246f);
                    rigT.LookAt(new Vector3(100f, 1.4f, 228f));
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_zone3.png", 1280, 720);
                    Debug.Log("SETUP zone3 frame");

                    // the blocks just past the street's end, where the facades are drawn on: one shot
                    // along the row from the cross road, one at a corner so a side wall shows too
                    playerGo.transform.position = new Vector3(-14f, 0.05f, 92f);
                    rigT.position = new Vector3(-10f, 3.0f, 100f);
                    rigT.LookAt(new Vector3(-40f, 8f, 74f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_outer.png", 640, 360);
                    rigT.position = new Vector3(-30f, 2.4f, 96f);
                    rigT.LookAt(new Vector3(-58f, 9f, 76f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_outer_b.png", 640, 360);
                    Debug.Log("SETUP outer frames");
                    // the leaves under the street tree at Godot (6.6, 22), and the gutter beside it
                    rigT.position = new Vector3(2.2f, 1.9f, -16.5f);
                    rigT.LookAt(new Vector3(6.8f, 0.2f, -22.5f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_leaves.png", 640, 360);
                    Debug.Log("SETUP leaves frame");
                    // his venues: the pharmacy booth (west, Godot z 10) and the workshop (west, z -36)
                    rigT.position = new Vector3(-1.2f, 2.0f, -3.5f);
                    rigT.LookAt(new Vector3(-7.6f, 1.4f, -10.5f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_pharm.png", 640, 360);
                    rigT.position = new Vector3(1.5f, 2.6f, 28f);
                    rigT.LookAt(new Vector3(-7.2f, 1.6f, 36f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_mech.png", 640, 360);
                    Debug.Log("SETUP venue frames");

                    // the cafe: the hero on the first stool in his sitting take, sampled straight
                    // from the clip (edit-mode Animator updates are unreliable)
                    {
                        var sitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Scenes/Clip_Jg_Sit.anim");
                        var pan = playerGo.GetComponentInChildren<Animator>();
                        if (sitClip != null && pan != null)
                        {
                            var mt = pan.transform;
                            Vector3 lp0 = mt.localPosition; Quaternion lr0 = mt.rotation;
                            pan.enabled = false;
                            playerGo.transform.position = new Vector3(6.7f, 0.16f, -28f);
                            mt.rotation = Quaternion.Euler(0f, 90f, 0f);
                            mt.localPosition = lp0 + new Vector3(0f, -0.10f, 0f);
                            sitClip.SampleAnimation(pan.gameObject, 2f);
                            rigT.position = new Vector3(3.6f, 1.8f, -25.4f);
                            rigT.LookAt(new Vector3(7.0f, 0.8f, -28.2f));
                            WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_cafe.png", 640, 360);
                            mt.localPosition = lp0; mt.rotation = lr0;
                            pan.enabled = true;
                            Debug.Log("SETUP cafe frame");
                        }
                        else Debug.LogWarning("SETUP cafe frame skipped clip=" + (sitClip != null) + " anim=" + (pan != null));
                    }
                    // a car close up by day: paint, glass, lamps, wheels
                    rigT.position = new Vector3(5.4f, 1.25f, 43.2f);
                    rigT.LookAt(new Vector3(2.6f, 0.75f, 38.4f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_car.png", 640, 360);
                    rigT.position = new Vector3(-0.2f, 1.4f, 9.5f);
                    rigT.LookAt(new Vector3(2.6f, 0.9f, 6.2f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_car_b.png", 640, 360);
                    // every modern car side by side on a plain floor away from the town, painted as
                    // traffic paints them: one frame from the front corner, one from the back corner
                    {
                        string[] lk = { "sedan", "taxi", "police", "hatch", "compact", "microbus", "tuktuk", "sport" };
                        var line = new GameObject("lineup");
                        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                        floor.transform.SetParent(line.transform, false);
                        floor.transform.localScale = new Vector3(6f, 1f, 3f);
                        var fr = floor.GetComponent<Renderer>();
                        if (fr != null) SetColor(fr.sharedMaterial = new Material(fr.sharedMaterial), new Color(0.32f, 0.32f, 0.33f));
                        for (int li = 0; li < lk.Length; li++)
                        {
                            var lsrc = AssetDatabase.LoadAssetAtPath<GameObject>(CarModel(lk[li]));
                            if (lsrc == null) { Debug.LogWarning("SETUP lineup missing " + lk[li]); continue; }
                            var lc = (GameObject)Object.Instantiate(lsrc, line.transform);
                            lc.name = "lineup_" + lk[li];
                            lc.transform.localPosition = new Vector3(-9f + li * 3f, 0f, 0f);
                            var lr = lc.GetComponentsInChildren<Renderer>();
                            Bounds lb = lr[0].bounds;
                            foreach (var r in lr) lb.Encapsulate(r.bounds);
                            lc.transform.position += new Vector3(0f, line.transform.position.y - lb.min.y, 0f);
                            Color lp = CarPaint(lk[li], li);
                            foreach (var r in lr)
                                foreach (var mat in r.materials)
                                {
                                    if (mat == null) continue;
                                    string mn = mat.name.ToLower();
                                    if (mn.Contains("body_pbr")) { PaintColour(mat, lp); SetGloss(mat, 0.4f); SetMetallic(mat, 0.28f); }
                                    else if (mn.Contains("glass")) { SetColor(mat, new Color(0.3f, 0.36f, 0.38f, 0.2f)); SetGloss(mat, 0.08f); SetMetallic(mat, 0.35f); }
                                }
                            CarLook.Apply(lc);
                        }
                        line.transform.position = new Vector3(0f, -200f, 0f);
                        rigT.position = new Vector3(0f, -197.6f, 12.5f);
                        rigT.LookAt(new Vector3(0f, -199.2f, 0f));
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_lineup.png", 1280, 720);
                        rigT.position = new Vector3(0f, -197.6f, -12.5f);
                        rigT.LookAt(new Vector3(0f, -199.2f, 0f));
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_lineup_b.png", 1280, 720);
                        // 1.1: the sedan with the sun behind it, the way his reference video is lit; out here
                        // on the open floor nothing stands between the camera and the sun
                        {
                            var tdx = Object.FindFirstObjectByType<Tod>();
                            var sedanL = line.transform.Find("lineup_sedan");
                            if (tdx != null && tdx.sun != null && sedanL != null)
                            {
                                Vector3 toSun = -tdx.sun.transform.forward;
                                Vector3 flat = new Vector3(toSun.x, 0f, toSun.z).normalized;
                                Vector3 carAt = sedanL.position + Vector3.up * 0.7f;
                                rigT.position = carAt - flat * 6.5f + Vector3.up * 0.4f + Vector3.Cross(Vector3.up, flat) * 1.6f;
                                rigT.rotation = Quaternion.LookRotation(Vector3.Slerp(flat, toSun, 0.5f));
                                WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_sun.png", 1280, 720);
                                Debug.Log("SETUP sun frame toSun=" + toSun + " cam=" + rigT.position);
                            }
                            else Debug.LogWarning("SETUP sun frame skipped");
                        }
                        // 1.1: his own Egyptian police car up close, from the front corner and the back corner
                        {
                            var polL = line.transform.Find("lineup_police");
                            if (polL != null)
                            {
                                foreach (var other in line.GetComponentsInChildren<Transform>())
                                    if (other.parent == line.transform && other != polL && other.name.StartsWith("lineup_")) other.gameObject.SetActive(false);
                                Vector3 polC = polL.position + Vector3.up * 0.8f;
                                rigT.position = polC + new Vector3(3.4f, 0.75f, 4.6f);
                                rigT.LookAt(polC);
                                WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_police.png", 1280, 720);
                                rigT.position = polC + new Vector3(-3.6f, 1.1f, -4.4f);
                                rigT.LookAt(polC);
                                WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_police_b.png", 1280, 720);
                                Debug.Log("SETUP police frames at " + polL.position);
                            }
                            else Debug.LogWarning("SETUP police frames skipped");
                        }
                        Object.DestroyImmediate(line);
                        Debug.Log("SETUP lineup frames");
                    }

                    // the new landmarks: the three pyramids from the link road, Khufu's steps up
                    // close, the tower from the bridge and its entrance with the sign
                    {
                        var lmShots = new[] {
                            new object[] { "/tmp/unity_lm_giza.png", new Vector3(-104f, 9f, 196f), new Vector3(-158f, 12f, 262f) },
                            new object[] { "/tmp/unity_lm_khufu.png", new Vector3(-136f, 2.2f, 219f), new Vector3(-150f, 15f, 250f) },
                            new object[] { "/tmp/unity_lm_tower.png", new Vector3(14f, 3f, 104f), new Vector3(0f, 38f, 160f) },
                            new object[] { "/tmp/unity_lm_tower_door.png", new Vector3(7f, 2.4f, 140f), new Vector3(0f, 4.5f, 153f) },
                            new object[] { "/tmp/unity_lm_sphinx.png", new Vector3(-52f, 3.2f, 228f), new Vector3(-74f, 3.4f, 220f) },
                            new object[] { "/tmp/unity_lm_sphinx_giza.png", new Vector3(-48f, 5f, 206f), new Vector3(-112f, 9f, 246f) } };
                        foreach (var sh in lmShots)
                        {
                            rigT.position = (Vector3)sh[1];
                            rigT.LookAt((Vector3)sh[2]);
                            WorldBuilder.RenderShot(cam, null, null, (string)sh[0], 1280, 720);
                        }
                        Debug.Log("SETUP landmark frames");
                    }

                    // mission 1 as it starts: the bus at the kerb by the hub, the green column over it
                    Vector3 keepPos = playerGo.transform.position;
                    float keepCash = root.cash;
                    try { ms.StartMission(0); }
                    catch (System.Exception ex) { Debug.LogWarning("SETUP m1 start threw " + ex); }
                    {
                        var mb = GameObject.Find("mission_bus");
                        if (mb != null)
                        {
                            var mbr = mb.GetComponentsInChildren<Renderer>();
                            Bounds mbb = mbr[0].bounds;
                            foreach (var r in mbr) mbb.Encapsulate(r.bounds);
                            Debug.Log("SETUP m1 bus at " + mb.transform.position.ToString("F2") + " bounds " + mbb.center.ToString("F2") + " size " + mbb.size.ToString("F2")
                                      + " prompt car " + (root.NearestCar() != null ? root.NearestCar().name : "none"));
                        }
                        else Debug.LogWarning("SETUP m1 no bus");
                        playerGo.transform.position = new Vector3(MissionSystem.Hub.x - 2.2f, 0.05f, MissionSystem.Hub.z);
                        hud.st.prompt = "";
                        rigT.position = new Vector3(MissionSystem.Hub.x - 4.5f, 3.0f, MissionSystem.Hub.z + 8f);
                        rigT.LookAt(new Vector3(4.8f, 1.4f, -53f));
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_m1.png", 1280, 720);
                        rigT.position = new Vector3(-3f, 7f, -8f);
                        rigT.LookAt(new Vector3(4.8f, 6f, -53f));
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_m1_far.png", 1280, 720);
                        // the microbus fares: waiting facing the road, walking to the door, seated, stepping out
                        try
                        {
                            Vector3 f0 = ms.M1FareShot(0);
                            rigT.position = f0 + new Vector3(4.2f, 1.5f, 3.2f);
                            rigT.LookAt(f0 + new Vector3(0f, 1.0f, 0f));
                            WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_m1_wait.png", 960, 540);
                            Vector3 f1 = ms.M1FareShot(1);
                            rigT.position = f1 + new Vector3(-2.3f, 2.0f, 6.0f);
                            rigT.LookAt(f1 + new Vector3(0.6f, 0.9f, 0.4f));
                            WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_m1_board.png", 960, 540);
                            Vector3 f2 = ms.M1FareShot(2);
                            rigT.position = f2 + new Vector3(-2.9f, 0.75f, -0.9f);
                            rigT.LookAt(f2);
                            WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_m1_seated.png", 960, 540);
                            Vector3 f3 = ms.M1FareShot(3);
                            rigT.position = f3 + new Vector3(-4.5f, 2.0f, 5.5f);
                            rigT.LookAt(f3 + new Vector3(0f, 0.9f, 0f));
                            WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_m1_alight.png", 960, 540);
                            // the arrow to the next fare, with the mission panels, seen from behind the player
                            ms.SetTarget(new Vector3(-4f, 0f, 30f));
                            ms.SyncHudNow();
                            playerGo.transform.position = new Vector3(2.5f, 0.05f, -20f);
                            playerGo.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                            hud.st.prompt = "";
                            rigT.position = new Vector3(4.5f, 3.4f, -27f);
                            rigT.LookAt(new Vector3(1.5f, 1.4f, -14f));
                            if (root.gameCam == null) root.gameCam = cam;
                            WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_hud_arrow.png", 1280, 720);
                            Debug.Log("SETUP hud arrow frame target " + ms.target.ToString("F1"));
                        }
                        catch (System.Exception ex) { Debug.LogWarning("SETUP m1 fare shots threw " + ex); }
                        foreach (var o in Object.FindObjectsOfType<GameObject>())
                            if (o != null && (o.name == "mission_bus" || o.name.StartsWith("pax_") || o.name == "JobMarker" || o.name == "TargetBeam"))
                                Object.DestroyImmediate(o);
                        ms.state = "idle";
                    }

                    // the taxi: called from the pavement to the pyramids, comes along the road, takes him
                    {
                        if (hud.pins == null || hud.pins.Count == 0) hud.pins = GameRoot.DefaultPins();
                        // on the pavement, which is 0.16 m up: at 0.05 his feet were inside it in the frame
                        playerGo.transform.position = new Vector3(-6.4f, 0.17f, 20f);
                        var pcx = playerGo.GetComponent<PlayerController>();
                        if (pcx != null) pcx.mode = "foot";
                        int pyr = 9;
                        for (int pi = 0; pi < hud.pins.Count; pi++) if (hud.pins[pi].name == "الأهرامات") pyr = pi;
                        try
                        {
                            root.CallTaxi(pyr);
                            string tst = root.taxiState;
                            int steps = 0;
                            while (tst == "coming" && steps < 6000) { tst = root.TaxiStepForShot(0.05f); steps++; }
                            Debug.Log("SETUP taxi " + tst + " after " + (steps * 0.05f).ToString("F1") + " s at " + (root.taxiCar != null ? root.taxiCar.transform.position.ToString("F1") : "none"));
                            if (root.taxiCar != null)
                            {
                                Vector3 tp = root.taxiCar.transform.position;
                                rigT.position = new Vector3(-8.5f, 2.4f, 13f);
                                rigT.LookAt(tp + new Vector3(0f, 0.9f, 0f));
                                WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_taxi_arrive.png", 1280, 720);
                                // 1.1: the hero up close from the front while he waves the taxi down (his
                                // animator has been stepped here, so he is posed), to judge skin, clothes, rim
                                {
                                    var heroAn = playerGo.GetComponentInChildren<Animator>();
                                    Transform heroFace = heroAn != null ? heroAn.transform : playerGo.transform;
                                    Vector3 heroFwd = heroFace.forward; heroFwd.y = 0f; heroFwd.Normalize();
                                    Vector3 heroChest = playerGo.transform.position + Vector3.up * 1.3f;
                                    Vector3 heroKeepP = rigT.position; Quaternion heroKeepR = rigT.rotation;
                                    rigT.position = heroChest + heroFwd * 2.2f + Vector3.Cross(Vector3.up, heroFwd) * 0.8f + Vector3.up * 0.1f;
                                    rigT.LookAt(heroChest);
                                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_hero.png", 960, 720);
                                    rigT.position = heroKeepP; rigT.rotation = heroKeepR;
                                    Debug.Log("SETUP hero close frame at " + playerGo.transform.position);
                                }
                                root.TaxiBoardForShot();
                                tst = root.taxiState;
                                steps = 0;
                                bool shotMid = false;
                                while (tst == "ride" && steps < 12000)
                                {
                                    tst = root.TaxiStepForShot(0.05f);
                                    steps++;
                                    if (!shotMid && root.taxiCar != null && root.taxiCar.transform.position.x < -120f)
                                    {
                                        shotMid = true;
                                        var tc = root.taxiCar.transform;
                                        rigT.position = tc.position - tc.forward * 8f + Vector3.up * 3f;
                                        rigT.LookAt(tc.position + tc.forward * 6f + Vector3.up * 1f);
                                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_taxi_ride.png", 1280, 720);
                                    }
                                }
                                Debug.Log("SETUP taxi ride " + tst + " after " + (steps * 0.05f).ToString("F1") + " s, player at " + playerGo.transform.position.ToString("F1"));
                                Vector3 pp2 = playerGo.transform.position;
                                rigT.position = pp2 + new Vector3(10f, 6f, -12f);
                                rigT.LookAt(pp2 + new Vector3(-8f, 6f, 20f));
                                WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_taxi_drop.png", 1280, 720);
                                if (root.taxiCar != null) Object.DestroyImmediate(root.taxiCar.gameObject);
                            }
                        }
                        catch (System.Exception ex) { Debug.LogWarning("SETUP taxi threw " + ex); }
                        root.taxiState = "";
                        root.cash = keepCash;
                        playerGo.transform.position = keepPos;
                        if (root.taxiCar != null) Object.DestroyImmediate(root.taxiCar.gameObject);
                        // the voice player the mission's lines made outside play mode: the game makes its own
                        var narr = GameObject.Find("Narration");
                        if (narr != null) Object.DestroyImmediate(narr);
                    }
                    // drivers at the wheel: the first taxi and the microbus, from the kerb side
                    foreach (var dcar in Object.FindObjectsOfType<Car>())
                    {
                        foreach (Transform ch in dcar.transform)
                        {
                            if (ch.name != "driver") continue;
                            var drs = ch.GetComponentsInChildren<Renderer>();
                            if (drs.Length == 0) continue;
                            Bounds db = drs[0].bounds;
                            foreach (var r in drs) db.Encapsulate(r.bounds);
                            var crs = dcar.GetComponentsInChildren<Renderer>();
                            Bounds cbd = crs[0].bounds;
                            foreach (var r in crs) if (!r.transform.IsChildOf(ch)) cbd.Encapsulate(r.bounds);
                            Debug.Log("SETUP driverpos " + dcar.name + " car " + cbd.center.ToString("F2") + " size " + cbd.size.ToString("F2")
                                      + " driver " + db.center.ToString("F2") + " size " + db.size.ToString("F2"));
                        }
                    }
                    rigT.position = new Vector3(2.9f, 4.6f, 41.5f);
                    rigT.LookAt(new Vector3(2.5f, 0.8f, 38.2f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_driver.png", 640, 360);
                    rigT.position = new Vector3(-5.6f, 1.7f, 13.6f);
                    rigT.LookAt(new Vector3(-2.6f, 1.2f, 16f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_driver_b.png", 640, 360);
                    Debug.Log("SETUP driver frames " + DriverSeat.Summary);
                    // a street tree brought down by a car, as GameRoot.TreeTilt lays it, leaves still falling
                    {
                        var treesRoot = GameObject.Find("Trees");
                        if (treesRoot != null && treesRoot.transform.childCount > 3)
                        {
                            var tn = treesRoot.transform.GetChild(3);
                            var trs = tn.GetComponentsInChildren<Renderer>();
                            Bounds tb = trs[0].bounds;
                            foreach (var r in trs) tb.Encapsulate(r.bounds);
                            Vector3 tpos = new Vector3(tb.center.x, 0f, tb.center.z);
                            var pv = new GameObject("treePivot");
                            pv.transform.position = tpos;
                            var oldParent = tn.parent;
                            tn.SetParent(pv.transform, true);
                            Vector3 away = new Vector3(-Mathf.Sign(tpos.x), 0f, 0.25f).normalized;
                            pv.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.up * Mathf.Cos(1.45f) + away * Mathf.Sin(1.45f));
                            Elosta.Fx.LeafBurst(tpos + Vector3.up * 2.5f, 26);
                            foreach (var ps in Object.FindObjectsOfType<ParticleSystem>()) ps.Simulate(0.45f, true, true);
                            rigT.position = new Vector3(-Mathf.Sign(tpos.x) * 3.5f, 2.6f, tpos.z - 9f);
                            rigT.LookAt(tpos + new Vector3(-Mathf.Sign(tpos.x) * 2.5f, 0.8f, 0f));
                            WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_tree.png", 640, 360);
                            pv.transform.rotation = Quaternion.identity;
                            tn.SetParent(oldParent, true);
                            Object.DestroyImmediate(pv);
                            foreach (var ex in GameObject.FindObjectsOfType<Elosta.FxLife>()) Object.DestroyImmediate(ex.gameObject);
                            Debug.Log("SETUP tree frame at " + tpos.ToString("F1"));
                        }
                    }
                    // the front menu over the street, main page and mission list
                    {
                        var hs = hud.st;
                        bool tOn = hs.title_on;
                        hs.title_on = true; hs.menu_t = 3f; hs.menu_page_t = 3f; hs.menu_black = 0f;
                        hs.menu_has_save = true; hs.menu_mission_idx = 2;
                        hs.menu_save_line = "المهمة ٣ من ٥ — ١٬٢٥٠ ج";
                        hs.menu_titles = MissionSystem.TITLES; hs.menu_pay = MissionSystem.BASE_PAY;
                        rigT.position = new Vector3(1.2f, 3.2f, -20f);
                        rigT.LookAt(new Vector3(-0.6f, 1.7f, 0f));
                        hs.menu_page = "main";
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_menu.png", 1280, 720);
                        hs.menu_page = "missions";
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_menu_m.png", 1280, 720);
                        // 1.5: the update notice over the main page, and the rules behind it
                        {
                            hs.menu_page = "main";
                            hud.ShowUpdate("1.6", "1.5");
                            hud.Rebuild(1280, 720);
                            hs.menu_t = 5f;
                            WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_update.png", 1280, 720);
                            WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_update_t.png", 960, 720);
                            hud.updOpen = false; hs.menu_t = 3f;
                            bool okV = UpdateCheck.Newer("1.6", "1.5") && UpdateCheck.Newer("1.10", "1.9") && UpdateCheck.Newer("2", "1.9")
                                && !UpdateCheck.Newer("1.5", "1.5") && !UpdateCheck.Newer("1.4", "1.5") && !UpdateCheck.Newer("", "1.5")
                                && !UpdateCheck.Newer("<html>", "1.5") && UpdateCheck.Parse("{\"version\":\"1.6\"}") == "1.6" && UpdateCheck.Parse("<html>") == "";
                            Debug.Log("SETUP update rules " + (okV ? "PASS" : "FAIL"));
                        }
                        hs.menu_page = "settings";
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_menu_s.png", 1280, 720);
                        hs.menu_page = "main";
                        // the same front page on a long phone (20:9) and on a tablet (4:3)
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_menu_w.png", 1600, 720);
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_menu_t.png", 960, 720);
                        // paused over the game: no key art, the street shows
                        hs.menu_paused = true;
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_menu_p.png", 1280, 720);
                        hs.menu_paused = false;
                        Debug.Log("SETUP menu art " + hud.MenuArtOn);
                        hs.menu_page = "main"; hs.title_on = tOn;
                        Debug.Log("SETUP menu frames");
                    }
                    // the hero with a club and with the pistol, standing in his idle take
                    {
                        var idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Scenes/Clip_Jg_Idle.anim");
                        var pan2 = playerGo.GetComponentInChildren<Animator>();
                        Transform handT = pan2 != null ? GameRoot.SkinBone(pan2.transform, "RightHand") : null;
                        if (idleClip != null && pan2 != null && handT != null)
                        {
                            pan2.enabled = false;
                            playerGo.transform.position = new Vector3(0.5f, 0.05f, -20f);
                            pan2.transform.rotation = Quaternion.Euler(0f, 200f, 0f);
                            idleClip.SampleAnimation(pan2.gameObject, 0.5f);
                            rigT.position = new Vector3(0.5f - 0.6f, 1.5f, -20f - 2.4f);
                            rigT.LookAt(new Vector3(0.5f, 1.0f, -20f));
                            foreach (var kind in new[] { "club", "bat" })
                            {
                                var w = GameRoot.WeaponForShot(handT, kind);
                                WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_weapon_" + kind + ".png", 640, 360);
                                Object.DestroyImmediate(w);
                            }
                            pan2.enabled = true;
                            Debug.Log("SETUP weapon frames hand=" + handT.name + " scale=" + handT.lossyScale.ToString("F3"));
                        }
                        else Debug.LogWarning("SETUP weapon frames skipped");
                    }
                    // 2.0: the sports car (Honda NSX 1990 by Lexyc16, CC BY 4.0) in the street, from the
                    // front corner and the back corner, then put back where the traffic left it
                    {
                        var spGo = GameObject.Find("car_sport_6");
                        if (spGo != null)
                        {
                            Vector3 spKeepP = spGo.transform.position;
                            Quaternion spKeepR = spGo.transform.rotation;
                            spGo.transform.position = new Vector3(2.4f, spKeepP.y, -16f);
                            spGo.transform.rotation = Quaternion.Euler(0f, 205f, 0f);
                            Vector3 spMid = spGo.transform.position + Vector3.up * 0.6f;
                            Vector3 spFwd = spGo.transform.forward;
                            Vector3 spSide = Vector3.Cross(Vector3.up, spFwd);
                            rigT.position = spMid + spFwd * 5.2f + spSide * 2.6f + Vector3.up * 0.55f;
                            rigT.LookAt(spMid);
                            WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_sport_front.png", 1280, 720);
                            rigT.position = spMid - spFwd * 5.4f - spSide * 2.4f + Vector3.up * 0.7f;
                            rigT.LookAt(spMid);
                            WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_sport_back.png", 1280, 720);
                            var spRends = spGo.GetComponentsInChildren<Renderer>();
                            Bounds spB = spRends[0].bounds;
                            foreach (var spR in spRends) spB.Encapsulate(spR.bounds);
                            Debug.Log("SETUP sport car size " + spB.size.ToString("F2") + " renderers " + spRends.Length);
                            spGo.transform.position = spKeepP;
                            spGo.transform.rotation = spKeepR;
                        }
                        else Debug.LogWarning("SETUP sport car missing");
                    }
                    // the edge of the map from the pyramids road: the city should carry on
                    rigT.position = new Vector3(-120f, 3.2f, 205f);
                    rigT.LookAt(new Vector3(-175f, 12f, 292f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_edge.png", 640, 360);
                    rigT.position = new Vector3(150f, 3.2f, 95f);
                    rigT.LookAt(new Vector3(240f, 10f, 160f));
                    WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_edge_b.png", 640, 360);
                    // a car blowing up on the street, a quarter second in
                    {
                        Vector3 bp = new Vector3(-2.2f, 0.7f, 6f);
                        Elosta.Fx.Explosion(bp);
                        foreach (var ps in Object.FindObjectsOfType<ParticleSystem>()) ps.Simulate(0.25f, true, true);
                        playerGo.transform.position = new Vector3(4f, 0.05f, -8f);
                        rigT.position = new Vector3(5.5f, 2.4f, -9f);
                        rigT.LookAt(new Vector3(-2.2f, 2.2f, 6f));
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_boom.png", 640, 360);
                        foreach (var ex in GameObject.FindObjectsOfType<Elosta.FxLife>()) Object.DestroyImmediate(ex.gameObject);
                        foreach (var gq in GameObject.FindObjectsOfType<MeshRenderer>())
                            if (gq != null && gq.gameObject.name == "scorch") Object.DestroyImmediate(gq.gameObject);
                        Debug.Log("SETUP boom frame");
                    }

                    // the avenue at midnight: lamp pools, shop light, lit signs and windows
                    if (todC != null)
                    {
                        todC.tod = 0.0f; todC.fixedTod = true; todC.Apply();
                        RenderProbeForShot("night");
                        rigT.position = new Vector3(1.5f, 2.8f, -34f);
                        rigT.LookAt(new Vector3(-0.5f, 1.6f, -10f));
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_night_street.png", 640, 360);
                        rigT.position = new Vector3(-20f, 4f, 95f);
                        rigT.LookAt(new Vector3(-60f, 6f, 76f));
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_night_outer.png", 640, 360);
                        rigT.position = new Vector3(18f, 3f, 92f);
                        rigT.LookAt(new Vector3(0f, 36f, 160f));
                        WorldBuilder.RenderShot(cam, null, null, "/tmp/unity_night_tower.png", 1280, 720);
                        Debug.Log("SETUP night frames");
                        // 1.5: the Nile by night, at sunset and by day
                        {
                            float nileFar = cam.farClipPlane;
                            cam.farClipPlane = 480f;
                            var nileShots = new[] {
                                new object[] { "/tmp/unity_nile_night.png", 0.0f, new Vector3(-30f, 3.2f, 88.6f), new Vector3(4f, 13f, 160f) },
                                new object[] { "/tmp/unity_nile_dusk.png", 0.735f, new Vector3(-6.5f, 3.4f, 118f), new Vector3(-90f, 1.5f, 128f) },
                                new object[] { "/tmp/unity_nile_dusk_b.png", 0.735f, new Vector3(36f, 4.2f, 89.4f), new Vector3(-20f, -0.5f, 126f) },
                                new object[] { "/tmp/unity_nile_bridge.png", 0.4f, new Vector3(27f, 3.6f, 89.4f), new Vector3(0f, -0.4f, 114f) },
                                new object[] { "/tmp/unity_nile_day.png", 0.4f, new Vector3(-22f, 3.4f, 88.8f), new Vector3(-90f, 0.5f, 135f) },
                                new object[] { "/tmp/unity_nile_deck.png", 0.4f, new Vector3(-3f, 4.6f, 96f), new Vector3(-34f, 0f, 122f) },
                                new object[] { "/tmp/unity_nile_desert.png", 0.4f, new Vector3(-196f, 3.2f, 100f), new Vector3(-150f, 0.5f, 140f) },
                                new object[] { "/tmp/unity_nile_top.png", 0.4f, new Vector3(70f, 60f, 60f), new Vector3(-40f, 0f, 140f) } };
                            foreach (var sh in nileShots)
                            {
                                todC.tod = (float)sh[1]; todC.Apply();
                                rigT.position = (Vector3)sh[2];
                                rigT.LookAt((Vector3)sh[3]);
                                WorldBuilder.RenderShot(cam, null, null, (string)sh[0], 1280, 720);
                            }
                            cam.farClipPlane = nileFar;
                            Debug.Log("SETUP nile frames");
                        }
                        todC.tod = 0.4f; todC.Apply();
                    }
                    // the HUD by day: the radar, the gun shop counter, the arrested screen
                    {
                        hud.root = root;
                        var hs = hud.st;
                        hs.title_on = false;
                        hs.mode = "foot";
                        hs.health = 80f; hs.cash = 640; hs.stars = 2;
                        hs.weapon = "شومة";
                        playerGo.transform.position = new Vector3(-2f, 0.05f, -20f);
                        rigT.position = new Vector3(-2f, 3.0f, -26f);
                        rigT.LookAt(new Vector3(-2f, 1.4f, -12f));
                        hs.msg = "هربت منهم!"; hs.msg_label = "الشرطة"; hs.msg_t = 1.5f;
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_radar.png", 1280, 720);
                        // the radar at Giza: the three pyramids and the Sphinx drawn where they stand
                        {
                            Vector3 keepP = playerGo.transform.position;
                            string keepMsg = hs.msg;
                            hs.msg = "";
                            playerGo.transform.position = new Vector3(-108f, 0.05f, 212f);
                            rigT.position = new Vector3(-100f, 4.2f, 203f);
                            rigT.LookAt(new Vector3(-130f, 8f, 250f));
                            WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_radar_giza.png", 1280, 720);
                            playerGo.transform.position = keepP;
                            rigT.position = new Vector3(-2f, 3.0f, -26f);
                            rigT.LookAt(new Vector3(-2f, 1.4f, -12f));
                            hs.msg = keepMsg;
                            Debug.Log("SETUP radar giza frame");
                        }
                        hs.msg_t = 0f;
                        hs.shop_open = true; hs.shop_t = 1f; hs.shop_cash = 640; hs.shop_owned = "club"; hs.shop_ammo = 0;
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_shop.png", 1280, 720);
                        hs.shop_open = false;
                        hs.over_kind = "busted"; hs.over_t = 2.6f; hs.over_lines = new[] { "دفعت غرامة ٣٢٠ ج", "السلاح اتصادر" };
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_busted.png", 1280, 720);
                        hs.over_kind = "";
                        hs.weapon = "";
                        Debug.Log("SETUP hud frames");
                    }
                    ms.BuildZoneForShot(4);
                    if (todC != null) { todC.tod = 0.93f; todC.fixedTod = true; todC.Apply(); RenderProbeForShot("late"); }
                    ms.SpawnWeddingForShot();
                    foreach (var wa in Object.FindObjectsOfType<Animator>())
                    {
                        if (wa.runtimeAnimatorController == null || !wa.gameObject.activeInHierarchy) continue;
                        if (!wa.gameObject.name.StartsWith("pax_") && wa.transform.root.name.StartsWith("pax_") == false) continue;
                        wa.Play("Walk", 0, Random.value);
                        wa.Update(0f);
                    }
                    playerGo.transform.position = new Vector3(190f, 0.05f, 278f);
                    rigT.position = new Vector3(190f, 3.0f, 281f);
                    rigT.LookAt(new Vector3(190f, 1.6f, 250f));
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_zone4.png", 1280, 720);
                    Debug.Log("SETUP zone4 frame at night");

                    // the compound courtyard, framed on a guard where he actually stands
                    Vector3 gp = ms.GuardPos(0);
                    Debug.Log("SETUP guards=" + ms.GuardCount + " first at " + gp);
                    rigT.position = gp + new Vector3(-6.5f, 3.6f, 6.5f);
                    rigT.LookAt(gp + new Vector3(0f, 1.1f, 0f));
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_compound.png", 1280, 720);
                    Debug.Log("SETUP compound frame");

                    // the phone screens from hud.gd, drawn over the world
                    hud.st.phone_open = true;
                    hud.st.phone_page = "";
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_phone_home.png", 1280, 720);
                    hud.st.phone_page = "map";
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_phone_map.png", 1280, 720);
                    hud.st.phone_page = "camera";
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_phone_cam.png", 1280, 720);
                    hud.st.phone_page = "taxi";
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_phone_taxi.png", 1280, 720);
                    // the album, holding our own last render, to prove the photo window and its quad
                    var shot = new Texture2D(2, 2);
                    shot.LoadImage(System.IO.File.ReadAllBytes("/tmp/unity_zone4.png"));
                    hud.photoTex = shot;
                    hud.photoN = 1;
                    hud.st.phone_page = "photo";
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_phone_photo.png", 1280, 720);
                    hud.st.phone_open = false;
                    hud.st.phone_page = "";
                    Debug.Log("SETUP phone frames");

                    // his phone's own landscape resolution, HUD on, so the frame proves it fits
                    rigT.position = new Vector3(MissionSystem.Hub.x - 6.4f, 3.2f, MissionSystem.Hub.z + 7.6f);
                    rigT.LookAt(new Vector3(MissionSystem.Hub.x, 1.4f, MissionSystem.Hub.z));
                    hud.st.prompt = "مهمة ١: يوم أول في الحارة";
                    if (model != null)
                    {
                        var pa = model.GetComponentInChildren<Animator>();
                        if (pa != null && pa.runtimeAnimatorController != null) { pa.Play("Walk", 0, 0.42f); pa.Update(0f); }
                    }
                    WorldBuilder.RenderShot(cam, ui, hud, "/tmp/unity_hud_1600.png", 1600, 720);
                    Debug.Log("SETUP wide HUD frame 1600x720");

                    // after every frame: the bot plays each mission, the taxi and a retry through
                    hud.st.title_on = false;
                    MissionTest.Shot = (n, cp, lk) =>
                    {
                        // the earlier frames leave their own prompt and stars on the HUD
                        hud.st.prompt = "";
                        hud.st.stars = 0;
                        // the taxi frame came out black: the boot fade was still drawn over it
                        hud.st.menu_black = 0f;
                        if (hud.st.m_fade != 0f) Debug.Log("MTEST frame " + n + ": a scene-cut fade " + hud.st.m_fade.ToString("F2") + " was still over the screen");
                        hud.st.m_fade = 0f;
                        hud.st.title_on = false;
                        rigT.position = cp;
                        rigT.LookAt(lk);
                        WorldBuilder.RenderShot(cam, ui, hud, "/tmp/" + n + ".png", 1280, 720);
                    };
                    try { MissionTest.Run(root, ms); }
                    catch (System.Exception ex) { Debug.Log("MTEST BUG the play-test itself threw " + ex); }
                }
            }
            // the frame this build can be checked on is a phone screenshot, so the facts that
            // explain a wrong frame are printed into the frame

            Debug.Log("SETUP done");
            return playerGo;
        }
    }
}
