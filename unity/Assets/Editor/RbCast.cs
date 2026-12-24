using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Elosta
{
    // 1.6: the realistic cast. Microsoft Rocketbox avatars (MIT, Assets/Game/rb) for the people the
    // user picked: the boss, the pasha, Noor, the police, the detectives, the pasha's guards, the
    // thief and his gang, and the people in the street.
    //
    // Their skeleton is a 3ds Max Biped resting in an A-pose; the game's own moves (A_Punch, A_Kick)
    // are mixamo takes on a T-posed rig. Both are given a humanoid avatar built here from a T-posed
    // copy of the skeleton, and every move is baked through Unity's human pose (muscles) into a
    // humanoid clip, so one walk, one run, one idle, one punch and one kick fit every new person.
    public static class RbCast
    {
        const string Dir = "Assets/Game/rb/";

        // the game's model keys (what the scripts spawn) and who plays them now
        public static readonly Dictionary<string, string> Cast = new Dictionary<string, string>();
        static RbCast()
        {
            Cast["Remy"] = "Male_Adult_02";
            Cast["Alex"] = "Male_Adult_14";
            Cast["Kate"] = "Female_Adult_02";
            Cast["Megan"] = "Female_Adult_10";
            Cast["worker"] = "Construction_Male_02";
            Cast["casual_2"] = "Delivery_Male_01";
            Cast["casual_hoodie"] = "Male_Adult_18";
            Cast["punk"] = "Male_Adult_18";
            Cast["suit"] = "Male_Adult_07";
            Cast["police"] = "Police_Male_03";
            Cast["guard"] = "Business_Male_02";
            Cast["pasha"] = "Business_Male_04";
            Cast["noor"] = "Female_Adult_06";
            Cast["saqr"] = "Male_Adult_15";
        }

        public static bool Female(string rb) { return rb.StartsWith("Female"); }

        static void Log(string s) { Debug.Log("SETUP rb " + s); }

        // ---- the humanoid avatars --------------------------------------------------------------

        static readonly string[,] BipedMap =
        {
            { "Hips", "Bip01 Pelvis" }, { "Spine", "Bip01 Spine" }, { "Chest", "Bip01 Spine1" }, { "UpperChest", "Bip01 Spine2" },
            { "Neck", "Bip01 Neck" }, { "Head", "Bip01 Head" },
            { "LeftShoulder", "Bip01 L Clavicle" }, { "LeftUpperArm", "Bip01 L UpperArm" }, { "LeftLowerArm", "Bip01 L Forearm" }, { "LeftHand", "Bip01 L Hand" },
            { "RightShoulder", "Bip01 R Clavicle" }, { "RightUpperArm", "Bip01 R UpperArm" }, { "RightLowerArm", "Bip01 R Forearm" }, { "RightHand", "Bip01 R Hand" },
            { "LeftUpperLeg", "Bip01 L Thigh" }, { "LeftLowerLeg", "Bip01 L Calf" }, { "LeftFoot", "Bip01 L Foot" }, { "LeftToes", "Bip01 L Toe0" },
            { "RightUpperLeg", "Bip01 R Thigh" }, { "RightLowerLeg", "Bip01 R Calf" }, { "RightFoot", "Bip01 R Foot" }, { "RightToes", "Bip01 R Toe0" },
        };
        static readonly string[,] MixamoMap =
        {
            { "Hips", "Hips" }, { "Spine", "Spine" }, { "Chest", "Spine1" }, { "UpperChest", "Spine2" },
            { "Neck", "Neck" }, { "Head", "Head" },
            { "LeftShoulder", "LeftShoulder" }, { "LeftUpperArm", "LeftArm" }, { "LeftLowerArm", "LeftForeArm" }, { "LeftHand", "LeftHand" },
            { "RightShoulder", "RightShoulder" }, { "RightUpperArm", "RightArm" }, { "RightLowerArm", "RightForeArm" }, { "RightHand", "RightHand" },
            { "LeftUpperLeg", "LeftUpLeg" }, { "LeftLowerLeg", "LeftLeg" }, { "LeftFoot", "LeftFoot" }, { "LeftToes", "LeftToeBase" },
            { "RightUpperLeg", "RightUpLeg" }, { "RightLowerLeg", "RightLeg" }, { "RightFoot", "RightFoot" }, { "RightToes", "RightToeBase" },
        };

        static string Bare(string n)
        {
            int c = n.LastIndexOf(':');
            return c >= 0 ? n.Substring(c + 1) : n;
        }

        static Transform Find(Transform root, string name, bool bare)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if ((bare ? Bare(t.name) : t.name) == name) return t;
            return null;
        }

        // turn one bone so the direction to its child points along want (world)
        static void Aim(Transform bone, Transform child, Vector3 want)
        {
            if (bone == null || child == null) return;
            Vector3 d = child.position - bone.position;
            if (d.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(d.normalized, want.normalized) * bone.rotation;
        }

        // the arms straight out to the sides, as a humanoid avatar expects its rest to be
        static void TPose(Transform root, string[,] map, bool bare)
        {
            var b = new Dictionary<string, Transform>();
            for (int i = 0; i < map.GetLength(0); i++) b[map[i, 0]] = Find(root, map[i, 1], bare);
            Vector3 fwd = Vector3.forward;
            if (b["LeftFoot"] != null && b["LeftToes"] != null)
            {
                fwd = b["LeftToes"].position - b["LeftFoot"].position;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.forward;
                fwd.Normalize();
            }
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Aim(b["LeftUpperArm"], b["LeftLowerArm"], -right);
            Aim(b["LeftLowerArm"], b["LeftHand"], -right);
            Aim(b["RightUpperArm"], b["RightLowerArm"], right);
            Aim(b["RightLowerArm"], b["RightHand"], right);
            Aim(b["LeftUpperLeg"], b["LeftLowerLeg"], Vector3.down);
            Aim(b["LeftLowerLeg"], b["LeftFoot"], Vector3.down);
            Aim(b["RightUpperLeg"], b["RightLowerLeg"], Vector3.down);
            Aim(b["RightLowerLeg"], b["RightFoot"], Vector3.down);
        }

        static Avatar BuildAvatar(GameObject inst, string[,] map, bool bare, string save)
        {
            // pose a throwaway copy, read its skeleton, and build the avatar for the real one
            var tmp = (GameObject)Object.Instantiate(inst);
            tmp.transform.position = Vector3.zero;
            tmp.transform.rotation = Quaternion.identity;
            TPose(tmp.transform, map, bare);
            var human = new List<HumanBone>();
            for (int i = 0; i < map.GetLength(0); i++)
            {
                var t = Find(tmp.transform, map[i, 1], bare);
                if (t == null) continue;
                var hb = new HumanBone();
                hb.boneName = t.name;
                hb.humanName = map[i, 0];
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }
            var skel = new List<SkeletonBone>();
            foreach (var t in tmp.GetComponentsInChildren<Transform>(true))
            {
                var sb = new SkeletonBone();
                sb.name = t == tmp.transform ? inst.name : t.name;
                sb.position = t.localPosition;
                sb.rotation = t.localRotation;
                sb.scale = t.localScale;
                skel.Add(sb);
            }
            var hd = new HumanDescription();
            hd.human = human.ToArray();
            hd.skeleton = skel.ToArray();
            hd.upperArmTwist = 0.5f;
            hd.lowerArmTwist = 0.5f;
            hd.upperLegTwist = 0.5f;
            hd.lowerLegTwist = 0.5f;
            hd.armStretch = 0.05f;
            hd.legStretch = 0.05f;
            hd.feetSpacing = 0f;
            hd.hasTranslationDoF = false;
            Object.DestroyImmediate(tmp);
            var av = AvatarBuilder.BuildHumanAvatar(inst, hd);
            av.name = System.IO.Path.GetFileNameWithoutExtension(save);
            AssetDatabase.DeleteAsset(save);
            AssetDatabase.CreateAsset(av, save);
            Log("avatar " + save + " valid=" + av.isValid + " human=" + av.isHuman + " bones=" + human.Count);
            return av;
        }

        // ---- baking moves into humanoid clips -------------------------------------------------

        static readonly Dictionary<string, AnimationClip> baked = new Dictionary<string, AnimationClip>();

        static AnimationClip Bake(GameObject inst, Avatar av, Transform foot, Transform toe, System.Action<float> poseAt, float length, string name, bool loop)
        {
            // every clip faces the root's +z: the source's own facing (its toes at rest) is taken out
            Quaternion face = Quaternion.identity;
            if (foot != null && toe != null)
            {
                Vector3 f = inst.transform.InverseTransformDirection(toe.position - foot.position);
                f.y = 0f;
                if (f.sqrMagnitude > 1e-8f) face = Quaternion.Inverse(Quaternion.LookRotation(f.normalized, Vector3.up));
            }
            var hph = new HumanPoseHandler(av, inst.transform);
            var hp = new HumanPose();
            int nm = HumanTrait.MuscleCount;
            var keep = new List<int>();
            for (int i = 0; i < nm; i++)
            {
                string mn = HumanTrait.MuscleName[i];
                if (mn.Contains("Thumb") || mn.Contains("Index") || mn.Contains("Middle") || mn.Contains("Ring") || mn.Contains("Little")) continue;
                keep.Add(i);
            }
            var curves = new AnimationCurve[nm];
            foreach (var i in keep) curves[i] = new AnimationCurve();
            var rt = new AnimationCurve[3];
            var rq = new AnimationCurve[4];
            for (int i = 0; i < 3; i++) rt[i] = new AnimationCurve();
            for (int i = 0; i < 4; i++) rq[i] = new AnimationCurve();
            int frames = Mathf.Max(2, Mathf.CeilToInt(length * 30f) + 1);
            for (int f = 0; f < frames; f++)
            {
                float t = Mathf.Min(length, f / 30f);
                poseAt(t);
                hph.GetHumanPose(ref hp);
                foreach (var i in keep) curves[i].AddKey(t, hp.muscles[i]);
                rt[0].AddKey(t, 0f);
                rt[1].AddKey(t, hp.bodyPosition.y);
                rt[2].AddKey(t, 0f);
                Quaternion br = face * hp.bodyRotation;
                rq[0].AddKey(t, br.x);
                rq[1].AddKey(t, br.y);
                rq[2].AddKey(t, br.z);
                rq[3].AddKey(t, br.w);
            }
            var clip = new AnimationClip();
            clip.name = name;
            clip.frameRate = 30f;
            foreach (var i in keep)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), HumanTrait.MuscleName[i]), curves[i]);
            string[] ax = { "x", "y", "z", "w" };
            for (int i = 0; i < 3; i++)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT." + ax[i]), rt[i]);
            for (int i = 0; i < 4; i++)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootQ." + ax[i]), rq[i]);
            var st = AnimationUtility.GetAnimationClipSettings(clip);
            st.loopTime = loop;
            st.keepOriginalOrientation = true;
            st.keepOriginalPositionY = true;
            st.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, st);
            string path = "Assets/Scenes/" + name + ".anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            hph.Dispose();
            Log("baked " + name + " frames=" + frames + " len=" + length.ToString("F2") + " human=" + clip.humanMotion);
            return clip;
        }

        static AnimationClip FirstClip(string path)
        {
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var c = a as AnimationClip;
                if (c != null && !c.name.StartsWith("__preview__")) return c;
            }
            return null;
        }

        // a Rocketbox take (same skeleton) through a Rocketbox avatar
        static AnimationClip BakeRb(string rb, string take, string name, bool loop)
        {
            if (baked.ContainsKey(name)) return baked[name];
            var src = FirstClip(Dir + "_anim/" + take + ".fbx");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + rb + "/" + rb + ".fbx");
            if (src == null || model == null) { Log("no take " + take + " or model " + rb); baked[name] = null; return null; }
            var inst = (GameObject)Object.Instantiate(model);
            inst.name = model.name;
            var av = AvatarFor(rb, inst);
            var clip = Bake(inst, av, Find(inst.transform, "Bip01 L Foot", false), Find(inst.transform, "Bip01 L Toe0", false), t => src.SampleAnimation(inst, t), src.length, name, loop);
            Object.DestroyImmediate(inst);
            baked[name] = clip;
            return clip;
        }

        // one of the game's mixamo takes (A_Punch, A_Kick): its curves put on its own skeleton by
        // bone name, then read back as a human pose
        static AnimationClip BakeMixamo(string take, string name)
        {
            if (baked.ContainsKey(name)) return baked[name];
            string path = "Assets/Game/c/c/A_" + take + ".glb";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (model == null || src == null) { Log("no mixamo " + take); baked[name] = null; return null; }
            var inst = (GameObject)Object.Instantiate(model);
            inst.name = model.name;
            var av = BuildAvatar(inst, MixamoMap, true, "Assets/Scenes/RbMixamoAvatar.asset");
            var bones = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(Bare(t.name))) bones[Bare(t.name)] = t;
            var binds = AnimationUtility.GetCurveBindings(src);
            System.Action<float> poseAt = t =>
            {
                var q = new Dictionary<Transform, Vector4>();
                foreach (var b in binds)
                {
                    if (!b.propertyName.StartsWith("m_LocalRotation")) continue;
                    var segs = b.path.Split('/');
                    Transform bt;
                    if (!bones.TryGetValue(Bare(segs[segs.Length - 1]), out bt)) continue;
                    Vector4 v;
                    if (!q.TryGetValue(bt, out v)) v = new Vector4(0f, 0f, 0f, 1f);
                    float val = AnimationUtility.GetEditorCurve(src, b).Evaluate(t);
                    char c = b.propertyName[b.propertyName.Length - 1];
                    if (c == 'x') v.x = val;
                    else if (c == 'y') v.y = val;
                    else if (c == 'z') v.z = val;
                    else v.w = val;
                    q[bt] = v;
                }
                foreach (var kv in q)
                    kv.Key.localRotation = new Quaternion(kv.Value.x, kv.Value.y, kv.Value.z, kv.Value.w).normalized;
            };
            var clip = Bake(inst, av, Find(inst.transform, "LeftFoot", true), Find(inst.transform, "LeftToeBase", true), poseAt, src.length, name, false);
            Object.DestroyImmediate(inst);
            baked[name] = clip;
            return clip;
        }

        static readonly Dictionary<string, Avatar> avatars = new Dictionary<string, Avatar>();

        static Avatar AvatarFor(string rb, GameObject inst)
        {
            Avatar av;
            if (avatars.TryGetValue(rb, out av)) return av;
            av = BuildAvatar(inst, BipedMap, false, "Assets/Scenes/RbAvatar_" + rb + ".asset");
            avatars[rb] = av;
            return av;
        }

        // ---- controllers ----------------------------------------------------------------------

        static readonly Dictionary<string, AnimatorController> ctrls = new Dictionary<string, AnimatorController>();

        static AnimatorController Controller(bool female, bool idleFirst)
        {
            string key = (female ? "F" : "M") + (idleFirst ? "Idle" : "Walk");
            AnimatorController ctrl;
            if (ctrls.TryGetValue(key, out ctrl)) return ctrl;
            string rb = female ? "Female_Adult_02" : "Male_Adult_02";
            string g = female ? "f" : "m";
            var moves = new List<KeyValuePair<string, AnimationClip>>();
            var walk = BakeRb(rb, g + "_walk_neutral_01", "Rb" + (female ? "F" : "M") + "_Walk", true);
            var idle = BakeRb(rb, g + "_idle_neutral_01", "Rb" + (female ? "F" : "M") + "_Idle", true);
            var run = BakeRb(rb, g + "_run_neutral_01", "Rb" + (female ? "F" : "M") + "_Run", true);
            var punch = BakeMixamo("Punch", "Rb_Punch");
            var kick = BakeMixamo("Kick", "Rb_Kick");
            if (idleFirst) moves.Add(new KeyValuePair<string, AnimationClip>("Idle", idle));
            moves.Add(new KeyValuePair<string, AnimationClip>("Walk", walk));
            if (!idleFirst) moves.Add(new KeyValuePair<string, AnimationClip>("Idle", idle));
            moves.Add(new KeyValuePair<string, AnimationClip>("Run", run));
            moves.Add(new KeyValuePair<string, AnimationClip>("Punch", punch));
            moves.Add(new KeyValuePair<string, AnimationClip>("Kick", kick));
            string path = "Assets/Scenes/RbCtrl_" + key + ".controller";
            AssetDatabase.DeleteAsset(path);
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            foreach (var kv in moves)
            {
                if (kv.Value == null) continue;
                ctrl.AddMotion(kv.Value);
                var states = ctrl.layers[0].stateMachine.states;
                states[states.Length - 1].state.name = kv.Key;
            }
            AssetDatabase.SaveAssets();
            ctrls[key] = ctrl;
            Log("controller " + key + " states=" + ctrl.layers[0].stateMachine.states.Length);
            return ctrl;
        }

        // ---- materials ------------------------------------------------------------------------

        static Material Mat(string dir, string matName)
        {
            string m = matName.Replace(" (Instance)", "");
            int us = m.IndexOf('_');
            string pre = us > 0 ? m.Substring(0, us) : m;
            string part = us > 0 ? m.Substring(us + 1) : "body";
            if (part == "equpiment") part = "equipment";
            if (part == "opacity")
            {
                var hair = new Material(Shader.Find("Standard"));
                hair.name = m + "_rb";
                hair.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + pre + "_opacity_color.png"));
                hair.SetFloat("_Mode", 1f);
                hair.SetFloat("_Cutoff", 0.45f);
                hair.SetFloat("_Glossiness", 0.15f);
                hair.EnableKeyword("_ALPHATEST_ON");
                hair.SetOverrideTag("RenderType", "TransparentCutout");
                hair.renderQueue = 2450;
                hair.SetInt("_Cull", 0);
                return hair;
            }
            var sh = Shader.Find("Game/Hero");
            if (sh == null) sh = Shader.Find("Standard");
            var dst = new Material(sh);
            dst.name = m + "_rb";
            var col = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + pre + "_" + part + "_color.jpg");
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + pre + "_" + part + "_normal.jpg");
            if (col != null) dst.SetTexture("_MainTex", col);
            else dst.SetColor("_Color", new Color(0.12f, 0.12f, 0.13f));
            if (nor != null && dst.HasProperty("_BumpMap")) dst.SetTexture("_BumpMap", nor);
            return dst;
        }

        // ---- a person -------------------------------------------------------------------------

        // A wrapper holding the posed, scaled person (toes towards the wrapper's +z), its Animator
        // on the model with the humanoid avatar and the shared controller. Feet at the wrapper's
        // origin. height in metres.
        public static GameObject Make(string key, float height, bool idleFirst)
        {
            string rb;
            if (!Cast.TryGetValue(key, out rb)) { Log("no cast for " + key); return null; }
            string dir = Dir + rb + "/";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(dir + rb + ".fbx");
            if (src == null) { Log("missing model " + rb); return null; }
            var wrap = new GameObject("rb_" + key);
            var inst = (GameObject)Object.Instantiate(src);
            inst.name = src.name;
            // keep only the high detail mesh
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.gameObject.name.Contains("hipoly")) { Object.DestroyImmediate(r.gameObject); continue; }
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Mat(dir, mats[i] != null ? mats[i].name : "x_body");
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                var sk = r as SkinnedMeshRenderer;
                if (sk != null) sk.updateWhenOffscreen = true;
            }
            var av = AvatarFor(rb, inst);
            var an = inst.GetComponent<Animator>();
            if (an == null) an = inst.AddComponent<Animator>();
            an.avatar = av;
            an.applyRootMotion = false;
            an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            an.runtimeAnimatorController = Controller(Female(rb), idleFirst);
            inst.transform.SetParent(wrap.transform, false);
            // pose it once so the feet and the facing can be measured
            an.Play(idleFirst ? "Idle" : "Walk", 0, 0.2f);
            an.Update(0f);
            var foot = Find(inst.transform, "Bip01 L Foot", false);
            var toe = Find(inst.transform, "Bip01 L Toe0", false);
            if (foot != null && toe != null)
            {
                Vector3 f = toe.position - foot.position;
                f.y = 0f;
                if (f.sqrMagnitude > 1e-8f)
                    inst.transform.localRotation = Quaternion.FromToRotation(f.normalized, Vector3.forward) * inst.transform.localRotation;
            }
            an.Update(0f);
            Bounds b = Bounds(inst);
            float s = b.size.y > 0.5f ? height / b.size.y : 1f;
            inst.transform.localScale = inst.transform.localScale * s;
            an.Update(0f);
            b = Bounds(inst);
            inst.transform.position += new Vector3(wrap.transform.position.x - b.center.x, wrap.transform.position.y - b.min.y, wrap.transform.position.z - b.center.z);
            Log("person " + key + " = " + rb + " height " + height.ToString("F2") + " scale " + s.ToString("F3"));
            return wrap;
        }

        static Bounds Bounds(GameObject go)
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
    }
}
