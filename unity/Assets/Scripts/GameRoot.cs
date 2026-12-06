using UnityEngine;

namespace Elosta
{
    // Owns the frame to frame state that main.gd kept on the scene root, and routes
    // HUD button taps to the player. Gameplay systems attach here as they are ported.
    public class GameRoot : MonoBehaviour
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
        Car promptCar;
        public Transform playerModel;
        public MissionSystem missions;
        public float upEngine, upTyres;
        public float fightT;
        float deadT, arrestT;

        // the phone, from main.gd
        public bool phoneOpen;
        public string phonePage = "";
        public int photoN;
        public string taxiState = "";
        public Car taxiCar;
        public GameObject sedanTemplate;
        public Camera gameCam;

        // pursuit, straight from main.gd
        public GameObject copTemplate;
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
            // A 5 cm near plane spends most of the depth buffer on the first metre, and the outer roads
            // lie only 3 to 9 cm over the ground plane, 50 to 200 m away. 15 cm gives three times the
            // depth resolution out there; the follow camera stays 5 m from anything it looks at.
            if (gameCam != null && gameCam.nearClipPlane < 0.15f) gameCam.nearClipPlane = 0.15f;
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

        bool taxiRide, taxiLine2;
        float taxiRideT;

        void Update()
        {
            float dt = Time.deltaTime;
            // _taxi_ride_talk in main.gd: a second line 25 s into a taxi ride
            if (taxiRide && !taxiLine2 && player != null && player.mode == "car" && driveCar == taxiCar)
            {
                taxiRideT += dt;
                if (taxiRideT >= 25f) { taxiLine2 = true; Sfx.TaxiLine(); }
            }
            if (player != null && !player.dead && !player.arrested) Pursuit(dt);
            if (player != null && player.mode == "car") Drive(dt);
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

            // heat cools one star every fourteen seconds, as main.gd does
            if (player != null && !player.dead && !player.arrested && heat > 0f)
            {
                heatDecay += Time.deltaTime;
                if (heatDecay > 14f)
                {
                    heatDecay = 0f;
                    heat = Mathf.Max(0f, heat - 1f);
                    int ns = Mathf.CeilToInt(heat);
                    if (ns != stars) { stars = ns; st.stars_flash_t = 0.4f; }
                }
            }
            if (deadT > 0f)
            {
                deadT -= Time.deltaTime;
                if (deadT <= 0f) Respawn();
            }
            if (arrestT > 0f)
            {
                arrestT -= Time.deltaTime;
                if (arrestT <= 0f) Respawn();
            }
            if (st.msg_t > 0f) st.msg_t -= Time.deltaTime;
            if (st.stars_flash_t > 0f) st.stars_flash_t -= Time.deltaTime;
            if (st.title_on)
            {
                if (rig != null) rig.yaw += Time.deltaTime * 0.10f;
                if (pad != null) pad.move = Vector2.zero;
            }
        }

        public void Button(string key)
        {
            if (hud != null && hud.st.title_on) return;
            switch (key)
            {
                // held, not toggled: TouchPad clears it when the finger leaves the button
                case "run": if (player != null) player.runToggle = true; break;
                case "punch": if (player != null) player.Attack("Punch"); break;
                case "kick": if (player != null) player.Attack("Kick"); break;
                case "phone": phoneOpen = !phoneOpen; break;
                case "act":
                    if (player != null && player.mode == "car")
                    {
                        if (Mathf.Abs(carSpeed) < 3f) ExitCar();
                    }
                    else if (taxiState == "arrived" && taxiCar != null && player != null
                             && (taxiCar.transform.position - player.transform.position).magnitude < 8f)
                    {
                        EnterCar(taxiCar);
                        Narration.Raise("taxi_ride_started", NarrationManifest.FreePlayClip("taxi_ride_started"));
                    }
                    else if (missions != null && missions.state == "failed") missions.Retry();
                    else if (missions != null && missions.state == "idle"
                             && missions.PromptFor(player.transform.position) != "") missions.StartMission(missions.missionIdx);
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

        // call_taxi in main.gd: a yellow sedan drives up to the player
        public void CallTaxi(int i)
        {
            if (taxiCar != null) { Toast("التاكسي جاي خلاص"); return; }
            if (i < 0 || hud == null || i >= hud.pins.Count) return;
            var tpl = sedanTemplate != null ? sedanTemplate : (missions != null ? missions.sedanTemplate : null);
            if (tpl == null) { Debug.LogWarning("TAXI no sedan template"); return; }
            var go = Object.Instantiate(tpl);
            go.name = "taxi";
            go.SetActive(true);
            float y = go.transform.position.y;
            go.transform.position = new Vector3(-3.2f, y, player.transform.position.z + 60f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            MissionSystem.PaintBody(go, new Color(0.93f, 0.82f, 0.18f));
            var car = go.AddComponent<Car>();
            car.parked = true;
            taxiCar = car;
            taxiState = "coming";
            phoneOpen = false;
            phonePage = "";
            Toast("التاكسي في السكة، استناه");
            Narration.Raise("taxi_called", NarrationManifest.FreePlayClip("taxi_called"));
            Debug.Log("TAXI called from pin " + i);
        }

        // _taxi_update in main.gd
        void TaxiUpdate(float dt)
        {
            if (taxiCar == null || taxiState != "coming" || player == null) return;
            Vector3 d = player.transform.position - taxiCar.transform.position;
            d.y = 0f;
            float dl = d.magnitude;
            if (dl > 8f)
            {
                Vector3 dirv = d / dl;
                taxiCar.transform.position += dirv * 8f * dt;
                taxiCar.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(dirv.x, dirv.z) * Mathf.Rad2Deg, 0f);
            }
            else
            {
                taxiState = "arrived";
                Toast("التاكسي وصل — اضغط تفاعل عشان تركب");
                Narration.Raise("taxi_arrived", NarrationManifest.FreePlayClip("taxi_arrived"));
            }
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

        void UpdatePrompt()
        {
            if (hud == null || player == null) return;
            if (player.mode == "car") { hud.st.prompt = "انزل"; promptCar = null; return; }
            if (player.dead || player.arrested) { hud.st.prompt = ""; promptCar = null; return; }
            promptCar = NearestCar();
            string mp = missions != null ? missions.PromptFor(player.transform.position) : "";
            hud.st.prompt = promptCar != null ? "اركب" : mp;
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
            foreach (var c in Car.All)
            {
                if (c == null || c == driveCar) continue;
                float d = Vector3.Distance(c.transform.position, pp);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        public void EnterCar(Car c)
        {
            if (c == null || player == null) return;
            driveCar = c;
            c.enabled = false;
            carSpeed = 0f;
            player.mode = "car";
            if (c == taxiCar) { taxiRide = true; taxiRideT = 0f; taxiLine2 = false; Sfx.TaxiLine(); }
            if (playerModel != null) playerModel.gameObject.SetActive(false);
            if (rig != null) { rig.target = c.transform; rig.yaw = c.transform.eulerAngles.y * Mathf.Deg2Rad; }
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
            if (playerModel != null) playerModel.gameObject.SetActive(true);
            driveCar.enabled = true;
            Sfx.EngineOff();
            taxiRide = false;
            driveCar = null;
            carSpeed = 0f;
            player.mode = "foot";
            if (rig != null) rig.target = player.transform;
        }

        // _drive in main.gd: throttle and brake from the stick, steering that scales
        // with speed, and the kerb clamps. Trees and walls come with the street colliders.
        void Drive(float dt)
        {
            var c = driveCar;
            if (c == null) return;
            Vector2 sv = pad != null ? pad.move : Vector2.zero;
            float vmax = 22f * (0.45f + 0.55f * 1f) * (upEngine > 0f ? 1.28f : 1f);
            float thr = -sv.y;
            if (player.dead || player.arrested) thr = 0f;
            if (thr > 0.2f)
            {
                if (carSpeed < -0.5f) carSpeed += 30f * dt;
                else carSpeed = Mathf.Min(vmax, carSpeed + (upEngine > 0f ? 17f : 12f) * dt * thr);
            }
            else if (thr < -0.2f)
            {
                if (carSpeed > 0.5f) carSpeed -= 30f * dt;
                else carSpeed = Mathf.Max(-6f, carSpeed - 7f * dt);
            }
            else carSpeed = Mathf.Lerp(carSpeed, 0f, Mathf.Min(1f, 0.7f * dt));

            float steer = (player.dead || player.arrested) ? 0f : sv.x;
            float yaw = c.transform.eulerAngles.y;
            yaw -= steer * Mathf.Clamp(carSpeed / 6f, -1f, 1f) * (upTyres > 0f ? 1.9f : 1.5f) * dt * Mathf.Rad2Deg;
            c.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            float rad = yaw * Mathf.Deg2Rad;
            Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 np = c.transform.position + fwd * carSpeed * dt;
            float gz = -np.z;
            if (gz > -70f)
            {
                if (Mathf.Abs(np.x) > 8.2f) { np.x = Mathf.Clamp(np.x, -8.2f, 8.2f); carSpeed *= 0.8f; }
                gz = Mathf.Clamp(gz, -halfLen + 3f, halfLen - 3f);
            }
            else
            {
                np.x = Mathf.Clamp(np.x, -226f, 226f);
                gz = Mathf.Clamp(gz, -286f, -70f);
            }
            c.transform.position = new Vector3(np.x, c.transform.position.y, -gz);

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
                    Toast("خبطت!");
                    if (rig != null) rig.Shake(Mathf.Clamp(imp * 0.035f, 0.10f, 0.42f), 0.28f);
                }
                Vector2 push = dist > 0.01f ? d / dist : new Vector2(1f, 0f);
                c.transform.position = new Vector3(cp.x + push.x * 0.5f, cp.y, cp.z + push.y * 0.5f);
                carSpeed *= -0.3f;
                cp = c.transform.position;
            }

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

        // The chase from main.gd: one car at a time, off screen, then chase, block or leave.
        void Pursuit(float dt)
        {
            Vector3 pp = player.transform.position;
            float pgz = -pp.z;
            int want = Mathf.Min(stars, 3) + (stars > 0 ? dCopExtra : 0);
            if (stars > 0 && !pursuitWas)
            {
                pursuitWas = true;
                Toast("الشرطة جاية!");
            }
            if (cops.Count < want && Time.time * 1000f > copSpawnMs)
            {
                copSpawnMs = Time.time * 1000f + 1500f * dCopGap;
                SpawnCop(cops.Count);
            }
            if (stars == 0 && cops.Count > 0 && pursuitWas)
            {
                pursuitWas = false;
                foreach (var c0 in cops) { c0.role = "leave"; c0.leave_t = 0f; }
                Toast("هربت منهم!");
            }
            for (int i = cops.Count - 1; i >= 0; i--)
            {
                var c = cops[i];
                if (c == null) { cops.RemoveAt(i); continue; }
                Vector3 d = pp - c.transform.position; d.y = 0f;
                float dl = d.magnitude;
                float spd = (7f + stars * 1.8f) * dCopSpd;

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
                        c.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(c.transform.eulerAngles.y, 90f, Mathf.Min(1f, dt * 3f)), 0f);
                    c.bt_t += dt;
                    if (c.bt_t > 10f) c.role = "chase";
                }
                else
                {
                    if (dl > 4f)
                    {
                        float boost = dl < 24f ? 1.35f : 1f;
                        c.transform.position += d.normalized * spd * boost * dt;
                        c.transform.position = ClampRoad(c.transform.position, 5.4f);
                    }
                    c.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(c.transform.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Min(1f, dt * 5f)), 0f);
                }

                if (stars > 0 && dl < 25f) Sfx.CopBark(c.transform.position);
                Sfx.SirenFrom(c.transform.position);

                if (stars > 0 && player.mode == "foot" && dl < 5f)
                {
                    c.grab += dt;
                    if (c.grab > 0.9f) BeginArrest();
                }
                else c.grab = 0f;

                if (dl < 22f)
                {
                    c.sh += dt;
                    if (c.sh > 0.8f)
                    {
                        c.sh = 0f;
                        if (Random.value < 0.6f) HurtPlayer(player.mode == "car" ? 4f : 7f);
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
            if (i == 1 && stars >= 2)
            {
                Vector3 fwd = player.transform.forward; fwd.y = 0f;
                if (fwd.magnitude < 0.1f) fwd = Vector3.forward;
                fwd = fwd.normalized;
                Vector3 bp = player.transform.position + fwd * 48f;
                bp.x = Mathf.Clamp(bp.x, -3.2f, 3.2f);
                bp.z = -(Mathf.Clamp(-bp.z, -halfLen + 5f, halfLen - 5f));
                cop.bt = bp;
                cop.role = "block";
                Vector3 back = bp - fwd * 30f;
                back.x = Mathf.Clamp(back.x, -5.2f, 5.2f);
                back.z = -(Mathf.Clamp(-back.z, -halfLen + 5f, halfLen - 5f));
                go.transform.position = back;
            }
            cops.Add(cop);
            Debug.Log("PURSUIT spawn i=" + i + " role=" + cop.role + " pos=" + go.transform.position.ToString("F1") + " stars=" + stars);
        }

        // do_hit in main.gd: one cone in front of the player, 2.1 m long, 0.2 dot.
        public void PlayerHit(Vector3 pos, Vector3 fwd, float dmg, bool kick)
        {
            Sfx.Hit(pos, kick);
            foreach (var n in npcs)
            {
                if (n == null || n.st == "down") continue;
                Vector3 d = n.transform.position - pos; d.y = 0f;
                float len = d.magnitude;
                if (len > 2.1f || len < 0.001f) continue;
                if (Vector3.Dot(d.normalized, fwd) <= 0.2f) continue;
                n.hp -= dmg;
                n.transform.position += d.normalized * 0.35f;
                Sfx.NpcBark(n);
                if (rig != null) rig.Shake(kick ? 0.16f : 0.09f, kick ? 0.16f : 0.11f);
                fightT = 16f;
                if (n.hp <= 0f) Ko(n);
                else { n.st = "fight"; n.ft = 10f; if (n.animator != null) n.animator.speed = 1.6f; }
            }
        }

        // ko in main.gd: the knock out raises heat, sets the stars and pays a little.
        public void Ko(Npc n)
        {
            n.KnockDown();
            heat += 0.6f * dHeat;
            heatDecay = 0f;
            stars = Mathf.Min(5, Mathf.CeilToInt(heat));
            Narration.Raise("heat_rose", "heat_rose");
            int g = Random.Range(15, 46);
            cash += g;
            Toast("وقّعته! لقيت " + g + " ج");
        }

        public void HurtPlayer(float a)
        {
            if (player == null || player.dead || player.arrested) return;
            player.health -= a;
            if (player.health > 0f) return;
            player.health = 0f;
            if (stars > 0) BeginArrest();
            else { player.dead = true; deadT = 3.5f; Toast("مات! استنى شوية"); }
        }

        public void BeginArrest()
        {
            if (player == null || player.arrested) return;
            player.arrested = true;
            Narration.Raise("arrest", "arrest");
            arrestT = 4f;
            Toast("اتقبض عليك");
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
        }

        public void Toast(string m)
        {
            if (hud == null) return;
            hud.st.msg = m;
            hud.st.msg_t = 2.2f;
        }
    }
}
