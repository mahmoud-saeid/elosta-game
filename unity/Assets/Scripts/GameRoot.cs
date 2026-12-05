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
        public float fightT;
        float deadT, arrestT;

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
            if (hud == null) hud = FindObjectOfType<Hud>();
            if (player == null) player = FindObjectOfType<PlayerController>();
            if (rig == null) rig = FindObjectOfType<CameraRig>();
            if (pad == null) pad = FindObjectOfType<TouchPad>();
            if (hud != null)
            {
                hud.st.title_on = true;
                hud.st.health = 100f;
                hud.st.cash = 250;
                hud.st.mode = "foot";
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (player != null && !player.dead && !player.arrested) Pursuit(dt);
            if (hud == null) return;
            var st = hud.st;
            st.mode = player != null ? player.mode : "foot";
            st.run_toggle = player != null && player.runToggle;
            st.health = player != null ? player.health : 100f;
            st.cash = (int)cash;
            st.stars = st.title_on ? 2 : stars;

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
                case "run": if (player != null) player.runToggle = !player.runToggle; break;
                case "punch": if (player != null) player.Attack("Punch"); break;
                case "kick": if (player != null) player.Attack("Kick"); break;
                default: break;   // act, tea, shisha, stand, phone arrive with traffic and missions
            }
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
            foreach (var n in npcs)
            {
                if (n == null || n.st == "down") continue;
                Vector3 d = n.transform.position - pos; d.y = 0f;
                float len = d.magnitude;
                if (len > 2.1f || len < 0.001f) continue;
                if (Vector3.Dot(d.normalized, fwd) <= 0.2f) continue;
                n.hp -= dmg;
                n.transform.position += d.normalized * 0.35f;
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
