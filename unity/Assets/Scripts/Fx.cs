using UnityEngine;

namespace Elosta
{
    // Fire and smoke, ported from main.gd car_explode / _burn_wreck / _car_hp_fx. His CPUParticles3D
    // become Unity ParticleSystems built in code with the same counts, lifetimes, speeds, gravity
    // and colour ramps; the soft billboards are drawn by Game/FxPuff.
    public static class Fx
    {
        static Material addMat, alphaMat, solidMat;
        // the editor's frame renders build effects outside play mode, where Destroy is refused
        static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
        static Mesh cube;

        static Material Mat(bool additive, float shape)
        {
            var sh = Shader.Find("Game/FxPuff");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh);
            m.SetFloat("_Shape", shape);
            m.SetFloat("_SrcBlend", additive ? 1f : 5f);    // One / SrcAlpha
            m.SetFloat("_DstBlend", additive ? 1f : 10f);   // One / OneMinusSrcAlpha
            m.renderQueue = additive ? 3010 : 3000;
            return m;
        }
        public static Material Add { get { if (addMat == null) addMat = Mat(true, 0f); return addMat; } }
        public static Material Alpha { get { if (alphaMat == null) alphaMat = Mat(false, 0f); return alphaMat; } }
        static Material Solid { get { if (solidMat == null) solidMat = Mat(false, 1f); return solidMat; } }
        static Material leafMat, addSolid;
        static Material AddSolid { get { if (addSolid == null) addSolid = Mat(true, 1f); return addSolid; } }
        static Material Leaf { get { if (leafMat == null) leafMat = Mat(false, 3f); return leafMat; } }

        static Gradient Ramp(float[] at, Color[] cols)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[at.Length];
            var ak = new GradientAlphaKey[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                ck[i] = new GradientColorKey(new Color(cols[i].r, cols[i].g, cols[i].b), at[i]);
                ak[i] = new GradientAlphaKey(cols[i].a, at[i]);
            }
            g.SetKeys(ck, ak);
            return g;
        }

        static AnimationCurve Curve(params float[] tv)
        {
            var c = new AnimationCurve();
            for (int i = 0; i + 1 < tv.Length; i += 2) c.AddKey(tv[i], tv[i + 1]);
            return c;
        }

        // one CPUParticles3D worth of settings
        struct Spec
        {
            public int amount; public float life; public bool oneShot; public float explosive;
            public float sphere; public Vector3 box; public float spread;
            public float v0, v1; public float gravityUp; public float damp;
            public float s0, s1; public Gradient ramp; public AnimationCurve sizeCurve;
            public Material mat; public bool mesh; public float spin; public bool world;
        }

        static ParticleSystem Make(string name, Transform parent, Vector3 pos, Spec s)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            // shape cones point along local +z: turn it to aim up
            if (parent != null) { go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); }
            else { go.transform.position = pos; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); }
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = s.oneShot ? s.life : 1f;
            main.loop = !s.oneShot;
            main.startLifetime = s.life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.v0, s.v1);
            main.startSize = new ParticleSystem.MinMaxCurve(s.s0, s.s1);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -s.gravityUp / 9.81f;
            main.simulationSpace = s.world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = s.amount * 2;
            main.playOnAwake = true;
            var em = ps.emission;
            if (s.oneShot)
            {
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)s.amount) });
                if (s.explosive < 0.99f)   // his explosiveness under 1 spreads the rest over the life
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(s.amount * s.explosive)),
                                         new ParticleSystem.Burst(s.life * 0.2f, (short)(s.amount * (1f - s.explosive))) });
            }
            else em.rateOverTime = s.amount / s.life;
            var sh = ps.shape;
            if (s.box != Vector3.zero)
            {
                sh.shapeType = ParticleSystemShapeType.Box;
                // the system is turned -90 about x: local (x, y, z) is world (x, z, -y)
                sh.scale = new Vector3(s.box.x * 2f, s.box.z * 2f, s.box.y * 2f);
            }
            else if (s.sphere > 0f)
            {
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = s.sphere;
            }
            else
            {
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = Mathf.Min(s.spread, 89f);
                sh.radius = 0.15f;
            }
            if (s.sphere > 0f && s.spread >= 90f) sh.randomDirectionAmount = 0f;
            if (s.damp > 0f)
            {
                var lim = ps.limitVelocityOverLifetime;
                lim.enabled = true;
                lim.limit = 40f;
                lim.drag = s.damp;
            }
            if (s.ramp != null)
            {
                var col = ps.colorOverLifetime;
                col.enabled = true;
                col.color = new ParticleSystem.MinMaxGradient(s.ramp);
            }
            if (s.sizeCurve != null)
            {
                var so = ps.sizeOverLifetime;
                so.enabled = true;
                so.size = new ParticleSystem.MinMaxCurve(1f, s.sizeCurve);
            }
            if (s.spin > 0f)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-s.spin * Mathf.Deg2Rad, s.spin * Mathf.Deg2Rad);
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = s.mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (s.mesh)
            {
                if (cube == null) cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = cube;
                var main3 = ps.main;
                main3.startSize3D = false;
                main3.startRotation3D = true;
                main3.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main3.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main3.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            }
            else r.renderMode = ParticleSystemRenderMode.Billboard;
            go.SetActive(true);
            return ps;
        }

        static readonly Color[] FireCols = {
            new Color(1f, 0.84f, 0.46f, 0.95f), new Color(1f, 0.68f, 0.20f, 0.95f), new Color(1f, 0.42f, 0.06f, 0.86f),
            new Color(0.76f, 0.16f, 0.02f, 0.5f), new Color(0.25f, 0.06f, 0.02f, 0f) };

        // car_explode's fireball, smoke column, debris, flash, shockwave and scorch
        public static void Explosion(Vector3 pos)
        {
            var root = new GameObject("Explosion");
            root.transform.position = pos;
            root.AddComponent<FxLife>().life = 3.6f;

            Make("fire", root.transform, Vector3.zero, new Spec {
                amount = 58, life = 0.78f, oneShot = true, explosive = 1f, sphere = 0.5f, spread = 180f,
                v0 = 2.2f, v1 = 10.5f, gravityUp = 3f, damp = 1.7f, s0 = 1.2f, s1 = 3f,
                ramp = Ramp(new[] { 0f, 0.1f, 0.3f, 0.62f, 1f }, FireCols),
                sizeCurve = Curve(0f, 0.3f, 0.22f, 1f, 1f, 0.12f), mat = Add, world = true });
            Make("smoke", root.transform, Vector3.zero, new Spec {
                amount = 64, life = 3f, oneShot = true, explosive = 0.8f, sphere = 1.1f, spread = 58f,
                v0 = 1.1f, v1 = 3.4f, gravityUp = 0.85f, damp = 0.6f, s0 = 2f, s1 = 4.2f,
                ramp = Ramp(new[] { 0f, 0.12f, 0.55f, 1f }, new[] {
                    new Color(0.30f, 0.27f, 0.24f, 0f), new Color(0.17f, 0.16f, 0.15f, 0.74f),
                    new Color(0.10f, 0.10f, 0.10f, 0.58f), new Color(0.05f, 0.05f, 0.05f, 0f) }),
                sizeCurve = Curve(0f, 0.55f, 0.5f, 0.9f, 1f, 1f), mat = Alpha, world = true });
            Make("debris", root.transform, Vector3.zero, new Spec {
                amount = 16, life = 1.5f, oneShot = true, explosive = 1f, spread = 80f,
                v0 = 5f, v1 = 13f, gravityUp = -13f, s0 = 0.08f, s1 = 0.2f, spin = 420f,
                ramp = Ramp(new[] { 0f, 0.15f, 0.45f, 1f }, new[] {
                    new Color(1f, 0.72f, 0.30f, 1f), new Color(1f, 0.42f, 0.10f, 1f),
                    new Color(0.32f, 0.13f, 0.05f, 1f), new Color(0.10f, 0.09f, 0.08f, 1f) }),
                mat = Solid, mesh = true, world = true });

            // the flash: 9 energy over 26 m, gone in 0.7 s
            var lg = new GameObject("flash");
            lg.transform.SetParent(root.transform, false);
            lg.transform.localPosition = new Vector3(0f, 1f, 0f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.62f, 0.25f);
            l.range = 26f;
            l.intensity = 4f;
            l.shadows = LightShadows.None;
            var fl = lg.AddComponent<FxLife>();
            fl.life = 0.7f; fl.light = l; fl.light0 = l.intensity;

            // the shockwave ring on the ground
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Kill(ring.GetComponent<Collider>());
            ring.name = "shockwave";
            ring.transform.position = new Vector3(pos.x, 0.07f, pos.z);
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = Vector3.one * 2f;
            var rm = Mat(true, 2f);
            rm.color = new Color(1f, 0.93f, 0.78f, 0.95f);
            var rr = ring.GetComponent<MeshRenderer>();
            rr.sharedMaterial = rm;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rl = ring.AddComponent<FxLife>();
            rl.life = 0.55f; rl.ringMat = rm; rl.ringFrom = 2f; rl.ringTo = 11.2f;

            // the scorch mark stays
            var sc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Kill(sc.GetComponent<Collider>());
            sc.name = "scorch";
            sc.transform.position = new Vector3(pos.x, 0.03f, pos.z);
            sc.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            sc.transform.localScale = Vector3.one * 5.2f;
            var sm = Mat(false, 0f);
            sm.color = new Color(0.05f, 0.04f, 0.04f, 1.6f);
            sm.renderQueue = 2990;
            var sr = sc.GetComponent<MeshRenderer>();
            sr.sharedMaterial = sm;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // _burn_wreck's flames and smoke on the wreck: 2.4 s of fire, then it dies down
        public static void BurnWreck(Transform car)
        {
            var root = new GameObject("WreckFire");
            root.transform.SetParent(car, false);
            var life = root.AddComponent<FxLife>();
            life.life = 3.6f; life.stopAt = 2.4f;
            Make("smoke", root.transform, new Vector3(0f, 0.9f, 0f), new Spec {
                amount = 16, life = 3.4f, box = new Vector3(0.7f, 0.2f, 1.6f), spread = 22f,
                v0 = 0.5f, v1 = 1.3f, gravityUp = 0.8f, s0 = 1f, s1 = 2.2f,
                ramp = Ramp(new[] { 0f, 0.2f, 0.7f, 1f }, new[] {
                    new Color(0.28f, 0.26f, 0.25f, 0f), new Color(0.24f, 0.23f, 0.22f, 0.26f),
                    new Color(0.14f, 0.13f, 0.13f, 0.20f), new Color(0.10f, 0.10f, 0.10f, 0f) }),
                mat = Alpha, world = true });
            Make("flames", root.transform, new Vector3(0f, 0.55f, 0f), new Spec {
                amount = 20, life = 0.55f, box = new Vector3(0.75f, 0.18f, 1.7f), spread = 20f,
                v0 = 0.5f, v1 = 1.5f, gravityUp = 1.3f, s0 = 0.4f, s1 = 1f,
                ramp = Ramp(new[] { 0f, 0.25f, 0.65f, 1f }, new[] {
                    new Color(1f, 0.92f, 0.55f, 0.9f), new Color(1f, 0.62f, 0.12f, 0.8f),
                    new Color(0.85f, 0.22f, 0.03f, 0.35f), new Color(0.3f, 0.05f, 0.01f, 0f) }),
                sizeCurve = Curve(0f, 0.5f, 0.4f, 1f, 1f, 0.2f), mat = Add, world = true });
        }

        // _car_hp_fx: a damaged car (under 45) smokes from the bonnet until it is fixed or blown
        public static GameObject DamageSmoke(Transform car)
        {
            var ps = Make("DamageSmoke", car, new Vector3(0f, 0.8f, 0f), new Spec {
                amount = 18, life = 1.6f, spread = 20f, v0 = 0.6f, v1 = 1.6f, gravityUp = 0.9f, s0 = 0.21f, s1 = 0.63f,
                ramp = Ramp(new[] { 0f, 0.15f, 1f }, new[] {
                    new Color(0.2f, 0.2f, 0.2f, 0f), new Color(0.2f, 0.2f, 0.2f, 0.5f), new Color(0.25f, 0.25f, 0.25f, 0f) }),
                sizeCurve = Curve(0f, 0.6f, 1f, 1.6f), mat = Alpha, world = true });
            return ps.gameObject;
        }

        // a blow landing: a puff of dust off the clothes and a few bright flecks
        public static void HitSpark(Vector3 pos, bool heavy)
        {
            var root = new GameObject("HitSpark");
            root.transform.position = pos;
            root.AddComponent<FxLife>().life = 0.8f;
            Make("dust", root.transform, Vector3.zero, new Spec {
                amount = heavy ? 10 : 6, life = 0.45f, oneShot = true, explosive = 1f, sphere = 0.12f, spread = 180f,
                v0 = 0.6f, v1 = 1.8f, gravityUp = 0.4f, damp = 3f, s0 = 0.18f, s1 = heavy ? 0.42f : 0.3f,
                ramp = Ramp(new[] { 0f, 0.15f, 1f }, new[] {
                    new Color(0.85f, 0.8f, 0.7f, 0f), new Color(0.8f, 0.75f, 0.66f, 0.45f), new Color(0.7f, 0.66f, 0.6f, 0f) }),
                sizeCurve = Curve(0f, 0.5f, 1f, 1.4f), mat = Alpha, world = true });
            Make("flecks", root.transform, Vector3.zero, new Spec {
                amount = heavy ? 9 : 5, life = 0.22f, oneShot = true, explosive = 1f, sphere = 0.05f, spread = 180f,
                v0 = 2.5f, v1 = 5.5f, gravityUp = -6f, s0 = 0.04f, s1 = 0.08f,
                ramp = Ramp(new[] { 0f, 1f }, new[] { new Color(1f, 0.95f, 0.8f, 1f), new Color(1f, 0.7f, 0.3f, 0f) }),
                mat = Add, world = true });
        }

        // the pistol: a flash at the muzzle and a streak to where the round went
        public static void Muzzle(Vector3 muzzle, Vector3 end)
        {
            var root = new GameObject("Muzzle");
            root.transform.position = muzzle;
            var life = root.AddComponent<FxLife>();
            life.life = 0.09f;
            var lg = new GameObject("flash");
            lg.transform.SetParent(root.transform, false);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.8f, 0.45f); l.range = 6f; l.intensity = 3f;
            l.shadows = LightShadows.None;
            life.light = l; life.light0 = 3f;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Kill(q.GetComponent<Collider>());
            q.transform.SetParent(root.transform, false);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Add;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var cam = Camera.main;
            if (cam != null) q.transform.rotation = Quaternion.LookRotation(q.transform.position - cam.transform.position);
            q.transform.localScale = Vector3.one * 0.35f;
            var mf = q.GetComponent<MeshFilter>();
            var cols = new Color[4];
            for (int i = 0; i < 4; i++) cols[i] = new Color(1f, 0.85f, 0.5f, 1f);
            mf.mesh.colors = cols;
            // the streak
            var lr = root.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, muzzle);
            lr.SetPosition(1, end);
            lr.startWidth = 0.03f; lr.endWidth = 0.01f;
            lr.sharedMaterial = AddSolid;
            lr.startColor = new Color(1f, 0.9f, 0.6f, 0.9f);
            lr.endColor = new Color(1f, 0.8f, 0.5f, 0.2f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // _leaf_burst: a handful of leaves knocked off a tree, fluttering down
        public static void LeafBurst(Vector3 pos, int n)
        {
            var root = new GameObject("LeafBurst");
            root.transform.position = pos;
            root.AddComponent<FxLife>().life = 2.6f;
            var ps = Make("leaves", root.transform, Vector3.zero, new Spec {
                amount = n, life = 2.2f, oneShot = true, explosive = 0.9f, sphere = 0.9f, spread = 70f,
                v0 = 1.2f, v1 = 3.4f, gravityUp = -3.2f, damp = 1.4f, s0 = 0.12f, s1 = 0.2f, spin = 540f,
                ramp = Ramp(new[] { 0f, 0.8f, 1f }, new[] {
                    new Color(0.30f, 0.46f, 0.20f, 1f), new Color(0.36f, 0.44f, 0.18f, 1f), new Color(0.36f, 0.44f, 0.18f, 0f) }),
                mat = Leaf, world = true });
            // a few dry ones among the green
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f), new Color(1.5f, 1.25f, 0.7f));
        }

        // the cafe's shisha: a thin column of pale smoke off the table for five seconds
        public static void Shisha(Vector3 pos)
        {
            var root = new GameObject("ShishaSmoke");
            root.transform.position = pos;
            var life = root.AddComponent<FxLife>();
            life.life = 7.6f; life.stopAt = 5f;
            Make("smoke", root.transform, Vector3.zero, new Spec {
                amount = 14, life = 2.4f, spread = 12f, v0 = 0.3f, v1 = 0.6f, gravityUp = 0.25f, s0 = 0.15f, s1 = 0.3f,
                ramp = Ramp(new[] { 0f, 0.15f, 1f }, new[] {
                    new Color(0.9f, 0.9f, 0.9f, 0f), new Color(0.92f, 0.92f, 0.92f, 0.35f), new Color(0.95f, 0.95f, 0.95f, 0f) }),
                sizeCurve = Curve(0f, 0.5f, 1f, 2.6f), mat = Alpha, world = true });
        }
    }

    // timers for the effects: the flash fading, the ring widening, emitters stopping, cleanup
    public class FxLife : MonoBehaviour
    {
        public float life = 1f, stopAt = -1f, t;
        public Light light;
        public float light0;
        public Material ringMat;
        public float ringFrom, ringTo;
        bool stopped;

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            if (light != null) light.intensity = light0 * (1f - k);
            if (ringMat != null)
            {
                float e = 1f - (1f - k) * (1f - k);
                transform.localScale = Vector3.one * Mathf.Lerp(ringFrom, ringTo, e);
                var c = ringMat.color; c.a = 0.95f * (1f - k); ringMat.color = c;
            }
            if (stopAt >= 0f && !stopped && t >= stopAt)
            {
                stopped = true;
                foreach (var ps in GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (t >= life) Destroy(gameObject);
        }
    }
}
