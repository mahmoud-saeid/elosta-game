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
        public Dictionary<string, GameObject> people = new Dictionary<string, GameObject>();

        GameObject marker;
        Car bus;
        readonly List<GameObject> pax = new List<GameObject>();
        int curPax = -1;
        public float fare;
        public bool meterOn;
        int faresDone;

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

        void Awake() { I = this; }

        public bool GiverActive()
        {
            // mission two is not ported yet, so the giver goes quiet after mission one
            return (state == "idle" || state == "ended") && missionIdx < 1;
        }

        public bool NearGiver(Vector3 unityPos)
        {
            return Vector2.Distance(new Vector2(Hub.x, Hub.z), new Vector2(unityPos.x, unityPos.z)) < 3.8f;
        }

        public string PromptFor(Vector3 unityPos)
        {
            if (state != "idle" || !NearGiver(unityPos)) return "";
            if (missionIdx >= 5) return "المعلم صقر: الحكاية خلصت";
            if (missionIdx >= 1) return "";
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
            meterOn = false;
            fare = 0f;
        }
    }
}
