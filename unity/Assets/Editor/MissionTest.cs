using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // A play-through of the five story missions, the taxi and a fail-and-retry of each mission,
    // run in the editor after the frames. A bot plays them the way a player would: it walks with
    // the player's own capsule (so walls stop it), drives the mission car along the roads the
    // car is allowed on (the same wall test the game uses), fights by knocking the foes down,
    // and steps the mission one frame at a time. Every line it prints starts "MTEST", and every
    // thing a player could not get past is a line with "BUG".
    public static class MissionTest
    {
        const float DT = 1f / 30f;
        const float RUN = 6.8f;
        static GameRoot R;
        static MissionSystem M;
        static CharacterController CC;
        static float vy;
        static int bugs;
        static bool ccWorks = true;

        static void Log(string s) { Debug.Log("MTEST " + s); }
        static void Bug(string s) { bugs++; Debug.Log("MTEST BUG " + s); }

        // set by the frame step: a frame of the mission as the bot plays it (name, camera, look-at)
        public static System.Action<string, Vector3, Vector3> Shot;
        static void Snap(string name, Vector3 cam, Vector3 look)
        {
            if (Shot == null) return;
            try { Shot(name, cam, look); Log("frame " + name); }
            catch (System.Exception e) { Log("frame " + name + " failed: " + e.Message); }
        }

        // 1.6: one frame for each of the new people the user picked, where the game puts them
        static GameObject CastOne(string key, Vector3 at, float yaw, string state, float t)
        {
            var go = M.Person(key, at);
            if (go == null) { Bug("cast: no " + key); return null; }
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.SetActive(false);
            go.SetActive(true);
            var an = go.GetComponentInChildren<Animator>();
            if (an == null) { Bug("cast: " + key + " has no animator"); return go; }
            an.enabled = true;
            an.speed = 1f;
            an.Play(state, 0, t);
            an.Update(0f);
            if (an.avatar == null || !an.avatar.isHuman) Bug("cast: " + key + " avatar is not humanoid");
            return go;
        }

        static void CastShots()
        {
            var made = new List<GameObject>();
            Transform g = M.giver;
            if (g != null)
            {
                var keepRot = g.rotation;
                g.rotation = Quaternion.Euler(0f, 270f, 0f);
                var gan = g.GetComponentInChildren<Animator>();
                if (gan != null) { gan.Play("Idle", 0, 0.3f); gan.Update(0f); }
                Physics.SyncTransforms();
                Snap("unity_cast_saqr", g.position + new Vector3(-3.2f, 1.55f, 0.6f), g.position + new Vector3(0f, 1.05f, 0f));
                g.rotation = keepRot;
            }
            made.Add(CastOne("police", new Vector3(-7.6f, 0.16f, -10.2f), 90f, "Idle", 0.2f));
            made.Add(CastOne("police", new Vector3(-7.9f, 0.16f, -8.8f), 100f, "Walk", 0.35f));
            made.Add(CastOne("suit", new Vector3(-7.3f, 0.16f, -7.4f), 80f, "Idle", 0.6f));
            Snap("unity_cast_police", new Vector3(-3.2f, 1.6f, -8.2f), new Vector3(-7.5f, 1.05f, -8.9f));
            made.Add(CastOne("noor", new Vector3(-7.8f, 0.16f, 36f), 90f, "Idle", 0.4f));
            Snap("unity_cast_noor", new Vector3(-4.7f, 1.55f, 35.0f), new Vector3(-7.8f, 1.05f, 36f));
            made.Add(CastOne("pasha", new Vector3(7.5f, 0.16f, 10f), 270f, "Idle", 0.1f));
            made.Add(CastOne("guard", new Vector3(8.2f, 0.16f, 8.7f), 270f, "Idle", 0.5f));
            made.Add(CastOne("guard", new Vector3(8.2f, 0.16f, 11.3f), 270f, "Idle", 0.8f));
            Snap("unity_cast_pasha", new Vector3(3.6f, 1.6f, 10.4f), new Vector3(7.8f, 1.1f, 10f));
            made.Add(CastOne("punk", new Vector3(-7.4f, 0.16f, -30f), 90f, "Idle", 0.3f));
            made.Add(CastOne("punk", new Vector3(-7.9f, 0.16f, -28.4f), 120f, "Punch", 0.45f));
            made.Add(CastOne("punk", new Vector3(-7.9f, 0.16f, -31.6f), 60f, "Kick", 0.45f));
            Snap("unity_cast_thief", new Vector3(-3.4f, 1.6f, -29.4f), new Vector3(-7.6f, 1.0f, -30f));
            foreach (var m in made) if (m != null) Object.DestroyImmediate(m);
            Physics.SyncTransforms();
        }

        public static void Run(GameRoot root, MissionSystem ms)
        {
            R = root; M = ms;
            if (R == null || M == null || R.player == null) { Log("no root, missions or player"); return; }
            CC = R.player.GetComponent<CharacterController>();
            bugs = 0;
            CheckCapsule();
            try { CornerCheck(); }
            catch (System.Exception e) { Bug("corner check threw " + e.Message); }
            try { FeetCheck(); }
            catch (System.Exception e) { Bug("feet check exception " + e.GetType().Name + ": " + e.Message + " @ " + Short(e.StackTrace)); }
            try { CastShots(); }
            catch (System.Exception e) { Bug("cast shots exception " + e.GetType().Name + ": " + e.Message + " @ " + Short(e.StackTrace)); }
            for (int i = 0; i < 5; i++)
            {
                try { PlayMission(i); }
                catch (System.Exception e) { Bug("n=" + (i + 1) + " exception " + e.GetType().Name + ": " + e.Message + " @ " + Short(e.StackTrace)); }
            }
            // the save points: fail after one, retry, and play on from there to the end
            for (int i = 2; i < 5; i++)
            {
                try { PlayMission(i, true); }
                catch (System.Exception e) { Bug("checkpoint n=" + (i + 1) + " exception " + e.GetType().Name + ": " + e.Message + " @ " + Short(e.StackTrace)); }
            }
            for (int i = 2; i < 5; i++)
            {
                try { PersistCp(i); }
                catch (System.Exception e) { Bug("saved checkpoint n=" + (i + 1) + " exception " + e.GetType().Name + ": " + e.Message + " @ " + Short(e.StackTrace)); }
            }
            for (int i = 0; i < 5; i++)
            {
                try { FailRetry(i); }
                catch (System.Exception e) { Bug("retry n=" + (i + 1) + " exception " + e.GetType().Name + ": " + e.Message + " @ " + Short(e.StackTrace)); }
            }
            try { TaxiAll(); }
            catch (System.Exception e) { Bug("taxi exception " + e.GetType().Name + ": " + e.Message + " @ " + Short(e.StackTrace)); }
            Reset();
            Log("SUMMARY bugs=" + bugs);
        }

        static string Short(string st)
        {
            if (string.IsNullOrEmpty(st)) return "";
            var lines = st.Split('\n');
            return lines[0].Trim() + (lines.Length > 1 ? " | " + lines[1].Trim() : "");
        }

        // ---------------------------------------------------------------- the player's capsule
        static void CheckCapsule()
        {
            Reset();
            Vector3 a = R.player.transform.position;
            for (int k = 0; k < 15; k++) WalkStep(a + new Vector3(0f, 0f, 20f));
            Vector3 b = R.player.transform.position;
            ccWorks = CC != null && (b - a).magnitude > 1.5f;
            Log("capsule check moved " + (b - a).magnitude.ToString("F2") + " m, using " + (ccWorks ? "CharacterController.Move" : "capsule casts"));
        }

        // The lowest toe bone of a figure, as PlayerController.FitFeet reads it (toe-base bones sit
        // about 4 cm above the sole), with the figure's clip held at a moment of its cycle.
        static Transform[] Toes(Transform m)
        {
            var l = new List<Transform>();
            foreach (var t in m.GetComponentsInChildren<Transform>())
            { string n = t.name.ToLowerInvariant(); if (n.Contains("toe") && !n.Contains("end")) l.Add(t); }
            if (l.Count == 0)
                foreach (var t in m.GetComponentsInChildren<Transform>())
                    if (t.name.ToLowerInvariant().Contains("foot")) l.Add(t);
            return l.ToArray();
        }
        static float Sole(Transform[] toes)
        {
            float low = float.MaxValue;
            foreach (var t in toes) if (t != null) low = Mathf.Min(low, t.position.y);
            return low == float.MaxValue ? float.NaN : low - 0.04f;
        }
        static AnimationClip Clip(Animator an, string want)
        {
            if (an == null || an.runtimeAnimatorController == null) return null;
            AnimationClip loose = null;
            foreach (var c in an.runtimeAnimatorController.animationClips)
            {
                if (c == null) continue;
                string nm = c.name.ToLowerInvariant();
                if (nm == want) return c;
                // "Sit_Idle" is the seat in a car, not standing still
                if (loose == null && nm.Contains(want) && !nm.Contains("sit")) loose = c;
            }
            return loose;
        }
        // the sole's height over the ground across a clip (lowest of four moments, then the
        // average of those): below zero means the feet are in the ground
        static string SoleOverGround(Animator an, Transform[] toes, float ground, string clip, out float avg)
        {
            avg = float.NaN;
            var c = Clip(an, clip);
            if (c == null || toes.Length == 0) return clip + " none";
            float sum = 0f; string each = "";
            for (int k = 0; k < 4; k++)
            {
                c.SampleAnimation(an.gameObject, c.length * k / 4f);
                float g = Sole(toes) - ground;
                sum += g; each += (k > 0 ? " " : "") + g.ToString("F2");
            }
            avg = sum / 4f;
            return clip + " [" + each + "]";
        }

        // The corniche corners: no empty slot between the avenue's last block and the corner
        // building, and the night light high enough that the asphalt is not striped.
        static void CornerCheck()
        {
            Physics.SyncTransforms();
            foreach (float sx in new[] { -1f, 1f })
            {
                var o = new Vector3(sx * 15f, 6f, 69f);
                bool hit = false; float far = 0f;
                foreach (var h in Physics.RaycastAll(o, Vector3.forward, 10f))
                    if (h.collider.name.StartsWith("col")) { hit = true; far = Mathf.Max(far, h.point.z); }
                int open = 0;
                for (float z = 72.2f; z < 76f; z += 0.5f)
                    if (!Physics.CheckSphere(new Vector3(sx * 15f, 6f, z), 0.2f)) open++;
                Log("corniche corner x=" + (sx * 15f) + ": solid=" + hit + " empty samples between z 72 and 76=" + open);
                if (open > 0) Bug("gap between the avenue's last block and the corniche corner at x " + (sx * 15f));
            }
            var tod = UnityEngine.Object.FindFirstObjectByType<Elosta.Tod>();
            if (tod != null && tod.sun != null)
            {
                float keep = tod.tod;
                foreach (float t in new[] { 0.02f, 0.25f, 0.5f, 0.75f })
                {
                    tod.tod = t; tod.Apply();
                    float elevDeg = -tod.sun.transform.forward.y;
                    elevDeg = Mathf.Asin(Mathf.Clamp(elevDeg, -1f, 1f)) * Mathf.Rad2Deg;
                    Log("light at tod " + t + ": " + elevDeg.ToString("F0") + " degrees up, bias " + tod.sun.shadowBias + "/" + tod.sun.shadowNormalBias + " shadow strength " + tod.sun.shadowStrength.ToString("F2"));
                    if (elevDeg < 14f) Bug("light only " + elevDeg.ToString("F0") + " degrees up at tod " + t);
                }
                tod.tod = keep; tod.Apply();
            }
        }

        static void FeetCheck()
        {
            Reset();
            var pc = R.player;
            Transform model = pc.model;
            Vector3 keepModel = model != null ? model.localPosition : Vector3.zero;
            foreach (var spot in new[] { new Vector3(-7.5f, 0.6f, 20f), new Vector3(0f, 0.6f, 20f) })
            {
                Place(spot);
                for (int k = 0; k < 40; k++) WalkStep(spot);
                Vector3 at = pc.transform.position;
                float ground = Npc.GroundUnder(at, 0.5f, pc.transform);
                string where = Mathf.Abs(spot.x) > 6f ? "pavement" : "road";
                if (float.IsNaN(ground)) { Bug("feet: no ground under the player on the " + where); continue; }
                Log("feet: player on the " + where + " stands at y " + at.y.ToString("F3") + ", ground " + ground.ToString("F3"));
                if (where == "pavement" && ground < 0.1f) Bug("feet: the pavement has nothing to stand on at its own height (ground read " + ground.ToString("F2") + " m), so he stands inside the kerb");
                if (at.y < ground - 0.03f) Bug("feet: the player stands " + (ground - at.y).ToString("F2") + " m inside the " + where);
                if (model != null)
                {
                    var an = model.GetComponent<Animator>();
                    var toes = Toes(model);
                    float idle, walk;
                    string a = SoleOverGround(an, toes, ground, "idle", out idle);
                    // the game moves the model once, at his first idle, so the sole meets the ground;
                    // what is left after that is what you see
                    float fit = float.IsNaN(idle) ? 0f : Mathf.Clamp(-idle, -0.4f, 0.4f);
                    model.localPosition = keepModel + new Vector3(0f, fit, 0f);
                    string b = SoleOverGround(an, toes, ground, "walk", out walk);
                    string c2 = SoleOverGround(an, toes, ground, "run", out float run);
                    Log("feet: player on the " + where + " sole over the ground before the fit " + a + ", fit " + fit.ToString("F2") + ", then " + b + " " + c2);
                    if (!float.IsNaN(walk) && walk < -0.05f) Bug("feet: walking on the " + where + " his feet are " + (-walk).ToString("F2") + " m in the ground");
                    model.localPosition = keepModel;
                }
            }

            // the people: put each where he walks, let him find the ground, then look at his feet
            int n = 0, sunk = 0, floating = 0;
            Npc shown = null; Vector3 shownWas = Vector3.zero;
            foreach (var p in Object.FindObjectsOfType<Npc>())
            {
                if (p == null || p.transform.parent != null || n >= 8) continue;
                Vector3 was = p.transform.position;
                float before = p.TestGroundGap();
                float g = Npc.GroundUnder(was, 0.5f, p.transform);
                if (float.IsNaN(g)) continue;
                n++;
                // what StayOnGround settles on
                p.transform.position = new Vector3(was.x, g, was.z);
                var an = p.animator != null ? p.animator : p.GetComponentInChildren<Animator>();
                var toes = Toes(p.transform);
                string w = SoleOverGround(an, toes, g, "walk", out float walk);
                Log("feet: " + p.name + " at " + was.ToString("F2") + " was " + before.ToString("F2") + " m off the ground; on it, sole over the ground " + w);
                if (!float.IsNaN(walk) && walk < -0.05f) sunk++;
                if (!float.IsNaN(walk) && walk > 0.08f) floating++;
                if (shown == null && Mathf.Abs(was.z) < 70f) { shown = p; shownWas = was; }
                else p.transform.position = was;
            }
            Log("feet: " + n + " people looked at, " + sunk + " with feet in the ground, " + floating + " floating");
            if (sunk > 0) Bug("feet: " + sunk + " of " + n + " people walk with their feet in the ground");

            // the frame: him and one walker side by side on the pavement, the camera at knee height
            Place(new Vector3(-7.5f, 0.6f, 20f));
            for (int k = 0; k < 40; k++) WalkStep(new Vector3(-7.5f, 0.6f, 20f));
            if (model != null)
            {
                var an = model.GetComponent<Animator>();
                var c = Clip(an, "idle");
                float gnd = Npc.GroundUnder(pc.transform.position, 0.5f, pc.transform);
                if (c != null && !float.IsNaN(gnd))
                {
                    c.SampleAnimation(an.gameObject, 0f);
                    model.localPosition = keepModel + new Vector3(0f, Mathf.Clamp(gnd - Sole(Toes(model)), -0.4f, 0.4f), 0f);
                    c.SampleAnimation(an.gameObject, 0f);
                }
            }
            if (shown != null)
            {
                float g2 = Npc.GroundUnder(new Vector3(-7.4f, 0.6f, 21.6f), 0.5f, shown.transform);
                shown.transform.position = new Vector3(-7.4f, float.IsNaN(g2) ? 0.16f : g2, 21.6f);
                shown.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var an = shown.animator != null ? shown.animator : shown.GetComponentInChildren<Animator>();
                var c = Clip(an, "walk");
                if (c != null) c.SampleAnimation(an.gameObject, c.length * 0.25f);
            }
            Physics.SyncTransforms();
            Snap("unity_feet_pavement", new Vector3(-3.9f, 1.25f, 17.2f), new Vector3(-7.5f, 0.45f, 20.8f));
            if (shown != null) shown.transform.position = shownWas;
            if (model != null) model.localPosition = keepModel;
            Reset();
        }

        static void Place(Vector3 p)
        {
            if (CC != null) CC.enabled = false;
            R.player.transform.position = p;
            if (CC != null) CC.enabled = true;
            Physics.SyncTransforms();
            vy = 0f;
        }

        static void Reset()
        {
            if (R.driveCar != null) R.ExitCar();
            if (M.state == "active") M.QuitMission();
            else M.ResetIdle();
            M.ClearCheckpoint();   // it outlives a quit now; every test starts clean
            if (M.state == "success") { for (int k = 0; k < 200 && M.state == "success"; k++) M.Tick(DT); }
            M.testBlind = false;
            R.player.mode = "foot";
            R.player.health = 100f;
            R.carSpeed = 0f;
            Place(new Vector3(MissionSystem.Hub.x - 3f, 0.1f, MissionSystem.Hub.z + 2f));
        }

        // one step of the walk toward a point, the player's street clamps after it
        static void WalkStep(Vector3 to)
        {
            Vector3 p = R.player.transform.position;
            Vector3 d = to - p; d.y = 0f;
            float step = Mathf.Min(d.magnitude, RUN * DT);
            Vector3 mv = d.magnitude > 0.01f ? d.normalized * step : Vector3.zero;
            if (ccWorks && CC != null)
            {
                if (!CC.enabled) CC.enabled = true;
                vy -= 20f * DT;
                if (CC.isGrounded) vy = -2f;
                CC.Move(mv + Vector3.up * vy * DT);
            }
            else
            {
                Vector3 c = p + Vector3.up * 0.9f;
                if (mv.sqrMagnitude > 0f && Physics.CapsuleCast(c - Vector3.up * 0.55f, c + Vector3.up * 0.55f, 0.35f, mv.normalized, mv.magnitude, ~0, QueryTriggerInteraction.Ignore)) mv = Vector3.zero;
                R.player.transform.position = p + mv;
            }
            // PlayerController's clamps, in Godot space
            p = R.player.transform.position;
            float gx = p.x;
            float gz = -p.z;
            if (gz > -70f) { gx = Mathf.Clamp(gx, -8.6f, 8.6f); gz = Mathf.Clamp(gz, -70f, 71f); }
            else { gx = Mathf.Clamp(gx, -228f, 228f); gz = Mathf.Clamp(gz, -288f, -70f); }
            if (gx != p.x || -gz != p.z) { R.player.transform.position = new Vector3(gx, p.y, -gz); Physics.SyncTransforms(); }
        }

        // walk to a point, stepping the mission each frame; a BUG if the walk gets stuck
        static bool WalkTo(Vector3 to, float arrive, string what, System.Func<bool> stop = null, float maxT = 120f)
        {
            if (R.driveCar != null) R.ExitCar();
            R.player.mode = "foot";
            float t = 0f;
            float best = 1e9f;
            float sinceBest = 0f;
            while (t < maxT)
            {
                if (stop != null && stop()) return true;
                Vector3 p = R.player.transform.position;
                Vector3 d = to - p; d.y = 0f;
                if (d.magnitude < arrive) return true;
                WalkStep(to);
                M.Tick(DT);
                t += DT;
                if (M.state != "active") return false;
                if (d.magnitude < best - 0.2f) { best = d.magnitude; sinceBest = 0f; }
                else sinceBest += DT;
                if (R.player.transform.position.y < -5f)
                {
                    Bug("n=" + (M.cur + 1) + " phase=" + M.phase + " fell through the ground walking to " + what + " at " + p.ToString("F1"));
                    Place(new Vector3(to.x, 0.2f, to.z));
                    return true;
                }
                if (sinceBest > 2f)
                {
                    Bug("n=" + (M.cur + 1) + " phase=" + M.phase + " stuck walking to " + what + " " + to.ToString("F1") + " at " + p.ToString("F1") + Blocker(p, d));
                    Place(new Vector3(to.x, p.y + 0.1f, to.z) - d.normalized * Mathf.Min(arrive * 0.5f, 0.5f));
                    return true;
                }
            }
            Bug("n=" + (M.cur + 1) + " phase=" + M.phase + " walk to " + what + " ran out of time");
            return false;
        }

        static string Blocker(Vector3 p, Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.0001f) return "";
            RaycastHit hit;
            Vector3 c = p + Vector3.up * 0.9f;
            if (Physics.CapsuleCast(c - Vector3.up * 0.5f, c + Vector3.up * 0.5f, 0.34f, dir.normalized, out hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                return " blocked by '" + hit.collider.name + "' (" + Path(hit.collider.transform) + ") at " + hit.point.ToString("F1");
            return " (nothing in the way: a clamp)";
        }

        static string Path(Transform t)
        {
            string s = t.name;
            for (int i = 0; i < 2 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        static void Wait(float secs, System.Func<bool> until = null)
        {
            for (float t = 0f; t < secs; t += DT)
            {
                if (until != null && until()) return;
                M.Tick(DT);
                if (M.state != "active" && M.state != "choice") return;
            }
        }

        // ---------------------------------------------------------------- driving
        static void Board(Car c, string what)
        {
            if (c == null) { Bug("n=" + (M.cur + 1) + " phase=" + M.phase + " no car to board (" + what + ")"); return; }
            if (R.driveCar == c) return;
            if (R.driveCar != null) R.ExitCar();
            WalkTo(c.transform.position, 3f, what);
            if (M.state != "active") return;
            if (R.NearestCar() != c)
                Log("n=" + (M.cur + 1) + " the car nearest him at " + what + " is " + (R.NearestCar() != null ? R.NearestCar().name : "none") + ", not " + c.name);
            R.EnterCar(c);
        }

        // drive the car toward a point at a fair speed, the street's kerb clamp and the outer
        // roads' walls as Drive has them; the mission is stepped every frame
        static bool DriveTo(Vector3 to, float arrive, string what, float maxT = 120f)
        {
            var c = R.driveCar;
            if (c == null) { Bug("n=" + (M.cur + 1) + " phase=" + M.phase + " not in a car to drive to " + what); return false; }
            float t = 0f;
            bool walled = false;
            while (t < maxT)
            {
                Vector3 p = c.transform.position;
                Vector3 d = to - p; d.y = 0f;
                if (d.magnitude < arrive) { R.carSpeed = 0f; for (int k = 0; k < 4; k++) M.Tick(DT); return true; }
                // a player holding the pedal: close to the car's top speed, which drops when it is hit
                float v = Mathf.Min(0.92f * R.CarVmax(c), d.magnitude / DT);
                Vector3 np = p + d.normalized * Mathf.Min(d.magnitude, v * DT);
                if (-np.z > -70f) np.x = Mathf.Clamp(np.x, -8.2f, 8.2f);
                else if (!walled && R.WallAt(new Vector3(np.x, p.y, np.z), c) != null)
                {
                    walled = true;
                    Bug("n=" + (M.cur + 1) + " phase=" + M.phase + " the straight drive to " + what + " " + to.ToString("F1") + " runs into '" + R.WallAt(new Vector3(np.x, p.y, np.z), c) + "' at " + np.ToString("F1"));
                }
                c.transform.position = new Vector3(np.x, p.y, np.z);
                if (d.sqrMagnitude > 0.01f) c.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                R.carSpeed = v;
                R.player.transform.position = c.transform.position;
                M.Tick(DT);
                t += DT;
                if (M.state != "active") return false;
                if (R.driveCar != c) { Log("n=" + (M.cur + 1) + " he is out of the car"); return false; }
            }
            Bug("n=" + (M.cur + 1) + " phase=" + M.phase + " drive to " + what + " ran out of time");
            return false;
        }

        static void KnockFoes(string what)
        {
            var foes = M.TestFoes;
            int n = 0;
            foreach (var f in foes)
            {
                if (f == null || f.st == "down") continue;
                WalkTo(f.transform.position, 1.6f, what + " foe " + f.name);
                if (M.state != "active") return;
                f.hp = 0f;
                f.st = "down";
                n++;
            }
            Log("n=" + (M.cur + 1) + " knocked down " + n + " foes (" + what + ")");
        }

        // ---------------------------------------------------------------- the missions
        static readonly string[] Leftovers = { "mission_bus", "mission_sedan", "mission_hatch", "mission_sedan5", "zaki_car", "hostile_block", "hostile_chase", "ledger", "ledger_glow", "pax_", "rider_", "guard_cone" };

        static int Count(string prefix)
        {
            int n = 0;
            foreach (var g in Object.FindObjectsOfType<GameObject>())
                if (g.name.StartsWith(prefix) && g.activeInHierarchy && g.transform.parent == null) n++;
            return n;
        }

        static string Census()
        {
            string s = "";
            foreach (var p in Leftovers) { int n = Count(p); if (n > 0) s += " " + p + "=" + n; }
            return s == "" ? " none" : s;
        }

        static readonly string[] CpPhase = { "", "", "yard", "escape", "drive" };

        static void PlayMission(int i, bool fromCp = false)
        {
            Reset();
            M.missionIdx = i;
            float cash0 = R.cash;
            M.StartMission(i);
            if (M.state != "active") { Bug("n=" + (i + 1) + " did not start, state=" + M.state); return; }
            M.testBlind = i == 3;
            M.testSeenTicks = 0;
            if (fromCp)
            {
                if (i == 2 || i == 3) Wait(3f, () => M.phase != "cut" && M.phase != "workshop");
                M.TestForceCheckpoint();
                M.Fail("خلص الوقت");
                M.SyncHudNow();
                if (!M.HasCheckpoint) Bug("checkpoint n=" + (i + 1) + " the failed mission shows no save point");
                if (i == 4) Snap("unity_cp_fail", R.player.transform.position + new Vector3(0f, 3f, -6f), R.player.transform.position + new Vector3(0f, 1f, 0f));
                M.Retry();
                Wait(3f, () => M.phase != "cut");
                Log("checkpoint n=" + (i + 1) + " resumed=" + M.resumedFromCp + " state=" + M.state + " phase=" + M.phase + " he is at " + R.player.transform.position.ToString("F1") + " mode=" + R.player.mode + " timer=" + M.timer.ToString("F0") + " car_hp=" + (M.MissionCar() != null ? M.MissionCar().hp.ToString("F0") : "-"));
                if (!M.resumedFromCp || M.phase != CpPhase[i]) Bug("checkpoint n=" + (i + 1) + " the retry did not start from the save point: phase " + M.phase);
                M.SyncHudNow();
                if (i == 4) Snap("unity_cp_resume", new Vector3(-9f, 4.2f, 78f), new Vector3(12f, 1f, 84.5f));
            }
            bool sawCp = fromCp;
            bool sawCones = false;
            bool sawChase = false;
            bool sawRoute = false;
            M.testChaserWallFrames = 0;
            M.testChaserFrames = 0;
            int guard = 0;
            string last = "";
            int sameCount = 0;
            while (M.state == "active" || M.state == "choice")
            {
                if (++guard > 80) { Bug("n=" + (i + 1) + " looped on phase " + M.phase + " without finishing"); break; }
                string ph = M.phase;
                if (ph == last) { if (++sameCount > 12) { Bug("n=" + (i + 1) + " phase " + ph + " never moved on"); break; } }
                else { sameCount = 0; Log("n=" + (i + 1) + " phase " + ph + " obj=[" + M.obj + "] target=" + (M.hasTarget ? M.target.ToString("F1") : "none") + " timer=" + M.timer.ToString("F0")); }
                last = ph;
                if (!sawRoute && M.hasTarget && R.hud != null)
                {
                    Vector3 pp = R.player.mode == "car" && R.driveCar != null ? R.driveCar.transform.position : R.player.transform.position;
                    float straight = new Vector2(M.target.x - pp.x, M.target.z - pp.z).magnitude;
                    if (straight > 60f)
                    {
                        sawRoute = true;
                        R.hud.UpdateRoute(pp, true);
                        Log("n=" + (i + 1) + " route on the radar: " + R.hud.RouteCount + " points, " + R.hud.RouteLength.ToString("F0") + " m along the roads for " + straight.ToString("F0") + " m straight, phase " + ph);
                        if (R.hud.RouteCount < 2) Bug("n=" + (i + 1) + " no route line on the radar to a target " + straight.ToString("F0") + " m away");
                        else if (R.hud.RouteLength > straight * 3.5f + 80f) Bug("n=" + (i + 1) + " the route line is " + R.hud.RouteLength.ToString("F0") + " m for " + straight.ToString("F0") + " m straight");
                        if (i == 1)
                        {
                            Vector3 fw = R.player.transform.forward; fw.y = 0f; fw = fw.sqrMagnitude > 0.01f ? fw.normalized : Vector3.forward;
                            Snap("unity_route_radar", pp - fw * 9f + new Vector3(0f, 5f, 0f), pp + fw * 6f + new Vector3(0f, 1f, 0f));
                        }
                    }
                }
                if (!sawCp && M.HasCheckpoint) { sawCp = true; Log("n=" + (i + 1) + " save point reached in phase " + ph); }
                if (i == 3 && !sawCones && M.TestCones > 0)
                {
                    sawCones = true;
                    Log("n=4 view cones drawn: " + M.TestCones + " of " + M.GuardCount + " guards");
                    Snap("unity_m4_cones", new Vector3(181f, 13f, 258f), new Vector3(164f, 0f, 268f));
                }
                if (i == 4 && !sawChase && ph == "drive" && M.hasTarget && M.target.z > 75f)
                {
                    // a chaser on the road behind him: from just behind and above it, looking at him
                    Vector3 ch;
                    float cd = M.TestNearestChaser(out ch);
                    bool lastPin = Vector3.Distance(M.target, new Vector3(0f, 0f, 116f)) < 1f;
                    if (cd < 45f || lastPin)
                    {
                        sawChase = true;
                        Vector3 pp = R.player.transform.position;
                        Vector3 back = ch - pp; back.y = 0f;
                        back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back;
                        Log("n=5 chase frame: nearest chaser " + cd.ToString("F0") + " m behind, at " + ch.ToString("F1"));
                        Snap("unity_m5_chase", ch + back * 9f + new Vector3(0f, 5.5f, 0f), Vector3.Lerp(ch, pp, 0.5f) + new Vector3(0f, 1f, 0f));
                    }
                }
                if (M.state == "choice") { M.Choose(1); break; }
                Act(i, ph);
                // a frame after every move, so the mission sees where he got to
                if (M.state == "active") { M.Tick(DT); M.Tick(DT); }
            }
            if (i >= 2 && !sawCp && M.state == "success") Bug("n=" + (i + 1) + " finished without reaching its save point");
            if (i == 3 && !sawCones) Bug("n=4 no guard view cone was drawn");
            if (i == 1 || i == 4)
            {
                Log("n=" + (i + 1) + " chasers inside a building " + M.testChaserWallFrames + " of " + M.testChaserFrames + " chaser frames, rejoined his trail " + M.TestRejoins + " times");
                if (M.testChaserWallFrames > 0) Bug("n=" + (i + 1) + " a chaser drove inside a building for " + M.testChaserWallFrames + " frames");
            }
            float car = M.MissionCar() != null ? M.MissionCar().hp : -1f;
            if (M.state == "success")
                Log("n=" + (i + 1) + " PASS " + M.banner + " cash +" + (R.cash - cash0).ToString("F0") + (i == 3 ? " guard-sight frames " + M.testSeenTicks : "") + (M.endingText != "" ? " ending=[" + M.endingText + "]" : ""));
            else if (M.state == "failed") Bug("n=" + (i + 1) + " FAILED [" + M.failReason + "] in phase " + M.phase);
            else Log("n=" + (i + 1) + " ended in state " + M.state + " phase " + M.phase);
            // the banner runs out and the mission tidies itself away
            if (R.driveCar != null) R.ExitCar();
            for (int k = 0; k < 220 && M.state == "success"; k++) M.Tick(DT);
            Log("n=" + (i + 1) + " after: state=" + M.state + " missionIdx=" + M.missionIdx + " left in the world:" + Census());
        }

        static void Act(int i, string ph)
        {
            Car mc = M.MissionCar();
            if (ph == "cut" || ph == "")
            {
                Wait(3f, () => M.phase != ph);
                return;
            }
            if (ph == "board") { Board(mc, "the mission car"); M.Tick(DT); M.Tick(DT); return; }
            if (i == 0)
            {
                if (ph == "pickup")
                {
                    if (R.driveCar != mc) Board(mc, "the microbus");
                    DriveTo(M.target, 2f, "the fare");
                    Wait(1f, () => M.phase != "pickup");
                }
                else if (ph == "boarding")
                {
                    R.carSpeed = 0f;
                    float t = 0f;
                    while (M.phase == "boarding" && t < 20f && M.state == "active") { M.Tick(DT); t += DT; }
                    Log("n=1 fare " + (M.TestPaxIndex + 1) + " got in after " + t.ToString("F1") + " s");
                    if (M.phase == "boarding") Bug("n=1 the fare never got into the microbus");
                }
                else if (ph == "drop") DriveTo(M.target, 3f, "the drop");
                else Wait(1f);
                return;
            }
            if (i == 1 || (i == 4 && ph == "drive"))
            {
                if (R.driveCar != mc) Board(mc, "the mission car");
                DriveTo(M.target, i == 4 ? 2f : 3f, ph);
                if (i == 1 && ph == "escape") Log("n=2 escape done, car hp " + (mc != null ? mc.hp.ToString("F0") : "?"));
                return;
            }
            if (i == 2)
            {
                if (ph == "workshop") WalkTo(M.target, 2.5f, "the workshop");
                else if (ph == "chase") ChaseThief();
                else if (ph == "yard") KnockFoes("the yard");
                else if (ph == "drive")
                {
                    Board(mc, "the hatchback");
                    DriveTo(M.target, 3f, "out of the yard");
                }
                else if (ph == "home")
                {
                    Wait(2f);
                    if (R.driveCar != mc) Board(mc, "the hatchback");
                    DriveTo(M.target, 3f, "the workshop");
                }
                else Wait(1f);
                return;
            }
            if (i == 3)
            {
                if (ph == "sneak")
                {
                    WalkTo(new Vector3(184f, 0f, 268f), 0.8f, "the lane by the wall", () => M.phase != "sneak");
                    Snap("unity_m4_gate", new Vector3(187f, 2.4f, 261f), new Vector3(176f, 1.6f, 266f));
                    WalkTo(new Vector3(177.2f, 0f, 266f), 0.6f, "the gate", () => M.phase != "sneak");
                    WalkTo(new Vector3(173f, 0f, 266f), 0.6f, "inside the gate", () => M.phase != "sneak");
                }
                else if (ph == "ledger")
                {
                    WalkTo(new Vector3(172f, 0f, 266f), 0.6f, "inside the gate", () => M.phase != "ledger");
                    WalkTo(new Vector3(163f, 0f, 254.6f), 0.6f, "the storeroom door", () => M.phase != "ledger");
                    WalkTo(new Vector3(159.6f, 0f, 254.6f), 0.4f, "near the ledger table", () => M.phase != "ledger");
                    Snap("unity_m4_ledger", new Vector3(161.8f, 2.3f, 252.2f), new Vector3(157f, 0.6f, 255f));
                    WalkTo(new Vector3(158.4f, 0f, 254.6f), 0.4f, "the ledger table", () => M.phase != "ledger");
                    if (M.phase == "ledger") Bug("n=4 at the ledger table and the ledger was not taken, he is at " + R.player.transform.position.ToString("F2") + " ledger target " + M.target.ToString("F2"));
                }
                else if (ph == "escape")
                {
                    WalkTo(new Vector3(163f, 0f, 254.6f), 0.6f, "out of the storeroom", () => M.phase != "escape");
                    WalkTo(new Vector3(172f, 0f, 266f), 0.6f, "the gate", () => M.phase != "escape");
                    WalkTo(new Vector3(178.5f, 0f, 266f), 0.6f, "out of the gate", () => M.phase != "escape");
                    WalkTo(new Vector3(186.5f, 0f, 278f), 0.8f, "the lane", () => M.phase != "escape");
                    WalkTo(new Vector3(190f, 0f, 286f), 1.5f, "the lane's end", () => M.phase != "escape");
                    Wait(1f, () => M.phase != "escape");
                }
                else Wait(1f);
                return;
            }
            if (i == 4)
            {
                if (ph == "confront") { if (R.driveCar != null) R.ExitCar(); KnockFoes("the bridge"); Wait(2f, () => M.state != "active"); }
                else Wait(1f);
            }
        }

        static readonly Vector3[] ALLEY = {
            new Vector3(100f, 0f, 209f), new Vector3(100f, 0f, 243f), new Vector3(104f, 0f, 246f),
            new Vector3(97f, 0f, 246f), new Vector3(97f, 0f, 254f), new Vector3(104f, 0f, 254f),
            new Vector3(108f, 5f, 254f), new Vector3(120f, 5f, 254f), new Vector3(130f, 5f, 254f),
            new Vector3(136f, 5f, 254f), new Vector3(142f, 0f, 254f), new Vector3(142f, 0f, 266f) };

        // he runs the thief's own route behind him: the alley, the dog-leg, the ramp, the roofs
        static void ChaseThief()
        {
            // the nearest point of his route first, so a second pass carries on from where he is
            int w0 = 1;
            float bd = 1e9f;
            for (int w = 1; w < ALLEY.Length; w++)
            {
                float dd = Vector3.Distance(R.player.transform.position, ALLEY[w]);
                if (dd < bd) { bd = dd; w0 = w; }
            }
            bool told = false;
            for (int w = w0; w < ALLEY.Length && M.phase == "chase" && M.state == "active"; w++)
            {
                WalkTo(ALLEY[w], 0.7f, "alley point " + w, () => M.phase != "chase" || (M.TestThiefCaught && !told));
                if (w == 6) Snap("unity_m3_ramp", new Vector3(99f, 3.4f, 248.5f), new Vector3(109f, 3.6f, 254.5f));
                if (M.TestThiefCaught && !told)
                {
                    told = true;
                    Log("n=3 thief caught, he is at " + R.player.transform.position.ToString("F1") + " and the target now " + M.target.ToString("F1") + " obj=[" + M.obj + "]");
                    w--;
                }
            }
            if (!told) Log("n=3 the thief reached the yard first, caught=" + M.TestThiefCaught);
            if (M.phase == "chase")
                WalkTo(new Vector3(138f, 0f, 266f), 2f, "the yard", () => M.phase != "chase");
            Wait(0.5f, () => M.phase != "chase");
            if (M.phase == "chase") Bug("n=3 in the yard and the fight did not start");
        }

        // a quick fail and retry of each mission: nothing may be left behind twice
        // the save point outlives closing the game: save as the phone does, forget everything in
        // memory, read the save back, start the mission again, and it picks up from the save point
        static void PersistCp(int i)
        {
            Reset();
            M.missionIdx = i;
            M.StartMission(i);
            if (i == 2 || i == 3) Wait(3f, () => M.phase != "cut" && M.phase != "workshop");
            M.TestForceCheckpoint();
            R.TestSaveAndReload();
            bool kept = M.HasSavedCp(i);
            bool idle = M.state == "idle";
            M.StartMission(i);
            Wait(3f, () => M.phase != "cut");
            Log("saved checkpoint n=" + (i + 1) + ": after closing and opening the game kept=" + kept + " idle=" + idle + ", started again resumed=" + M.resumedFromCp + " phase=" + M.phase);
            if (!kept || !M.resumedFromCp || M.phase != CpPhase[i]) Bug("saved checkpoint n=" + (i + 1) + " did not survive closing the game: kept=" + kept + " resumed=" + M.resumedFromCp + " phase=" + M.phase);
            if (i == 4) { M.SyncHudNow(); Snap("unity_cp_reopen", new Vector3(-9f, 4.2f, 78f), new Vector3(12f, 1f, 84.5f)); }
            // a finished mission takes its save point with it
            M.Succeed();
            for (int k = 0; k < 200 && M.state == "success"; k++) M.Tick(DT);
            R.TestSaveAndReload();
            if (M.HasSavedCp(i)) Bug("saved checkpoint n=" + (i + 1) + " still there after the mission was won");
            Reset();
        }

        static void FailRetry(int i)
        {
            Reset();
            M.missionIdx = i;
            M.StartMission(i);
            if (i == 2 || i == 3) Wait(3f, () => M.phase != "cut" && M.phase != "workshop");
            M.Fail("test");
            string a = Census();
            M.Retry();
            if (i == 3) Wait(3f, () => M.phase != "cut");
            string b = Census();
            M.QuitMission();
            string c = Census();
            Log("retry n=" + (i + 1) + " failed:" + a + " | retried:" + b + " | quit:" + c);
            if (c != " none") Bug("retry n=" + (i + 1) + " quitting left" + c);
        }

        // ---------------------------------------------------------------- the taxi to every pin
        static void TaxiAll()
        {
            Reset();
            if (R.hud == null) { Log("taxi: no hud"); return; }
            if (R.hud.pins == null || R.hud.pins.Count == 0) R.hud.pins = GameRoot.DefaultPins();
            Vector3[] froms = { new Vector3(MissionSystem.Hub.x - 3f, 0.1f, MissionSystem.Hub.z + 2f), new Vector3(-7f, 0.2f, 40f) };
            for (int i = 0; i < R.hud.pins.Count; i++)
            {
                Reset();
                Place(froms[i % froms.Length]);
                R.CallTaxi(i);
                if (R.taxiCar == null) { Bug("taxi " + R.hud.pins[i].name + ": no taxi came"); continue; }
                float t = 0f;
                string st = R.taxiState;
                while (st == "coming" && t < 90f) { st = R.TaxiStepForShot(DT); t += DT; }
                if (st != "arrived") { Bug("taxi to " + R.hud.pins[i].name + ": still '" + st + "' after " + t.ToString("F0") + " s, taxi at " + R.taxiCar.transform.position.ToString("F1") + " he at " + R.player.transform.position.ToString("F1")); CleanTaxi(); continue; }
                float came = t;
                R.TaxiBoardForShot();
                t = 0f;
                while (st != "leaving" && st != "" && t < 400f) { st = R.TaxiStepForShot(DT); t += DT; }
                Vector3 pin = new Vector3(R.hud.pins[i].x, 0f, -R.hud.pins[i].z);
                Vector3 at = R.player.transform.position;
                float off = new Vector2(at.x - pin.x, at.z - pin.z).magnitude;
                if (st != "leaving") Bug("taxi to " + R.hud.pins[i].name + ": ride did not end after " + t.ToString("F0") + " s, at " + at.ToString("F1"));
                // a landmark's pin is on the monument itself; the pyramids' pin is Khufu's middle,
                // 26 m inside its foot, and the taxi now drives onto the sand to that foot
                else if (R.hud.pins[i].name == "الأهرامات" && off > 40f) Bug("taxi to the pyramids: dropped " + off.ToString("F0") + " m from Khufu's middle at " + at.ToString("F1") + ", not at its foot");
                else if (off > (System.Array.IndexOf(CityMapData.markNames, R.hud.pins[i].name) >= 0 ? 55f : 45f)) Bug("taxi to " + R.hud.pins[i].name + ": dropped " + off.ToString("F0") + " m from the pin at " + at.ToString("F1"));
                if (R.hud.pins[i].name == "الأهرامات" && st == "leaving")
                {
                    Snap("unity_taxi_pyramids", at + new Vector3(3f, 2.6f, -7f), new Vector3(-150f, 10f, 256f));
                    // the taxi goes back to the road, not on into Khufu
                    float maxZ = -1e9f;
                    for (int k = 0; k < 300 && R.taxiCar != null; k++) { R.TaxiStepForShot(DT); if (R.taxiCar != null) maxZ = Mathf.Max(maxZ, R.taxiCar.transform.position.z); }
                    Log("taxi at the pyramids: he got out at " + at.ToString("F1") + ", the taxi went no further north than z " + maxZ.ToString("F0"));
                    if (maxZ > 226f) Bug("taxi left the pyramids into Khufu, reached z " + maxZ.ToString("F0"));
                }
                if (st != "leaving" || off > 55f) { }
                else Log("taxi to " + R.hud.pins[i].name + ": came in " + came.ToString("F0") + " s, ride " + t.ToString("F0") + " s, dropped " + off.ToString("F0") + " m from the pin, he is on foot=" + (R.player.mode == "foot"));
                CleanTaxi();
            }
        }

        static void CleanTaxi()
        {
            if (R.driveCar != null) R.ExitCar();
            for (int k = 0; k < 600 && R.taxiCar != null; k++) R.TaxiStepForShot(DT);
            if (R.taxiCar != null) { Object.DestroyImmediate(R.taxiCar.gameObject); R.taxiCar = null; }
            R.taxiState = "";
        }
    }
}
