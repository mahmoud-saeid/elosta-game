using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Elosta
{
    // main.gd _fit_driver / _seat_in / _sit_anim_for with its driving flag: somebody at the wheel of the
    // traffic, the police cars and the microbus. His sitting take (sit_pose.txt, frame 0) is put on
    // one of the four walkers' rigs, the legs pushed down to the pedals (30 / -45 degrees) and the
    // arms raised to the wheel (60 / 50 degrees about the model's side axis), exactly his offsets.
    // A driver never moves, so each posed walker is baked once into plain meshes
    // (Assets/Scenes/Driver_<name>_<n>.asset) and every car only carries those: no skinning cost.
    // His axes are converted the same way the clips are (glTF/Godot to Unity: x mirrored).
    public static class DriverSeat
    {
        public static readonly string[] Models = { "Remy", "Alex", "Kate", "Megan" };

        class Baked
        {
            public List<Mesh> meshes = new List<Mesh>();
            public List<Material[]> mats = new List<Material[]>();
            public List<Matrix4x4> rel = new List<Matrix4x4>();
            public Vector3 head, hip;
        }
        static readonly Dictionary<string, Baked> cache = new Dictionary<string, Baked>();
        public static string Summary = "";
        static Dictionary<string, Quaternion> sit;
        static Vector3 sitHips;
        const float HeroHipsY = 0.966f;

        static void LoadSit()
        {
            if (sit != null) return;
            sit = new Dictionary<string, Quaternion>();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var line in System.IO.File.ReadAllLines("Assets/Editor/sit_pose.txt"))
            {
                if (line.StartsWith("#")) continue;
                var parts = line.Split('\t');
                if (parts.Length < 3) continue;
                string bone = parts[1].Substring(parts[1].LastIndexOf(':') + 1);
                var v = parts[2].Split(';')[0].Split(',');
                if (parts[0] == "rot" && v.Length >= 5)
                    sit[bone] = new Quaternion(float.Parse(v[1], inv), float.Parse(v[2], inv), float.Parse(v[3], inv), float.Parse(v[4], inv));
                else if (parts[0] == "pos" && v.Length >= 4)
                    sitHips = new Vector3(float.Parse(v[1], inv), float.Parse(v[2], inv), float.Parse(v[3], inv));
            }
        }

        static string Short(string n)
        {
            int c = n.LastIndexOf(':');
            if (c >= 0) return n.Substring(c + 1);
            return n.Replace("mixamorig_", "").Replace("mixamorig", "");
        }

        static Baked Bake(string nm)
        {
            Baked bk;
            if (cache.TryGetValue(nm, out bk)) return bk;
            LoadSit();
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/h/" + nm + ".glb");
            if (src == null) { Debug.LogWarning("SETUP driver: no model " + nm); return null; }
            var p = (GameObject)Object.Instantiate(src);
            p.transform.position = Vector3.zero;
            p.transform.rotation = Quaternion.identity;
            foreach (var an in p.GetComponentsInChildren<Animator>(true)) an.enabled = false;
            var rs = p.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { Object.DestroyImmediate(p); return null; }
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            bool female = nm == "Kate" || nm == "Megan";
            float sc = (female ? 1.63f : 1.76f) / Mathf.Max(0.01f, b.size.y) * 0.94f;
            p.transform.localScale = Vector3.one * sc;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in p.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("mixamorig") && !bones.ContainsKey(Short(t.name))) bones[Short(t.name)] = t;
            var restWorld = new Dictionary<string, Quaternion>();
            foreach (var kv in bones) restWorld[kv.Key] = kv.Value.rotation;

            int hit = 0;
            foreach (var kv in sit)
            {
                Transform t;
                if (!bones.TryGetValue(kv.Key, out t)) continue;
                t.localRotation = kv.Value;
                hit++;
            }
            Transform hips;
            if (bones.TryGetValue("Hips", out hips))
            {
                var r0 = hips.localPosition;
                float k = r0.y / HeroHipsY;
                hips.localPosition = new Vector3(r0.x, sitHips.y * k, r0.z + (sitHips.z + 0.0035f) * k);
            }
            // the pedals: thighs 30 degrees, shins -45, about his bone-local z (mirrored: angle negated)
            string[] legs = { "LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg" };
            foreach (var ln in legs)
            {
                Transform t;
                if (!bones.TryGetValue(ln, out t)) continue;
                float a = ln.EndsWith("UpLeg") ? 30f : -45f;
                t.localRotation = t.localRotation * Quaternion.AngleAxis(-a, Vector3.forward);
            }
            // the wheel: arms 60, forearms 50, about the model's side axis taken in each bone's rest
            // frame; Godot's model +x is the character's left, which is Unity's -x
            string[] arms = { "LeftArm", "RightArm", "LeftForeArm", "RightForeArm" };
            foreach (var an in arms)
            {
                Transform t;
                if (!bones.TryGetValue(an, out t)) continue;
                Vector3 al = (Quaternion.Inverse(restWorld[an]) * Vector3.left).normalized;
                float lsgn = an.StartsWith("Left") ? 1f : -1f;     // his lsgn * lf
                float ang = (an.EndsWith("ForeArm") ? 50f : 60f) * lsgn;
                t.localRotation = t.localRotation * Quaternion.AngleAxis(-ang, al);
            }

            bk = new Baked();
            Transform head;
            bk.head = bones.TryGetValue("Head", out head) ? head.position : new Vector3(0f, 1.2f, 0f);
            bk.hip = hips != null ? hips.position : new Vector3(0f, 0.55f, 0f);
            // the posed skeleton's own extent: from the lowest bone to a little over the head bone
            float boneLow = float.MaxValue;
            foreach (var kv in bones) boneLow = Mathf.Min(boneLow, kv.Value.position.y);
            float boneH = (bk.head.y - boneLow) + 0.11f;
            int k2 = 0;
            foreach (var smr in p.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null || !smr.enabled) continue;
                var m = new Mesh();
                smr.BakeMesh(m, true);
                m.RecalculateBounds();
                m.name = "Driver_" + nm + "_" + k2;
                string path = "Assets/Scenes/Driver_" + nm + "_" + k2 + ".asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(m, path);
                bk.meshes.Add(m);
                bk.mats.Add(smr.sharedMaterials);
                bk.rel.Add(Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one));
                k2++;
            }
            // BakeMesh's handling of scale differs between rigs (some carry it on the root node,
            // some in the mesh), so the baked size is measured and matched to the posed skeleton
            float mLow = float.MaxValue, mHigh = float.MinValue;
            for (int i = 0; i < bk.meshes.Count; i++)
            {
                var b2 = bk.meshes[i].bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = new Vector3((c & 1) == 0 ? b2.min.x : b2.max.x, (c & 2) == 0 ? b2.min.y : b2.max.y, (c & 4) == 0 ? b2.min.z : b2.max.z);
                    float yy = bk.rel[i].MultiplyPoint3x4(corner).y;
                    mLow = Mathf.Min(mLow, yy); mHigh = Mathf.Max(mHigh, yy);
                }
            }
            float meshH = mHigh - mLow;
            float fix = meshH > 0.01f ? boneH / meshH : 1f;
            if (Mathf.Abs(fix - 1f) > 0.08f)
            {
                for (int i = 0; i < bk.rel.Count; i++)
                {
                    var r0 = bk.rel[i];
                    Vector3 pos0 = r0.GetColumn(3);
                    // a bake without the rig's scale is the right shape at the wrong size about the
                    // renderer's own origin, which is where it is scaled back
                    bk.rel[i] = Matrix4x4.TRS(pos0, r0.rotation, r0.lossyScale * fix);
                }
            }
            Summary += nm + ": bones " + hit + " skel " + boneH.ToString("F2") + " mesh " + meshH.ToString("F2")
                       + " fix " + fix.ToString("F2") + " head " + bk.head.y.ToString("F2") + "; ";
            foreach (var mf in p.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null) continue;
                bk.meshes.Add(mf.sharedMesh);
                bk.mats.Add(mr.sharedMaterials);
                bk.rel.Add(mf.transform.localToWorldMatrix);
            }
            Debug.Log("SETUP driver " + nm + " bones posed=" + hit + " parts=" + bk.meshes.Count
                      + " head=" + bk.head.ToString("F2") + " hip=" + bk.hip.ToString("F2"));
            Object.DestroyImmediate(p);
            cache[nm] = bk;
            return bk;
        }

        static GameObject Put(Transform car, string nm, Vector3 at, float headY, float hipX, string goName = "driver")
        {
            var bk = Bake(nm);
            if (bk == null) return null;
            var d = new GameObject(goName);
            d.transform.SetParent(car, false);
            d.transform.localRotation = Quaternion.identity;
            // his anchoring: the head at the car's head height, the pelvis on the seat's line
            d.transform.localPosition = new Vector3(hipX - bk.hip.x, headY - bk.head.y, at.z);
            for (int i = 0; i < bk.meshes.Count; i++)
            {
                var g = new GameObject("part" + i);
                g.transform.SetParent(d.transform, false);
                var m = bk.rel[i];
                g.transform.localPosition = m.GetColumn(3);
                g.transform.localRotation = m.rotation;
                g.transform.localScale = m.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = bk.meshes[i];
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterials = bk.mats[i];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return d;
        }

        // The mission microbus's fares, seated on its bench behind the driver and hidden: each is
        // shown while that fare rides with him, named "rider_" and the fare's model name.
        public static void Riders(GameObject car, string[] who)
        {
            var rs = car.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
            foreach (var r in rs)
            {
                if (r.transform.parent != null && r.transform.parent.name == "driver") continue;
                var wb = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = new Vector3((c & 1) == 0 ? wb.min.x : wb.max.x, (c & 2) == 0 ? wb.min.y : wb.max.y, (c & 4) == 0 ? wb.min.z : wb.max.z);
                    var l = car.transform.InverseTransformPoint(corner);
                    mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
                }
            }
            float len = mx.z - mn.z, cx = (mn.x + mx.x) * 0.5f;
            float dz = len * 0.035f;
            foreach (var t in car.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (n.EndsWith("wheel_f") || n.Contains("wheel_fl") || n.Contains("wheel_fr"))
                {
                    dz = car.transform.InverseTransformPoint(t.position).z - 1.33f;
                    break;
                }
            }
            float head = 1.18f + mn.y - 0.04f;
            // the bench seat by the sliding door (his right), then the one across, then the back row
            Vector3[] slots = { new Vector3(cx + 0.42f, 0f, dz - 1.15f), new Vector3(cx - 0.42f, 0f, dz - 1.15f), new Vector3(cx + 0.42f, 0f, dz - 2.25f) };
            for (int i = 0; i < who.Length; i++)
            {
                var s = slots[i % slots.Length];
                var g = Put(car.transform, who[i], new Vector3(0f, 0f, s.z), head, s.x, "rider_" + who[i]);
                if (g != null) g.SetActive(false);
            }
            Debug.Log("SETUP microbus riders " + who.Length + " len=" + len.ToString("F2") + " dz=" + dz.ToString("F2"));
        }

        // kind: taxi, sedan, hatch, compact, microbus, tuktuk, police
        public static void Seat(GameObject car, string kind, int idx)
        {
            var rs = car.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
            foreach (var r in rs)
            {
                var wb = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = new Vector3((c & 1) == 0 ? wb.min.x : wb.max.x, (c & 2) == 0 ? wb.min.y : wb.max.y, (c & 4) == 0 ? wb.min.z : wb.max.z);
                    var l = car.transform.InverseTransformPoint(corner);
                    mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
                }
            }
            float len = mx.z - mn.z, cx = (mn.x + mx.x) * 0.5f;
            float dz = len * 0.035f;
            foreach (var t in car.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (n.EndsWith("wheel_f") || n.Contains("wheel_fl") || n.Contains("wheel_fr"))
                {
                    dz = car.transform.InverseTransformPoint(t.position).z - 1.33f;
                    break;
                }
            }
            float head = 1.13f;
            switch (kind)
            {
                case "police": head = 1.15f; break;
                case "hatch": head = 1.11f; break;
                case "compact": head = 1.10f; break;
                case "microbus": head = 1.18f; break;
                case "tuktuk": head = 1.24f; break;
                case "sport": head = 1.02f; break;
            }
            head += mn.y;   // his heights are from the ground the car stands on
            int i = Mathf.Abs(idx) % 4;
            if (kind == "tuktuk") Put(car.transform, "Alex", new Vector3(0f, 0f, dz * 0.6f - 0.45f), head, cx);
            else if (kind == "microbus")
            {
                Put(car.transform, Models[i], new Vector3(0f, 0f, dz), head, cx - 0.42f);
                Put(car.transform, Models[(i + 1) % 4], new Vector3(0f, 0f, dz - 1.15f), head - 0.04f, cx + 0.42f);
                Put(car.transform, Models[(i + 2) % 4], new Vector3(0f, 0f, dz - 1.15f), head - 0.04f, cx - 0.42f);
            }
            else Put(car.transform, Models[i], new Vector3(0f, 0f, dz), head, cx - 0.33f);
        }
    }
}
