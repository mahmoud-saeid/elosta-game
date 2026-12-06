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
        // the stick's steering, eased in and out so a flick does not snap the car round
        float steerS;
        Car promptCar;
        public Transform playerModel;
        public MissionSystem missions;
        public float upEngine, upTyres, upPaint;
        // what the action button does here, decided with the prompt (his prompt_kind)
        string promptKind = "";

        // His three street venues from main.gd _venues, Godot z mirrored. The booths, the cross, the
        // awning and the signs come with the world dump; these are the spots that answer the button.
        static readonly Vector3 PharmPos = new Vector3(-6.4f, 0f, -10f);   // pharmacy booth, west, r 2.4
        static readonly Vector3 FoodPos = new Vector3(6.4f, 0f, 14f);      // food kiosk, east, r 2.4
        static readonly Vector3 MechPos = new Vector3(-5.0f, 0f, 36f);     // workshop, west, r 5.5 (6 on foot)
        static readonly Color UpCol = new Color(0.58f, 0.09f, 0.07f);      // his up_col, the paint job

        static float Flat(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }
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
                    if (player == null) break;
                    if (player.mode == "car")
                    {
                        if (promptKind == "mech_fix") VenueAction("mech_fix");
                        else if (Mathf.Abs(carSpeed) < 3f) ExitCar();
                    }
                    else if (taxiState == "arrived" && taxiCar != null && player != null
                             && (taxiCar.transform.position - player.transform.position).magnitude < 8f)
                    {
                        EnterCar(taxiCar);
                        Narration.Raise("taxi_ride_started", NarrationManifest.FreePlayClip("taxi_ride_started"));
                    }
                    else if (missions != null && missions.state == "failed") missions.Retry();
                    else if (promptKind == "up_engine" || promptKind == "up_tyres" || promptKind == "up_paint")
                        VenueAction(promptKind);
                    else if (missions != null && missions.state == "idle"
                             && missions.PromptFor(player.transform.position) != "") missions.StartMission(missions.missionIdx);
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

        // update_prompt in main.gd, in his order: the workshop, the mission giver, the two booths,
        // then the nearest car. In a car only the workshop (repair) and getting out.
        void UpdatePrompt()
        {
            promptKind = "";
            promptCar = null;
            if (hud == null || player == null) return;
            if (player.dead || player.arrested) { hud.st.prompt = ""; return; }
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
                    cash -= 40f;
                    driveCar.hp = 100f;
                    Toast("الميكانيكي صلّح العربية");
                    return;
                case "up_engine":
                    if (cash < 300f) { Toast("الموتور بـ ٣٠٠ ج ومعاكش"); return; }
                    cash -= 300f; upEngine = 1f;
                    Toast("الموتور اتظبط — سحب وسرعة أعلى");
                    return;
                case "up_tyres":
                    if (cash < 200f) { Toast("الكاوتش بـ ٢٠٠ ج"); return; }
                    cash -= 200f; upTyres = 1f;
                    Toast("كاوتش جديد — تحكم أحسن");
                    return;
                case "up_paint":
                    if (cash < 150f) { Toast("الرش بـ ١٥٠ ج"); return; }
                    cash -= 150f; upPaint = 1f;
                    var pc = NearestCar();
                    if (pc != null) MissionSystem.PaintBody(pc.gameObject, UpCol);
                    Toast("رشيت العربية");
                    return;
                case "pharm":
                    if (player.health >= 99f) Toast("صحتك كاملة");
                    else if (cash < 60f) Toast("العلاج بـ 60 ج ومعاكش");
                    else
                    {
                        cash -= 60f;
                        player.health = Mathf.Min(100f, player.health + 60f);
                        Toast("اشتريت علاج، الصحة +60");
                    }
                    return;
                case "food":
                    if (player.health >= 99f) Toast("صحتك كاملة");
                    else if (cash < 15f) Toast("الساندوتش بـ 15 ج");
                    else
                    {
                        cash -= 15f;
                        player.health = Mathf.Min(100f, player.health + 25f);
                        Toast("فول وطعمية، الصحة +25");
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
            // his enter_car: once the paint job is bought, every car he takes gets it
            else if (upPaint > 0f) MissionSystem.PaintBody(c.gameObject, UpCol);
            if (playerModel != null) playerModel.gameObject.SetActive(false);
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
            if (playerModel != null) playerModel.gameObject.SetActive(true);
            driveCar.enabled = true;
            Sfx.EngineOff();
            taxiRide = false;
            driveCar = null;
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
            float vmax = 22f * (0.45f + 0.55f * Mathf.Clamp01(c.hp / 100f)) * (upEngine > 0f ? 1.28f : 1f);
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

            float steerIn = (player.dead || player.arrested) ? 0f : sv.x;
            // eased: in over ~0.3 s, back to centre faster, so the stick feels like a wheel
            steerS = Mathf.MoveTowards(steerS, steerIn, dt * (Mathf.Abs(steerIn) > Mathf.Abs(steerS) ? 3.5f : 6f));
            // and gentler at speed: full rate up to 8 m/s, 60 % of it at the 22 m/s top
            float hiSpeed = Mathf.Lerp(1f, 0.6f, Mathf.Clamp01((Mathf.Abs(carSpeed) - 8f) / 14f));
            float yaw = c.transform.eulerAngles.y;
            // Godot's "rotation.y -= steer" turns right in Godot's frame. The port mirrors z, which
            // flips the sense of every turn about Y: copied as it was, the stick steered the car the
            // wrong way. In Unity a right turn is a growing heading.
            yaw += steerS * Mathf.Clamp(carSpeed / 6f, -1f, 1f) * (upTyres > 0f ? 1.9f : 1.5f) * hiSpeed * dt * Mathf.Rad2Deg;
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
                    carSpeed *= 0.8f;
                    // his kerb nudge: scraping the kerb straightens the car along the street
                    yaw = Mathf.LerpAngle(yaw, Mathf.Cos(rad) > 0f ? 0f : 180f, 0.1f);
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

        static readonly Collider[] wallHits = new Collider[8];

        // A building box from the world dump in the car's way. Only the dump's own colliders count
        // (WorldBuilder names them "col"); the car's body, the player, people and the ground do not.
        // The sphere sits 1.5 m up with a 1 m radius, clear of kerbs and pavement slabs.
        bool HitsWall(Vector3 at, Car self)
        {
            int n = Physics.OverlapSphereNonAlloc(at + new Vector3(0f, 1.5f, 0f), 1f, wallHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = wallHits[i];
                if (h == null || !(h is BoxCollider) || !h.name.StartsWith("col")) continue;
                if (self != null && h.transform.IsChildOf(self.transform)) continue;
                return true;
            }
            return false;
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
