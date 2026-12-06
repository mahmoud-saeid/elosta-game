using System.IO;
using UnityEditor;
using UnityEngine;

namespace Elosta
{
    // A 20 s portrait teaser filmed in the game's own scene, frame by frame, in the editor: the
    // street, the walker, a fight, a drive, a night chase and a crane shot to close. Physics and
    // MonoBehaviour updates do not run in a batch editor, so every moving thing here (walkers,
    // traffic, the player's animation, the cars) is stepped by hand at 1/30 s per frame.
    // Each shot goes to /tmp/promo/sN/f_0000.jpg; the workflow encodes them.
    // Run by .github/workflows/promo.yml only; the game build never calls it.
    public static class PromoReel
    {
        // rendered at 720x1280 and scaled to 1080x1920 afterwards: the CI renderer is software
        const int W = 720, H = 1280, FPS = 30;
        const float DT = 1f / FPS;
        static Camera cam;
        static RenderTexture rt;
        static Texture2D tex;
        static string dir;
        static int n;

        public static void Run()
        {
            var playerGo = SceneSetup.BuildForPromo();
            cam = Camera.main;
            if (cam == null) { Debug.LogError("PROMO no camera"); return; }
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.08f;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            tex = new Texture2D(W, H, TextureFormat.RGB24, false);

            var root = Object.FindObjectOfType<GameRoot>();
            var pc = playerGo != null ? playerGo.GetComponent<PlayerController>() : null;
            var model = pc != null ? pc.model : null;
            var pa = model != null ? model.GetComponent<Animator>() : null;
            var tod = Object.FindObjectOfType<Tod>();
            foreach (var nm in new[] { "giver_beam", "giver_ring" })
            {
                var g = GameObject.Find(nm);
                if (g != null) g.SetActive(false);
            }
            var cars = Object.FindObjectsOfType<Car>();
            foreach (var c in cars) c.gameObject.SetActive(true);
            Debug.Log("PROMO start cars=" + cars.Length + " npcs=" + (root != null ? root.npcs.Count : -1) + " model=" + (model != null));

            SetTod(tod, 0.36f);
            StartCrowd(root);

            // 1. the street: up from the fallen leaves under a tree to the length of the street
            if (Want("s1")) { Begin("s1");
            for (int i = 0; i < 105; i++)
            {
                float e = Ease(i / 104f);
                Vector3 p = Vector3.Lerp(new Vector3(6.0f, 0.45f, -17.0f), new Vector3(1.2f, 7.0f, -33f), e);
                Vector3 l = Vector3.Lerp(new Vector3(7.0f, 0.2f, -22.5f), new Vector3(0f, 5.5f, 40f), Ease(Mathf.Clamp01(i / 90f)));
                Shoot(p, l);
                StepWorld(root, cars);
            }

            // 2. on foot: he walks the pavement toward a camera that backs away in front of him
            }
            if (Want("s2")) { SetTod(tod, 0.36f); Begin("s2");
            if (model != null) model.gameObject.SetActive(true);
            for (int i = 0; i < 90; i++)
            {
                float t = i * DT;
                float z = -6f + t * 1.63f;
                playerGo.transform.position = new Vector3(-7.4f, 0.16f, z);
                if (model != null) model.rotation = Quaternion.Euler(0f, 0f, 0f);
                HeroPose(model, "Walk", t);
                float e = Ease(i / 89f);
                Vector3 p = new Vector3(Mathf.Lerp(-5.2f, -4.6f, e), Mathf.Lerp(1.0f, 1.6f, e), z + Mathf.Lerp(2.6f, 3.6f, e));
                Shoot(p, new Vector3(-7.3f, 1.15f, z + 0.3f));
                StepWorld(root, cars);
            }

            // 3. a fight, filmed from the side so the blows read: punch, punch, kick, he goes down
            }
            if (Want("s3")) { SetTod(tod, 0.36f); if (model != null) model.gameObject.SetActive(true); Begin("s3");
            Npc foe = null;
            if (root != null) foreach (var c in root.npcs) if (c != null) { foe = c; break; }
            Vector3 me = new Vector3(-1.6f, 0f, 8f);
            playerGo.transform.position = me;
            if (model != null) model.rotation = Quaternion.Euler(0f, 0f, 0f);
            Vector3 foeP = me + new Vector3(0f, 0f, 1.15f);
            Animator fa = foe != null ? foe.GetComponentInChildren<Animator>() : null;
            if (foe != null)
            {
                foe.st = "fight";
                foe.transform.position = foeP;
                foe.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }
            for (int i = 0; i < 90; i++)
            {
                float t = i * DT;
                if (t < 0.64f) HeroPose(model, "Punch", t * 1.6f);
                else if (t < 1.28f) HeroPose(model, "Punch", (t - 0.64f) * 1.6f);
                else if (t < 2.09f) HeroPose(model, "Kick", (t - 1.28f) * 1.6f);
                else HeroPose(model, "Idle", t - 2.09f);
                if (foe != null)
                {
                    // rocked back a little by each punch, and down on his back from the kick
                    float rock = 0f;
                    if (t > 0.35f && t < 0.6f) rock = Mathf.Sin((t - 0.35f) / 0.25f * Mathf.PI) * 10f;
                    if (t > 0.99f && t < 1.24f) rock = Mathf.Sin((t - 0.99f) / 0.25f * Mathf.PI) * 12f;
                    float fall = Mathf.Clamp01((t - 1.83f) / 0.28f);
                    foe.transform.position = foeP + new Vector3(0f, 0.3f * fall, 0.25f * fall);
                    foe.transform.rotation = Quaternion.Euler(-90f * Ease(fall) - rock, 180f, 0f);
                    if (fa != null) { fa.speed = 1f; fa.Play("Walk", 0, 0.1f); fa.Update(0f); }
                }
                float ang = Mathf.Lerp(70f, 112f, Ease(i / 89f)) * Mathf.Deg2Rad;
                Vector3 mid = me + new Vector3(0f, 1.1f, 0.6f);
                Vector3 p = mid + new Vector3(Mathf.Cos(ang) * 3.1f, Mathf.Lerp(0.2f, 0.5f, i / 89f), Mathf.Sin(ang) * 3.1f - 1.2f);
                Shoot(p, mid);
                StepWorld(root, cars, foe);
            }

            // 4. driving: the taxi down the street, the camera chasing low behind it
            }
            if (Want("s4")) { SetTod(tod, 0.36f); Begin("s4");
            if (model != null) model.gameObject.SetActive(false);
            var drive = Pick(cars, "car_taxi");
            for (int i = 0; i < 105; i++)
            {
                float t = i * DT;
                float z = -46f + t * 15f;
                if (drive != null)
                {
                    drive.transform.position = new Vector3(0.3f, drive.transform.position.y, z);
                    drive.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(t * 1.6f) * 2.5f, 0f);
                }
                float sway = Mathf.Sin(t * 1.1f) * 0.7f;
                Shoot(new Vector3(0.3f + 1.0f + sway, 1.35f, z - 5.6f), new Vector3(0.2f, 1.0f, z + 9f));
                StepWorld(root, cars, null, drive);
            }

            // 5. night, the chase: a red hatchback flat out, the police car on its bumper, lights going
            }
            if (Want("s5")) { SetTod(tod, 0.93f); if (model != null) model.gameObject.SetActive(false); Begin("s5");
            var runner = Pick(cars, "car_hatch");
            GameObject cop = null;
            // the template ships hidden, and GameObject.Find does not see inactive objects
            GameObject copTpl = null;
            foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
                if (g.name == "CopTemplate" && g.scene.IsValid()) { copTpl = g; break; }
            if (copTpl != null) { cop = Object.Instantiate(copTpl); cop.SetActive(true); }
            Light red = MakeLight(cop, new Color(1f, 0.1f, 0.08f), new Vector3(-0.35f, 1.75f, 0f));
            Light blue = MakeLight(cop, new Color(0.1f, 0.3f, 1f), new Vector3(0.35f, 1.75f, 0f));
            for (int i = 0; i < 105; i++)
            {
                float t = i * DT;
                float z = -30f + t * 17f;
                if (runner != null) { runner.transform.position = new Vector3(-0.1f, runner.transform.position.y, z); runner.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(t * 2.2f) * 4f, 0f); }
                if (cop != null) { cop.transform.position = new Vector3(0.55f, 0f, z - 7.5f + Mathf.Sin(t * 1.3f) * 0.8f); cop.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(t * 1.9f + 1f) * 5f, 0f); }
                bool on = (i / 4) % 2 == 0;
                if (red != null) red.intensity = on ? 6f : 0.4f;
                if (blue != null) blue.intensity = on ? 0.4f : 6f;
                float cz = z + Mathf.Lerp(10f, 4.5f, Ease(i / 104f));
                Shoot(new Vector3(-2.4f, 0.75f, cz), new Vector3(0.4f, 0.9f, z - 2.5f));
                StepWorld(root, cars, null, runner);
            }
            if (cop != null) cop.SetActive(false);
            }

            // 6. the close: a crane up over the street at night, lamps and windows lit
            if (Want("s6")) { SetTod(tod, 0.93f); if (model != null) model.gameObject.SetActive(false); Begin("s6");
            for (int i = 0; i < 105; i++)
            {
                float e = Ease(i / 104f);
                Vector3 p = Vector3.Lerp(new Vector3(0.5f, 1.6f, 52f), new Vector3(0f, 17f, 62f), e);
                Shoot(p, Vector3.Lerp(new Vector3(0f, 2f, 20f), new Vector3(0f, 4f, -40f), e));
                StepWorld(root, cars);
            }
            }
            Debug.Log("PROMO done");
        }

        static string want = System.Environment.GetEnvironmentVariable("PROMO_SHOTS") ?? "";
        static bool Want(string shot) { return want == "" || ("," + want + ",").Contains("," + shot + ","); }

        // The hero is posed straight from the baked takes, sampled onto his bones. Animator.Play
        // with a zero-length Update did not change his state in a batch editor (the walk shot
        // came out in the punch's guard).
        static AnimationClip HeroClip(string n)
        {
            return AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Scenes/Clip_Jg_" + n + ".anim");
        }

        static void HeroPose(Transform model, string n, float time)
        {
            if (model == null) return;
            var c = HeroClip(n);
            if (c == null) { Debug.LogWarning("PROMO no clip " + n); return; }
            var an = model.GetComponent<Animator>();
            if (an != null) an.enabled = false;
            c.SampleAnimation(model.gameObject, c.isLooping ? Mathf.Repeat(time, c.length) : Mathf.Min(time, c.length));
        }

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        static void SetTod(Tod tod, float v)
        {
            if (tod == null) return;
            tod.tod = v; tod.fixedTod = true; tod.Apply();
        }

        static void Begin(string shot)
        {
            dir = "/tmp/promo/" + shot;
            Directory.CreateDirectory(dir);
            n = 0;
            Debug.Log("PROMO shot " + shot);
        }

        static void Shoot(Vector3 pos, Vector3 look)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(dir + "/f_" + n.ToString("D4") + ".jpg", tex.EncodeToJPG(93));
            RenderTexture.active = null;
            cam.targetTexture = null;
            n++;
        }

        static void Pose(Animator a, string state, float norm, bool loop = true)
        {
            if (a == null || a.runtimeAnimatorController == null) return;
            a.speed = 1f;
            a.Play(state, 0, loop ? Mathf.Repeat(norm, 1f) : Mathf.Clamp01(norm));
            a.Update(0f);
        }

        static Car Pick(Car[] cars, string prefix)
        {
            foreach (var c in cars) if (c != null && c.name.StartsWith(prefix)) return c;
            return cars.Length > 0 ? cars[0] : null;
        }

        static Light MakeLight(GameObject on, Color c, Vector3 local)
        {
            if (on == null) return null;
            var g = new GameObject("promo_light");
            g.transform.SetParent(on.transform, false);
            g.transform.localPosition = local;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = 14f; l.intensity = 5f; l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        static void StartCrowd(GameRoot root)
        {
            if (root == null) return;
            foreach (var p in root.npcs)
            {
                if (p == null) continue;
                p.st = "walk";
                p.transform.rotation = Quaternion.Euler(0f, p.dir > 0f ? 180f : 0f, 0f);
                var a = p.GetComponentInChildren<Animator>();
                if (a != null && a.runtimeAnimatorController != null) { a.speed = 1f; a.Play("Walk", 0, Random.value); a.Update(0f); }
            }
        }

        // the walkers walk and the traffic drives, one frame's worth
        static void StepWorld(GameRoot root, Car[] cars, Npc skip = null, Car skipCar = null)
        {
            if (root != null)
                foreach (var p in root.npcs)
                {
                    if (p == null || p == skip) continue;
                    var tp = p.transform.position;
                    float gz = -tp.z + p.dir * p.speed * DT;
                    if (Mathf.Abs(gz) > 69f) { p.dir = -p.dir; p.transform.rotation = Quaternion.Euler(0f, p.dir > 0f ? 180f : 0f, 0f); }
                    p.transform.position = new Vector3(tp.x, tp.y, -gz);
                    var a = p.GetComponentInChildren<Animator>();
                    if (a != null && a.runtimeAnimatorController != null) a.Update(DT);
                }
            foreach (var c in cars)
            {
                if (c == null || c == skipCar || c.parked || !c.gameObject.activeInHierarchy) continue;
                var cp = c.transform.position;
                float gz = -cp.z + c.dir * c.speed * DT;
                if (gz > 70f) gz = -70f;
                if (gz < -70f) gz = 70f;
                c.transform.position = new Vector3(cp.x, cp.y, -gz);
            }
        }
    }
}
