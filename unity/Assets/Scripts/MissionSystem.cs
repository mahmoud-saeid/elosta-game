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
        public Dictionary<string, GameObject> people = new Dictionary<string, GameObject>();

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

        // diff() in missions.gd, the two numbers the ambush uses
        struct Diff { public float chaserSpd, ram; }
        Diff DiffNow { get { return new Diff { chaserSpd = 15f + 1.6f * missionIdx, ram = 8f + 1.5f * missionIdx }; } }

        // hub in Unity space: Godot (7.4, 0, 48) with z negated
        public static readonly Vector3 Hub = new Vector3(7.4f, 0f, -48f);

        public static readonly string[] TITLES = {
            "يوم أول في الحارة", "الدين", "العربية المسروقة", "ليلة الفرح", "مطاردة الكوبري" };
        public static readonly int[] BASE_PAY = { 250, 450, 700, 1100, 2000 };
        public static readonly float[] BASE_TIME = { 150f, 140f, 95f, 150f, 100f };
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

        void Awake() { I = this; }

        public bool GiverActive()
        {
            // missions three to five are not ported yet, so the giver goes quiet after two
            return (state == "idle" || state == "ended") && missionIdx < 2;
        }

        public bool NearGiver(Vector3 unityPos)
        {
            return Vector2.Distance(new Vector2(Hub.x, Hub.z), new Vector2(unityPos.x, unityPos.z)) < 3.8f;
        }

        public string PromptFor(Vector3 unityPos)
        {
            if (state != "idle" || !NearGiver(unityPos)) return "";
            if (missionIdx >= 5) return "المعلم صقر: الحكاية خلصت";
            return "مهمة " + Hud.ArNum(missionIdx + 1) + ": " + TITLES[missionIdx];
        }

        float TimeScale => 1f - 0.07f * missionIdx;

        public void StartMission(int i)
        {
            if (state == "active") return;
            cur = i;
            state = "active";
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
                root.Toast(INTRO[i]);
            }
            Debug.Log("MISSION start n=" + (i + 1) + " title=" + title + " pay=" + pay);
            if (i == 0) M1Start();
            else if (i == 1) M2Start();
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
                var mat = new Material(Shader.Find("Sprites/Default"));
                mat.color = new Color(1f, 0.82f, 0.25f, 0.5f);
                mr.material = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            marker.transform.position = new Vector3(p.x, 0.1f, p.z);
            marker.transform.localScale = new Vector3(3.4f, 0.05f, 3.4f);
            marker.SetActive(true);
        }

        public void ClearTarget()
        {
            hasTarget = false;
            if (marker != null) marker.SetActive(false);
        }

        void M1Start()
        {
            if (microbusTemplate == null) { Debug.LogWarning("MISSION no microbus template"); return; }
            var go = Object.Instantiate(microbusTemplate);
            go.name = "mission_bus";
            go.SetActive(true);
            go.transform.position = new Vector3(3f, 0f, -52f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            bus = go.AddComponent<Car>();
            bus.parked = true;
            bus.hp = 100f;
            pax.Clear();
            for (int i = 0; i < M1_FROM.Length; i++)
            {
                GameObject n = SpawnPerson(M1_WHO[i], M1_FROM[i] + new Vector3(-1.4f, 0.16f, 0f));
                if (n != null) n.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                pax.Add(n);
            }
            SetPhase("board", "اركب الميكروباص وابدأ الشغل");
            SetTarget(go.transform.position);
        }

        GameObject SpawnPerson(string who, Vector3 pos)
        {
            if (!people.ContainsKey(who)) { Debug.LogWarning("MISSION no model " + who); return null; }
            var go = Object.Instantiate(people[who]);
            go.name = "pax_" + who;
            go.transform.position = pos;
            return go;
        }

        void Update()
        {
            float dt = Time.deltaTime;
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
                if (hostiles.Count > 0) StepHostiles(dt);
            }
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
        }

        void M1(float dt)
        {
            if (root == null || root.player == null) return;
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
                if (driving && Vector3.Distance(bus.transform.position, p.transform.position) < 6f && spd < 4f)
                {
                    p.SetActive(false);
                    fare = 5f;
                    meterOn = true;
                    root.Toast("الزبون ركب — العداد اشتغل");
                    SetPhase("drop", "وصّل الزبون واستنى العداد — قف عند العلامة");
                    SetTarget(M1_TO[curPax]);
                    Debug.Log("MISSION M1 pickup " + (curPax + 1));
                }
            }
            else if (phase == "drop")
            {
                if (driving) fare += spd * dt * 0.55f;
                Vector3 to = M1_TO[curPax];
                if (driving && Vector3.Distance(bus.transform.position, to) < 6f && spd < 4f)
                {
                    int got = Mathf.RoundToInt(fare);
                    root.cash += got;
                    meterOn = false;
                    p.SetActive(true);
                    p.transform.position = to + new Vector3(1.4f, 0.16f, 0f);
                    faresDone++;
                    root.Toast("الراجل دفع " + Hud.ArNum(got) + " ج");
                    Debug.Log("MISSION M1 dropoff " + (curPax + 1) + " fare=" + got + " cash=" + root.cash);
                    if (faresDone >= 3) Succeed();
                    else { curPax++; M1NextPickup(); }
                }
            }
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
            go.transform.position = new Vector3(3f, 0f, -52f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            PaintBody(go, new Color(0.2f, 0.22f, 0.28f));
            m2car = go.AddComponent<Car>();
            m2car.parked = true;
            m2car.hp = 100f;
            shipments = 0;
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
            var h = go.AddComponent<Hostile>();
            h.role = role;
            h.spd = spd;
            h.missions = this;
            hostiles.Add(h);
            return h;
        }

        // _hostile_step in missions.gd. His chasers follow the player's own trail to stay on
        // the road; the streets here are straight, so they steer straight at the player with
        // the same road clamps and the same ram timing.
        void StepHostiles(float dt)
        {
            Vector3 pp = root.player.transform.position;
            for (int i = hostiles.Count - 1; i >= 0; i--)
            {
                var h = hostiles[i];
                if (h == null) { hostiles.RemoveAt(i); continue; }
                if (h.role != "chase") continue;
                Vector3 toP = pp - h.transform.position; toP.y = 0f;
                float dl = toP.magnitude;
                if (dl > 0.5f)
                {
                    h.transform.position += toP.normalized * h.spd * dt;
                    Vector3 p = h.transform.position;
                    float gz = -p.z;
                    float gx = p.x;
                    if (gz > -70f) gx = Mathf.Clamp(gx, -5.4f, 5.4f);
                    else if (gz < -92f && gz > -140f) gx = Mathf.Clamp(gx, -7f, 7f);
                    h.transform.position = new Vector3(gx, p.y, p.z);
                    h.transform.rotation = Quaternion.Euler(0f,
                        Mathf.LerpAngle(h.transform.eulerAngles.y, Mathf.Atan2(toP.x, toP.z) * Mathf.Rad2Deg, Mathf.Min(1f, dt * 5f)), 0f);
                }
                if (root.driveCar != null && dl < 4.6f)
                {
                    h.ramT -= dt;
                    if (h.ramT <= 0f)
                    {
                        h.ramT = 1.5f;
                        float dmg = DiffNow.ram;
                        root.driveCar.hp = Mathf.Max(0f, root.driveCar.hp - dmg);
                        root.carSpeed = -Mathf.Abs(root.carSpeed) * 0.3f - 1f;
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

        public void Succeed()
        {
            if (state != "active") return;
            int i = cur;
            if (root != null) root.cash += pay;
            missionIdx = Mathf.Max(missionIdx, i + 1);
            state = "success";
            banner = "نجحت المهمة  +" + Hud.ArNum(pay) + " ج";
            bannerT = 5f;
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
        }

        public void Retry()
        {
            if (state != "failed") return;
            int i = cur;
            Cleanup();
            state = "idle";
            StartMission(i);
        }

        public void QuitMission()
        {
            int i = cur;
            Cleanup();
            state = "idle";
            cur = -1;
            title = "";
            obj = "";
            if (root != null && root.player != null)
            {
                if (root.driveCar != null) root.ExitCar();
                root.player.transform.position = Hub + new Vector3(-3f, 0.16f, 2f);
            }
            Debug.Log("MISSION quit n=" + (i + 1));
        }

        void Cleanup()
        {
            ClearTarget();
            foreach (var p in pax) if (p != null) Object.Destroy(p);
            pax.Clear();
            if (bus != null) { Object.Destroy(bus.gameObject); bus = null; }
            if (m2car != null) { Object.Destroy(m2car.gameObject); m2car = null; }
            foreach (var h in hostiles) if (h != null) Object.Destroy(h.gameObject);
            hostiles.Clear();
            shipments = 0;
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
        public MissionSystem missions;
    }
}
