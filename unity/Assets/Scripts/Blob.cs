using UnityEngine;

namespace Elosta
{
    // 1.2: the contact shadow (Game/BlobShadow) under cars and people. One flat quad named "blob"
    // per object, made once. The material comes from GameRoot.blobMat (saved with the scene, so the
    // shader is in the build); the scene setup also attaches them before it renders its frames.
    public static class Blob
    {
        public static Material Mat;
        static Mesh quad;
        static MaterialPropertyBlock mpb;

        static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "blobQuad" };
            quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            quad.RecalculateBounds();
            return quad;
        }

        public static void Attach(Transform t, Vector3 localCenter, Vector2 size, float strength)
        {
            if (t == null || Mat == null || t.Find("blob") != null) return;
            var g = new GameObject("blob");
            g.transform.SetParent(t, false);
            Vector3 ls = t.lossyScale;
            float sx = Mathf.Abs(ls.x) > 1e-4f ? ls.x : 1f;
            float sz = Mathf.Abs(ls.z) > 1e-4f ? ls.z : 1f;
            g.transform.localPosition = localCenter;
            g.transform.localRotation = Quaternion.identity;
            g.transform.localScale = new Vector3(size.x / sx, 1f, size.y / sz);
            g.AddComponent<MeshFilter>().sharedMesh = Quad();
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.SetFloat("_Strength", strength);
            mr.SetPropertyBlock(mpb);
        }

        // a car: the patch is the car's own footprint in its frame, a little larger, at its wheels
        public static void ForCar(Transform t)
        {
            if (t == null || Mat == null || t.Find("blob") != null) return;
            Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.name == "blob") continue;
                var wb = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = new Vector3((c & 1) == 0 ? wb.min.x : wb.max.x, (c & 2) == 0 ? wb.min.y : wb.max.y, (c & 4) == 0 ? wb.min.z : wb.max.z);
                    var l = t.InverseTransformPoint(corner);
                    mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
                    any = true;
                }
            }
            if (!any) return;
            Vector3 ls = t.lossyScale;
            Attach(t, new Vector3((mn.x + mx.x) * 0.5f, mn.y + 0.04f / Mathf.Max(ls.y, 1e-3f), (mn.z + mx.z) * 0.5f),
                new Vector2((mx.x - mn.x) * ls.x * 1.22f, (mx.z - mn.z) * ls.z * 1.12f), 0.78f);
        }

        public static void ForPerson(Transform t)
        {
            if (t == null) return;
            Attach(t, new Vector3(0f, 0.035f / Mathf.Max(t.lossyScale.y, 1e-3f), 0f), new Vector2(1.15f, 1.15f), 0.72f);
        }

        public static void AttachAll()
        {
            if (Mat == null) return;
            int nc = 0, np = 0;
            foreach (var c in Object.FindObjectsByType<Car>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { ForCar(c.transform); nc++; }
            foreach (var n in Object.FindObjectsByType<Npc>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { ForPerson(n.transform); np++; }
            var p = Object.FindFirstObjectByType<PlayerController>();
            if (p != null) { ForPerson(p.transform); np++; }
            Debug.Log("BLOB attached cars=" + nc + " people=" + np);
        }
    }
}
