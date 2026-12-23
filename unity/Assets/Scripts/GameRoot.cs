using UnityEngine;

namespace Elosta
{
    // Owns the frame to frame state that main.gd kept on the scene root, and routes
    // HUD button taps to the player. Gameplay systems attach here as they are ported.
    public partial class GameRoot : MonoBehaviour
    {
        public Hud hud;
        public PlayerController player;
        public CameraRig rig;
        public TouchPad pad;
        public System.Collections.Generic.List<Npc> npcs = new System.Collections.Generic.List<Npc>();

        // heat, stars and cash from main.gd
        public float heat, heatDecay, dHeat = 1f;
        public int stars;
        public float cash = 250f;

        // driving, from _drive in main.gd
        public Car driveCar;
        public float carSpeed;
        // the stick's steering, eased in and out so a flick does not snap the car round
        float steerS;
        Car promptCar;
        public Transform playerModel;
        public MissionSystem missions;
        public float upEngine, upTyres, upPaint;
        // what the action button does here, decided with the prompt (his prompt_kind)
        string promptKind = "";
        int promptSeat = -1;

        // His three street venues from main.gd _venues, Godot z mirrored. The booths, the cross, the
        // awning and the signs come with the world dump; these are the spots that answer the button.
        static readonly Vector3 PharmPos = new Vector3(-6.4f, 0f, -10f);   // pharmacy booth, west, r 2.4
        static readonly Vector3 FoodPos = new Vector3(6.4f, 0f, 14f);      // food kiosk, east, r 2.4
        static readonly Vector3 MechPos = new Vector3(-5.0f, 0f, 36f);     // workshop, west, r 5.5 (6 on foot)
        static readonly Color UpCol = new Color(0.58f, 0.09f, 0.07f);      // his up_col, the paint job

        static float Flat(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }

        // ---- the cafe, قهوة البلد (main.gd _venues / sit_down / stand_up / order) -----------
        // Four stools round two tables on the east pavement at Godot z 30 +/- 2; the stools at
        // x 6.7 face the table (+x), the ones at 8.5 face back (-x). Godot z mirrored.
        static readonly Vector3[] Seats = {
            new Vector3(6.7f, 0.16f, -28f), new Vector3(8.5f, 0.16f, -28f),
            new Vector3(6.7f, 0.16f, -32f), new Vector3(8.5f, 0.16f, -32f) };
        static readonly Vector3 CafeTable = new Vector3(7.6f, 0.7f, -28f);
        int seatIdx = -1;
        Vector3 modelRest;
        bool modelRestSet;

        void SitDown(int i)
        {
            if (player == null || i < 0 || i >= Seats.Length) return;
            seatIdx = i;
            player.mode = "seated";
            player.transform.position = Seats[i];
            if (playerModel != null)
            {
                if (!modelRestSet) { modelRest = playerModel.localPosition; modelRestSet = true; }
                playerModel.rotation = Quaternion.Euler(0f, Seats[i].x < 7f ? 90f : -90f, 0f);
                // his stools are low (0.33 m) for a take made on a chair: settle him 10 cm
                playerModel.localPosition = modelRest + new Vector3(0f, -0.10f, 0f);
            }
            player.Play("Sit", 1f, 0.25f);
            Toast("قعدت على القهوة");
        }

        public void StandUp()
        {
            if (player == null || player.mode != "seated") return;
            player.mode = "foot";
            seatIdx = -1;
            if (playerModel != null && modelRestSet) playerModel.localPosition = modelRest;
            var p = player.transform.position;
            player.transform.position = new Vector3(Mathf.Clamp(p.x - 0.3f, -8.6f, 8.6f), 0.05f, p.z);
            player.curAnim = "";
            player.Play("Idle");
        }

        void Order(string kind)
        {
            if (player == null) return;
            if (kind == "tea")
            {
                if (cash < 10f) { Toast("مفيش فلوس كفاية"); return; }
                cash -= 10f; Sfx.Cash();
                player.health = Mathf.Min(100f, player.health + 5f);
                Toast("شاي سخن، الصحة +5");
            }
            else
            {
                if (cash < 25f) { Toast("مفيش فلوس كفاية"); return; }
                cash -= 25f; Sfx.Cash();
                player.health = Mathf.Min(100f, player.health + 8f);
                Fx.Shisha(new Vector3(CafeTable.x, 0.95f, seatIdx >= 0 ? Seats[seatIdx].z : CafeTable.z));
                Toast("شيشة تفاحتين، الصحة +8");
            }
            SaveGame();
        }

        // ---- delivery side jobs (main.gd job_start / _job_apply / _job_update) ---------------
        // A chain of three orders handed out at the stand by the kiosk; each must reach its door
        // before the clock runs out. Godot z mirrored.
        struct Job { public Vector3 pos; public string name; public int pay; public float t; }
        static readonly Job[] JobChain = {
            new Job { pos = new Vector3(-6.4f, 0f, -10f), name = "صيدلية ٢٤ ساعة", pay = 60, t = 120f },
            new Job { pos = new Vector3(-5f, 0f, 36f), name = "ورشة المعلم", pay = 90, t = 150f },
            new Job { pos = new Vector3(7.6f, 0f, -30f), name = "قهوة البلد", pay = 140, t = 180f } };
        static readonly Vector3 JobGiver = new Vector3(6.4f, 0f, 18.5f);
        [System.NonSerialized] public int jobStage;
        float jobT;
        GameObject jobMarker, giverMarker;

        static GameObject GlowDisc(string name, Color col, Color emit)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name;
            Object.Destroy(g.GetComponent<Collider>());
            var mr = g.GetComponent<MeshRenderer>();
            var gs = Shader.Find("Game/Glow");
            if (gs == null) gs = Shader.Find("Sprites/Default");
            var mat = new Material(gs);
            mat.color = col;
            if (mat.HasProperty("_Emission")) { mat.SetColor("_Emission", emit); mat.SetFloat("_Energy", 1.5f); }
            mr.material = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        public void JobStart()
        {
            jobI = 0;
            jobStage = 1;
            JobApply();
        }

        void JobApply()
        {
            var j = JobChain[jobI];
            jobT = j.t;
            if (jobMarker == null) jobMarker = GlowDisc("DeliveryMarker", new Color(1f, 0.8f, 0.2f, 0.5f), new Color(1f, 0.72f, 0.12f));
            jobMarker.transform.position = j.pos + new Vector3(0f, 0.06f, 0f);
            jobMarker.transform.localScale = new Vector3(3.4f, 0.025f, 3.4f);
            jobMarker.SetActive(true);
            Toast("أوردر: " + j.name + " — " + Hud.ArNum(j.pay) + " ج");
        }

        public void JobCancel()
        {
            jobStage = 0;
            if (jobMarker != null) jobMarker.SetActive(false);
        }

        void JobUpdate(float dt)
        {
            if (hud != null) { hud.st.j_label = ""; }
            // the stand's soft ring, so the order counter can be found while no order runs
            bool showGiver = jobStage == 0 && (missions == null || missions.state != "active");
            if (giverMarker == null && showGiver)
            {
                giverMarker = GlowDisc("DeliveryStand", new Color(1f, 0.85f, 0.3f, 0.35f), new Color(1f, 0.7f, 0.15f));
                giverMarker.transform.position = JobGiver + new Vector3(0f, 0.04f, 0f);
                giverMarker.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);
            }
            if (giverMarker != null && giverMarker.activeSelf != showGiver) giverMarker.SetActive(showGiver);
            if (jobStage != 1 || player == null) return;
            if (player.dead || player.arrested) { JobCancel(); return; }
            jobT -= dt;
            var j = JobChain[jobI];
            Vector3 pp = player.mode == "car" && driveCar != null ? driveCar.transform.position : player.transform.position;
            float d = Flat(j.pos, pp);
            if (hud != null)
            {
                hud.st.j_label = j.name;
                hud.st.j_dist = (int)d;
                hud.st.j_left = (int)Mathf.Max(0f, jobT);
            }
            if (jobMarker != null)
            {
                var mp = jobMarker.transform.position;
                jobMarker.transform.position = new Vector3(mp.x, 0.06f + Mathf.Sin(Time.time * 1000f / 420f) * 0.05f, mp.z);
            }
            if (d < 5f)
            {
                cash += j.pay; Sfx.Cash();
                jobI++;
                if (jobI >= JobChain.Length)
                {
                    jobI = 0;
                    JobCancel();
                    Toast("خلصت الشغلانة! +" + Hud.ArNum(j.pay) + " ج");
                    SaveGame();
                    return;
                }
                Toast("تم التوصيل! +" + Hud.ArNum(j.pay) + " ج — الأوردر اللي بعده");
                SaveGame();
                JobApply();
                return;
            }
            if (jobT <= 0f)
            {
                jobI = 0;
                JobCancel();
                Toast("فات الوقت — الأوردر راح");
            }
        }

        // ---- car damage, explosions and wrecks (main.gd _car_hp_fx / car_explode / _burn_wreck) ----
        void CarHpFx()
        {
            for (int i = Car.All.Count - 1; i >= 0; i--)
                if (i < Car.All.Count) CheckCar(Car.All[i]);
            if (driveCar != null) CheckCar(driveCar);
        }

        void CheckCar(Car c)
        {
            if (c == null || c.blown) return;
            if (c.hp <= 0f) { CarExplode(c); return; }
            bool smoke = c.hp < 45f;
            if (smoke && c.smokeFx == null) c.smokeFx = Fx.DamageSmoke(c.transform);
            else if (!smoke && c.smokeFx != null) { Object.Destroy(c.smokeFx); c.smokeFx = null; }
        }

        public void CarExplode(Car c)
        {
            if (c == null || c.blown) return;
            c.blown = true;
            c.hp = 0f;
            if (c.smokeFx != null) { Object.Destroy(c.smokeFx); c.smokeFx = null; }
            ShowDrivers(c, false);
            var copOf = c.GetComponent<Cop>();
            if (copOf != null) { cops.Remove(copOf); Object.Destroy(copOf); }
            Vector3 pos = c.transform.position + new Vector3(0f, 0.7f, 0f);
            Sfx.Boom(pos);
            Fx.Explosion(pos);
            Vector3 camP = gameCam != null ? gameCam.transform.position : pos;
            if (rig != null) rig.Shake(0.55f * Mathf.Clamp(1f - Vector3.Distance(pos, camP) / 26f, 0.25f, 1f), 0.55f);
            // shove everything nearby: walkers knocked flat, cars thrown and hurt (the chain
            // reaction fires next frame, as his call_deferred does)
            foreach (var n in npcs)
            {
                if (n == null) continue;
                Vector3 dn = n.transform.position - pos; dn.y = 0f;
                if (dn.magnitude >= 13f) continue;
                if (n.st != "down") n.KnockDown();
                if (dn.magnitude > 0.1f) n.transform.position += dn.normalized * 1.6f;
            }
            foreach (var o in Car.All.ToArray())
            {
                if (o == null || o == c || o.blown) continue;
                Vector3 dc = o.transform.position - pos; dc.y = 0f;
                float dcl = dc.magnitude;
                if (dcl >= 11f) continue;
                if (dcl > 0.1f) o.transform.position += dc.normalized * 1.8f;
                o.hp = Mathf.Max(0f, o.hp - (dcl < 6f ? 70f : 35f));
            }
            bool inside = player != null && player.mode == "car" && driveCar == c;
            if (inside) { carSpeed = 0f; ExitCar(); }
            if (player != null)
            {
                Vector3 dp = player.transform.position - pos; dp.y = 0f;
                float dpl = dp.magnitude;
                if (dpl < 14f)
                {
                    float k = 1f - dpl / 14f;
                    HurtPlayer(38f * k);
                    if (dpl > 0.1f && player.mode == "foot")
                    {
                        player.transform.position += dp.normalized * (1.4f * k);
                        Physics.SyncTransforms();
                    }
                    Toast("الانفجار شالك!");
                }
            }
            BurnWreck(c);
            Toast("العربية فرقعت!");
            Debug.Log("EXPLFX pos=" + pos);
        }

        // the wreck: charred black, a short fire, then it sits there for good
        void BurnWreck(Car c)
        {
            c.parked = true;
            c.speed = 0f;
            foreach (var r in c.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.materials;
                foreach (var m in mats)
                {
                    if (m.HasProperty("_Color")) m.color = new Color(0.07f, 0.065f, 0.06f, 1f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.07f, 0.065f, 0.06f, 1f));
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.1f);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                    m.DisableKeyword("_EMISSION");
                }
                r.materials = mats;
            }
            Fx.BurnWreck(c.transform);
        }

        // ---- the camera's feel ---------------------------------------------------------------
        // On foot, running, it swings round behind him on its own once the player has left the
        // camera alone for a second (the stick pushed mostly ahead). The field of view opens with
        // speed: a sprint, and a fast car, feel fast.
        float fovNow = 60f;
        void CameraFeel(float dt)
        {
            if (player == null || rig == null || hud == null || hud.st.title_on) return;
            if (player.mode == "foot" && player.moveSpeed > 3f && playerModel != null
                && Time.time - rig.manualT > 1.0f && Mathf.Abs(player.moveStick.x) < 0.55f)
            {
                Vector3 cf = rig.transform.forward; cf.y = 0f;
                Vector3 mf = playerModel.forward; mf.y = 0f;
                if (cf.sqrMagnitude > 0.001f && mf.sqrMagnitude > 0.001f)
                {
                    float delta = Vector3.SignedAngle(cf, mf, Vector3.up);
                    // dragging right lowers the yaw and turns the view clockwise, so a clockwise
                    // turn toward his back is a lower yaw
                    rig.yaw -= delta * Mathf.Deg2Rad * Mathf.Min(1f, dt * 1.6f);
                }
            }
            float want = 60f;
            if (player.mode == "car") want += Mathf.Clamp01((Mathf.Abs(carSpeed) - 6f) / 24f) * 14f;
            else if (player.sprinting) want += 7f;
            fovNow = Mathf.Lerp(fovNow, want, Mathf.Min(1f, dt * 3f));
            if (gameCam != null) gameCam.fieldOfView = fovNow;
        }

        // ---- hitstop (main.gd hitstop): the world nearly stops for a few frames on a heavy blow ----
        float hitstopUntil;
        bool hitstopOn;
        public void Hitstop(int ms)
        {
            if (hitstopOn) return;
            hitstopOn = true;
            hitstopUntil = Time.unscaledTime + ms / 1000f;
            Time.timeScale = 0.06f;
        }

        // ---- the street trees (main.gd trees in _drive): one hard hit leans a tree, two bring it down
        class StreetTree
        {
            public Transform node, pivot;
            public Vector3 pos;
            public Collider col;
            public int hits;
            public bool fallen;
            public float cool, animT = -1f;
            public Quaternion from, to;
        }
        System.Collections.Generic.List<StreetTree> trees;

        void FindTrees()
        {
            trees = new System.Collections.Generic.List<StreetTree>();
            var root = GameObject.Find("Trees");
            if (root == null) return;
            var hitsBuf = new Collider[8];
            foreach (Transform t in root.transform)
            {
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var st = new StreetTree { node = t, pos = new Vector3(b.center.x, 0f, b.center.z) };
                int n = Physics.OverlapSphereNonAlloc(st.pos + Vector3.up, 1.0f, hitsBuf, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (hitsBuf[i] is CapsuleCollider && hitsBuf[i].name.StartsWith("col")) { st.col = hitsBuf[i]; break; }
                trees.Add(st);
            }
        }

        void TreeTilt(StreetTree t, Vector3 away, float rad, float time)
        {
            if (t.pivot == null)
            {
                var pv = new GameObject("treePivot");
                pv.transform.position = t.pos;
                pv.transform.SetParent(t.node.parent, true);
                t.node.SetParent(pv.transform, true);
                t.pivot = pv.transform;
            }
            t.from = t.pivot.rotation;
            Vector3 tip = Vector3.up * Mathf.Cos(rad) + away * Mathf.Sin(rad);
            t.to = Quaternion.FromToRotation(Vector3.up, tip);
            t.animT = 0f;
            t.cool = Mathf.Max(t.cool, time);
        }

        void TreeAnim(float dt)
        {
            if (trees == null) return;
            foreach (var t in trees)
            {
                if (t.cool > 0f) t.cool -= Time.deltaTime;
                if (t.animT < 0f || t.pivot == null) continue;
                float dur = t.fallen ? 1.1f : 0.25f;
                t.animT += dt;
                float k = Mathf.Clamp01(t.animT / dur);
                float e = t.fallen ? k * k : 1f - (1f - k) * (1f - k);   // a fall speeds up, a lean settles
                t.pivot.rotation = Quaternion.Slerp(t.from, t.to, e);
                if (k >= 1f)
                {
                    t.animT = -1f;
                    if (t.fallen)
                    {
                        Fx.LeafBurst(t.pos + (t.to * Vector3.up) * 3.5f + Vector3.up * 0.3f, 22);
                        if (rig != null) rig.Shake(0.18f, 0.25f);
                    }
                }
            }
        }

        void CarTrees(Car c)
        {
            if (trees == null) FindTrees();
            Vector3 cp = c.transform.position;
            foreach (var t in trees)
            {
                if (t.fallen || t.cool > 0f) continue;
                Vector2 dd = new Vector2(cp.x - t.pos.x, cp.z - t.pos.z);
                if (dd.magnitude >= 1.5f) continue;
                float imp = Mathf.Abs(carSpeed);
                Vector2 back = dd.magnitude > 0.01f ? dd.normalized : new Vector2(0f, 1f);
                c.transform.position = new Vector3(cp.x + back.x * 0.9f, cp.y, cp.z + back.y * 0.9f);
                cp = c.transform.position;
                carSpeed = -carSpeed * 0.28f;
                if (imp <= 3f) continue;
                t.cool = 0.8f;
                c.hp = Mathf.Max(0f, c.hp - imp * 1.6f);
                if (rig != null) rig.Shake(Mathf.Clamp(imp * 0.035f, 0.10f, 0.40f), 0.30f);
                if (imp > 9f) Hitstop(55);
                Fx.LeafBurst(t.pos + Vector3.up * 3f, 14);
                t.hits++;
                Vector3 away = new Vector3(-back.x, 0f, -back.y);
                if (t.hits == 1)
                {
                    Toast("خبطت الشجرة!");
                    TreeTilt(t, away, 0.14f, 0.8f);
                }
                else
                {
                    Toast("الشجرة وقعت!");
                    t.fallen = true;
                    if (t.col != null) t.col.enabled = false;
                    TreeTilt(t, away, 1.45f, 0.8f);
                    Fx.LeafBurst(t.pos + Vector3.up * 2f, 26);
                }
            }
        }

        // the people at the wheel (DriverSeat bakes them in): out of sight while he drives
        public static void ShowDrivers(Car c, bool on)
        {
            if (c == null) return;
            foreach (Transform ch in c.transform)
                if (ch.name == "driver" && ch.gameObject.activeSelf != on) ch.gameObject.SetActive(on);
        }

        int NearSeat(Vector3 pp)
        {
            int best = -1; float bd = 1.6f;
            for (int i = 0; i < Seats.Length; i++)
            {
                float d = Flat(Seats[i], pp);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
        public float fightT;


        // the phone, from main.gd
        public bool phoneOpen;
        public string phonePage = "";
        public int photoN;
        public string taxiState = "";
        public Car taxiCar;
        public GameObject sedanTemplate, taxiTemplate;
        public Camera gameCam;

        // pursuit, straight from main.gd
        public GameObject copTemplate;
        public Material blobMat;   // 1.2: the contact shadow under cars and people (Blob.cs)
        public System.Collections.Generic.List<Cop> cops = new System.Collections.Generic.List<Cop>();
        public float dCopSpd = 1f, dCopGap = 1f, dCopDist = 64f;
        public int dCopExtra;
        float copSpawnMs;
        bool pursuitWas;
        public const float halfLen = 72f;

        void Awake()
        {
            // Unity on Android runs at 30 fps unless the game asks for more: targetFrameRate is -1 by
            // default, which a phone reads as 30, and vSyncCount is ignored there. Nothing asked, so
            // the Diag line sat at 30 whatever the scene cost. 60 is his Godot build's rate.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            if (blobMat != null) Blob.Mat = blobMat;
            // The look was set up in the editor scripts (soft shadows, 2 cascades, 70 m), but those
            // write the editor's own quality level. A phone runs its platform default, Medium: hard
            // 512-pixel shadows that end 20 m away, no texture filtering at grazing angles. This is
            // the phone's own version of that look, trimmed to what it held at 50-60 fps:
            // soft shadows to 40 m in 2 cascades at 1024, and anisotropic filtering on every
            // texture, which keeps the road, pavement and walls sharp toward the far end.
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowDistance = 40f;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            if (hud == null) hud = FindObjectOfType<Hud>();
            if (player == null) player = FindObjectOfType<PlayerController>();
            if (rig == null) rig = FindObjectOfType<CameraRig>();
            if (pad == null) pad = FindObjectOfType<TouchPad>();
            if (hud != null)
            {
                hud.root = this;
                hud.st.title_on = true;
                hud.st.health = 100f;
                hud.st.cash = 250;
                hud.st.mode = "foot";
                hud.pins = DefaultPins();
            }
            if (gameCam == null)
            {
                foreach (var c in Camera.allCameras) if (c.name != "UI Camera") { gameCam = c; break; }
            }
            // The HUD mesh lives on layer 5 at the world origin, for the UI camera. The game camera
            // drew it too, so every message also hung in the middle of the street as huge white
            // letters (the "هربت منهم" across the shops).
            if (gameCam != null) gameCam.cullingMask &= ~(1 << 5);
            // A 5 cm near plane spends most of the depth buffer on the first metre, and the outer roads
            // lie only 3 to 9 cm over the ground plane, 50 to 200 m away. 15 cm gives three times the
            // depth resolution out there; the follow camera stays 5 m from anything it looks at.
            // 15 cm still striped the road inside every shadow: the shadow pass finds each pixel's
            // ground point again from the depth buffer, and at 15 to 40 m that was off by more than
            // the shadow bias, row by row. 25 cm gives it 1.7 times the depth precision and still fits
            // inside the 25 cm sphere that keeps the follow camera off the walls.
            if (gameCam != null && gameCam.nearClipPlane < 0.25f) gameCam.nearClipPlane = 0.25f;
            LoadSettings();
        }

        // ---- the front menu (HudMenu.cs draws it) ----------------------------------------------
        [System.NonSerialized] public bool freeRoam;
        bool menuPaused;
        float flyT, bootBlack = 1f;
        static int nativeW, nativeH;
        int gfxLevel = 2;

        void LoadSettings()
        {
            gfxLevel = PlayerPrefs.GetInt("elosta_gfx", 2);
            Sfx.MusicOn = PlayerPrefs.GetInt("elosta_music", 1) == 1;
            AudioListener.volume = PlayerPrefs.GetInt("elosta_sound", 1) == 1 ? 1f : 0f;
            Haptics.On = PlayerPrefs.GetInt("elosta_vibrate", 1) == 1;
            ApplyGraphics(gfxLevel);
        }

        // 2: the look above. 1: hard shadows to 25 m at 85 % resolution. 0: no shadows and 70 %
        // resolution, for the phones that cannot hold the frame rate
        void ApplyGraphics(int level)
        {
            gfxLevel = Mathf.Clamp(level, 0, 2);
            if (nativeW == 0) { nativeW = Screen.width; nativeH = Screen.height; }
            if (gfxLevel == 2)
            {
                // 1.2: sharper and a little further: 2048 pixels (was 1024), 45 m (was 40)
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowResolution = ShadowResolution.High;
                QualitySettings.shadowCascades = 2;
                QualitySettings.shadowDistance = 45f;
            }
            else if (gfxLevel == 1)
            {
                QualitySettings.shadows = ShadowQuality.HardOnly;
                QualitySettings.shadowResolution = ShadowResolution.Low;
                QualitySettings.shadowCascades = 1;
                QualitySettings.shadowDistance = 25f;
            }
            else QualitySettings.shadows = ShadowQuality.Disable;
            // real lamp light near the player on the better settings (the drawn light does the rest)
            QualitySettings.pixelLightCount = gfxLevel == 2 ? 4 : (gfxLevel == 1 ? 2 : 0);
            float f = gfxLevel == 2 ? 1f : (gfxLevel == 1 ? 0.85f : 0.7f);
            if (Application.isMobilePlatform && nativeW > 0)
                Screen.SetResolution(Mathf.RoundToInt(nativeW * f), Mathf.RoundToInt(nativeH * f), true);
        }

        void RefreshMenu()
        {
            if (hud == null) return;
            var st = hud.st;
            st.menu_has_save = PlayerPrefs.HasKey(SaveKey);
            int mi = missions != null ? missions.missionIdx : 0;
            st.menu_mission_idx = mi;
            st.menu_titles = MissionSystem.TITLES;
            st.menu_pay = MissionSystem.BASE_PAY;
            st.menu_save_line = (mi >= 5 ? "الحكاية خلصت" : "المهمة " + Hud.ArNum(mi + 1) + " من ٥") + " — " + Hud.ArNum((int)cash) + " ج";
            st.menu_gfx = gfxLevel;
            st.menu_music = Sfx.MusicOn;
            st.menu_sound = AudioListener.volume > 0.5f;
            st.menu_vib = Haptics.On;
            st.menu_paused = menuPaused;
        }

        public void OpenMenu()
        {
            if (hud == null || hud.st.title_on || !string.IsNullOrEmpty(overKind)) return;
            hud.st.shop_open = false;
            menuPaused = true;
            hitstopOn = false;
            Time.timeScale = 0f;
            if (pad != null) pad.move = Vector2.zero;
            var st = hud.st;
            st.title_on = true;
            st.menu_page = "main";
            st.menu_t = 0.3f;
            st.menu_page_t = 0f;
            st.menu_confirm_reset = false;
            RefreshMenu();
        }

        void Note(string n) { if (hud != null) { hud.st.menu_note = n; hud.st.menu_note_t = 2.5f; } }

        void StartPlay()
        {
            if (hud != null) hud.st.title_on = false;
            menuPaused = false;
            Time.timeScale = 1f;
            if (rig != null) rig.enabled = true;
            if (missions != null) missions.RefreshGiver();
        }

        public void MenuAction(string a)
        {
            if (hud == null || string.IsNullOrEmpty(a)) return;
            var st = hud.st;
            if (a == "upd:x" || a == "upd:go")
            {
                hud.updOpen = false;
                if (a == "upd:go") Application.OpenURL(UpdateCheck.PageUrl);
                return;
            }
            if (a != "reset") st.menu_confirm_reset = false;
            if (a == "continue")
            {
                if (!menuPaused) freeRoam = false;
                StartPlay();
                if (!freeRoam && missions != null && missions.missionIdx < 5 && missions.state != "active")
                    Toast("المعلم صقر مستنيك على القهوة اللي ورا");
            }
            else if (a == "free")
            {
                freeRoam = true;
                if (missions != null && missions.state == "active") { Note("خلّص المهمة اللي شغالة الأول"); freeRoam = false; return; }
                StartPlay();
                Toast("العالم المفتوح: اتمشى، اركب عربية، اشتغل توصيل، اقعد على القهوة");
            }
            else if (a == "missions" || a == "settings") { st.menu_page = a; st.menu_page_t = 0f; }
            else if (a == "back") { st.menu_page = "main"; st.menu_page_t = 0f; }
            else if (a.StartsWith("mission:"))
            {
                int i = int.Parse(a.Substring(8));
                if (missions == null) return;
                if (missions.state == "active") { Note("خلّص المهمة اللي شغالة الأول"); return; }
                freeRoam = false;
                if (player != null)
                {
                    if (player.mode == "car") { carSpeed = 0f; ExitCar(); }
                    if (player.mode == "seated") StandUp();
                    player.transform.position = MissionSystem.Hub + new Vector3(-2.2f, 0.05f, 0f);
                    Physics.SyncTransforms();
                }
                JobCancel();
                StartPlay();
                if (missions.state == "failed" || missions.state == "success" || missions.state == "choice") missions.ResetIdle();
                missions.StartMission(i);
            }
            else if (a.StartsWith("gfx:"))
            {
                ApplyGraphics(int.Parse(a.Substring(4)));
                PlayerPrefs.SetInt("elosta_gfx", gfxLevel);
            }
            else if (a.StartsWith("music:"))
            {
                Sfx.MusicOn = a.EndsWith("1");
                PlayerPrefs.SetInt("elosta_music", Sfx.MusicOn ? 1 : 0);
            }
            else if (a.StartsWith("sound:"))
            {
                AudioListener.volume = a.EndsWith("1") ? 1f : 0f;
                PlayerPrefs.SetInt("elosta_sound", a.EndsWith("1") ? 1 : 0);
            }
            else if (a.StartsWith("vib:"))
            {
                Haptics.On = a.EndsWith("1");
                PlayerPrefs.SetInt("elosta_vibrate", Haptics.On ? 1 : 0);
                if (Haptics.On) Haptics.Pulse(60);
            }
            else if (a == "reset")
            {
                if (!st.menu_confirm_reset) { st.menu_confirm_reset = true; return; }
                st.menu_confirm_reset = false;
                ResetProgress();
                Note("اتمسح الحفظ، هتبدأ من الأول");
            }
            PlayerPrefs.Save();
            RefreshMenu();
        }

        void ResetProgress()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            cash = 250f;
            heat = 0f; stars = 0;
            if (player != null) player.health = 100f;
            if (missions != null) { missions.missionIdx = 0; missions.ResetIdle(); }
            missionChoice = "";
            upEngine = 0f; upTyres = 0f; upPaint = 0f;
            jobI = 0;
            JobCancel();
            SaveGame();
            PlayerPrefs.DeleteKey(SaveKey);
        }

        // behind the menu the camera drifts down the street toward the tower, a slow crane shot
        // that dips to black where it loops
        void MenuUpdate()
        {
            var st = hud.st;
            float dt = Time.unscaledDeltaTime;
            st.menu_t += dt;
            st.menu_page_t += dt;
            if (st.menu_note_t > 0f) st.menu_note_t -= dt;
            if (pad != null) pad.move = Vector2.zero;
            bootBlack = Mathf.Max(0f, bootBlack - dt / 1.4f);
            if (menuPaused) { st.menu_black = 0f; return; }
            if (rig != null && rig.enabled) rig.enabled = false;
            Transform ct = rig != null ? rig.transform : (gameCam != null ? gameCam.transform : null);
            if (ct == null) return;
            flyT += dt;
            const float cyc = 46f;
            float u = (flyT % cyc) / cyc;
            float z = Mathf.Lerp(-50f, 34f, u);
            float x = Mathf.Sin(flyT * 0.13f) * 2.0f;
            float y = 3.1f + Mathf.Sin(flyT * 0.09f) * 0.7f;
            ct.position = new Vector3(x, y, z);
            ct.LookAt(new Vector3(x * 0.35f - 1.2f * Mathf.Sin(flyT * 0.05f), 1.7f, z + 20f));
            float edge = Mathf.Min(u, 1f - u) * cyc;
            // the street's loop dips to black; behind the key art it is not seen, so only the boot fade
            st.menu_black = hud.MenuArtOn ? bootBlack : Mathf.Max(bootBlack, 1f - Mathf.Clamp01(edge / 0.9f));
        }

        // _map_pins in main.gd: the six hub pins, then his four landmarks
        public static System.Collections.Generic.List<Hud.Pin> DefaultPins()
        {
            var p = new System.Collections.Generic.List<Hud.Pin>();
            p.Add(new Hud.Pin { name = "قهوة البلد", x = 7.6f, z = 30f, col = new Color(0.95f, 0.75f, 0.25f) });
            p.Add(new Hud.Pin { name = "صيدلية", x = -7f, z = 10f, col = new Color(0.35f, 0.9f, 0.5f) });
            p.Add(new Hud.Pin { name = "كشك فول", x = 7f, z = -14f, col = new Color(1f, 0.55f, 0.2f) });
            p.Add(new Hud.Pin { name = "ورشة المعلم", x = -6f, z = -36f, col = new Color(0.4f, 0.65f, 1f) });
            p.Add(new Hud.Pin { name = "الجامع", x = -14f, z = 58f, col = new Color(0.85f, 0.85f, 0.9f) });
            p.Add(new Hud.Pin { name = "بيت الأسطى", x = 13f, z = 62f, col = new Color(1f, 0.45f, 0.45f) });
            for (int i = 0; i < CityMapData.markNames.Length; i++)
                p.Add(new Hud.Pin
                {
                    name = CityMapData.markNames[i],
                    x = CityMapData.markPos[i][0],
                    z = CityMapData.markPos[i][1],
                    col = new Color(CityMapData.markCol[i][0], CityMapData.markCol[i][1], CityMapData.markCol[i][2]),
                    big = true
                });
            return p;
        }

        bool taxiRide, taxiLine2, taxiStopAsk;
        float taxiRideT, taxiV, taxiLeaveT, taxiFareM, taxiBlockT;
        System.Collections.Generic.List<Vector3> taxiPath;
        int taxiPI, taxiDest = -1;
        string taxiDestName = "";
        Vector3 taxiRideStart;

        // ---- save_game / load_game in main.gd -----------------------------------------------
        // His user://save.json, kept here in PlayerPrefs as the same JSON fields. Written on every
        // purchase, every mission and delivery paid, every 20 s, and whenever the phone pauses or
        // closes the game (his NOTIFICATION_APPLICATION_PAUSED / FOCUS_OUT / CLOSE_REQUEST).
        [System.Serializable]
        class SaveData
        {
            public int save_ver = 2;
            public float cash, health = 100f;
            public int stars, job_i, mission_idx;
            public string mission_choice = "";
            public int up_engine, up_tyres, up_paint;
            // the mission save point (-1: none)
            public int cp_mission = -1;
            public float cp_timer, cp_strip, cp_hp;
            public string cp_where = "";
        }
        const string SaveKey = "elosta_save";
        [System.NonSerialized] public string missionChoice = "";
        [System.NonSerialized] public int jobI;
        float autosaveT;
        bool loaded;

        public void SaveGame()
        {
            if (!loaded) return;   // never overwrite a save with the defaults before it was read
            var d = new SaveData
            {
                cash = cash, stars = stars, job_i = jobI,
                mission_idx = missions != null ? missions.missionIdx : 0,
                mission_choice = missionChoice,
                up_engine = upEngine > 0f ? 1 : 0, up_tyres = upTyres > 0f ? 1 : 0, up_paint = upPaint > 0f ? 1 : 0,
                health = player != null ? player.health : 100f,
            };
            if (missions != null) missions.CpExport(out d.cp_mission, out d.cp_timer, out d.cp_strip, out d.cp_hp, out d.cp_where);
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }

        void LoadGame()
        {
            loaded = true;
            if (!PlayerPrefs.HasKey(SaveKey)) return;
            SaveData v = null;
            try { v = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey)); } catch (System.Exception) { v = null; }
            if (v == null) return;
            cash = v.cash;
            stars = v.stars;
            jobI = Mathf.Max(0, v.job_i);
            if (missions != null) missions.missionIdx = Mathf.Clamp(v.mission_idx, 0, 5);
            missionChoice = v.mission_choice ?? "";
            upEngine = v.up_engine; upTyres = v.up_tyres; upPaint = v.up_paint;
            if (player != null) player.health = Mathf.Clamp(v.health, 1f, 100f);
            if (missions != null) missions.CpImport(v.cp_mission, v.cp_timer, v.cp_strip, v.cp_hp, v.cp_where);
            Debug.Log("SAVE loaded cash=" + cash + " mission_idx=" + v.mission_idx + " up=" + v.up_engine + v.up_tyres + v.up_paint);
        }

        // the play-test: save, as the phone does when the game is closed, then read it back
        public void TestSaveAndReload()
        {
            loaded = true;
            SaveGame();
            if (missions != null) missions.TestForget();
            LoadGame();
        }

        void Start()
        {
            if (missions == null) missions = FindObjectOfType<MissionSystem>();
            LoadGame();
            RefreshMenu();
            if (hud != null) { hud.st.menu_t = 0f; hud.st.menu_page_t = -0.35f; hud.st.menu_page = "main"; }
            // 1.5: is there a newer version on the website?
            if (hud != null && !Application.isEditor) gameObject.AddComponent<UpdateCheck>().hud = hud;
        }

        void OnApplicationPause(bool paused) { if (paused) SaveGame(); }
        void OnApplicationFocus(bool focus) { if (!focus) SaveGame(); }
        void OnApplicationQuit() { SaveGame(); }

        void Update()
        {
            autosaveT += Time.unscaledDeltaTime;
            if (autosaveT > 20f) { autosaveT = 0f; SaveGame(); }
            if (hitstopOn && Time.unscaledTime >= hitstopUntil) { hitstopOn = false; Time.timeScale = 1f; }
            TreeAnim(Time.unscaledDeltaTime);
            CarHpFx();
            JobUpdate(Time.deltaTime);
            CombatUpdate(Time.deltaTime);
            float dt = Time.deltaTime;
            if (hornT > 0f) hornT -= dt;
            // _taxi_ride_talk in main.gd: a second line 25 s into a taxi ride
            if (taxiRide && !taxiLine2 && player != null && player.mode == "car" && driveCar == taxiCar)
            {
                taxiRideT += dt;
                if (taxiRideT >= 25f) { taxiLine2 = true; Sfx.TaxiLine(); }
            }
            if (player != null && !player.dead && !player.arrested) Pursuit(dt);
            if (player != null && player.mode == "car")
            {
                if (taxiState == "ride" && driveCar != null && driveCar == taxiCar) TaxiRide(dt);
                else Drive(dt);
            }
            UpdatePrompt();
            if (hud == null) return;
            var st = hud.st;
            st.mode = player != null ? player.mode : "foot";
            st.run_toggle = player != null && player.runToggle;
            st.health = player != null ? player.health : 100f;
            st.cash = (int)cash;
            st.car_hp = driveCar != null ? driveCar.hp : -1f;
            st.car_speed = carSpeed;
            st.stars = st.title_on ? 2 : stars;
            st.phone_open = phoneOpen;
            st.phone_page = phonePage;
            if (hud != null) { hud.photoN = photoN; hud.taxiState = taxiState; }
            TaxiUpdate(Time.deltaTime);

            // heat cools one star every eleven seconds (1.4; main.gd had fourteen)
            if (player != null && !player.dead && !player.arrested && heat > 0f)
            {
                // the heat holds while the police can see him: a car or a man on foot within 35 m
                if (!PoliceNear(35f)) heatDecay += Time.deltaTime;
                if (heatDecay > 11f)   // 1.4: was 14 s a star
                {
                    heatDecay = 0f;
                    heat = Mathf.Max(0f, heat - 1f);
                    int ns = Mathf.CeilToInt(heat);
                    if (ns != stars) { stars = ns; st.stars_flash_t = 0.4f; }
                }
            }
            OverUpdate();
            if (st.shop_open) { st.shop_t += Time.unscaledDeltaTime; if (st.shop_note_t > 0f) st.shop_note_t -= Time.unscaledDeltaTime; }
            if (st.msg_t > 0f) st.msg_t -= Time.unscaledDeltaTime;
            if (st.hurt_t > 0f) st.hurt_t -= Time.unscaledDeltaTime;
            if (player != null) st.stamina = player.stamina;
            CameraFeel(Time.deltaTime);
            if (st.stars_flash_t > 0f) st.stars_flash_t -= Time.deltaTime;
            if (st.title_on) MenuUpdate();
        }

        // 1.1: his horn, from any car or the tuk-tuk; the traffic ahead pulls over for it
        float hornT;
        public void Honk()
        {
            if (player == null || player.mode != "car" || driveCar == null || hornT > 0f) return;
            hornT = 0.5f;
            Sfx.Horn(driveCar.transform.position);
            if (Haptics.On) Haptics.Pulse(30);
            int n = Car.HornFrom(driveCar.transform.position, driveCar.transform.forward, driveCar);
            Debug.Log("HORN cars=" + n);
        }

        public void Button(string key)
        {
            if (hud != null && hud.st.title_on) return;
            switch (key)
            {
                case "menu": OpenMenu(); break;
                // held, not toggled: TouchPad clears it when the finger leaves the button
                case "run": if (player != null) player.runToggle = true; break;
                // his start_attack: a punch from the stool stands him up first
                case "punch":
                    if (player == null) break;
                    StandUp();
                    if (weapon == "pistol") Shoot();
                    else player.Attack("Punch");
                    break;
                case "kick": if (player != null) { StandUp(); player.Attack("Kick"); } break;
                case "tea": if (player != null && player.mode == "seated") Order("tea"); break;
                case "shisha": if (player != null && player.mode == "seated") Order("shisha"); break;
                case "stand": StandUp(); break;
                case "phone": phoneOpen = !phoneOpen; break;
                case "horn": Honk(); break;
                case "act":
                    if (player == null) break;
                    if (player.mode == "seated") { StandUp(); break; }
                    if (player.mode == "car")
                    {
                        if (taxiState == "ride" && driveCar == taxiCar) { if (!taxiStopAsk) { taxiStopAsk = true; Toast("حاضر، هنقف هنا"); } }
                        else if (promptKind == "mech_fix") VenueAction("mech_fix");
                        else if (Mathf.Abs(carSpeed) < 3f) ExitCar();
                    }
                    else if (taxiState == "arrived" && taxiCar != null && player != null
                             && (taxiCar.transform.position - player.transform.position).magnitude < 8f)
                    {
                        EnterCar(taxiCar);
                        TaxiRideStart();
                        Narration.Raise("taxi_ride_started", NarrationManifest.FreePlayClip("taxi_ride_started"));
                    }
                    else if (missions != null && missions.state == "failed") missions.Retry();
                    else if (promptKind == "up_engine" || promptKind == "up_tyres" || promptKind == "up_paint")
                        VenueAction(promptKind);
                    else if (missions != null && missions.state == "idle"
                             && missions.PromptFor(player.transform.position) != "") missions.StartMission(missions.missionIdx);
                    else if (promptKind == "sit") SitDown(promptSeat);
                    else if (promptKind == "job") JobStart();
                    else if (promptKind == "weapon") TakePickup(promptSeat);
                    else if (promptKind == "shop") OpenShop();
                    else if (promptKind == "pharm" || promptKind == "food") VenueAction(promptKind);
                    else if (promptCar != null) EnterCar(promptCar);
                    break;
                default: break;   // act, tea, shisha, stand, phone arrive with traffic and missions
            }
        }

        // phone_tap in main.gd
        public void PhoneTap(string key)
        {
            if (string.IsNullOrEmpty(key) || key == "noop") return;
            if (key == "close") { phoneOpen = false; phonePage = ""; return; }
            if (key == "back") { phonePage = ""; return; }
            if (key.StartsWith("p:")) { phonePage = key.Substring(2); return; }
            if (key == "shutter") { TakePhoto(); return; }
            if (key.StartsWith("taxi:")) { CallTaxi(int.Parse(key.Substring(5))); return; }
        }

        // call_taxi in main.gd, made to work: a white Cairo taxi comes down the road to the
        // player along the road graph, waits, and once he is in drives him to the pin he picked.
        public void CallTaxi(int i)
        {
            if (taxiCar != null && taxiState != "leaving") { Toast("التاكسي جاي خلاص"); return; }
            if (taxiCar != null) { Object.Destroy(taxiCar.gameObject); taxiCar = null; }
            if (i < 0 || hud == null || i >= hud.pins.Count || player == null) return;
            if (player.mode == "car") { Toast("انزل من العربية الأول واطلب التاكسي"); return; }
            var tpl = taxiTemplate != null ? taxiTemplate : (sedanTemplate != null ? sedanTemplate : (missions != null ? missions.sedanTemplate : null));
            if (tpl == null) { Debug.LogWarning("TAXI no template"); return; }
            Vector3 pp = player.transform.position;
            if (TaxiNav.DistToRoad(pp) > 40f) { Toast("مفيش طريق قريب، امشي للشارع واطلب تاني"); return; }
            var go = Object.Instantiate(tpl);
            go.name = "taxi";
            go.SetActive(true);
            // the templates wait 60 m under the map: the taxi came up there before and never arrived
            float y = tpl.transform.position.y + 60f;
            Vector3 start = TaxiNav.StartFor(pp, 75f);
            taxiPath = TaxiNav.Route(start, pp, y);
            taxiPI = 1;
            go.transform.position = taxiPath[0];
            Vector3 d0 = taxiPath.Count > 1 ? taxiPath[1] - taxiPath[0] : Vector3.forward;
            d0.y = 0f;
            go.transform.rotation = Quaternion.LookRotation(d0.sqrMagnitude > 0.01f ? d0.normalized : Vector3.forward, Vector3.up);
            if (taxiTemplate == null) MissionSystem.PaintBody(go, new Color(0.96f, 0.96f, 0.94f));
            var car = go.AddComponent<Car>();
            car.parked = true;
            car.hp = 100f;
            taxiCar = car;
            taxiV = 0f;
            taxiDest = i;
            taxiDestName = hud.pins[i].name;
            taxiState = "coming";
            phoneOpen = false;
            phonePage = "";
            Toast("التاكسي جاي لك، ورايح " + taxiDestName);
            Narration.Raise("taxi_called", NarrationManifest.FreePlayClip("taxi_called"));
            Debug.Log("TAXI called to " + taxiDestName + " from " + start + " route " + taxiPath.Count + " pts "
                      + Mathf.RoundToInt(TaxiNav.Length(taxiPath)) + " m");
        }

        // a pin is in Godot space (z unflipped); the taxi drops him on the road nearest to it
        Vector3 PinPos(int i)
        {
            if (hud == null || i < 0 || i >= hud.pins.Count) return Vector3.zero;
            return new Vector3(hud.pins[i].x, 0f, -hud.pins[i].z);
        }

        // one step along taxiPath: speed eased for the corner ahead and for any car in the lane,
        // heading turned toward the next point. True once the end of the path is reached.
        bool TaxiFollow(float dt, float vTop)
        {
            var c = taxiCar;
            if (c == null || taxiPath == null || taxiPI >= taxiPath.Count) return true;
            Vector3 p = c.transform.position;
            Vector3 tgt = taxiPath[taxiPI];
            Vector3 d = tgt - p; d.y = 0f;
            float dl = d.magnitude;
            bool last = taxiPI == taxiPath.Count - 1;
            if (dl < (last ? 0.6f : 3.0f))
            {
                if (last) { taxiV = 0f; return true; }
                taxiPI++;
                return false;
            }
            // slow for the corner at the next point, and to a stop at the last
            float want = vTop;
            if (last) want = Mathf.Min(vTop, Mathf.Sqrt(2f * 4f * Mathf.Max(0f, dl - 0.5f)));
            else
            {
                Vector3 nd = taxiPath[taxiPI + 1] - tgt; nd.y = 0f;
                float turn = Vector3.Angle(d, nd);
                float vc = Mathf.Lerp(vTop, 5f, Mathf.Clamp01(turn / 90f));
                want = Mathf.Min(want, Mathf.Sqrt(vc * vc + 2f * 5f * Mathf.Max(0f, dl - 4f)));
            }
            Vector3 fwd = c.transform.forward; fwd.y = 0f; fwd.Normalize();
            float gap = c.GapAhead(p, fwd, 0f, true);
            // a parked or wrecked car in the lane would hold it for ever: after 3 s it pulls round
            if (gap < 6f) taxiBlockT += dt; else taxiBlockT = 0f;
            if (gap < 18f && taxiBlockT < 3f) want = Mathf.Min(want, vTop * Mathf.Clamp01((gap - 2f) / 14f));
            // and a walker in the road: wait for him
            if (taxiState == "coming" && player != null)
            {
                Vector3 pw = player.transform.position - p; pw.y = 0f;
                if (Vector3.Dot(pw, fwd) > 0f && Vector3.Dot(pw, fwd) < 7f && Mathf.Abs(Vector3.Dot(pw, Vector3.Cross(Vector3.up, fwd))) < 1.6f)
                    want = 0f;
            }
            taxiV = Mathf.MoveTowards(taxiV, want, (want < taxiV ? 9f : 3.5f) * dt);
            // steer: the heading swings toward the target at a rate that suits the speed
            float hTo = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float h = c.transform.eulerAngles.y;
            float rate = Mathf.Lerp(140f, 70f, Mathf.Clamp01(taxiV / 14f));
            h = Mathf.MoveTowardsAngle(h, hTo, rate * dt);
            c.transform.rotation = Quaternion.Euler(0f, h, 0f);
            float rad = h * Mathf.Deg2Rad;
            Vector3 step = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * taxiV * dt;
            c.transform.position = p + step;
            return false;
        }

        // _taxi_update in main.gd, now along the roads
        void TaxiUpdate(float dt)
        {
            if (taxiCar == null) { if (taxiState != "") taxiState = ""; return; }
            if (taxiState == "coming")
            {
                if (player == null) return;
                bool there = TaxiFollow(dt, 11f);
                float near = Flat(taxiCar.transform.position, player.transform.position);
                if (there || (near < 7f && taxiV < 6f))
                {
                    taxiV = 0f;
                    taxiState = "arrived";
                    Sfx.Horn(taxiCar.transform.position);
                    Toast("التاكسي وصل، اضغط تفاعل وانت جنبه عشان تركب");
                    Narration.Raise("taxi_arrived", NarrationManifest.FreePlayClip("taxi_arrived"));
                }
            }
            else if (taxiState == "leaving")
            {
                taxiLeaveT += dt;
                bool gone = TaxiFollow(dt, 10f);
                if (gone || taxiLeaveT > 14f || (player != null && Flat(taxiCar.transform.position, player.transform.position) > 60f))
                {
                    Object.Destroy(taxiCar.gameObject);
                    taxiCar = null;
                    taxiState = "";
                }
            }
        }


        // for the editor's frames: one step of the taxi as Update runs it, and boarding it
        public string TaxiStepForShot(float dt)
        {
            if (taxiState == "ride" && driveCar != null && driveCar == taxiCar) TaxiRide(dt);
            else TaxiUpdate(dt);
            return taxiState;
        }
        public void TaxiBoardForShot() { if (taxiCar != null) { EnterCar(taxiCar); TaxiRideStart(); } }

        // he is in: the route to his pin, the meter at zero
        void TaxiRideStart()
        {
            if (taxiCar == null) return;
            Vector3 to = PinPos(taxiDest);
            taxiPath = TaxiNav.Route(taxiCar.transform.position, to, taxiCar.transform.position.y);
            // the pyramids stand back from the link road: the driver turns off onto the sand and
            // sets him down at the foot of Khufu, not on the road 40 m below it
            Vector3 sand;
            if (TaxiOffRoad(taxiDestName, out sand))
                taxiPath.Add(new Vector3(sand.x, taxiCar.transform.position.y, sand.z));
            taxiPI = 1;
            taxiV = 0f;
            taxiFareM = 0f;
            taxiStopAsk = false;
            taxiRideStart = taxiCar.transform.position;
            taxiState = "ride";
            int m = Mathf.RoundToInt(TaxiNav.Length(taxiPath));
            Toast("على " + taxiDestName + "، المشوار " + Hud.ArNum(m) + " متر. اضغط تفاعل لو عاوز تنزل قبلها");
            Debug.Log("TAXI ride to " + taxiDestName + " " + m + " m, " + taxiPath.Count + " pts");
        }

        // a landmark that stands off the road: where on the sand the taxi stops for it
        public static bool TaxiOffRoad(string pin, out Vector3 at)
        {
            if (pin == "الأهرامات") { at = new Vector3(-150f, 0f, 222f); return true; }
            at = Vector3.zero;
            return false;
        }

        // the driver drives; the player only rides. The camera follows as it does when he drives.
        void TaxiRide(float dt)
        {
            var c = taxiCar;
            if (c == null) return;
            Vector3 before = c.transform.position;
            bool there = taxiStopAsk ? (taxiV = Mathf.MoveTowards(taxiV, 0f, 10f * dt)) <= 0.01f : TaxiFollow(dt, 14f);
            if (taxiStopAsk && taxiV > 0.01f)
            {
                Vector3 f = c.transform.forward; f.y = 0f;
                c.transform.position += f.normalized * taxiV * dt;
            }
            taxiFareM += Flat(before, c.transform.position);
            carSpeed = taxiV;
            if (rig != null)
                rig.yaw = Mathf.LerpAngle(rig.yaw * Mathf.Rad2Deg, -c.transform.eulerAngles.y, Mathf.Min(1f, dt * 3f)) * Mathf.Deg2Rad;
            Sfx.Engine(c.transform.position, taxiV);
            if (player != null) player.transform.position = c.transform.position;
            if (there) TaxiDropOff(!taxiStopAsk);
        }

        void TaxiDropOff(bool arrived)
        {
            // fare: 10 to get in, 5 a 100 m, as a Cairo meter roughly runs
            int fare = 10 + Mathf.RoundToInt(taxiFareM / 100f * 5f);
            int paid = Mathf.Min(fare, Mathf.FloorToInt(cash));
            cash -= paid;
            Sfx.Cash();
            var c = taxiCar;
            ExitCar();
            // he gets out on the kerb side, away from the traffic
            if (c != null && player != null)
            {
                Vector3 right = c.transform.right; right.y = 0f;
                Vector3 p = c.transform.position + right.normalized * 2.2f;
                player.transform.position = new Vector3(p.x, 0.05f, p.z);
            }
            if (c != null)
            {
                c.enabled = false;   // still the taxi's: no driver-less car left for the street to hit
                c.parked = true;
                // the taxi drives on, out of his way, and goes
                taxiPath = new System.Collections.Generic.List<Vector3>();
                Vector3 f = c.transform.forward; f.y = 0f; f.Normalize();
                taxiPath.Add(c.transform.position);
                if (TaxiNav.DistToRoad(c.transform.position) > 6f)
                {
                    // set down on the sand: back to the road first, then away along it, not on
                    // into the pyramid ahead
                    int e; float tt; Vector2 ra;
                    TaxiNav.Project(c.transform.position, out e, out tt, out ra);
                    Vector2 along = (TaxiNav.N[TaxiNav.E[e, 1]] - TaxiNav.N[TaxiNav.E[e, 0]]).normalized;
                    float y = c.transform.position.y;
                    Vector3 rp = new Vector3(ra.x, y, ra.y);
                    taxiPath.Add(rp);
                    taxiPath.Add(rp + new Vector3(along.x, 0f, along.y) * 60f);
                }
                else taxiPath.Add(c.transform.position + f * 60f);
                taxiPI = 1;
                taxiLeaveT = 0f;
                taxiState = "leaving";
            }
            string paidTxt = paid < fare ? (" ودفعت " + Hud.ArNum(paid) + " بس، الباقي سماح") : "";
            Toast((arrived ? "وصلت " + taxiDestName : "نزلت قبل " + taxiDestName) + "، الأجرة " + Hud.ArNum(fare) + " ج" + paidTxt);
            Debug.Log("TAXI drop " + (arrived ? "at" : "before") + " " + taxiDestName + " fare " + fare + " paid " + paid);
            SaveGame();
        }

        // take_photo in main.gd: hide the HUD and the player, grab the frame, keep it 768x432
        public void TakePhoto() { StartCoroutine(TakePhotoCo()); }

        System.Collections.IEnumerator TakePhotoCo()
        {
            if (hud == null) yield break;
            var cam = gameCam != null ? gameCam : Camera.main;
            if (cam == null) yield break;
            bool wasVis = playerModel != null && playerModel.gameObject.activeSelf;
            hud.HudVisible(false);
            if (playerModel != null) playerModel.gameObject.SetActive(false);
            yield return new WaitForEndOfFrame();
            var rt = new RenderTexture(768, 432, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(768, 432, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 768, 432), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            hud.HudVisible(true);
            if (playerModel != null) playerModel.gameObject.SetActive(wasVis);
            photoN++;
            hud.photoN = photoN;
            hud.photoTex = tex;
            phonePage = "photo";
            Toast("الصورة اتخزنت في الألبوم");
            Debug.Log("PHOTO taken n=" + photoN);
        }

        // update_prompt in main.gd, in his order: the workshop, the mission giver, the two booths,
        // then the nearest car. In a car only the workshop (repair) and getting out.
        void UpdatePrompt()
        {
            promptKind = "";
            promptCar = null;
            if (hud == null || player == null) return;
            if (player.dead || player.arrested || player.mode == "seated") { hud.st.prompt = ""; return; }
            if (player.mode == "car")
            {
                if (driveCar != null && Flat(driveCar.transform.position, MechPos) < 5.5f)
                {
                    hud.st.prompt = "صلّح العربية (40 ج)";
                    promptKind = "mech_fix";
                    return;
                }
                hud.st.prompt = "انزل";
                return;
            }
            Vector3 pp = player.transform.position;
            if (Flat(pp, MechPos) < 6f)
            {
                string uk = UpgradeNext();
                promptKind = uk;
                hud.st.prompt = uk == "" ? "الورشة — كل حاجة مظبوطة"
                    : uk == "up_engine" ? "ترقية موتور — ٣٠٠ ج"
                    : uk == "up_tyres" ? "ترقية كاوتش — ٢٠٠ ج"
                    : "رش العربية — ١٥٠ ج";
                return;
            }
            string mp = missions != null ? missions.PromptFor(pp) : "";
            if (mp != "") { hud.st.prompt = mp; promptKind = "mission"; return; }
            if (Flat(GunShopPos, pp) < 2.2f) { hud.st.prompt = "محل السلاح"; promptKind = "shop"; return; }
            int wp = NearPickup(pp);
            if (wp >= 0) { hud.st.prompt = "خد " + WeaponName(pickups[wp].kind); promptKind = "weapon"; promptSeat = wp; return; }
            if (jobStage == 0 && Flat(JobGiver, pp) < 3.2f) { hud.st.prompt = "خد أوردر التوصيل"; promptKind = "job"; return; }
            int seat = NearSeat(pp);
            if (seat >= 0) { hud.st.prompt = "اقعد"; promptKind = "sit"; promptSeat = seat; return; }
            if (Flat(pp, PharmPos) < 2.4f) { hud.st.prompt = "صيدلية: علاج 60 ج"; promptKind = "pharm"; return; }
            if (Flat(pp, FoodPos) < 2.4f) { hud.st.prompt = "كشك: أكل 15 ج"; promptKind = "food"; return; }
            promptCar = NearestCar();
            if (promptCar != null) { hud.st.prompt = "اركب"; promptKind = "car"; }
            else hud.st.prompt = "";
        }

        // upgrade_next: the engine, then the tyres, then the paint
        string UpgradeNext()
        {
            if (upEngine <= 0f) return "up_engine";
            if (upTyres <= 0f) return "up_tyres";
            if (upPaint <= 0f) return "up_paint";
            return "";
        }

        // the venue half of his do_action, prices and toasts as he wrote them
        void VenueAction(string kind)
        {
            switch (kind)
            {
                case "mech_fix":
                    if (driveCar == null) return;
                    if (cash < 40f) { Toast("الميكانيكي عايز 40 ج"); return; }
                    cash -= 40f; Sfx.Cash();
                    driveCar.hp = 100f;
                    Toast("الميكانيكي صلّح العربية");
                    SaveGame();
                    return;
                case "up_engine":
                    if (cash < 300f) { Toast("الموتور بـ ٣٠٠ ج ومعاكش"); return; }
                    cash -= 300f; upEngine = 1f; Sfx.Cash();
                    Toast("الموتور اتظبط — سحب وسرعة أعلى");
                    SaveGame();
                    return;
                case "up_tyres":
                    if (cash < 200f) { Toast("الكاوتش بـ ٢٠٠ ج"); return; }
                    cash -= 200f; upTyres = 1f; Sfx.Cash();
                    Toast("كاوتش جديد — تحكم أحسن");
                    SaveGame();
                    return;
                case "up_paint":
                    if (cash < 150f) { Toast("الرش بـ ١٥٠ ج"); return; }
                    cash -= 150f; upPaint = 1f; Sfx.Cash();
                    var pc = NearestCar();
                    if (pc != null) MissionSystem.PaintBody(pc.gameObject, UpCol);
                    Toast("رشيت العربية");
                    SaveGame();
                    return;
                case "pharm":
                    if (player.health >= 99f) Toast("صحتك كاملة");
                    else if (cash < 60f) Toast("العلاج بـ 60 ج ومعاكش");
                    else
                    {
                        cash -= 60f; Sfx.Cash();
                        player.health = Mathf.Min(100f, player.health + 60f);
                        Toast("اشتريت علاج، الصحة +60");
                        SaveGame();
                    }
                    return;
                case "food":
                    if (player.health >= 99f) Toast("صحتك كاملة");
                    else if (cash < 15f) Toast("الساندوتش بـ 15 ج");
                    else
                    {
                        cash -= 15f; Sfx.Cash();
                        player.health = Mathf.Min(100f, player.health + 25f);
                        Toast("فول وطعمية، الصحة +25");
                        SaveGame();
                    }
                    return;
            }
        }

        public Car NearestCar()
        {
            Car best = null;
            float bd = 4.5f;
            if (Car.All.Count == 0)
            {
                // the registry is filled by OnEnable; if a car was added without it, rebuild
                foreach (var c0 in Object.FindObjectsOfType<Car>())
                    if (!Car.All.Contains(c0)) Car.All.Add(c0);
            }
            Vector3 pp = player != null ? player.transform.position : Vector3.zero;
            // the mission's own vehicle wins when he is beside it: a street car pulled up next to
            // the parked bus used to take the prompt, and the mission never saw him board
            if (missions != null && missions.state == "active")
            {
                var mc = missions.MissionCar();
                if (mc != null && mc != driveCar && !mc.blown && Vector3.Distance(mc.transform.position, pp) < 6f) return mc;
            }
            foreach (var c in Car.All)
            {
                if (c == null || c == driveCar || c.blown || c.GetComponent<Cop>() != null) continue;
                if (c == taxiCar && taxiState != "arrived") continue;
                float d = Vector3.Distance(c.transform.position, pp);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        public void EnterCar(Car c)
        {
            if (c == null || player == null) return;
            driveCar = c;
            Car.Driven = c;
            var rf = c.GetComponent<RoadFollower>();
            if (rf != null) Object.Destroy(rf);
            c.external = false;
            c.parked = true;
            c.enabled = false;
            carSpeed = 0f;
            player.mode = "car";
            if (c == taxiCar) { taxiRide = true; taxiRideT = 0f; taxiLine2 = false; Sfx.TaxiLine(); }
            // his enter_car: once the paint job is bought, every car he takes gets it
            else if (upPaint > 0f) MissionSystem.PaintBody(c.gameObject, UpCol);
            if (playerModel != null) playerModel.gameObject.SetActive(false);
            if (c != taxiCar) ShowDrivers(c, false);
            // the rig's yaw is the negative of a Unity heading: rig yaw -h puts the camera straight
            // behind a car facing h. Copying h itself put it on the mirrored side the moment the car
            // was not pointing down +z. Godot's 8 m car distance and 0.3 pitch (main.gd 3218-3222).
            steerS = 0f;
            if (rig != null)
            {
                rig.target = c.transform;
                rig.yaw = -c.transform.eulerAngles.y * Mathf.Deg2Rad;
                rig.dist = 8f;
                rig.pitch = 0.3f;
            }
            Toast("ركبت العربية، اسحب لفوق للبنزين ولتحت للفرامل");
        }

        public void ExitCar()
        {
            if (driveCar == null || player == null) return;
            float ry = driveCar.transform.eulerAngles.y * Mathf.Deg2Rad;
            Vector3 side = new Vector3(Mathf.Cos(ry), 0f, -Mathf.Sin(ry)) * 2f;
            Vector3 p = driveCar.transform.position + side;
            // the street is narrow, the side zones (alley, yard) are not
            float pgz = -p.z;
            if (pgz > -70f)
            {
                pgz = Mathf.Clamp(pgz, -70f, halfLen - 1f);
                player.transform.position = new Vector3(Mathf.Clamp(p.x, -8.5f, 8.5f), 0.05f, -pgz);
            }
            else
            {
                pgz = Mathf.Clamp(pgz, -286f, -70f);
                player.transform.position = new Vector3(Mathf.Clamp(p.x, -226f, 226f), 0.05f, -pgz);
            }
            // the capsule keeps its own position: without this he stood where he got in
            Physics.SyncTransforms();
            if (playerModel != null) playerModel.gameObject.SetActive(true);
            // the car is his now: its driver does not come back when he gets out
            driveCar.enabled = true;
            Sfx.EngineOff();
            taxiRide = false;
            driveCar = null;
            Car.Driven = null;
            carSpeed = 0f;
            player.mode = "foot";
            if (rig != null) { rig.target = player.transform; rig.dist = 5.2f; }
        }

        // _drive in main.gd: throttle and brake from the stick, steering that scales
        // with speed, and the kerb clamps. Trees and walls come with the street colliders.
        void Drive(float dt)
        {
            var c = driveCar;
            if (c == null) return;
            Vector2 sv = pad != null ? pad.move : Vector2.zero;
            // his vmax: a battered car loses top speed, down to 45 % at no health (main.gd 3287).
            // The port had the health term fixed at 1, so crashes cost nothing.
            float vmax = CarVmax(c);
            float thr = -sv.y;
            if (player.dead || player.arrested) thr = 0f;
            // 1.4: softer driving. The pull eases off as the car nears its top speed, so it no
            // longer jumps forward and stays easy to hold; the brake bites less hard.
            if (thr > 0.2f)
            {
                if (carSpeed < -0.5f) carSpeed += 22f * dt;
                else
                {
                    float near = Mathf.Clamp01(carSpeed / Mathf.Max(1f, vmax));
                    float pull = (upEngine > 0f ? 15f : 10.5f) * (1f - 0.55f * near * near);
                    carSpeed = Mathf.Min(vmax, carSpeed + pull * dt * thr);
                }
            }
            else if (thr < -0.2f)
            {
                if (carSpeed > 0.5f) carSpeed -= 20f * dt;
                else carSpeed = Mathf.Max(-6f, carSpeed - 6f * dt);
            }
            else carSpeed = Mathf.Lerp(carSpeed, 0f, Mathf.Min(1f, 0.6f * dt));

            // 1.4: the stick has a small dead middle and a curve, so a little push turns a little
            // and only a full push turns hard. Before, a few millimetres of thumb meant a sharp turn.
            float sx = (player.dead || player.arrested) ? 0f : sv.x;
            float sa = Mathf.Clamp01((Mathf.Abs(sx) - 0.08f) / 0.92f);
            float steerIn = Mathf.Sign(sx) * sa * (0.4f + 0.6f * sa);
            // eased: in over ~0.45 s, back to centre a little faster, so the stick feels like a wheel
            steerS = Mathf.MoveTowards(steerS, steerIn, dt * (Mathf.Abs(steerIn) > Mathf.Abs(steerS) ? 2.4f : 4.2f));
            // and gentler at speed: full rate up to 7 m/s, half of it at the 22 m/s top
            float hiSpeed = Mathf.Lerp(1f, 0.5f, Mathf.Clamp01((Mathf.Abs(carSpeed) - 7f) / 15f));
            float yaw = c.transform.eulerAngles.y;
            // Godot's "rotation.y -= steer" turns right in Godot's frame. The port mirrors z, which
            // flips the sense of every turn about Y: copied as it was, the stick steered the car the
            // wrong way. In Unity a right turn is a growing heading.
            yaw += steerS * Mathf.Clamp(carSpeed / 6f, -1f, 1f) * (upTyres > 0f ? 1.8f : 1.45f) * hiSpeed * dt * Mathf.Rad2Deg;
            // 1.4: in the long street, with the stick let go, the car settles straight along the
            // road when it is already nearly straight, so small wobbles fix themselves.
            if (Mathf.Abs(steerIn) < 0.05f && Mathf.Abs(carSpeed) > 3f && -c.transform.position.z > -70f)
            {
                float axis = Mathf.Cos(yaw * Mathf.Deg2Rad) > 0f ? 0f : 180f;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, axis)) < 12f)
                    yaw = Mathf.LerpAngle(yaw, axis, Mathf.Min(1f, dt * 1.4f));
            }
            float rad = yaw * Mathf.Deg2Rad;
            Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 old = c.transform.position;
            Vector3 np = old + fwd * carSpeed * dt;
            float gz = -np.z;
            if (gz > -70f)
            {
                if (Mathf.Abs(np.x) > 8.2f)
                {
                    np.x = Mathf.Clamp(np.x, -8.2f, 8.2f);
                    // 1.4: scraping the kerb slows the car a little instead of nearly stopping it.
                    // The old 20 % cut came every frame, so a touch of the kerb killed all speed.
                    carSpeed *= Mathf.Max(0f, 1f - 1.6f * dt);
                    // his kerb nudge: scraping the kerb straightens the car along the street
                    yaw = Mathf.LerpAngle(yaw, Mathf.Cos(rad) > 0f ? 0f : 180f, Mathf.Min(1f, dt * 6f));
                }
                // Only the far end is a wall (main.gd 3309-3311). The port clamped both ends to 69 m,
                // so the near end stopped the car a metre before the street opens onto the outer
                // roads and nobody could ever drive out of the street.
                if (gz > halfLen - 3f) { gz = halfLen - 3f; carSpeed = -carSpeed * 0.3f; }
            }
            else
            {
                np.x = Mathf.Clamp(np.x, -226f, 226f);
                gz = Mathf.Clamp(gz, -286f, -70f);
                // his car_walls: the outer blocks are solid. The port had none, so the car drove
                // through the buildings out there. The building boxes are the dump's colliders.
                if (HitsWall(new Vector3(np.x, old.y, -gz), c))
                {
                    np = old; gz = -old.z;
                    float imp = Mathf.Abs(carSpeed);
                    if (imp > 4f && rig != null) rig.Shake(Mathf.Clamp(imp * 0.03f, 0.08f, 0.35f), 0.25f);
                    // a wall hit costs the car what a car hit does (main.gd 3368)
                    if (imp > 4f) { c.hp = Mathf.Max(0f, c.hp - imp * 1.2f); Toast("خبطت!"); Haptics.Pulse(Mathf.Clamp((int)(imp * 6f), 40, 120)); }
                    carSpeed = -carSpeed * 0.3f;
                }
            }
            c.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            c.transform.position = new Vector3(np.x, c.transform.position.y, -gz);
            // the camera swings round behind the car, as main.gd 3221 does with lerp_angle
            if (rig != null)
                rig.yaw = Mathf.LerpAngle(rig.yaw * Mathf.Rad2Deg, -yaw, Mathf.Min(1f, dt * 3f)) * Mathf.Deg2Rad;

            // collisions with the other cars: damage, a shove back and a bounce
            Vector3 cp = c.transform.position;
            foreach (var o in Car.All)
            {
                if (o == null || o == c || !o.enabled) continue;
                Vector2 d = new Vector2(cp.x - o.transform.position.x, cp.z - o.transform.position.z);
                float dist = d.magnitude;
                if (dist >= 2.3f) continue;
                float imp = Mathf.Abs(carSpeed);
                if (imp > 2f)
                {
                    c.hp = Mathf.Max(0f, c.hp - imp * 1.2f);
                    // the other car takes it too: a police car rammed hard enough smokes, then burns
                    o.hp = Mathf.Max(0f, o.hp - imp * (o.GetComponent<Cop>() != null ? 1.5f : 1.0f));
                    Toast("خبطت!");
                    if (rig != null) rig.Shake(Mathf.Clamp(imp * 0.035f, 0.10f, 0.42f), 0.28f);
                    if (imp > 9f) Hitstop(55);
                    Haptics.Pulse(Mathf.Clamp((int)(imp * 6f), 40, 120));
                    Fx.HitSpark((c.transform.position + o.transform.position) * 0.5f + new Vector3(0f, 0.8f, 0f), imp > 8f);
                }
                Vector2 push = dist > 0.01f ? d / dist : new Vector2(1f, 0f);
                c.transform.position = new Vector3(cp.x + push.x * 0.5f, cp.y, cp.z + push.y * 0.5f);
                carSpeed *= -0.3f;
                cp = c.transform.position;
            }

            CarTrees(c);

            // and running people over
            if (Mathf.Abs(carSpeed) > 5f)
            {
                foreach (var n in npcs)
                {
                    if (n == null || n.st == "down") continue;
                    Vector2 dn = new Vector2(n.transform.position.x - cp.x, n.transform.position.z - cp.z);
                    if (dn.magnitude < 1.7f) Ko(n);
                }
            }

            Sfx.Engine(cp, carSpeed);

            // the player rides with the car, so cops, missions and the camera all follow
            if (player != null) player.transform.position = cp;
        }

        static readonly Collider[] wallHits = new Collider[8];

        // A building box from the world dump in the car's way. Only the dump's own colliders count
        // (WorldBuilder names them "col"); the car's body, the player, people and the ground do not.
        // The sphere sits 1.5 m up with a 1 m radius, clear of kerbs and pavement slabs.
        // the top speed of a car he drives, as Drive uses it: a battered car is slower
        public float CarVmax(Car c)
        {
            if (c == null) return 22f;
            return 22f * (0.45f + 0.55f * Mathf.Clamp01(c.hp / 100f)) * (upEngine > 0f ? 1.28f : 1f);
        }

        public bool HitsWall(Vector3 at, Car self) { return WallAt(at, self) != null; }

        // the wall a car at this point would hit, by its path in the scene, or null
        public string WallAt(Vector3 at, Car self)
        {
            int n = Physics.OverlapSphereNonAlloc(at + new Vector3(0f, 1.5f, 0f), 1f, wallHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = wallHits[i];
                if (h == null || !(h is BoxCollider || h is MeshCollider) || !h.name.StartsWith("col")) continue;
                if (self != null && h.transform.IsChildOf(self.transform)) continue;
                string path = h.name;
                for (var t = h.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                return path;
            }
            return null;
        }

        // The chase from main.gd: one car at a time, off screen, then chase, block or leave.
        void Pursuit(float dt)
        {
            Vector3 pp = player.transform.position;
            float pgz = -pp.z;
            // 1.2: the police got smarter. They read where he is going (his speed over the last
            // moments), come at him in pairs from both sides, keep apart instead of piling into one
            // spot, and from two stars they close the road ahead with two cars across it.
            if (dt > 0.0001f)
            {
                Vector3 v = (pp - pursuitLastPos) / dt; v.y = 0f;
                if (v.magnitude > 40f) v = Vector3.zero;   // a teleport (mission start, respawn)
                pursuitVel = Vector3.Lerp(pursuitVel, v, Mathf.Min(1f, dt * 3f));
            }
            pursuitLastPos = pp;
            int want = Mathf.Min(stars + (stars >= 3 ? 1 : 0), 5) + (stars > 0 ? dCopExtra : 0);
            if (stars > 0 && !pursuitWas)
            {
                pursuitWas = true;
                Toast("الشرطة جاية!");
            }
            int chasers = 0;
            int blockers = 0;
            foreach (var c1 in cops) if (c1 != null) { if (c1.role == "block") blockers++; else if (c1.role != "leave") chasers++; }
            if (chasers < want && Time.time * 1000f > copSpawnMs)
            {
                copSpawnMs = Time.time * 1000f + 2400f * dCopGap;   // 1.4: was 1.5 s between cars
                SpawnCop(cops.Count);
            }
            if (stars >= 2 && blockers == 0 && Time.time > roadblockNext && pursuitVel.magnitude > 4f)
            {
                roadblockNext = Time.time + 30f;   // 1.4: was 22 s
                SpawnRoadblock();
            }
            if (stars == 0 && cops.Count > 0 && pursuitWas)
            {
                pursuitWas = false;
                foreach (var c0 in cops) { c0.role = "leave"; c0.leave_t = 0f; }
                OfficersLeave();
                Toast("هربت منهم!");
            }
            for (int i = cops.Count - 1; i >= 0; i--)
            {
                var c = cops[i];
                if (c == null) { cops.RemoveAt(i); continue; }
                Vector3 d = pp - c.transform.position; d.y = 0f;
                float dl = d.magnitude;
                // 1.4: a little slower, so a good driver can get away (was 7 + 1.8 per star)
                float spd = (6.3f + stars * 1.45f) * dCopSpd;
                var cc = c.GetComponent<Car>();
                if (cc != null) spd *= 0.5f + 0.5f * Mathf.Clamp01(cc.hp / 100f);

                if (c.role == "leave")
                {
                    Vector3 away = c.transform.position - pp; away.y = 0f;
                    if (away.magnitude < 1f) away = Vector3.forward;
                    away = away.normalized;
                    c.transform.position += away * 13f * dt;
                    c.transform.position = ClampRoad(c.transform.position, 5.4f);
                    c.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(c.transform.eulerAngles.y, Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, Mathf.Min(1f, dt * 3f)), 0f);
                    c.leave_t += dt;
                    if (c.leave_t > 9f || dl > 95f) { Object.Destroy(c.gameObject); cops.RemoveAt(i); }
                    continue;
                }

                if (c.role == "block")
                {
                    Vector3 db = c.bt - c.transform.position; db.y = 0f;
                    if (db.magnitude > 2.4f)
                    {
                        c.transform.position += db.normalized * Mathf.Min(spd * 1.15f, db.magnitude * 2.2f) * dt;
                        c.transform.position = ClampRoad(c.transform.position, 5.4f);
                        c.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(c.transform.eulerAngles.y, Mathf.Atan2(db.x, db.z) * Mathf.Rad2Deg, Mathf.Min(1f, dt * 4f)), 0f);
                    }
                    else
                        c.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(c.transform.eulerAngles.y, c.bt.x < 0f ? 90f : -90f, Mathf.Min(1f, dt * 3f)), 0f);
                    c.bt_t += dt;
                    if (c.bt_t > 10f) c.role = "chase";
                }
                else if (c.menOut && player.mode == "foot")
                {
                    // parked where the men got out
                }
                else
                {
                    // aim where he will be, not where he is, and from his side: the cars of a pair
                    // take the left and the right, so a turn away from one runs into the other
                    float lead = Mathf.Clamp(dl / Mathf.Max(spd, 1f), 0f, 1.6f);
                    Vector3 aim = pp + pursuitVel * lead;
                    if (dl < 26f) aim.x += (i % 2 == 0 ? -1.9f : 1.9f);
                    Vector3 da = aim - c.transform.position; da.y = 0f;
                    // keep a car's length from the other police cars
                    Vector3 sep = Vector3.zero;
                    foreach (var o in cops)
                    {
                        if (o == null || o == c) continue;
                        Vector3 od = c.transform.position - o.transform.position; od.y = 0f;
                        float om = od.magnitude;
                        if (om < 5.5f && om > 0.01f) sep += od / om * (5.5f - om);
                    }
                    if (dl > 4f || sep.sqrMagnitude > 0.01f)
                    {
                        float boost = dl < 24f ? 1.15f : 1f;   // 1.4: was 1.35
                        Vector3 step = (dl > 4f ? da.normalized * spd * boost : Vector3.zero) + sep * 2.2f;
                        c.transform.position += step * dt;
                        c.transform.position = ClampRoad(c.transform.position, 5.4f);
                    }
                    Vector3 look = da.sqrMagnitude > 0.25f ? da : d;
                    c.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(c.transform.eulerAngles.y, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, Mathf.Min(1f, dt * 5f)), 0f);
                }

                if (stars > 0 && dl < 25f) Sfx.CopBark(c.transform.position);
                Sfx.SirenFrom(c.transform.position);

                // On foot, the car pulls up and two men get out to take him (OfficersOut). The old
                // rule arrested him the moment a car came within 5 m, before anyone had touched him.
                if (stars > 0 && player.mode == "foot" && dl < 18f && !c.menOut) OfficersOut(c);

                // the shooting from the car is for the big wanted levels only
                if (stars >= 3 && dl < 22f)
                {
                    c.sh += dt;
                    if (c.sh > 1.1f)   // 1.4: was 0.8 s, 4 hp in the car
                    {
                        c.sh = 0f;
                        if (Random.value < 0.6f) HurtPlayer(player.mode == "car" ? 3f : 7f);
                    }
                }
            }
        }

        static Vector3 ClampRoad(Vector3 p, float xl)
        {
            float gz = Mathf.Clamp(-p.z, -halfLen + 2f, halfLen - 2f);
            return new Vector3(Mathf.Clamp(p.x, -xl, xl), p.y, -gz);
        }

        void SpawnCop(int i)
        {
            if (copTemplate == null) return;
            var go = Object.Instantiate(copTemplate);
            go.name = "cop_" + i;
            go.SetActive(true);
            Vector3 pp = player.transform.position;
            float pgz = -pp.z;
            float zz = pgz + (pgz > 0f ? -dCopDist : dCopDist);
            zz = Mathf.Clamp(zz, -halfLen + 5f, halfLen - 5f);
            float gx = Mathf.Clamp(Random.Range(-4.2f, 4.2f), -5.2f, 5.2f);
            go.transform.position = new Vector3(gx, 0f, -zz);
            var cop = go.AddComponent<Cop>();
            cop.role = "chase";
            // a body like any car: it can be rammed, smoke and burn, and walkers cannot pass through
            var copCar = go.AddComponent<Car>();
            copCar.parked = true;
            copCar.hp = 100f;
            cops.Add(cop);
            Debug.Log("PURSUIT spawn i=" + i + " role=" + cop.role + " pos=" + go.transform.position.ToString("F1") + " stars=" + stars);
        }

        // Editor check for the frames: drives the given car forward at 11 m/s for the given time with
        // two stars and runs the pursuit step by step (Time.time stands still in the editor, so the
        // spawn timer is opened each step). Returns a line with what the police did.
        public string PursuitTestForShot(Car drive, float secs)
        {
            stars = 2;
            roadblockNext = -1f;   // Time.time is 0 in the editor, so the timers start below it
            pursuitWas = true;
            Vector3 fwd = drive.transform.forward; fwd.y = 0f; fwd.Normalize();
            pursuitLastPos = player.transform.position;
            int steps = Mathf.RoundToInt(secs / 0.05f);
            for (int k = 0; k < steps; k++)
            {
                drive.transform.position += fwd * 11f * 0.05f;
                player.transform.position = drive.transform.position;
                copSpawnMs = -1f;
                Pursuit(0.05f);
            }
            int chase = 0;
            int block = 0;
            float minGap = 999f;
            float bxMin = 99f;
            float bxMax = -99f;
            for (int a = 0; a < cops.Count; a++)
            {
                if (cops[a] == null) continue;
                if (cops[a].role == "block") { block++; bxMin = Mathf.Min(bxMin, cops[a].transform.position.x); bxMax = Mathf.Max(bxMax, cops[a].transform.position.x); }
                else chase++;
                for (int b = a + 1; b < cops.Count; b++)
                    if (cops[b] != null) minGap = Mathf.Min(minGap, Vector3.Distance(cops[a].transform.position, cops[b].transform.position));
            }
            return "chase=" + chase + " block=" + block + " blockX=" + bxMin.ToString("F1") + ".." + bxMax.ToString("F1") + " minGap=" + minGap.ToString("F1") + " vel=" + pursuitVel.magnitude.ToString("F1");
        }

        public void PursuitClearForShot()
        {
            foreach (var c0 in cops) if (c0 != null) Object.DestroyImmediate(c0.gameObject);
            cops.Clear();
            stars = 0;
            pursuitWas = false;
        }

        // 1.2: two cars close the road 45 m ahead of where he is driving, side by side across it,
        // each from its own kerb. They hold it for 10 s and then join the chase.
        float roadblockNext;
        Vector3 pursuitLastPos;
        Vector3 pursuitVel;
        public void SpawnRoadblock()
        {
            if (copTemplate == null) return;
            Vector3 dir = pursuitVel; dir.y = 0f; dir.x = 0f;
            if (dir.magnitude < 0.5f) { dir = player.transform.forward; dir.y = 0f; dir.x = 0f; }
            float sz = dir.z >= 0f ? 1f : -1f;
            Vector3 pp = player.transform.position;
            float bz = Mathf.Clamp(pp.z + sz * 45f, -halfLen + 6f, halfLen - 6f);
            if (Mathf.Abs(bz - pp.z) < 20f) return;   // too near the end of the street to close it
            for (int k = 0; k < 2; k++)
            {
                var go = Object.Instantiate(copTemplate);
                go.name = "cop_block_" + k;
                go.SetActive(true);
                float side = k == 0 ? -1f : 1f;
                var cop = go.AddComponent<Cop>();
                cop.role = "block";
                cop.bt = new Vector3(side * 2.45f, 0f, bz);
                go.transform.position = new Vector3(side * 5.2f, 0f, bz + sz * 10f);
                go.transform.rotation = Quaternion.Euler(0f, sz > 0f ? 180f : 0f, 0f);
                var copCar = go.AddComponent<Car>();
                copCar.parked = true;
                copCar.hp = 100f;
                cops.Add(cop);
            }
            Toast("البوليس قافل الطريق قدامك!");
            Debug.Log("PURSUIT roadblock at z=" + bz.ToString("F1") + " stars=" + stars);
        }

        // do_hit in main.gd: one cone in front of the player, 2.1 m long, 0.2 dot.
        public void PlayerHit(Vector3 pos, Vector3 fwd, float dmg, bool kick)
        {
            Sfx.Hit(pos, kick);
            // a weapon in the hand hits harder and a little further (kicks stay kicks)
            if (!kick) { dmg *= WeaponDamage(); }
            float reach = kick ? 2.1f : 2.1f + WeaponReach();
            bool landed = false;
            Npc victim = null;
            foreach (var n in npcs.ToArray())
            {
                if (n == null || n.st == "down") continue;
                Vector3 d = n.transform.position - pos; d.y = 0f;
                float len = d.magnitude;
                if (len > reach || len < 0.001f) continue;
                if (Vector3.Dot(d.normalized, fwd) <= 0.2f) continue;
                landed = true;
                victim = n;
                Fx.HitSpark(n.transform.position + new Vector3(0f, 1.25f, 0f) - d.normalized * 0.25f, kick || dmg > 1.5f);
                Haptics.Pulse(kick || dmg > 1.5f ? 40 : 25);
                n.hp -= dmg;
                n.transform.position += d.normalized * (dmg > 1.5f ? 0.7f : 0.35f);
                Sfx.NpcBark(n);
                if (rig != null) rig.Shake(kick || dmg > 1.5f ? 0.16f : 0.09f, kick ? 0.16f : 0.11f);
                Hitstop(kick || dmg > 1.5f ? 70 : 42);
                fightT = 16f;
                if (n.officer)
                {
                    heat = Mathf.Max(heat, stars) + 0.5f * dHeat; heatDecay = 0f; stars = Mathf.Min(5, Mathf.CeilToInt(heat));
                    // keep hitting the police and they stop using sticks
                    officerHits++;
                    if (officerHits >= 3 || stars >= 3 || n.hp <= 0f) OfficersDraw();
                }
                if (n.hp <= 0f) Ko(n);
                else n.OnHit();
            }
            if (landed)
            {
                if (victim != null && !victim.officer) GangUp(victim);
                ScareAround(pos, 11f, null);
            }
            else PunchCar(pos, fwd, dmg, kick);
        }

        // people near a fight or a shot back away from it
        public void ScareAround(Vector3 pos, float radius, Npc except)
        {
            foreach (var w in npcs)
            {
                if (w == null || w == except || w.st == "down" || w.st == "fight" || w.officer || w.persistent) continue;
                Vector3 d = w.transform.position - pos; d.y = 0f;
                if (d.magnitude < radius) w.Scare(Random.Range(6f, 10f));
            }
        }

        // ko in main.gd: the knock out raises heat, sets the stars and pays a little.
        public void Ko(Npc n)
        {
            n.KnockDown();
            ScareAround(n.transform.position, 12f, n);
            heat += 0.6f * dHeat;
            heatDecay = 0f;
            stars = Mathf.Min(5, Mathf.CeilToInt(heat));
            Narration.Raise("heat_rose", "heat_rose");
            int g = Random.Range(15, 46);
            cash += g; Sfx.Cash();
            Toast("وقّعته! لقيت " + g + " ج");
        }

        public void HurtPlayer(float a)
        {
            if (player == null || player.dead || player.arrested) return;
            player.health -= a;
            if (hud != null) hud.st.hurt_t = 0.5f;
            Haptics.Pulse(a >= 15f ? 90 : 45);
            if (player.health > 0f) return;
            player.health = 0f;
            if (stars > 0) BeginArrest();
            else { player.dead = true; StartOver("wasted"); }
        }

        public void BeginArrest()
        {
            if (player == null || player.arrested) return;
            player.arrested = true;
            Narration.Raise("arrest", "arrest");
            StartOver("busted");
        }

        void Respawn()
        {
            if (player == null) return;
            player.dead = false;
            player.arrested = false;
            player.health = 100f;
            cash = Mathf.Floor(cash / 2f);
            heat = 0f;
            stars = 0;
            // the chase is over with the arrest (or the hospital): no "you got away" afterwards
            pursuitWas = false;
            foreach (var c0 in cops) if (c0 != null) Object.Destroy(c0.gameObject);
            cops.Clear();
            OfficersLeave();
            DropWeapon();
            if (player.mode == "car" && driveCar != null) { carSpeed = 0f; ExitCar(); }
        }

        // A message drops in at the top of the screen as a card: the message, and under it a
        // small label saying what it is about. It stays three seconds and goes back up.
        public void Toast(string m, string label = null)
        {
            if (hud == null) return;
            hud.st.msg = m;
            hud.st.msg_label = label ?? ToastLabel(m);
            hud.st.msg_t = 3.0f;
        }

        static string ToastLabel(string m)
        {
            if (m.Contains("هرب") || m.Contains("مباحث") || m.Contains("بوليس") || m.Contains("الشرطة") || m.Contains("اتقبض") || m.Contains("القسم")) return "الشرطة";
            if (m.Contains("المسدس") || m.Contains("الشومة") || m.Contains("المضرب") || m.Contains("الماسورة") || m.Contains("طلق") || m.Contains("السلاح")) return "سلاح";
            if (m.Contains("أوردر") || m.Contains("التوصيل") || m.Contains("الشغلانة")) return "توصيل";
            if (m.Contains("الصحة") || m.Contains("صحتك") || m.Contains("الصيدلية")) return "الصحة";
            if (m.Contains("العربية") || m.Contains("خبطت") || m.Contains("الشجرة") || m.Contains("فرقعت") || m.Contains("الانفجار")) return "عربية";
            if (m.Contains(" ج") || m.Contains("فلوس")) return "فلوس";
            return "إشعار";
        }
    }
}
