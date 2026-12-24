using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // Port of missions.gd. Mission one (the microbus delivery run) is complete here;
    // the giver only offers a mission once the one before it has been finished.
    public class MissionSystem : MonoBehaviour
    {
        public static MissionSystem I;

        public GameRoot root;
        public Hud hud;

        public string state = "idle";        // idle | active | failed | success | choice | ended
        public int cur = -1;
        public int missionIdx;               // how many missions are done
        public string phase = "", title = "", obj = "";
        public float timer = -1f, tPhase;
        public int pay;
        public string failReason = "", banner = "", endingText = "";
        public float bannerT;
        public Vector3 target;
        public bool hasTarget;

        public Transform giver;
        public GameObject beam, ring;
        public GameObject microbusTemplate;
        public GameObject sedanTemplate;
        public GameObject hatchTemplate;
        public Tod tod;
        // Unity does not save a Dictionary in a scene: built in the editor it came back empty on
        // the phone, so no passenger, foe, officer or outside walker could ever be made. The
        // templates are saved as two lists and the dictionary is rebuilt from them on first use.
        public Dictionary<string, GameObject> people = new Dictionary<string, GameObject>();
        public List<string> peopleNames = new List<string>();
        public List<GameObject> peopleTemplates = new List<GameObject>();

        GameObject marker;
        Car bus;
        readonly List<GameObject> pax = new List<GameObject>();
        int curPax = -1;
        public float fare;
        public bool meterOn;
        int faresDone;

        // mission two: the trader's shipments and the ambush
        Car m2car;
        int shipments;
        readonly List<Hostile> hostiles = new List<Hostile>();

        // mission three: the alley run, the thief and the gang in the yard
        Car m3car;
        GameObject thief;
        int thiefWp = 1;
        bool thiefCaught;
        float thiefSpeed, strip, stripTotal;
        readonly List<Npc> m3foes = new List<Npc>();
        bool zone3;

        // mission four: the wedding lane, Zaki's compound and the ledger
        GameObject ledger, ledgerGlow;
        bool haveItem;
        float detect;
        float savedTod;
        bool savedTodFixed;
        bool zone4;
        readonly List<GameObject> guests = new List<GameObject>();
        readonly List<Guard> guards = new List<Guard>();

        // mission five: the chase to the bridge and Zaki
        Car m5car;
        GameObject zakiCar;   // left on the bridge for good before: a retry put a second one there
        int chaseI;
        bool zakiDown;

        class Guard
        {
            public GameObject node;
            public Vector3[] route;
            public int wp = 1;
            public float speed = 1.7f, range = 10f;
            // the patch of ground he can see, drawn so the player can read it
            public GameObject cone;
            public Mesh coneMesh;
            public Material coneMat;
            public Vector3[] coneV;
        }

        // ---- the save point halfway through the long missions: a retry after a fail starts there
        int cpMission = -1;
        float cpTimer, cpStrip, cpHp;
        public bool HasCheckpoint { get { return cpMission >= 0 && cpMission == cur; } }
        public string cpWhere = "";
        public bool resumedFromCp;   // for the editor's play-test

        void SaveCheckpoint(string what)
        {
            if (cpMission == cur) return;
            cpMission = cur;
            cpTimer = timer;
            cpStrip = strip;
            cpHp = (cur == 4 && m5car != null) ? m5car.hp : 100f;
            cpWhere = what;
            savedCp = cur;
            if (root != null) root.Toast("اتحفظت نقطة رجوع: " + what);
            // kept on the phone: closing the game no longer loses it
            if (root != null) root.SaveGame();
            Debug.Log("MISSION checkpoint saved n=" + (cur + 1) + " at " + what + " timer=" + timer.ToString("F0") + " car_hp=" + cpHp.ToString("F0"));
        }

        // The save point outlives the game being closed: the save file carries it, and starting
        // that mission again (from the man who gives it or the menu) picks up from it. Finishing
        // the mission clears it; it belongs to the next mission only.
        int savedCp = -1;
        public bool HasSavedCp(int i) { return savedCp == i && cpMission == i; }
        public void CpExport(out int m, out float t, out float s, out float hp, out string w)
        {
            m = savedCp >= 0 && savedCp == cpMission ? savedCp : -1;
            t = cpTimer; s = cpStrip; hp = cpHp; w = cpWhere ?? "";
        }
        public void CpImport(int m, float t, float s, float hp, string w)
        {
            if (m < 2 || m > 4 || m != missionIdx) { savedCp = -1; return; }
            savedCp = m; cpMission = m;
            cpTimer = t; cpStrip = s; cpHp = hp; cpWhere = w ?? "";
            Debug.Log("MISSION checkpoint loaded from the save n=" + (m + 1) + " at " + cpWhere);
        }
        public void ClearCheckpoint() { cpMission = -1; savedCp = -1; }
        // the play-test: the game closed and opened again (what was in memory is gone)
        public void TestForget()
        {
            if (state == "active") Cleanup();
            state = "idle"; cur = -1; title = ""; obj = ""; timer = -1f; hasTarget = false;
            cpMission = -1; savedCp = -1; cpTimer = 0f; cpStrip = 0f; cpHp = 0f; cpWhere = "";
        }

        // the play-test: a checkpoint as if he had just reached it
        public void TestForceCheckpoint()
        {
            savedCp = cur;
            cpMission = cur;
            cpTimer = BASE_TIME[cur] * TimeScale * 0.5f;
            cpStrip = 0f;
            cpHp = 70f;
            cpWhere = "test";
        }
        // the fade his cut_to draws between scenes
        bool cutActive; int fadePhase; float fade; Vector3 cutPos; float cutYaw; System.Action cutCb;

        // diff() in missions.gd, the two numbers the ambush uses
        struct Diff { public float chaserSpd, ram; }
        // The chasers were 21.4 m/s by mission five, as fast as his car flat out, and every ram threw
        // his car backwards: once they reached him they rammed him every 1.5 s until the car died.
        // They now top out a little under his car, and a ram costs both of them speed.
        // 1.4: the chasing cars are a little slower (was 15 + 1.1 a mission, 19.4 m/s on the bridge chase
        // against his 22), so the softer throttle does not leave him caught
        Diff DiffNow { get { return new Diff { chaserSpd = 13.5f + 1.0f * missionIdx, ram = 8f + 1f * missionIdx }; } }

        // hub in Unity space: Godot (7.4, 0, 48) with z negated
        public static readonly Vector3 Hub = new Vector3(7.4f, 0f, -48f);

        public static readonly string[] TITLES = {
            "يوم أول في الحارة", "الدين", "العربية المسروقة", "ليلة الفرح", "مطاردة الكوبري" };
        public static readonly int[] BASE_PAY = { 250, 450, 700, 1100, 2000 };
        public static readonly float[] BASE_TIME = { 150f, 140f, 95f, 150f, 100f };

        // Narration clips, one "event", "clip name" pair at a time, indexed by mission.
        // A name with no file behind it plays nothing, so the voice can arrive line by line and the
        // game never changes. The files go in Assets/Resources/Narration/<name>.wav (or .ogg, .mp3).
        static readonly string[][] NARR = {
            new[] { "start", "m1_start", "pickup", "m1_pickup", "drop", "m1_drop", "fail", "m1_fail" },
            new[] { "start", "m2_start", "fail", "m2_fail" },
            new[] { "start", "m3_start", "fail", "m3_fail" },
            new[] { "start", "m4_start", "fail", "m4_fail" },
            new[] { "start", "m5_start", "fail", "m5_fail" },
        };

        public static string[][] MissionNarrTable { get { return NARR; } }

        // the clip name this mission has for an event, or null when it has none
        public string NarrClip(string ev)
        {
            if (cur < 0 || cur >= NARR.Length) return null;
            var a = NARR[cur];
            for (int i = 0; i + 1 < a.Length; i += 2)
                if (a[i] == ev) return a[i + 1];
            return null;
        }
        static readonly string[] INTRO = {
            "المعلم صقر: يا سيد، النهاردة أول يوم ليك. خد الميكروباص وودّي الزباين قبل الزحمة.",
            "المعلم صقر: فلوسي عند التجار. هات الشحنات التلاتة، وخلي بالك من الكمين.",
            "نور: عربيتي اتسرقت من الورشة! اتتبّع الحرامية في الحواري واجيبها قبل ما تتفكك.",
            "المعلم صقر: الليلة فرح عند الباشا زكي. ادخل المخزن وهات الدفتر من غير ما حد يشوفك.",
            "المعلم صقر: الباشا زكي عرف! اهرب بالعربية من الحارة للكورنيش وعلى الكوبري.",
        };

        // mission one fares, Godot coordinates with z negated
        static readonly Vector3[] M1_FROM = {
            new Vector3(-4f, 0f, -26f), new Vector3(-4f, 0f, 30f), new Vector3(-4f, 0f, 58f) };
        static readonly Vector3[] M1_TO = {
            new Vector3(4f, 0f, 12f), new Vector3(4f, 0f, 48f), new Vector3(4f, 0f, -15f) };
        static readonly string[] M1_WHO = { "Kate", "Remy", "Megan" };

        // mission two: three shipments across the neighbourhood, Godot coordinates with z negated
        static readonly Vector3[] M2_SHIP = {
            new Vector3(-6f, 0f, -14f), new Vector3(6.6f, 0f, 26f), new Vector3(-5.6f, 0f, 56f) };
        static readonly string[] M2_NAMES = { "سوق الخضار", "تاجر الأقمشة", "مخزن الجملة" };

        // mission three: the workshop, then the alley behind it, Godot coordinates with z negated
        static readonly Vector3 W_SHOP = new Vector3(-5f, 0f, 36f);
        static readonly Vector3 A_START = new Vector3(100f, 0.2f, 209f);
        static readonly Vector3 A_YARD = new Vector3(134f, 0.2f, 270f);
        static readonly Vector3[] A_PATH = {
            new Vector3(100f, 0f, 209f), new Vector3(100f, 0f, 243f), new Vector3(104f, 0f, 246f),
            new Vector3(97f, 0f, 246f), new Vector3(97f, 0f, 254f), new Vector3(104f, 0f, 254f),
            new Vector3(108f, 5f, 254f), new Vector3(120f, 5f, 254f), new Vector3(130f, 5f, 254f),
            new Vector3(136f, 5f, 254f), new Vector3(142f, 0f, 254f), new Vector3(142f, 0f, 266f) };

        // mission four: the wedding lane and Zaki's house, Godot coordinates with z negated
        static readonly Vector3 W_START = new Vector3(190f, 0.2f, 284f);
        // inside the storeroom on a low table (it lay outside it, in the gap behind its back wall)
        static readonly Vector3 W_LEDGER = new Vector3(157f, 0.56f, 255f);
        static readonly Vector3 W_EXIT = new Vector3(190f, 0f, 286f);
        static readonly Vector3 W_GATE = new Vector3(176f, 0f, 266f);

        // mission five: the run to the bridge, Godot coordinates with z negated
        static readonly Vector3[] CHASE_PTS = {
            new Vector3(0f, 0f, -20f), new Vector3(0f, 0f, 30f), new Vector3(0f, 0f, 70f),
            new Vector3(0f, 0f, 82f), new Vector3(28f, 0f, 84f), new Vector3(3f, 0f, 87f),
            new Vector3(0f, 0f, 100f), new Vector3(0f, 0f, 116f) };
        static readonly string[] CHASE_LABELS = {
            "اخرج من الحارة بالعربية", "كمّل لآخر الشارع", "اوصل للميدان", "دخل في الكورنيش",
            "لف على الكورنيش", "ارجع ناحية الكوبري", "اطلع على الكوبري", "وسط الكوبري!" };

        void Awake() { I = this; }

        // Destroy does nothing outside play mode, so in the editor's play-test every mission
        // object stayed; in the game it is the same Destroy as before
        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        // ---- for the editor's play-test: what it has to reach, and the guards made blind
        [System.NonSerialized] public bool testBlind;
        [System.NonSerialized] public int testSeenTicks;
        public List<Npc> TestFoes { get { return m3foes; } }
        public GameObject TestThief { get { return thief; } }
        public bool TestThiefCaught { get { return thiefCaught; } }
        public int TestPaxIndex { get { return curPax; } }

        public bool GiverActive()
        {
            if (root != null && root.freeRoam) return false;   // the open world from the menu: no story
            return (state == "idle" || state == "ended") && missionIdx < 5;
        }

        public bool NearGiver(Vector3 unityPos)
        {
            return Vector2.Distance(new Vector2(Hub.x, Hub.z), new Vector2(unityPos.x, unityPos.z)) < 3.8f;
        }

        public string PromptFor(Vector3 unityPos)
        {
            if (state != "idle" || !NearGiver(unityPos)) return "";
            if (root != null && root.freeRoam) return "";
            if (missionIdx >= 5) return "المعلم صقر: الحكاية خلصت";
            return "مهمة " + Hud.ArNum(missionIdx + 1) + ": " + TITLES[missionIdx];
        }

        float TimeScale => 1f - 0.07f * missionIdx;

        public void StartMission(int i)
        {
            if (state == "active") return;
            bool fromSave = HasSavedCp(i);
            if (!fromSave) cpMission = -1;
            Begin(i, fromSave);
        }

        void Begin(int i, bool resume)
        {
            if (state == "active") return;
            resumedFromCp = resume;
            cur = i;
            state = "active";
            if (root != null) root.JobCancel();   // missions.gd start: a mission drops the running order
            tPhase = 0f;
            title = TITLES[i];
            pay = Mathf.RoundToInt(BASE_PAY[i] * (1f + 0.3f * missionIdx));
            timer = -1f;
            hasTarget = false;
            fare = 0f;
            meterOn = false;
            faresDone = 0;
            curPax = -1;
            banner = "";
            endingText = "";
            if (root != null)
            {
                root.heat = 0f;
                root.stars = 0;
                if (root.player != null) root.player.health = 100f;
                root.Toast(resume ? "رجعت من نقطة الحفظ: " + cpWhere : INTRO[i]);
            }
            Debug.Log("MISSION start n=" + (i + 1) + " title=" + title + " pay=" + pay + (resume ? " from the checkpoint at " + cpWhere : ""));
            if (resume && i == 2) { M3Resume(); return; }
            if (resume && i == 3) { M4Resume(); return; }
            if (resume && i == 4) { M5Resume(); return; }
            Narration.Raise("mission_started", NarrClip("start"));
            if (i == 0) M1Start();
            else if (i == 1) M2Start();
            else if (i == 2) M3Start();
            else if (i == 3) M4Start();
            else if (i == 4) M5Start();
            else Debug.Log("MISSION " + (i + 1) + " is not ported yet");
        }

        void SetPhase(string p, string o)
        {
            phase = p;
            obj = o;
            tPhase = 0f;
            Debug.Log("MISSION n=" + (cur + 1) + " phase=" + p + " obj=[" + o + "]");
        }

        public void SetTarget(Vector3 p)
        {
            target = p;
            hasTarget = true;
            if (marker == null)
            {
                marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = "JobMarker";
                var col = marker.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                var mr = marker.GetComponent<MeshRenderer>();
                var gs = Shader.Find("Game/Glow");
                if (gs == null) gs = Shader.Find("Sprites/Default");
                var mat = new Material(gs);
                mat.color = new Color(1f, 0.82f, 0.25f, 0.5f);
                if (mat.HasProperty("_Emission")) { mat.SetColor("_Emission", new Color(1f, 0.72f, 0.12f)); mat.SetFloat("_Energy", 1.5f); }
                mr.material = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            marker.transform.position = new Vector3(p.x, 0.1f, p.z);
            marker.transform.localScale = new Vector3(3.4f, 0.05f, 3.4f);
            marker.SetActive(true);
            // The disc alone sat flat under the bus and nobody found the bus. A tall green column
            // over the target shows from anywhere in the street and from the outer roads.
            if (tbeam == null)
            {
                tbeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tbeam.name = "TargetBeam";
                var bc = tbeam.GetComponent<Collider>();
                if (bc != null) Object.DestroyImmediate(bc);
                var gs = Shader.Find("Game/Glow");
                if (gs == null) gs = Shader.Find("Sprites/Default");
                var bm = new Material(gs);
                bm.color = new Color(0.35f, 1f, 0.45f, 0.26f);
                if (bm.HasProperty("_Emission")) { bm.SetColor("_Emission", new Color(0.25f, 1f, 0.35f)); bm.SetFloat("_Energy", 1.4f); }
                var br = tbeam.GetComponent<MeshRenderer>();
                br.material = bm;
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            tbeam.transform.position = new Vector3(p.x, 25f, p.z);
            tbeam.transform.localScale = new Vector3(1.3f, 25f, 1.3f);
            tbeam.SetActive(true);
            Debug.Log("MISSION target " + p.ToString("F1"));
        }

        GameObject tbeam;

        // the car the running mission gives him, if it has one
        public Car MissionCar()
        {
            if (state != "active") return null;
            if (cur == 0) return bus;
            if (cur == 1) return m2car;
            if (cur == 2) return m3car;
            if (cur == 4) return m5car;
            return null;
        }

        // the column hides once he is beside the target, so it does not stand inside the bus he boards
        void BeamStep()
        {
            if (tbeam == null) return;
            bool vis = hasTarget && state == "active";
            if (vis && root != null && root.player != null)
            {
                Vector3 d = root.player.transform.position - target; d.y = 0f;
                if (d.magnitude < 9f) vis = false;
            }
            if (tbeam.activeSelf != vis) tbeam.SetActive(vis);
            if (vis)
            {
                float k = 1f + 0.1f * Mathf.Sin(Time.time * 3f);
                tbeam.transform.localScale = new Vector3(1.3f * k, 25f, 1.3f * k);
            }
        }

        public void ClearTarget()
        {
            hasTarget = false;
            if (marker != null) marker.SetActive(false);
            if (tbeam != null) tbeam.SetActive(false);
        }

        void M1Start()
        {
            if (microbusTemplate == null) { Debug.LogWarning("MISSION no microbus template"); return; }
            var go = Object.Instantiate(microbusTemplate);
            go.name = "mission_bus";
            go.SetActive(true);
            go.transform.position = new Vector3(4.8f, 0f, -53f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            bus = go.AddComponent<Car>();
            GameRoot.ShowDrivers(bus, false);   // his to drive: nobody at the wheel
            bus.parked = true;
            bus.hp = 100f;
            pax.Clear();
            alighting.Clear();
            alightTo.Clear();
            paxAnim.Clear();
            for (int i = 0; i < M1_FROM.Length; i++)
            {
                // each fare waits on the pavement just over the kerb, facing the road he is picked up from
                Vector3 at = M1_FROM[i] + new Vector3(-2.4f, 0f, 0f);
                at.y = PaxY(at);
                GameObject n = SpawnPerson(M1_WHO[i], at);
                if (n != null)
                {
                    Vector3 road = M1_FROM[i] - at; road.y = 0f;
                    n.transform.rotation = Quaternion.LookRotation(road.normalized, Vector3.up);
                    PaxAnim(n, "Idle", 1f);
                }
                pax.Add(n);
            }
            SetPhase("board", "اركب الميكروباص وابدأ الشغل");
            SetTarget(go.transform.position);
        }

        public GameObject Person(string who, Vector3 pos) { return SpawnPerson(who, pos); }

        GameObject SpawnPerson(string who, Vector3 pos)
        {
            if (people.Count == 0)
                for (int i = 0; i < peopleNames.Count && i < peopleTemplates.Count; i++)
                    if (peopleTemplates[i] != null) people[peopleNames[i]] = peopleTemplates[i];
            if (!people.ContainsKey(who)) { Debug.LogWarning("MISSION no model " + who); return null; }
            var go = Object.Instantiate(people[who]);
            go.name = "pax_" + who;
            go.SetActive(true);
            go.transform.position = pos;
            return go;
        }

        void Update() { Tick(Time.deltaTime); }

        // one frame of the missions; the editor's play-test calls it with its own step
        public void Tick(float dt)
        {
            if (bannerT > 0f)
            {
                bannerT -= dt;
                if (bannerT <= 0f && state == "success") FinishSuccess();
            }
            if (state == "active")
            {
                tPhase += dt;
                if (timer >= 0f)
                {
                    timer -= dt;
                    if (timer <= 0f)
                    {
                        timer = 0f;
                        Fail("خلص الوقت");
                        return;
                    }
                }
                if (cur == 0) M1(dt);
                else if (cur == 1) M2(dt);
                else if (cur == 2) M3(dt);
                else if (cur == 3) M4(dt);
                else if (cur == 4) M5(dt);
                if (hostiles.Count > 0) StepHostiles(dt);
            }
            FadeStep(dt);
            BeamStep();
            if (ring != null)
            {
                ring.transform.Rotate(0f, dt * 70f, 0f, Space.World);
                bool vis = GiverActive();
                if (ring.activeSelf != vis) ring.SetActive(vis);
                if (beam != null && beam.activeSelf != vis) beam.SetActive(vis);
                if (vis && beam != null)
                {
                    float k = 1f + 0.08f * Mathf.Sin(Time.time * 3.3f);
                    beam.transform.localScale = new Vector3(1.8f * k, 8f, 1.8f * k);
                }
            }
            SyncHud();
        }

        public void SyncHudNow() { SyncHud(); }

        void SyncHud()
        {
            if (hud == null) return;
            var st = hud.st;
            st.m_state = state;
            st.m_title = title;
            st.m_obj = obj;
            st.m_timer = state == "active" ? timer : -1f;
            st.m_meter = (state == "active" && meterOn) ? fare : -1f;
            st.m_banner = state == "success" ? banner : "";
            st.m_fail = state == "failed" ? failReason : "";
            st.m_end = state == "success" ? endingText : "";
            st.m_detect = (state == "active" && cur == 3) ? detect : -1f;
            st.m_cp = state == "failed" && HasCheckpoint;
            st.m_strip = (state == "active" && cur == 2 && stripTotal > 0f &&
                          (phase == "chase" || phase == "yard" || phase == "drive"))
                ? Mathf.Clamp01(strip / stripTotal) : -1f;
        }

        void M1(float dt)
        {
            if (root == null || root.player == null) return;
            StepAlighting(dt);
            bool driving = root.driveCar != null && bus != null && root.driveCar == bus;
            float spd = Mathf.Abs(root.carSpeed);

            if (phase == "board")
            {
                if (driving)
                {
                    timer = BASE_TIME[0] * TimeScale;
                    curPax = 0;
                    M1NextPickup();
                }
                return;
            }
            if (curPax < 0 || curPax >= pax.Count) return;
            var p = pax[curPax];
            if (p == null) return;

            if (phase == "pickup")
            {
                // he waits facing the road until the microbus pulls up beside him
                if (driving && Vector3.Distance(bus.transform.position, p.transform.position) < 7.5f && spd < 4f)
                {
                    SetPhase("boarding", "استنى الزبون لحد ما يركب");
                    Debug.Log("MISSION M1 boarding " + (curPax + 1));
                }
            }
            else if (phase == "boarding")
            {
                // he walks to the sliding door while the microbus stands, and waits if it moves off
                Vector3 door = BusDoor(p.transform.position);
                Vector3 d = door - p.transform.position; d.y = 0f;
                float dist = d.magnitude;
                if (driving && spd < 2.5f && dist < 14f)
                {
                    Vector3 step = d.normalized * Mathf.Min(dist, 1.9f * dt);
                    Vector3 np = p.transform.position + step;
                    np.y = PaxY(np);
                    p.transform.position = np;
                    FaceTo(p, d, dt, 8f);
                    PaxAnim(p, "Walk", 1.25f);
                }
                else
                {
                    PaxAnim(p, "Idle", 1f);
                    if (bus != null) FaceTo(p, bus.transform.position - p.transform.position, dt, 4f);
                    if (dist > 20f) { SetPhase("pickup", "ارجع للزبون واقف عنده"); return; }
                }
                if (dist < 0.4f || (tPhase > 9f && dist < 3f))
                {
                    p.SetActive(false);
                    var seat = Rider(curPax);
                    if (seat != null) seat.SetActive(true);
                    fare = 5f;
                    meterOn = true;
                    root.Toast("الزبون ركب — العداد اشتغل");
                    SetPhase("drop", "وصّل الزبون واستنى العداد — قف عند العلامة");
                    SetTarget(M1_TO[curPax]);
                    Debug.Log("MISSION M1 pickup " + (curPax + 1) + " seated=" + (seat != null));
                    Narration.Raise("fare_picked_up", NarrClip("pickup"));
                }
            }
            else if (phase == "drop")
            {
                if (driving) fare += spd * dt * 0.55f;
                Vector3 to = M1_TO[curPax];
                if (driving && Vector3.Distance(bus.transform.position, to) < 6f && spd < 4f)
                {
                    int got = Mathf.RoundToInt(fare);
                    root.cash += got; Sfx.Cash();
                    meterOn = false;
                    AlightPax(curPax);
                    faresDone++;
                    root.Toast("الراجل دفع " + Hud.ArNum(got) + " ج");
                    Debug.Log("MISSION M1 dropoff " + (curPax + 1) + " fare=" + got + " cash=" + root.cash);
                    Narration.Raise("fare_dropped", NarrClip("drop"));
                    if (faresDone >= 3) Succeed();
                    else { curPax++; M1NextPickup(); }
                }
            }
        }

        // ---- the microbus fares: seated figure inside, the sliding door, walking off at the stop
        readonly List<GameObject> alighting = new List<GameObject>();
        readonly List<Vector3> alightTo = new List<Vector3>();
        readonly Dictionary<GameObject, string> paxAnim = new Dictionary<GameObject, string>();

        GameObject Rider(int i)
        {
            if (bus == null || i < 0 || i >= M1_WHO.Length) return null;
            var t = bus.transform.Find("rider_" + M1_WHO[i]);
            return t != null ? t.gameObject : null;
        }

        // the sliding door is on his right; the side nearer the given point is the one used
        Vector3 BusDoor(Vector3 near)
        {
            if (bus == null) return near;
            Transform bt = bus.transform;
            Vector3 a = bt.position + bt.right * 1.5f - bt.forward * 0.5f;
            Vector3 b = bt.position - bt.right * 1.5f - bt.forward * 0.5f;
            Vector3 d = (near - a).sqrMagnitude <= (near - b).sqrMagnitude ? a : b;
            d.y = PaxY(d);
            return d;
        }

        // the street's road is at ground level and its pavements (past 6 m from the middle) are raised
        static float PaxY(Vector3 p)
        {
            bool street = Mathf.Abs(p.z) < 72f && Mathf.Abs(p.x) < 12f;
            return street && Mathf.Abs(p.x) < 6f ? 0.03f : 0.16f;
        }

        static void FaceTo(GameObject g, Vector3 d, float dt, float rate)
        {
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            g.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(g.transform.eulerAngles.y, yaw, Mathf.Min(1f, dt * rate)), 0f);
        }

        void PaxAnim(GameObject p, string s, float spd)
        {
            if (p == null) return;
            var an = p.GetComponentInChildren<Animator>();
            if (an == null) return;
            int h = Animator.StringToHash(s);
            if (!an.HasState(0, h))
            {
                h = Animator.StringToHash("Walk");
                if (s == "Idle") spd = 0f;
                if (!an.HasState(0, h)) return;
            }
            an.speed = spd;
            string had;
            if (paxAnim.TryGetValue(p, out had) && had == s) return;
            paxAnim[p] = s;
            an.CrossFadeInFixedTime(h, 0.2f);
        }

        // he steps out of the sliding door and walks to the pavement, then goes about his day
        void AlightPax(int i)
        {
            if (i < 0 || i >= pax.Count || pax[i] == null) return;
            var p = pax[i];
            var seat = Rider(i);
            if (seat != null) seat.SetActive(false);
            Vector3 to = M1_TO[i];
            Vector3 kerb = to + new Vector3(Mathf.Sign(to.x) * 3.4f, 0f, 0f);
            kerb.y = PaxY(kerb);
            Vector3 door = BusDoor(kerb);
            p.SetActive(true);
            p.transform.position = door;
            FaceTo(p, kerb - door, 1f, 1f);
            paxAnim.Remove(p);
            PaxAnim(p, "Walk", 1.2f);
            alighting.Add(p);
            alightTo.Add(kerb);
        }

        void StepAlighting(float dt)
        {
            for (int k = alighting.Count - 1; k >= 0; k--)
            {
                var p = alighting[k];
                if (p == null) { alighting.RemoveAt(k); alightTo.RemoveAt(k); continue; }
                Vector3 d = alightTo[k] - p.transform.position; d.y = 0f;
                if (d.magnitude > 0.3f)
                {
                    Vector3 np = p.transform.position + d.normalized * Mathf.Min(d.magnitude, 1.6f * dt);
                    np.y = PaxY(np);
                    p.transform.position = np;
                    FaceTo(p, d, dt, 8f);
                    continue;
                }
                // on the pavement: he walks off along it like the other walkers
                var n = p.GetComponent<Npc>();
                if (n == null) n = p.AddComponent<Npc>();
                n.root = root;
                n.player = root != null && root.player != null ? root.player.transform : null;
                if (n.animator == null) n.animator = p.GetComponentInChildren<Animator>();
                n.roam = true;
                float away = Random.value < 0.5f ? 1f : -1f;
                n.roamA = p.transform.position;
                n.roamB = p.transform.position + new Vector3(0f, 0f, 14f * away);
                n.brave = 0f;
                paxAnim.Remove(p);
                alighting.RemoveAt(k);
                alightTo.RemoveAt(k);
                Debug.Log("MISSION M1 fare walked to the pavement at " + n.roamA.ToString("F1"));
            }
        }

        // editor test frames for the microbus fares: 1 walking to the door, 2 seated inside,
        // 3 stepping out at the stop; returns where the camera should look
        public Vector3 M1FareShot(int stage)
        {
            if (bus == null || pax.Count == 0 || pax[0] == null) return Vector3.zero;
            var p = pax[0];
            curPax = 0;
            if (stage == 0)
            {
                foreach (var w in pax) if (w != null) AnimNow(w, "Idle", 0.2f);
                Debug.Log("SETUP m1 fare waiting at " + p.transform.position.ToString("F1") + " yaw " + p.transform.eulerAngles.y.ToString("F0"));
                return p.transform.position;
            }
            if (stage == 1 || stage == 2)
            {
                bus.transform.position = new Vector3(M1_FROM[0].x, 0f, M1_FROM[0].z + 1.5f);
                bus.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                Physics.SyncTransforms();
            }
            if (stage == 1)
            {
                Vector3 door = BusDoor(p.transform.position);
                Vector3 mid = Vector3.Lerp(p.transform.position, door, 0.55f);
                mid.y = PaxY(mid);
                p.transform.position = mid;
                Vector3 d = door - mid; d.y = 0f;
                p.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                AnimNow(p, "Walk", 0.35f);
                Debug.Log("SETUP m1 fare walking to door " + door.ToString("F1") + " from " + mid.ToString("F1"));
                return mid;
            }
            if (stage == 2)
            {
                p.SetActive(false);
                var seat = Rider(0);
                if (seat != null) seat.SetActive(true);
                Vector3 at = bus.transform.position + Vector3.up * 1.3f;
                if (seat != null)
                {
                    var rr = seat.GetComponentsInChildren<Renderer>();
                    if (rr.Length > 0)
                    {
                        Bounds sb = rr[0].bounds;
                        foreach (var r in rr) sb.Encapsulate(r.bounds);
                        at = sb.center;
                    }
                }
                Debug.Log("SETUP m1 fare seated=" + (seat != null) + " at " + at.ToString("F2"));
                return at;
            }
            var seat2 = Rider(0);
            if (seat2 != null) seat2.SetActive(false);
            bus.transform.position = new Vector3(M1_TO[0].x, 0f, M1_TO[0].z);
            bus.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            Physics.SyncTransforms();
            AlightPax(0);
            Vector3 kerb = alightTo.Count > 0 ? alightTo[alightTo.Count - 1] : p.transform.position;
            Vector3 half = Vector3.Lerp(p.transform.position, kerb, 0.5f);
            half.y = PaxY(half);
            p.transform.position = half;
            AnimNow(p, "Walk", 0.6f);
            Debug.Log("SETUP m1 fare stepping out toward " + kerb.ToString("F1"));
            return half;
        }

        static void AnimNow(GameObject p, string s, float at)
        {
            // the stepping-out frame posed fine and the others did not: it had been switched off and
            // on again, which starts its animator afresh. Do that for every still frame.
            p.SetActive(false);
            p.SetActive(true);
            var an = p.GetComponentInChildren<Animator>(true);
            if (an == null) return;
            an.enabled = true;
            an.speed = 1f;
            // as the crowd frames do it: no state check (it says no outside play mode), play and step
            an.Play(s, 0, at);
            an.Update(0f);
            // and, as the player's frame does it, the clip itself put on with the animator off,
            // so the pose holds for the still frame whatever the animator did
            AnimationClip clip = null;
            if (an.runtimeAnimatorController != null)
                foreach (var c in an.runtimeAnimatorController.animationClips)
                    if (c != null && c.name.EndsWith("_" + s)) { clip = c; break; }
            // a humanoid take (the 1.6 cast) needs its animator to pose: Play and Update above did it
            if (clip != null && !clip.humanMotion)
            {
                an.enabled = false;
                clip.SampleAnimation(an.gameObject, at * clip.length);
            }
            Debug.Log("SETUP anim " + p.name + " " + s + " clip=" + (clip != null ? clip.name : "none") + " on " + an.gameObject.name);
        }

        void M1NextPickup()
        {
            SetPhase("pickup", "روح خد الزبون من العلامة (" + Hud.ArNum(curPax + 1) + " من ٣)");
            SetTarget(M1_FROM[curPax]);
        }

        // ---------------------------------------------------------------- mission two
        void M2Start()
        {
            if (sedanTemplate == null) { Debug.LogWarning("MISSION no sedan template"); return; }
            var go = Object.Instantiate(sedanTemplate);
            go.name = "mission_sedan";
            go.SetActive(true);
            go.transform.position = new Vector3(4.8f, 0f, -53f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            PaintBody(go, new Color(0.2f, 0.22f, 0.28f));
            m2car = go.AddComponent<Car>();
            GameRoot.ShowDrivers(m2car, false);   // his to drive: nobody at the wheel
            m2car.parked = true;
            m2car.hp = 100f;
            shipments = 0;
            if (m3car != null) { Kill(m3car.gameObject); m3car = null; }
            if (thief != null) { Kill(thief); thief = null; }
            foreach (var f in m3foes)
            {
                if (f == null) continue;
                if (root != null) root.npcs.Remove(f);
                Kill(f.gameObject);
            }
            m3foes.Clear();
            if (noor != null) { Kill(noor); noor = null; }
            strip = 0f;
            foreach (var g in guests) if (g != null) Kill(g);
            guests.Clear();
            foreach (var g in guards)
            {
                if (g.node != null) Kill(g.node);
                if (g.cone != null) Kill(g.cone);
                if (g.coneMesh != null) Kill(g.coneMesh);
                if (g.coneMat != null) Kill(g.coneMat);
            }
            guards.Clear();
            if (ledger != null) { Kill(ledger); ledger = null; }
            if (ledgerGlow != null) { Kill(ledgerGlow); ledgerGlow = null; }
            detect = 0f;
            haveItem = false;
            if (m5car != null) { Kill(m5car.gameObject); m5car = null; }
            chaseI = 0;
            zakiDown = false;
            SetPhase("board", "اركب عربية المعلم");
            SetTarget(go.transform.position);
        }

        bool CarDead(Car c) { return c == null || c.hp <= 0f; }
        bool InCar(Car c) { return c != null && root != null && root.driveCar == c; }

        void M2(float dt)
        {
            if (root == null || root.player == null) return;
            if (CarDead(m2car)) { Fail("العربية باظت"); return; }
            bool driving = InCar(m2car);
            float spd = Mathf.Abs(root.carSpeed);

            if (phase == "board")
            {
                if (driving)
                {
                    timer = BASE_TIME[1] * TimeScale;
                    M2Next();
                }
                return;
            }

            if (phase == "collect")
            {
                if (driving && Vector3.Distance(m2car.transform.position, M2_SHIP[shipments]) < 6f && spd < 6f)
                {
                    shipments++;
                    root.Toast("الشحنة " + Hud.ArNum(shipments) + " اتشالت");
                    Debug.Log("MISSION M2 shipment " + shipments + " collected at " + M2_NAMES[shipments - 1]);
                    if (shipments == 2) M2Ambush();
                    else if (shipments >= 3) M2Return("الشحنات معاك — رجّعها للمعلم صقر");
                    else M2Next();
                }
            }
            else if (phase == "escape")
            {
                if (driving && Vector3.Distance(m2car.transform.position, M2_SHIP[2]) < 6f && spd < 6f)
                {
                    shipments = 3;
                    root.Toast("الشحنة ٣ اتشالت");
                    Debug.Log("MISSION M2 shipment 3 collected, ambush survived car_hp=" + m2car.hp);
                    M2Return("اهرب بالشحنات ورجّعها للمعلم صقر");
                }
            }
            else if (phase == "return")
            {
                Vector3 back = new Vector3(Hub.x - 2.5f, 0f, Hub.z);
                if (driving && Vector3.Distance(m2car.transform.position, back) < 7f && spd < 6f) Succeed();
            }
        }

        void M2Next()
        {
            SetPhase("collect", "هات شحنة " + Hud.ArNum(shipments + 1) + " من " + M2_NAMES[shipments]);
            SetTarget(M2_SHIP[shipments]);
        }

        void M2Return(string o)
        {
            SetPhase("return", o);
            SetTarget(new Vector3(Hub.x - 2.5f, 0f, Hub.z));
        }

        void M2Ambush()
        {
            Diff d = DiffNow;
            // two blockers ahead in the road, chasers coming from behind
            HostileCar(new Vector3(-2.2f, 0f, 34f), 0f, "block", d.chaserSpd);
            HostileCar(new Vector3(2.8f, 0f, 44f), -17.2f, "block", d.chaserSpd);
            int nChase = 2 + (missionIdx >= 3 ? 1 : 0);
            for (int i = 0; i < nChase; i++)
                HostileCar(new Vector3(-2f + i * 3f, 0f, -(34f + i * 8f)), 180f, "chase", d.chaserSpd);
            root.Toast("كمين! الرجالة بتوع التاجر وراك!");
            Debug.Log("MISSION M2 ambush blockers=2 chasers=" + nChase + " chaser_spd=" + d.chaserSpd);
            SetPhase("escape", "كمين! اهرب منهم وهات الشحنة التالتة من " + M2_NAMES[2]);
            SetTarget(M2_SHIP[2]);
        }

        Hostile HostileCar(Vector3 pos, float yaw, string role, float spd)
        {
            if (sedanTemplate == null) return null;
            var go = Object.Instantiate(sedanTemplate);
            go.name = "hostile_" + role;
            go.SetActive(true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            PaintBody(go, new Color(0.08f, 0.08f, 0.1f));
            // a blocker is a car in the road: solid, as every parked car is. Without a Car on it the
            // car he drove went straight through the trader's road block.
            if (role == "block")
            {
                var bc = go.AddComponent<Car>();
                bc.parked = true;
                bc.hp = 100f;
            }
            // a car never starts inside a house: in toward the middle of the road until it is clear
            if (role == "chase")
            {
                Vector3 q = go.transform.position;
                for (int k = 0; k < 16 && InBuilding(q); k++) q.x = Mathf.MoveTowards(q.x, 0f, 1f);
                go.transform.position = q;
            }
            var h = go.AddComponent<Hostile>();
            if (root != null && root.player != null) { TrailAdd(root.player.transform.position); h.trailI = trail.Count - 1; }
            h.role = role;
            h.spd = spd;
            h.missions = this;
            hostiles.Add(h);
            return h;
        }

        // His chasers drive on the roads: they follow the trail his own car leaves (a point every
        // 2.5 m), and only head straight at him once nothing stands between them. Steering
        // straight at him took them through the houses at every corner of the corniche run.
        readonly List<Vector3> trail = new List<Vector3>();
        readonly RaycastHit[] chaseHits = new RaycastHit[16];
        readonly Collider[] chaseOver = new Collider[16];
        public int testChaserWallFrames;   // play-test: frames a chaser stood inside a building
        public int testChaserFrames;
        public float TestNearestChaser(out Vector3 at)
        {
            at = Vector3.zero;
            float best = 1e9f;
            if (root == null || root.player == null) return best;
            foreach (var h in hostiles)
            {
                if (h == null || h.role != "chase") continue;
                float d = Vector3.Distance(h.transform.position, root.player.transform.position);
                if (d < best) { best = d; at = h.transform.position; }
            }
            return best;
        }
        public int TestRejoins { get { int n = 0; foreach (var h in hostiles) if (h != null) n += h.rejoins; return n; } }

        void TrailAdd(Vector3 pp)
        {
            pp.y = 0f;
            if (trail.Count > 0 && (pp - trail[trail.Count - 1]).sqrMagnitude < 6.25f) return;
            trail.Add(pp);
            if (trail.Count > 800)
            {
                trail.RemoveAt(0);
                foreach (var h in hostiles) if (h != null) h.trailI = Mathf.Max(0, h.trailI - 1);
            }
        }

        static bool IsBuilding(Collider c)
        {
            if (c == null || !(c is BoxCollider || c is MeshCollider) || !c.name.StartsWith("col")) return false;
            if (c.GetComponentInParent<Car>() != null || c.GetComponentInParent<Hostile>() != null) return false;
            return true;
        }

        // no building between a and b (cars and people do not count)
        bool RoadClear(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; d.y = 0f;
            float len = d.magnitude;
            if (len < 0.2f) return true;
            Vector3 o = new Vector3(a.x, 1.2f, a.z);
            int n = Physics.SphereCastNonAlloc(o, 0.9f, d / len, chaseHits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (IsBuilding(chaseHits[i].collider)) return false;
            return true;
        }

        bool InBuilding(Vector3 at)
        {
            int n = Physics.OverlapSphereNonAlloc(new Vector3(at.x, 1.5f, at.z), 0.8f, chaseOver, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (IsBuilding(chaseOver[i])) return true;
            return false;
        }

        void StepHostiles(float dt)
        {
            Vector3 pp = root.player.transform.position;
            TrailAdd(pp);
            for (int i = hostiles.Count - 1; i >= 0; i--)
            {
                var h = hostiles[i];
                if (h == null) { hostiles.RemoveAt(i); continue; }
                if (h.role != "chase") continue;
                Vector3 hp0 = h.transform.position;
                Vector3 toP = pp - hp0; toP.y = 0f;
                float dl = toP.magnitude;
                if (h.stunT > 0f) h.stunT -= dt;
                else if (dl > 0.5f)
                {
                    // never faster than his car can go: a battered car lost top speed, and a
                    // chaser that kept its own pace caught him every time once he was hit
                    float hs = h.spd;
                    if (root.driveCar != null) hs = Mathf.Min(hs, 0.85f * root.CarVmax(root.driveCar));
                    Vector3 goal = pp;
                    bool onTrail = false;
                    h.lookT -= dt;
                    if (h.lookT <= 0f)
                    {
                        h.lookT = 0.15f;
                        h.direct = dl < 30f && RoadClear(hp0, pp);
                        if (!h.direct && trail.Count > 0)
                        {
                            h.trailI = Mathf.Clamp(h.trailI, 0, trail.Count - 1);
                            // the furthest point of his trail it can see from here, a few ahead
                            for (int k = Mathf.Min(trail.Count - 1, h.trailI + 10); k > h.trailI; k--)
                            {
                                Vector3 tk = trail[k] - hp0; tk.y = 0f;
                                if (tk.sqrMagnitude < 900f && RoadClear(hp0, trail[k])) { h.trailI = k; break; }
                            }
                        }
                    }
                    if (!h.direct && trail.Count > 0)
                    {
                        h.trailI = Mathf.Clamp(h.trailI, 0, trail.Count - 1);
                        Vector3 t0 = trail[h.trailI] - hp0; t0.y = 0f;
                        if (t0.sqrMagnitude < 4f && h.trailI < trail.Count - 1) h.trailI++;
                        goal = trail[h.trailI];
                        onTrail = true;
                    }
                    else if (h.direct) h.trailI = trail.Count - 1;
                    Vector3 dir = goal - hp0; dir.y = 0f;
                    if (dir.sqrMagnitude > 0.0001f)
                    {
                        dir.Normalize();
                        h.transform.position += dir * hs * dt;
                        Vector3 p = h.transform.position;
                        if (!onTrail)
                        {
                            float gz = -p.z;
                            float gx = p.x;
                            if (gz > -70f) gx = Mathf.Clamp(gx, -5.4f, 5.4f);
                            else if (gz < -92f && gz > -140f) gx = Mathf.Clamp(gx, -7f, 7f);
                            p = new Vector3(gx, p.y, p.z);
                        }
                        // never into a house: slide along the wall, or stay put
                        if (InBuilding(p))
                        {
                            Vector3 px = new Vector3(p.x, p.y, hp0.z), pz = new Vector3(hp0.x, p.y, p.z);
                            p = !InBuilding(px) ? px : (!InBuilding(pz) ? pz : hp0);
                        }
                        // boxed in with nothing of his trail in sight: it comes back onto his
                        // trail some way behind him, out of the way, as a car turning in after him
                        Vector3 moved = p - hp0; moved.y = 0f;
                        if (moved.magnitude < 0.25f * hs * dt) h.stuckT += dt; else h.stuckT = 0f;
                        if (h.stuckT > 1.5f && trail.Count > 1)
                        {
                            h.stuckT = 0f;
                            int k = trail.Count - 1;
                            float back = 0f;
                            while (k > 0 && back < 32f) { back += Vector3.Distance(trail[k], trail[k - 1]); k--; }
                            p = new Vector3(trail[k].x, hp0.y, trail[k].z);
                            h.trailI = k;
                            h.lookT = 0f;
                            h.rejoins++;
                            Debug.Log("MISSION chaser rejoined his trail " + back.ToString("F0") + " m behind him");
                        }
                        h.transform.position = p;
                        h.transform.rotation = Quaternion.Euler(0f,
                            Mathf.LerpAngle(h.transform.eulerAngles.y, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, Mathf.Min(1f, dt * 5f)), 0f);
                    }
                }
                testChaserFrames++;
                if (InBuilding(h.transform.position)) testChaserWallFrames++;
                if (root.driveCar != null && dl < 4.6f)
                {
                    h.ramT -= dt;
                    if (h.ramT <= 0f)
                    {
                        h.ramT = 1.5f;
                        h.stunT = 1.2f;
                        float dmg = DiffNow.ram;
                        root.driveCar.hp = Mathf.Max(0f, root.driveCar.hp - dmg);
                        root.carSpeed *= 0.5f;
                        if (root.rig != null) root.rig.Shake(0.2f, 0.22f);
                        root.Toast("خبطوا فيك!");
                        Debug.Log("MISSION hostile ram dmg=" + dmg + " car_hp=" + root.driveCar.hp);
                    }
                }
            }
        }

        // his cars are painted per spawn, so a mission car and a hostile car can share one model
        public static void PaintBody(GameObject go, Color c)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                foreach (var mat in r.materials)
                {
                    if (mat == null) continue;
                    if (!mat.name.ToLower().Contains("body_pbr")) continue;
                    if (mat.HasProperty("baseColorFactor")) mat.SetColor("baseColorFactor", c);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
                }
            }
        }

        // ---------------------------------------------------------------- mission three
        void M3Start()
        {
            Zone3();
            strip = 0f;
            SetPhase("workshop", "روح ورشة نور وشوف أثر الحرامية");
            SetTarget(W_SHOP);
            // 1.6: Noor herself waits on the pavement by her workshop
            if (noor == null)
            {
                noor = SpawnPerson("noor", new Vector3(-7.8f, 0.16f, 36f));
                if (noor != null)
                {
                    noor.name = "noor";
                    noor.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                    var na = noor.GetComponentInChildren<Animator>();
                    if (na != null) na.Play("Idle", 0, 0f);
                }
            }
        }
        GameObject noor;

        void M3(float dt)
        {
            if (root == null || root.player == null) return;
            bool driving = m3car != null && root.driveCar == m3car;

            if (phase == "workshop")
            {
                // he came by car: say it, the column alone gave no reason why nothing happened
                if (root.player.mode == "car" && Vector3.Distance(root.player.transform.position, W_SHOP) < 9f)
                    obj = "انزل من العربية وادخل الورشة";
                else obj = "روح ورشة نور وشوف أثر الحرامية";
                if (root.player.mode == "foot" &&
                    Vector3.Distance(root.player.transform.position, W_SHOP) < 4f)
                {
                    ClearTarget();
                    timer = BASE_TIME[2] * TimeScale;
                    stripTotal = timer;
                    root.Toast("أثر كاوتش اتجاه الحواري... الحرامية فاتوا من هنا");
                    SetPhase("cut", "بتتبع الأثر...");
                    CutTo(A_START, 180f, M3Enter);
                }
                return;
            }

            if (phase == "chase")
            {
                strip += dt;
                ThiefStep(dt);
            }
            else if (phase == "yard")
            {
                strip += dt;
                if (FoesAlive() == 0)
                {
                    if (m3car != null && root.driveCar != m3car) m3car.parked = true;
                    SetPhase("drive", "العربية رجعت! اركبها واطلع من الحوش");
                    SetTarget(new Vector3(134f, 0f, 278f));
                }
            }
            else if (phase == "drive")
            {
                strip += dt;
                if (m3car == null || m3car.hp <= 0f) Fail("العربية باظت");
                else if (driving && Vector3.Distance(m3car.transform.position, new Vector3(134f, 0f, 278f)) < 5f)
                {
                    timer = -1f;
                    SetPhase("home", "رجّع العربية لنور");
                    CutTo(new Vector3(-5f, 0f, 42f), 180f, M3Home);
                }
            }
            else if (phase == "home")
            {
                if (driving && Vector3.Distance(m3car.transform.position, W_SHOP) < 6f) Succeed();
            }
        }

        void M3Home()
        {
            SetTarget(W_SHOP);
        }

        // from the save point: the thief is down, he stands at the yard's way in, the gang inside
        void M3Resume()
        {
            Zone3();
            SetPhase("cut", "راجع للحوش...");
            CutTo(new Vector3(143f, 0.2f, 262f), 0f, () =>
            {
                M3Enter();
                if (root == null || root.player == null) return;
                root.player.transform.position = new Vector3(143f, 0.2f, 262f);
                Physics.SyncTransforms();
                if (thief != null) { Kill(thief); thief = null; }
                thiefCaught = true;
                stripTotal = BASE_TIME[2] * TimeScale;
                timer = Mathf.Max(cpTimer, 45f);
                strip = Mathf.Min(cpStrip, stripTotal * 0.8f);
                ActivateFoes();
                SetPhase("yard", "اضرب الحرامية اللي بيفككوا العربية");
                if (m3car != null) SetTarget(m3car.transform.position);
            });
        }

        void M3Enter()
        {
            if (root == null || root.player == null) return;
            root.player.transform.position = A_START;
            // the capsule keeps its own copy of where he is: without this its next Move put him back
            Physics.SyncTransforms();
            if (hatchTemplate == null) { Debug.LogWarning("MISSION no hatch template"); return; }
            var go = Object.Instantiate(hatchTemplate);
            go.name = "mission_hatch";
            go.SetActive(true);
            go.transform.position = new Vector3(134f, 0f, 271f);
            go.transform.rotation = Quaternion.identity;
            PaintBody(go, new Color(0.55f, 0.1f, 0.1f));
            m3car = go.AddComponent<Car>();
            GameRoot.ShowDrivers(m3car, false);   // his to drive: nobody at the wheel
            m3car.parked = true;
            m3car.hp = 100f;

            // two thieves stripping it, one more runs
            // 1.6: the thief's gang all wear his look (the user's pick for the thief and the gang)
            MakeFoe("punk", new Vector3(131f, 0.16f, 268f), 3.4f + 0.3f * missionIdx);
            MakeFoe("punk", new Vector3(137f, 0.16f, 273f), 3.4f + 0.3f * missionIdx);

            thief = SpawnPerson("punk", new Vector3(100f, 0.16f, 226f));
            thiefWp = 1;
            thiefCaught = false;
            thiefSpeed = 5.2f + 0.25f * missionIdx;
            if (thief != null)
            {
                var ta = thief.GetComponentInChildren<Animator>();
                if (ta != null) ta.speed = 2.2f;
            }
            strip = 0f;
            SetPhase("chase", "الحق الحرامي! متسيبوش يوصل العربية");
            Debug.Log("MISSION M3 enter car=" + (m3car != null) + " thief=" + (thief != null));
        }

        void ThiefStep(float dt)
        {
            if (thief == null) return;
            int pct = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(strip / Mathf.Max(stripTotal, 1f)) * 100f), 0, 100);
            obj = "الحق الحرامي — العربية اتفككت " + Hud.ArNum(pct) + "٪";

            if (thiefCaught) obj = "مسكت الحرامي! انزل الحوش واضرب العصابة — العربية اتفككت " + Hud.ArNum(pct) + "٪";
            if (!thiefCaught)
            {
                if (thiefWp < A_PATH.Length)
                {
                    Vector3 tgt = A_PATH[thiefWp] + new Vector3(0f, 0.16f, 0f);
                    Vector3 dv = tgt - thief.transform.position;
                    Vector3 flat = new Vector3(dv.x, 0f, dv.z);
                    if (flat.magnitude < 0.5f) thiefWp++;
                    else
                    {
                        float stp = thiefSpeed * dt;
                        Vector3 p = thief.transform.position + flat.normalized * Mathf.Min(stp, flat.magnitude);
                        float segLen = Mathf.Max(flat.magnitude, 0.01f);
                        p.y = Mathf.Lerp(p.y, tgt.y, Mathf.Min(1f, stp / segLen * 1.2f));
                        thief.transform.position = p;
                        thief.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 0f);
                    }
                }
                else
                {
                    // he reached the yard and joins the strippers
                    thiefCaught = true;
                    AsFoe(thief, 3.6f);
                    Debug.Log("MISSION M3 thief reached the yard and joined");
                }

                SetTarget(thief.transform.position);
                Vector3 pp = root.player.transform.position;
                if (Vector3.Distance(thief.transform.position, pp) < 2.3f &&
                    Mathf.Abs(thief.transform.position.y - pp.y) < 2f)
                {
                    thiefCaught = true;
                    var ta = thief.GetComponentInChildren<Animator>();
                    if (ta != null) ta.speed = 0f;
                    thief.transform.rotation = Quaternion.Euler(-90f, thief.transform.eulerAngles.y, 0f);
                    thief.transform.position += new Vector3(0f, 0.3f, 0f);
                    root.Toast("مسكت الحرامي! باقي العصابة في الحوش");
                    // the column stayed on the thief lying on the roof, and nothing showed the way on
                    SetTarget(A_YARD);
                    Debug.Log("MISSION M3 thief caught at " + thief.transform.position);
                }
            }

            if (strip >= stripTotal) { Fail("العربية اتفككت"); return; }

            if (phase == "chase" && Vector3.Distance(root.player.transform.position, A_YARD) < 14f)
            {
                ActivateFoes();
                SetPhase("yard", "اضرب الحرامية اللي بيفككوا العربية");
                if (m3car != null) SetTarget(m3car.transform.position);
                SaveCheckpoint("الحوش");
            }
        }

        Npc MakeFoe(string model, Vector3 pos, float hp)
        {
            var go = SpawnPerson(model, pos);
            if (go == null) return null;
            var n = AsFoe(go, hp);
            n.st = "stand";
            return n;
        }

        Npc AsFoe(GameObject go, float hp)
        {
            var n = go.GetComponent<Npc>();
            if (n == null) n = go.AddComponent<Npc>();
            n.root = root;
            n.player = root.player.transform;
            n.hp = hp;
            n.st = "fight";
            n.ft = 10f;
            n.persistent = true;
            n.punchDmg = 4f;
            if (n.animator == null) n.animator = go.GetComponentInChildren<Animator>();
            if (root != null && !root.npcs.Contains(n)) root.npcs.Add(n);
            if (!m3foes.Contains(n)) m3foes.Add(n);
            return n;
        }

        void ActivateFoes()
        {
            foreach (var n in m3foes)
            {
                if (n == null || n.st == "down") continue;
                if (n.st == "stand") { n.st = "fight"; n.ft = 10f; }
            }
        }

        int FoesAlive()
        {
            int c = 0;
            foreach (var n in m3foes) if (n != null && n.st != "down" && n.hp > 0f) c++;
            return c;
        }

        // ---- the alley zone his _build_zone3 raises when mission three starts
        void Zone3()
        {
            if (zone3) return;
            zone3 = true;
            var wall = new Color(0.5f, 0.46f, 0.4f);
            // alley: x 98..102, walls 7 m high on both sides
            FacadeBlock(91f, 226f, 14f, 36f, 7f, 21);
            FacadeBlock(109f, 226f, 14f, 36f, 7f, 22);
            // yard behind the alley, a low side wall so the way on is clear
            FacadeBlock(90f, 262f, 10f, 20f, 6f, 23);
            // roof block: rooftop at y = 5, reached by a ramp from the ground
            FacadeBlock(123f, 254f, 30f, 12f, 5f, 24);
            // each ramp ends flush on the roof's edge (x 108 and x 138): the old ones met the
            // wall 0.8 m below the roof on the way up, too high to step, and left a 1 m gap
            // on the way down
            Ramp(new Vector3(102f, 0f, 254f), new Vector3(108f, 5f, 254f), 3f);
            Ramp(new Vector3(144f, 0f, 254f), new Vector3(138f, 5f, 254f), 3f);
            // parapet rails to read as rooftops
            for (int i = 0; i < 7; i++)
                Solid(new Vector3(110f + i * 4.5f, 5.35f, 259.6f), new Vector3(3.6f, 0.7f, 0.2f), new Color(0.5f, 0.45f, 0.38f));
            // yard: floor mark, crates, wall
            Solid(new Vector3(134f, 0.03f, 270f), new Vector3(22f, 0.06f, 18f), new Color(0.42f, 0.38f, 0.32f));
            foreach (var cp in new[] { new Vector3(124f, 0.6f, 266f), new Vector3(125.5f, 0.6f, 266f), new Vector3(144f, 0.6f, 274f) })
                Solid(cp, Vector3.one * 1.2f, new Color(0.5f, 0.36f, 0.2f));
            var wc = new Color(0.55f, 0.5f, 0.42f);
            Solid(new Vector3(134f, 1.5f, 280.5f), new Vector3(22f, 3f, 0.5f), wc);
            Solid(new Vector3(122.75f, 1.5f, 270f), new Vector3(0.5f, 3f, 22f), wc);
            Solid(new Vector3(145.25f, 1.5f, 275f), new Vector3(0.5f, 3f, 12f), wc);
            NightLight(new Vector3(100f, 6f, 225f), new Color(1f, 0.85f, 0.6f), 2f, 14f);
            NightLight(new Vector3(134f, 6f, 268f), new Color(1f, 0.85f, 0.6f), 2.4f, 18f);
            Debug.Log("MISSION zone3 built (alley, rooftop run, yard)");
        }

        GameObject Solid(Vector3 c, Vector3 size, Color col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "z3";
            go.transform.position = c;
            go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Standard"));
            mat.color = col;
            mr.material = mat;
            return go;
        }

        // _facade_block from main.gd: a wall box in one of three plaster colours, with his
        // facade texture on all four sides above the 4.2 m ground floor.
        // (cx, cz) are Unity coordinates: the Godot z with its sign flipped.
        void FacadeBlock(float cx, float cz, float w, float d, float h, int seed)
        {
            Color[] walls = { new Color(0.72f, 0.64f, 0.5f), new Color(0.66f, 0.58f, 0.46f), new Color(0.6f, 0.56f, 0.5f) };
            Color[] shuts = { new Color(0.18f, 0.4f, 0.32f), new Color(0.4f, 0.26f, 0.15f), new Color(0.2f, 0.38f, 0.5f) };
            Color wallc = walls[seed % 3];
            Color trim = new Color(0.42f, 0.34f, 0.24f);
            Solid(new Vector3(cx, h * 0.5f, cz), new Vector3(w, h, d), wallc * 0.9f);
            if (h <= 4.2f) return;
            int floors = Mathf.Max(2, Mathf.RoundToInt((h - 4.2f) / 3f));
            var tex = MakeFacade(wallc, trim, shuts[seed % 3], seed * 7 + 3);
            float midy = 4.2f + (h - 4.2f) * 0.5f;
            float fh = h - 4.2f;
            FacadeQuad(new Vector3(cx, midy, cz - d * 0.5f - 0.02f), new Vector2(w, fh), tex, new Vector2(w / 6f, floors), new Vector3(0, 0, -1));
            FacadeQuad(new Vector3(cx, midy, cz + d * 0.5f + 0.02f), new Vector2(w, fh), tex, new Vector2(w / 6f, floors), new Vector3(0, 0, 1));
            FacadeQuad(new Vector3(cx - w * 0.5f - 0.02f, midy, cz), new Vector2(d, fh), tex, new Vector2(d / 6f, floors), new Vector3(-1, 0, 0));
            FacadeQuad(new Vector3(cx + w * 0.5f + 0.02f, midy, cz), new Vector2(d, fh), tex, new Vector2(d / 6f, floors), new Vector3(1, 0, 0));
        }

        void FacadeQuad(Vector3 pos, Vector2 size, Texture2D tex, Vector2 uv, Vector3 outward)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "z3_facade";
            var c = go.GetComponent<Collider>();
            if (c != null) Kill(c);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(-outward);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var mat = new Material(Shader.Find("Standard"));
            mat.mainTexture = tex;
            mat.mainTextureScale = uv;
            mat.SetFloat("_Glossiness", 0.05f);
            mat.SetFloat("_Metallic", 0f);
            go.GetComponent<MeshRenderer>().material = mat;
        }

        static void FillRect(Color32[] px, int W, int H, int x, int y, int w, int h, Color col)
        {
            Color32 c = col;
            for (int yy = y; yy < y + h && yy < H; yy++)
            {
                if (yy < 0) continue;
                int row = (H - 1 - yy) * W;       // his image rows run top down
                for (int xx = x; xx < x + w && xx < W; xx++)
                    if (xx >= 0) px[row + xx] = c;
            }
        }

        // make_facade in main.gd, rect for rect. Godot's random stream is not reproducible
        // here, so the scatter of plaster streaks and the window styles differ per seed,
        // but every size, position and colour rule is his.
        static Texture2D MakeFacade(Color wall, Color trim, Color shutter, int seed)
        {
            const int W = 256, H = 128;
            var px = new Color32[W * H];
            FillRect(px, W, H, 0, 0, W, H, wall);
            var r = new System.Random(seed);
            for (int i = 0; i < 500; i++)
            {
                int x = r.Next(W), y = r.Next(H);
                float dk = 0.03f + (float)r.NextDouble() * 0.09f;
                FillRect(px, W, H, x, y, r.Next(2, 17), r.Next(1, 6), wall * (1f - dk));
            }
            FillRect(px, W, H, 0, H - 14, W, 14, trim);
            FillRect(px, W, H, 0, H - 14, W, 3, trim * 0.65f);
            for (int k = 0; k < 2; k++)
            {
                int wx = 28 + k * 128;
                Color tl = trim + (Color.white - trim) * 0.15f;
                FillRect(px, W, H, wx - 3, 10, 62, 88, tl);
                FillRect(px, W, H, wx, 13, 56, 82, new Color(0.06f, 0.08f, 0.09f));
                int v = r.Next(4);
                if (v == 0)
                {
                    for (int yy = 13; yy < 93; yy += 7) FillRect(px, W, H, wx, yy, 56, 4, shutter);
                }
                else if (v == 1)
                {
                    FillRect(px, W, H, wx, 13, 26, 82, shutter * 0.9f);
                    FillRect(px, W, H, wx + 30, 13, 24, 46, new Color(0.86f, 0.83f, 0.76f));
                }
                else if (v == 2)
                {
                    FillRect(px, W, H, wx, 13, 56, 82, new Color(0.28f, 0.36f, 0.44f));
                    FillRect(px, W, H, wx, 13, 56, 20, new Color(0.5f, 0.6f, 0.68f));
                }
                else
                {
                    FillRect(px, W, H, wx, 13, 56, 82, new Color(0.12f, 0.1f, 0.08f));
                    FillRect(px, W, H, wx + 8, 60, 22, 30, new Color(0.55f, 0.2f, 0.15f));
                }
                int bx = wx - 8;
                FillRect(px, W, H, bx, H - 36, 72, 3, new Color(0.1f, 0.1f, 0.1f));
                for (int q = 0; q < 9; q++) FillRect(px, W, H, bx + q * 8 + 2, H - 33, 2, 19, new Color(0.1f, 0.1f, 0.1f));
                if (r.Next(3) == 0)
                {
                    FillRect(px, W, H, wx + 62, 28, 22, 18, new Color(0.8f, 0.8f, 0.78f));
                    FillRect(px, W, H, wx + 64, 34, 18, 3, new Color(0.4f, 0.4f, 0.4f));
                }
            }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true);
            t.SetPixels32(px);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Bilinear;
            t.Apply(true);
            return t;
        }

        void Ramp(Vector3 a, Vector3 b, float width)
        {
            float len = Vector3.Distance(a, b);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "z3_ramp";
            go.transform.localScale = new Vector3(width, 0.3f, len);
            go.transform.position = (a + b) * 0.5f - new Vector3(0f, 0.15f, 0f);
            go.transform.rotation = Quaternion.LookRotation(b - new Vector3(0f, 0.15f, 0f) - go.transform.position);
            var mr = go.GetComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(0.5f, 0.46f, 0.4f);
            mr.material = mat;
        }

        void NightLight(Vector3 p, Color col, float energy, float range)
        {
            var go = new GameObject("z3_light");
            go.transform.position = p;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = energy * 1.5f;
            l.shadows = LightShadows.None;
        }

        // ---- his cut_to: fade out, move the player, fade back in
        void CutTo(Vector3 pos, float yaw, System.Action after)
        {
            cutActive = true;
            fadePhase = 0;
            fade = 0f;
            cutPos = pos;
            cutYaw = yaw;
            cutCb = after;
        }

        void FadeStep(float dt)
        {
            if (!cutActive)
            {
                if (hud != null && hud.st.m_fade != 0f) hud.st.m_fade = 0f;
                return;
            }
            if (fadePhase == 0)
            {
                fade = Mathf.Min(1f, fade + dt * 3f);
                if (fade >= 1f)
                {
                    if (root != null && root.player != null)
                    {
                        if (root.driveCar != null)
                        {
                            root.driveCar.transform.position = cutPos;
                            root.driveCar.transform.rotation = Quaternion.Euler(0f, cutYaw, 0f);
                            root.carSpeed = 0f;
                        }
                        root.player.transform.position = cutPos;
                        // the capsule keeps its own copy of where he is: without this its next Move put him back
                        Physics.SyncTransforms();
                        // behind the heading: rig yaw is the negative of a Unity heading. Godot's
                        // "cam_yaw = rotation + PI" carried over unchanged put the camera in front.
                        if (root.rig != null) root.rig.yaw = -cutYaw * Mathf.Deg2Rad;
                    }
                    fadePhase = 1;
                    if (cutCb != null) { var cb = cutCb; cutCb = null; cb(); }
                }
            }
            else
            {
                fade = Mathf.Max(0f, fade - dt * 2.5f);
                if (fade <= 0f) cutActive = false;
            }
            if (hud != null) hud.st.m_fade = fade;
        }

        // ---------------------------------------------------------------- mission four
        void M4Night()
        {
            Zone4();
            if (tod != null)
            {
                savedTod = tod.tod;
                savedTodFixed = tod.fixedTod;
                tod.tod = 0.93f;
                tod.fixedTod = true;
                tod.Apply();
            }
        }

        // from the save point: the ledger in his hand, standing at the storeroom table
        void M4Resume()
        {
            M4Night();
            haveItem = false;
            detect = 0f;
            SetPhase("cut", "راجع للمخزن...");
            CutTo(W_START, 180f, () =>
            {
                M4Enter();
                if (root == null || root.player == null) return;
                root.player.transform.position = new Vector3(159.6f, 0.05f, 254.6f);
                Physics.SyncTransforms();
                haveItem = true;
                if (ledger != null) ledger.SetActive(false);
                if (ledgerGlow != null) ledgerGlow.SetActive(false);
                timer = Mathf.Max(cpTimer, 60f);
                detect = 0f;
                SetPhase("escape", "اخرج من البيت بالدفتر من غير ما حد يشوفك");
                SetTarget(W_EXIT);
            });
        }

        void M4Start()
        {
            M4Night();
            haveItem = false;
            detect = 0f;
            SetPhase("cut", "الفرح...");
            CutTo(W_START, 180f, M4Enter);
        }

        void M4Enter()
        {
            if (root == null || root.player == null) return;
            root.player.transform.position = W_START;
            // the capsule keeps its own copy of where he is: without this its next Move put him back
            Physics.SyncTransforms();

            // guests dancing in the lane, busy
            string[] models = { "Remy", "Kate", "Megan", "Alex", "worker", "casual_2" };
            for (int i = 0; i < 16; i++)
            {
                float gx = 185f + Mathf.Repeat(i * 2.9f, 10f);
                float gz = 256f + (i % 8) * 3.2f;
                var g = SpawnPerson(models[i % models.Length], new Vector3(gx, 0.16f, gz));
                if (g == null) continue;
                g.transform.rotation = Quaternion.Euler(0f, i * 63f, 0f);
                var ga = g.GetComponentInChildren<Animator>();
                if (ga != null) ga.speed = 1f + 0.4f * (i % 3);
                guests.Add(g);
            }

            // the ledger glowing in the storeroom
            ledger = Solid(W_LEDGER, new Vector3(0.5f, 0.12f, 0.7f), new Color(0.75f, 0.1f, 0.1f));
            ledger.name = "ledger";
            var lm = new Material(Shader.Find("Standard"));
            lm.color = new Color(1f, 0.2f, 0.15f);
            lm.EnableKeyword("_EMISSION");
            lm.SetColor("_EmissionColor", new Color(1f, 0.2f, 0.15f) * 1.6f);
            ledger.GetComponent<MeshRenderer>().material = lm;
            var lc = ledger.GetComponent<Collider>();
            if (lc != null) Kill(lc);
            ledgerGlow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ledgerGlow.name = "ledger_glow";
            var lgc = ledgerGlow.GetComponent<Collider>();
            if (lgc != null) Kill(lgc);
            ledgerGlow.transform.position = new Vector3(W_LEDGER.x, 0.06f, W_LEDGER.z);
            ledgerGlow.transform.localScale = new Vector3(1.8f, 0.03f, 1.8f);
            var lgs = Shader.Find("Game/Glow");
            if (lgs == null) lgs = Shader.Find("Sprites/Default");
            var lgm = new Material(lgs);
            lgm.color = new Color(1f, 0.3f, 0.2f, 0.55f);
            if (lgm.HasProperty("_Emission")) { lgm.SetColor("_Emission", new Color(1f, 0.2f, 0.15f)); lgm.SetFloat("_Energy", 1.5f); }
            ledgerGlow.GetComponent<MeshRenderer>().material = lgm;

            // guards: patrol loops with a view cone
            var routes = new Vector3[][]
            {
                new[] { new Vector3(170f, 0.16f, 258f), new Vector3(170f, 0.16f, 280f) },
                new[] { new Vector3(156f, 0.16f, 282f), new Vector3(168f, 0.16f, 282f), new Vector3(168f, 0.16f, 264f), new Vector3(156f, 0.16f, 264f) },
                new[] { new Vector3(162f, 0.16f, 256f), new Vector3(172f, 0.16f, 256f) },
            };
            int ng = 2 + (missionIdx >= 3 ? 1 : 0);
            for (int k = 0; k < ng; k++)
            {
                var gn = SpawnPerson("guard", routes[k][0]);   // 1.6: the pasha's guards
                if (gn == null) continue;
                var ga2 = gn.GetComponentInChildren<Animator>();
                if (ga2 != null) ga2.speed = 1f;
                guards.Add(new Guard
                {
                    node = gn,
                    route = routes[k],
                    wp = 1,
                    speed = 1.7f + 0.1f * missionIdx,
                    range = 10f + missionIdx * 0.5f
                });
                MakeCone(guards[guards.Count - 1]);
            }
            if (root != null) root.Toast("الأصفر اللي على الأرض هو اللي الحارس شايفه، لو دخلته هيحمر");

            timer = BASE_TIME[3] * TimeScale;
            SetPhase("sneak", "ادخل بيت الباشا زكي من غير ما حد يشوفك");
            SetTarget(W_GATE);
            Debug.Log("MISSION M4 enter guests=" + guests.Count + " guards=" + guards.Count);
        }

        void M4(float dt)
        {
            if (root == null || root.player == null) return;
            Vector3 pp = root.player.transform.position;

            // guard patrol and their view cone
            float seenBy = 0f;
            foreach (var g in guards)
            {
                if (g.node == null) continue;
                Vector3 tgt = g.route[g.wp % g.route.Length];
                Vector3 dv = tgt - g.node.transform.position;
                dv.y = 0f;
                if (dv.magnitude < 0.4f) g.wp = (g.wp + 1) % g.route.Length;
                else
                {
                    g.node.transform.position += dv.normalized * g.speed * dt;
                    g.node.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(dv.x, dv.z) * Mathf.Rad2Deg, 0f);
                }
                Vector3 toP = pp - g.node.transform.position;
                toP.y = 0f;
                float dist = toP.magnitude;
                Vector3 fwd = new Vector3(Mathf.Sin(g.node.transform.eulerAngles.y * Mathf.Deg2Rad), 0f,
                                          Mathf.Cos(g.node.transform.eulerAngles.y * Mathf.Deg2Rad));
                float rng = g.range;
                if (root.player.mode == "foot" && root.player.attackT > 0f) rng *= 1.6f;
                else if ((root.pad != null && root.pad.move.magnitude > 0.85f) || root.player.runToggle) rng *= 1.25f;
                bool sees = false;
                if (dist < rng && dist > 0.01f && Vector3.Dot(fwd, toP.normalized) > 0.5f && pp.y < 3f)
                {
                    if (LineClear(g.node.transform.position + new Vector3(0f, 1.55f, 0f), pp + new Vector3(0f, 1.1f, 0f)))
                    {
                        sees = true;
                        seenBy = Mathf.Max(seenBy, Mathf.Clamp((rng - dist) / rng + 0.25f, 0.2f, 1f));
                    }
                }
                DrawCone(g, fwd, rng, sees);
            }
            if (seenBy > 0f && testBlind) { testSeenTicks++; seenBy = 0f; }
            if (seenBy > 0f) detect = Mathf.Min(1f, detect + dt * 0.9f * seenBy);
            else detect = Mathf.Max(0f, detect - dt * 0.35f);
            if (detect >= 1f) { Fail("اتشافت!"); return; }

            if (phase == "sneak")
            {
                if (Vector3.Distance(pp, W_GATE) < 3f || pp.x < 175f)
                {
                    SetPhase("ledger", "هات الدفتر من المخزن — العلامة الحمرا");
                    SetTarget(W_LEDGER);
                }
            }
            else if (phase == "ledger")
            {
                // flat distance: the ledger lies on the table, he reaches it from the table's edge
                Vector2 dl2 = new Vector2(pp.x - W_LEDGER.x, pp.z - W_LEDGER.z);
                if (dl2.magnitude < 2.2f)
                {
                    haveItem = true;
                    if (ledger != null) ledger.SetActive(false);
                    if (ledgerGlow != null) ledgerGlow.SetActive(false);
                    root.Toast("خدت الدفتر!");
                    SaveCheckpoint("الدفتر معاك");
                    Debug.Log("MISSION M4 ledger taken detect=" + detect);
                    SetPhase("escape", "اخرج من البيت بالدفتر من غير ما حد يشوفك");
                    SetTarget(W_EXIT);
                }
            }
            else if (phase == "escape")
            {
                if (pp.x > 186f && Vector3.Distance(pp, W_EXIT) < 4f)
                {
                    Debug.Log("MISSION M4 escaped unseen detect_end=" + detect);
                    SetPhase("cut", "");
                    CutTo(new Vector3(Hub.x - 3f, 0.16f, Hub.z - 2f), 0f, M4Done);
                }
            }
        }

        // the view cone on the ground: 120 degrees wide like the sight test, as far as the guard
        // sees right now (further when he runs or fights), cut short where a wall stands
        const int ConeRays = 20;
        static readonly Color ConeCalm = new Color(1f, 0.86f, 0.2f, 0.2f);
        static readonly Color ConeSeen = new Color(1f, 0.12f, 0.08f, 0.38f);

        void MakeCone(Guard g)
        {
            var go = new GameObject("guard_cone");
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var sh = Shader.Find("Game/Glow");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            g.coneMat = new Material(sh);
            g.coneMat.color = ConeCalm;
            mr.sharedMaterial = g.coneMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            g.coneMesh = new Mesh();
            g.coneMesh.name = "guard_cone";
            g.coneMesh.MarkDynamic();
            g.coneV = new Vector3[ConeRays + 2];
            var tri = new int[ConeRays * 3];
            for (int k = 0; k < ConeRays; k++) { tri[k * 3] = 0; tri[k * 3 + 1] = k + 1; tri[k * 3 + 2] = k + 2; }
            g.coneMesh.vertices = g.coneV;
            g.coneMesh.triangles = tri;
            mf.sharedMesh = g.coneMesh;
            g.cone = go;
        }

        void DrawCone(Guard g, Vector3 fwd, float rng, bool sees)
        {
            if (g.cone == null || g.node == null) return;
            Vector3 gp = g.node.transform.position;
            Vector3 eye = gp + new Vector3(0f, 1.2f, 0f);
            g.cone.transform.position = new Vector3(gp.x, 0.07f, gp.z);
            g.cone.transform.rotation = Quaternion.identity;
            float yaw0 = Mathf.Atan2(fwd.x, fwd.z);
            g.coneV[0] = Vector3.zero;
            for (int k = 0; k <= ConeRays; k++)
            {
                float a = yaw0 + Mathf.Lerp(-60f, 60f, k / (float)ConeRays) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float len = rng;
                RaycastHit hit;
                if (Physics.Raycast(eye, dir, out hit, rng) && hit.collider != null &&
                    !(root.player != null && hit.collider.transform.IsChildOf(root.player.transform)) &&
                    !hit.collider.transform.IsChildOf(g.node.transform))
                    len = hit.distance;
                g.coneV[k + 1] = dir * len;
            }
            g.coneMesh.vertices = g.coneV;
            g.coneMesh.RecalculateBounds();
            g.coneMat.color = sees ? ConeSeen : ConeCalm;
        }

        // is the straight line between two points clear of the compound walls?
        bool LineClear(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            RaycastHit hit;
            if (!Physics.Raycast(a, d / len, out hit, len)) return true;
            if (root != null && root.player != null && hit.collider != null &&
                hit.collider.transform.IsChildOf(root.player.transform)) return true;
            return false;
        }

        void M4Done()
        {
            if (tod != null && !savedTodFixed)
            {
                tod.fixedTod = false;
                tod.tod = savedTod;
                tod.Apply();
            }
            else if (tod != null)
            {
                tod.tod = savedTod;
                tod.fixedTod = savedTodFixed;
                tod.Apply();
            }
            Succeed();
        }

        // the frame check builds a zone without a mission running, so its geometry can be seen
        public void SpawnWeddingForShot()
        {
            Zone4();
            M4Enter();
        }

        // where the guards actually are, so the compound frame can look at them
        public int GuardCount { get { return guards.Count; } }
        // the play-test: how many guards have a view cone with something in it
        public int TestCones
        {
            get
            {
                int n = 0;
                foreach (var g in guards)
                    if (g.cone != null && g.coneMesh != null && g.coneMesh.bounds.size.sqrMagnitude > 1f) n++;
                return n;
            }
        }
        public Vector3 GuardPos(int i)
        {
            if (i < 0 || i >= guards.Count || guards[i].node == null) return Vector3.zero;
            return guards[i].node.transform.position;
        }

        public void BuildZoneForShot(int i)
        {
            if (i == 3) Zone3();
            else Zone4();
        }

        // ---- the wedding lane and Zaki's compound, his _build_zone4
        void Zone4()
        {
            if (zone4) return;
            zone4 = true;
            Solid(new Vector3(190f, -0.02f, 250f), new Vector3(16f, 0.04f, 76f), new Color(0.24f, 0.23f, 0.22f));

            var lampCols = new[] {
                new Color(0.9f, 0.2f, 0.2f), new Color(0.95f, 0.8f, 0.2f),
                new Color(0.2f, 0.7f, 0.4f), new Color(0.9f, 0.4f, 0.7f) };
            int bi = 0;
            for (int gz = -284; gz < -214; gz += 6, bi++)
            {
                float z = -gz;
                Solid(new Vector3(181f, 3f, z), new Vector3(0.14f, 6f, 0.14f), new Color(0.3f, 0.3f, 0.32f));
                Solid(new Vector3(199f, 3f, z), new Vector3(0.14f, 6f, 0.14f), new Color(0.3f, 0.3f, 0.32f));
                Solid(new Vector3(190f, 5.8f, z), new Vector3(18f, 0.07f, 0.07f), new Color(0.25f, 0.2f, 0.2f));
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "bulb";
                var bc = bulb.GetComponent<Collider>();
                if (bc != null) Kill(bc);
                bulb.transform.position = new Vector3(190f, 5.5f, z);
                bulb.transform.localScale = Vector3.one * 0.56f;
                var bmat = new Material(Shader.Find("Standard"));
                bmat.color = lampCols[bi % 4];
                bmat.EnableKeyword("_EMISSION");
                bmat.SetColor("_EmissionColor", lampCols[bi % 4] * 2.2f);
                bulb.GetComponent<MeshRenderer>().material = bmat;
                if (bi % 2 == 0) NightLight(new Vector3(190f, 5f, z), lampCols[bi % 4], 2.2f, 12f);
            }

            // kosha stage and tent
            Solid(new Vector3(190f, 0.4f, 236f), new Vector3(9f, 0.8f, 5f), new Color(0.55f, 0.12f, 0.15f));
            Solid(new Vector3(190f, 2.4f, 238.4f), new Vector3(9f, 4f, 0.3f), new Color(0.9f, 0.75f, 0.25f));
            for (int i = 0; i < 5; i++)
                Solid(new Vector3(184.4f + i * 2.6f, 0.42f, 224f), Vector3.one * 1.3f, new Color(0.85f, 0.82f, 0.75f));

            // Zaki's house: compound wall, storeroom at the back
            var wc = new Color(0.62f, 0.56f, 0.46f);
            // the street wall, with the doorway his comment promised and never cut: the wall ran
            // whole from z 250 to 290, so nobody could get into the house and mission four could
            // not be finished. The gap is 4 m at the gate, z 264 to 268.
            Solid(new Vector3(176f, 1.7f, 257f), new Vector3(0.5f, 3.4f, 14f), wc);
            Solid(new Vector3(176f, 1.7f, 279f), new Vector3(0.5f, 3.4f, 22f), wc);
            Solid(new Vector3(176f, 3.25f, 266f), new Vector3(0.6f, 0.3f, 4.2f), new Color(0.42f, 0.34f, 0.24f));
            Solid(new Vector3(160f, 1.7f, 290f), new Vector3(32f, 3.4f, 0.5f), wc);
            Solid(new Vector3(144f, 1.7f, 270f), new Vector3(0.5f, 3.4f, 40f), wc);
            Solid(new Vector3(160f, 1.7f, 250f), new Vector3(32f, 3.4f, 0.5f), wc);
            var sc = new Color(0.45f, 0.4f, 0.34f);
            Solid(new Vector3(155f, 1.6f, 262f), new Vector3(10f, 3.2f, 0.4f), sc);
            Solid(new Vector3(155f, 1.6f, 252f), new Vector3(10f, 3.2f, 0.4f), sc);
            Solid(new Vector3(150f, 1.6f, 257f), new Vector3(0.4f, 3.2f, 10f), sc);
            Solid(new Vector3(160f, 1.6f, 259.5f), new Vector3(0.4f, 3.2f, 5f), sc);
            Solid(new Vector3(155f, 3.3f, 257f), new Vector3(10.4f, 0.3f, 10.4f), new Color(0.4f, 0.36f, 0.3f));
            foreach (var sp in new[] {
                new Vector3(152.5f, 0.5f, 259f), new Vector3(153.8f, 0.5f, 259f), new Vector3(152.5f, 0.5f, 254f) })
                Solid(sp, Vector3.one, new Color(0.7f, 0.62f, 0.45f));
            Solid(new Vector3(W_LEDGER.x, 0.24f, W_LEDGER.z), new Vector3(1.2f, 0.48f, 0.9f), new Color(0.36f, 0.25f, 0.16f));
            foreach (var cp in new[] {
                new Vector3(166f, 0.7f, 272f), new Vector3(168f, 0.7f, 272f), new Vector3(158f, 0.7f, 276f),
                new Vector3(150f, 0.7f, 268f), new Vector3(168f, 0.7f, 258f) })
                Solid(cp, new Vector3(1.8f, 1.4f, 1.8f), new Color(0.48f, 0.33f, 0.2f));
            NightLight(new Vector3(158f, 3f, 256f), new Color(1f, 0.8f, 0.5f), 1.4f, 7f);
            NightLight(new Vector3(162f, 4f, 272f), new Color(1f, 0.85f, 0.6f), 1.8f, 12f);
            Debug.Log("MISSION zone4 built (wedding lane, compound, storeroom)");
        }

        // ---------------------------------------------------------------- mission five
        void M5Start()
        {
            if (sedanTemplate == null) { Debug.LogWarning("MISSION no sedan template"); return; }
            var go = Object.Instantiate(sedanTemplate);
            go.name = "mission_sedan5";
            go.SetActive(true);
            go.transform.position = new Vector3(4.8f, 0f, -53f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            PaintBody(go, new Color(0.16f, 0.2f, 0.3f));
            m5car = go.AddComponent<Car>();
            GameRoot.ShowDrivers(m5car, false);   // his to drive: nobody at the wheel
            m5car.parked = true;
            m5car.hp = 100f;
            chaseI = 0;
            zakiDown = false;
            SetPhase("board", "اركب العربية بسرعة!");
            SetTarget(go.transform.position);
        }

        void M5(float dt)
        {
            if (root == null || root.player == null) return;
            if (phase != "confront" && phase != "choice" && (m5car == null || m5car.hp <= 0f))
            {
                Fail("العربية باظت");
                return;
            }
            bool driving = m5car != null && root.driveCar == m5car;

            if (phase == "board")
            {
                if (driving)
                {
                    timer = BASE_TIME[4] * TimeScale;
                    // Zaki's cars come in behind and block the avenue ahead
                    int nChase = 2 + missionIdx / 2;
                    for (int i = 0; i < nChase; i++)
                        HostileCar(new Vector3(-2f + i * 3.5f, 0f, -(66f + i * 9f)), 180f, "chase", DiffNow.chaserSpd);
                    HostileCar(new Vector3(-3f, 0f, 40f), 0f, "block", DiffNow.chaserSpd);
                    root.heat = 2f;
                    root.stars = 2;
                    root.Toast("الباشا زكي بعت رجالته!");
                    Debug.Log("MISSION M5 chasers=" + nChase + " speed=" + DiffNow.chaserSpd + " stars=" + root.stars);
                    M5Next();
                }
                return;
            }

            if (phase == "drive")
            {
                if (driving && Vector3.Distance(m5car.transform.position, CHASE_PTS[chaseI]) < 9f)
                {
                    Debug.Log("MISSION M5 checkpoint " + (chaseI + 1) + "/" + CHASE_PTS.Length + " car_hp=" + m5car.hp);
                    chaseI++;
                    if (chaseI >= CHASE_PTS.Length) M5Confront();
                    else M5Next();
                    if (chaseI == 4) SaveCheckpoint("الكورنيش");
                }
            }
            else if (phase == "confront")
            {
                if (zakiDown || (FoesAlive() == 0 && tPhase > 1f))
                {
                    zakiDown = true;
                    timer = -1f;
                    ClearTarget();
                    SetPhase("choice", "سيد، اختار: تفضل مع المعلم ولا تبدأ صفحة جديدة؟");
                    state = "choice";
                    Debug.Log("MISSION M5 Zaki down, choice offered");
                }
            }
        }

        void M5Next()
        {
            SetPhase("drive", CHASE_LABELS[chaseI] + " — اهرب من رجالة الباشا زكي");
            SetTarget(CHASE_PTS[chaseI]);
        }

        // from the save point: in the car at the corniche, Zaki's cars behind him in the street
        void M5Resume()
        {
            M5Start();
            if (m5car == null || root == null || root.player == null) return;
            Vector3 at = CHASE_PTS[3];
            m5car.transform.position = at;
            m5car.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            m5car.hp = Mathf.Max(cpHp, 50f);
            root.player.transform.position = at + new Vector3(0f, 0.05f, 0f);
            Physics.SyncTransforms();
            root.EnterCar(m5car);
            timer = Mathf.Max(cpTimer, 45f);
            int nChase = 2 + missionIdx / 2;
            // two lanes of the street, one behind the other: four abreast put the last car in a house
            for (int i = 0; i < nChase; i++)
                HostileCar(new Vector3(i % 2 == 0 ? -2.2f : 2.2f, 0f, 52f - i * 8f), 0f, "chase", DiffNow.chaserSpd);
            root.heat = 2f;
            root.stars = 2;
            chaseI = 4;
            M5Next();
            Debug.Log("MISSION M5 resumed at the corniche car_hp=" + m5car.hp);
        }

        void M5Confront()
        {
            // the chasers stop, Zaki's car blocks the deck, and it is on foot from here
            foreach (var h in hostiles) if (h != null) h.role = "idle";
            if (sedanTemplate != null)
            {
                var zc = Object.Instantiate(sedanTemplate);
                zc.name = "zaki_car";
                zc.SetActive(true);
                zc.transform.position = new Vector3(0f, 0f, 128f);
                zc.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                PaintBody(zc, new Color(0.05f, 0.05f, 0.06f));
                var zcc = zc.AddComponent<Car>();
                zcc.parked = true;
                zcc.hp = 100f;
                zakiCar = zc;
            }
            var zaki = MakeFoe("pasha", new Vector3(2f, 0.16f, 124f), 6f + missionIdx);
            if (zaki != null) { zaki.st = "fight"; zaki.ft = 10f; }
            var zakiGoon = MakeFoe("guard", new Vector3(-2f, 0.16f, 126f), 3f);
            if (zakiGoon != null) { zakiGoon.st = "fight"; zakiGoon.ft = 10f; }
            root.heat = 0f;
            root.stars = 0;
            ClearTarget();
            SetPhase("confront", "الباشا زكي قدامك على الكوبري! اضربه");
            root.Toast("نزّل من العربية وواجه الباشا زكي!");
            Debug.Log("MISSION M5 confrontation");
        }

        public void Choose(int c)
        {
            if (state != "choice") return;
            if (root != null) root.missionChoice = c == 0 ? "stay" : "newpage";
            if (c == 0) Succeed("سيد فضل مع المعلم صقر. الحارة لسه بتاعته، والدفتر اتحرق.");
            else Succeed("سيد مشي وفتح صفحة جديدة. الدفتر راح للنيابة والحارة اتغيرت.");
            Debug.Log("MISSION CHOICE n=5 choice=" + (c == 0 ? "stay" : "newpage"));
        }

        // his tap(): the choice buttons and the two fail buttons take a direct tap
        public bool Tap(Vector2 canvas)
        {
            float w = hud != null ? hud.screenW : 1280f, h = hud != null ? hud.screenH : 720f;
            if (state == "choice")
            {
                var r0 = new Rect(w * 0.5f - 330f, h * 0.5f + 10f, 310f, 84f);
                var r1 = new Rect(w * 0.5f + 20f, h * 0.5f + 10f, 310f, 84f);
                if (r0.Contains(canvas)) Choose(0);
                else if (r1.Contains(canvas)) Choose(1);
                return true;
            }
            if (state == "failed")
            {
                var r0 = new Rect(w * 0.5f - 330f, h * 0.5f + 40f, 310f, 76f);
                var r1 = new Rect(w * 0.5f + 20f, h * 0.5f + 40f, 310f, 76f);
                if (r0.Contains(canvas)) Retry();
                else if (r1.Contains(canvas)) QuitMission();
                return true;
            }
            return false;
        }

        public void Succeed(string extra = "")
        {
            if (state != "active" && state != "choice") return;
            int i = cur;
            if (root != null) root.cash += pay; Sfx.Cash();
            missionIdx = Mathf.Max(missionIdx, i + 1);
            cpMission = -1;
            savedCp = -1;
            if (root != null) root.SaveGame();   // his succeed(): m.save_game()
            state = "success";
            banner = "نجحت المهمة  +" + Hud.ArNum(pay) + " ج";
            bannerT = 5f;
            endingText = extra;
            ClearTarget();
            Debug.Log("MISSION SUCCESS n=" + (i + 1) + " payout=" + pay + " mission_idx=" + missionIdx);
        }

        void FinishSuccess()
        {
            Cleanup();
            state = missionIdx < 5 ? "idle" : "ended";
            cur = -1;
            title = "";
            obj = "";
            timer = -1f;
        }

        public void Fail(string reason)
        {
            if (state != "active") return;
            state = "failed";
            failReason = reason;
            ClearTarget();
            Debug.Log("MISSION FAIL n=" + (cur + 1) + " reason=[" + reason + "] phase=" + phase);
            Narration.Raise("mission_failed", NarrClip("fail"));
        }

        public void Retry()
        {
            if (state != "failed") return;
            int i = cur;
            bool fromCp = HasCheckpoint;
            Cleanup();
            state = "idle";
            Begin(i, fromCp);
        }

        // the menu starts a mission from any state but a running one
        public void ResetIdle()
        {
            if (state == "active") return;
            Cleanup();
            state = "idle";
            cur = -1;
            title = "";
            obj = "";
        }

        public void RefreshGiver()
        {
            bool vis = GiverActive();
            if (ring != null && ring.activeSelf != vis) ring.SetActive(vis);
            if (beam != null && beam.activeSelf != vis) beam.SetActive(vis);
        }

        public void QuitMission()
        {
            int i = cur;
            // the save point stays: quitting to the menu is not giving up on it
            
            Cleanup();
            state = "idle";
            cur = -1;
            title = "";
            obj = "";
            if (root != null && root.player != null)
            {
                if (root.driveCar != null) root.ExitCar();
                root.player.transform.position = Hub + new Vector3(-3f, 0.16f, 2f);
                // the capsule keeps its own copy of where he is: without this its next Move put him back
                Physics.SyncTransforms();
            }
            Debug.Log("MISSION quit n=" + (i + 1));
        }

        void Cleanup()
        {
            ClearTarget();
            foreach (var p in pax) if (p != null) Kill(p);
            pax.Clear();
            alighting.Clear();
            alightTo.Clear();
            paxAnim.Clear();
            if (bus != null) { Kill(bus.gameObject); bus = null; }
            if (m2car != null) { Kill(m2car.gameObject); m2car = null; }
            foreach (var h in hostiles) if (h != null) Kill(h.gameObject);
            hostiles.Clear();
            trail.Clear();
            shipments = 0;
            if (m3car != null) { Kill(m3car.gameObject); m3car = null; }
            if (thief != null) { Kill(thief); thief = null; }
            foreach (var f in m3foes)
            {
                if (f == null) continue;
                if (root != null) root.npcs.Remove(f);
                Kill(f.gameObject);
            }
            m3foes.Clear();
            if (noor != null) { Kill(noor); noor = null; }
            strip = 0f;
            foreach (var g in guests) if (g != null) Kill(g);
            guests.Clear();
            foreach (var g in guards)
            {
                if (g.node != null) Kill(g.node);
                if (g.cone != null) Kill(g.cone);
                if (g.coneMesh != null) Kill(g.coneMesh);
                if (g.coneMat != null) Kill(g.coneMat);
            }
            guards.Clear();
            if (ledger != null) { Kill(ledger); ledger = null; }
            if (ledgerGlow != null) { Kill(ledgerGlow); ledgerGlow = null; }
            detect = 0f;
            haveItem = false;
            if (m5car != null) { Kill(m5car.gameObject); m5car = null; }
            if (zakiCar != null) { Kill(zakiCar); zakiCar = null; }
            chaseI = 0;
            zakiDown = false;
            meterOn = false;
            fare = 0f;
        }
    }

    // one of the trader's cars in the mission two ambush: block or chase, and ram the player.
    public class Hostile : MonoBehaviour
    {
        public string role = "chase";
        public float spd = 15f;
        public float ramT;
        public float stunT;   // after a ram it sits a moment before it comes on again
        public int trailI;    // the point of the player's trail it drives to
        public float lookT;
        public bool direct;   // he is in clear view: straight at him
        public float stuckT;
        public int rejoins;
        public MissionSystem missions;
    }
}
