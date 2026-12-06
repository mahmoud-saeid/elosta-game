using UnityEngine;

namespace Elosta
{
    // A person in the world. Street walkers go up and down the pavement (main.gd), people outside
    // the street walk back and forth along a stretch of their own (roam), tourists stand about.
    // Hit somebody and he answers: the brave ones fight back with their fists, the rest run, and
    // people standing near a fight back off from it. Police officers on foot chase and grab.
    public class Npc : MonoBehaviour
    {
        public float dir = 1f;
        public float speed = 1.2f;
        public float halfLen = 72f;
        public string st = "walk";
        public float ring, rad = 3.5f, wt;
        public float hp = 3f, ft, atk, t;
        public bool chase, gather;
        public Transform player;
        public Animator animator;
        public GameRoot root;

        // how he takes a beating: fight back or run (set once, at random, unless a mission says)
        public float brave = -1f;
        public float punchDmg = 6f;
        // a mission foe or an officer: does not give up and wander off
        public bool persistent;
        public bool officer;
        // outside the street: walks between roamA and roamB (Unity space)
        public bool roam;
        public Vector3 roamA, roamB;
        bool roamToB = true;

        // the x he walks along, taken on his first step; he returns to it after stepping aside
        float laneX = float.NaN;
        float downY0;
        bool downStarted;
        string anim = "";
        float punchT = -1f;
        bool punchHit;

        void Start()
        {
            if (brave < 0f) brave = Random.value;
        }

        bool InStreet { get { return Mathf.Abs(transform.position.z) < 72f && Mathf.Abs(transform.position.x) < 12f; } }

        // the states his controller has (Walk always; Idle, Run and Punch on the rebuilt walkers);
        // a missing one falls back to the walk at a speed that suits it
        void Anim(string s, float spd = 1f)
        {
            if (animator == null) return;
            animator.speed = spd;
            if (anim == s) return;
            int h = Animator.StringToHash(s);
            if (animator.HasState(0, h)) { animator.CrossFadeInFixedTime(h, 0.15f); anim = s; }
            else
            {
                if (anim != "Walk" && animator.HasState(0, Animator.StringToHash("Walk"))) animator.CrossFadeInFixedTime("Walk", 0.15f);
                anim = "Walk";
                animator.speed = s == "Idle" ? 0f : (s == "Run" ? 2.0f : (s == "Punch" ? 2.4f : spd));
            }
        }

        void SetSpeed(float s) { Anim(s <= 0.01f ? "Idle" : "Walk", Mathf.Max(0.01f, s)); }

        void Face(Vector3 d, float dt, float rate)
        {
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(transform.eulerAngles.y, yaw, Mathf.Min(1f, dt * rate)), 0f);
        }

        // keep him on his feet somewhere sensible: in the street, the pavements and the road
        void Keep()
        {
            Vector3 p = transform.position;
            if (InStreet) p.x = Mathf.Clamp(p.x, -8.6f, 8.6f);
            p.x = Mathf.Clamp(p.x, -226f, 226f);
            p.z = Mathf.Clamp(p.z, -halfLen + 1f, 286f);
            transform.position = p;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (player == null) return;
            Vector3 toP = player.position - transform.position; toP.y = 0f;
            float dl = toP.magnitude;
            switch (st)
            {
                case "walk": if (roam) Roam(dt); else Walk(dt, dl); break;
                case "watch": Watch(dt, dl, toP); break;
                case "chase": Chase(dt, dl, toP); break;
                case "fight": Fight(dt, dl, toP); break;
                case "flee": Flee(dt, dl, toP); break;
                case "down": Down(dt); break;
                case "stand":
                    Anim("Idle");
                    if (root != null && root.player != null && root.player.attackT > 0f && dl < 3f)
                    { st = "fight"; ft = 14f; }
                    break;
            }
        }

        // ---- what happens when he is hit, or sees a fight ----
        public void OnHit()
        {
            if (st == "down") return;
            if (officer || persistent || brave > 0.55f) { st = "fight"; ft = persistent ? 9999f : 14f; }
            else Scare(8f);
        }

        public void Scare(float time)
        {
            if (st == "down" || officer || persistent) return;
            if (st == "fight") return;
            st = "flee";
            ft = time;
        }

        void Flee(float dt, float dl, Vector3 toP)
        {
            Vector3 away = -toP;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            away.y = 0f;
            // in the street he runs along it, not into the shopfronts
            if (InStreet) away = new Vector3(away.x * 0.2f, 0f, away.z == 0f ? 1f : away.z);
            away.Normalize();
            transform.position += away * 5.0f * dt;
            Keep();
            Face(away, dt, 8f);
            Anim("Run", 1.1f);
            ft -= dt;
            if (ft <= 0f && dl > 14f) TurnAround();
        }

        void Walk(float dt, float dl)
        {
            Anim("Walk", 1f);
            Vector3 p = transform.position;
            float gz = -p.z + dir * speed * dt;
            // A walker steps aside for the player instead of walking through him: within 1.6 m
            // ahead and 0.7 m to either side he drifts sideways off the player's line, and drifts
            // back to his own lane once past. Pavement edges are kept (kerb at 6 m, shopfronts 9 m).
            if (float.IsNaN(laneX)) laneX = p.x;
            float wantX = laneX;
            Vector3 tp = player.position - p; tp.y = 0f;
            float ahead = -tp.z * dir;   // Unity -z is his direction of travel when dir > 0
            if (ahead > -0.3f && ahead < 1.6f && Mathf.Abs(tp.x) < 0.75f)
                wantX = player.position.x + (tp.x > 0f ? -0.8f : 0.8f);
            float nx = Mathf.MoveTowards(p.x, wantX, 1.3f * dt);
            if (Mathf.Abs(laneX) > 5.5f) nx = Mathf.Sign(laneX) * Mathf.Clamp(Mathf.Abs(nx), 6.2f, 8.7f);
            p.x = nx;
            if (Mathf.Abs(gz) > halfLen - 3f)
            {
                dir = -dir;
                // dir > 0 walks toward Unity -z, so it faces 180, as at the spawn
                transform.rotation = Quaternion.Euler(0f, dir > 0f ? 180f : 0f, 0f);
            }
            transform.position = new Vector3(p.x, p.y, -gz);
            if (gather && dl < 26f)
            {
                st = "watch";
                wt = Random.Range(9f, 16f);
                chase = Random.value < 0.35f;
            }
        }

        void Roam(float dt)
        {
            // a tourist who ran off goes back to his spot and stands there again
            if ((roamB - roamA).sqrMagnitude < 0.01f)
            {
                Vector3 h = roamA - transform.position; h.y = 0f;
                if (h.magnitude < 0.5f) { st = "stand"; return; }
                Anim("Walk", 1f);
                transform.position += h.normalized * speed * dt;
                Face(h, dt, 5f);
                return;
            }
            Anim("Walk", 1f);
            Vector3 goal = roamToB ? roamB : roamA;
            Vector3 d = goal - transform.position; d.y = 0f;
            if (d.magnitude < 0.6f) { roamToB = !roamToB; return; }
            transform.position += d.normalized * speed * dt;
            Face(d, dt, 5f);
        }

        void Watch(float dt, float dl, Vector3 toP)
        {
            Vector3 want = player.position + new Vector3(Mathf.Sin(ring), 0f, Mathf.Cos(ring)) * rad;
            if (InStreet) want.x = Mathf.Clamp(want.x, -8.6f, 8.6f);
            Vector3 dd = want - transform.position; dd.y = 0f;
            if (dd.magnitude > 0.4f)
            {
                transform.position += dd.normalized * 2.6f * dt;
                Anim("Walk", 1.4f);
            }
            else Anim("Idle");
            Face(toP, dt, 6f);
            wt -= dt;
            if (chase && dl > 7f) { st = "chase"; ft = 6f; }
            else if (wt <= 0f || !gather) TurnAround();
        }

        void TurnAround()
        {
            st = "walk";
            if (!roam)
            {
                dir = Random.value < 0.5f ? 1f : -1f;
                // dir > 0 walks toward Unity -z (Godot +z mirrored), so it faces 180, as at the spawn
                transform.rotation = Quaternion.Euler(0f, dir > 0f ? 180f : 0f, 0f);
                // a walker who ran off ends up wherever he stopped: that is his lane now
                if (InStreet) laneX = Mathf.Sign(transform.position.x == 0f ? 1f : transform.position.x) * Mathf.Clamp(Mathf.Abs(transform.position.x), 6.2f, 8.7f);
            }
            Anim("Walk", 1f);
        }

        void Chase(float dt, float dl, Vector3 toP)
        {
            if (dl > 2.8f) { transform.position += toP.normalized * 4.8f * dt; Anim("Run", 1f); }
            else Anim("Idle");
            Keep();
            Face(toP, dt, 8f);
            ft -= dt;
            if (ft <= 0f) { chase = false; TurnAround(); }
        }

        // He comes at you running and throws a punch every second and a half. The blow lands
        // 0.4 s into the swing if you are still in reach, so stepping back makes him miss.
        void Fight(float dt, float dl, Vector3 toP)
        {
            Face(toP, dt, 9f);
            bool inCar = root != null && root.player != null && root.player.mode == "car";
            if (inCar && !officer) { Scare(6f); return; }
            if (inCar)
            {
                // he drove off: run after the car a little, no punches through the door
                if (dl > 2.5f) { transform.position += toP.normalized * 5.6f * dt; Keep(); Anim("Run", 1f); }
                else Anim("Idle");
                return;
            }
            if (punchT >= 0f)
            {
                punchT += dt;
                if (!punchHit && punchT > 0.4f)
                {
                    punchHit = true;
                    if (dl < 1.7f && root != null && root.player != null && !root.player.dead)
                    {
                        root.HurtPlayer(punchDmg);
                        if (root.rig != null) root.rig.Shake(0.12f, 0.14f);
                        Sfx.Hit(transform.position + transform.forward * 0.6f, false);
                        if (officer) root.OfficerGrab(this);
                    }
                }
                if (punchT > 0.9f) punchT = -1f;
                return;
            }
            if (dl > 1.25f)
            {
                float spd = officer ? 5.6f : 4.4f;
                transform.position += toP.normalized * Mathf.Min(spd * dt, dl - 1.1f);
                Keep();
                Anim("Run", 1f);
            }
            else
            {
                Anim("Idle");
                atk += dt;
                if (atk > (officer ? 1.1f : 1.5f))
                {
                    atk = Random.Range(-0.3f, 0.2f);
                    punchT = 0f;
                    punchHit = false;
                    anim = "";
                    Anim("Punch", 1.1f);
                }
            }
            ft -= dt;
            if (!persistent && (ft <= 0f || dl > 28f))
            {
                hp = Mathf.Max(hp, 3f);
                TurnAround();
            }
        }

        // ko in main.gd: falls on its back over 0.25 s and gets up eight seconds later.
        public void KnockDown()
        {
            st = "down";
            t = 0f;
            punchT = -1f;
            downStarted = false;
            anim = "";
            if (animator != null) animator.speed = 0f;
        }

        void Down(float dt)
        {
            if (!downStarted) { downStarted = true; downY0 = transform.position.y; }
            t += dt;
            float k = Mathf.Min(1f, t / 0.25f);
            transform.rotation = Quaternion.Euler(-90f * k, transform.eulerAngles.y, 0f);
            Vector3 p = transform.position;
            transform.position = new Vector3(p.x, Mathf.Lerp(downY0, 0.3f, k), p.z);
            if (t > 8f && !officer && !persistent)
            {
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                transform.position = new Vector3(p.x, roam ? roamA.y : 0.16f, p.z);
                hp = 3f;
                st = "flee"; ft = 7f;
            }
        }
    }
}
