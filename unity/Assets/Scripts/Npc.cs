using UnityEngine;

namespace Elosta
{
    // Pedestrian from main.gd: walks the street, turns round at the ends, watches the
    // player when a crowd gathers, chases, fights back, and goes down when knocked out.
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
        // the x he walks along, taken on his first step; he returns to it after stepping aside
        float laneX = float.NaN;
        public Animator animator;
        public GameRoot root;

        float downY0;
        bool downStarted;

        void Update()
        {
            float dt = Time.deltaTime;
            if (player == null) return;
            Vector3 toP = player.position - transform.position; toP.y = 0f;
            float dl = toP.magnitude;
            switch (st)
            {
                case "walk": Walk(dt, dl); break;
                case "watch": Watch(dt, dl, toP); break;
                case "chase": Chase(dt, dl, toP); break;
                case "fight": Fight(dt, dl, toP); break;
                case "down": Down(dt); break;
                case "stand":
                    if (root != null && root.player != null && root.player.attackT > 0f && dl < 3f)
                    { st = "fight"; ft = 10f; SetSpeed(1.6f); }
                    break;
            }
        }

        void SetSpeed(float s)
        {
            if (animator != null) animator.speed = s;
        }

        void Walk(float dt, float dl)
        {
            Vector3 p = transform.position;
            float gz = -p.z + dir * speed * dt;
            // A walker steps aside for the player instead of walking through him: within 1.6 m
            // ahead and 0.7 m to either side he drifts sideways off the player's line, and drifts
            // back to his own lane once past. Pavement edges are kept (kerb at 6 m, shopfronts 9 m).
            if (float.IsNaN(laneX)) laneX = p.x;
            float wantX = laneX;
            if (player != null)
            {
                Vector3 tp = player.position - p; tp.y = 0f;
                float ahead = -tp.z * dir;   // Unity -z is his direction of travel when dir > 0
                if (ahead > -0.3f && ahead < 1.6f && Mathf.Abs(tp.x) < 0.75f)
                    wantX = player.position.x + (tp.x > 0f ? -0.8f : 0.8f);
            }
            float nx = Mathf.MoveTowards(p.x, wantX, 1.3f * dt);
            if (Mathf.Abs(laneX) > 5.5f) nx = Mathf.Sign(laneX) * Mathf.Clamp(Mathf.Abs(nx), 6.2f, 8.7f);
            p.x = nx;
            if (Mathf.Abs(gz) > halfLen - 3f)
            {
                dir = -dir;
                // Same rule as the spawn in SceneSetup: dir > 0 walks toward Unity -z, so it faces 180.
                // His main.gd line reads "0 if dir < 0" on the OLD dir in Godot space; copied onto the
                // new dir with no mirror, it turned every walker round backwards at the street's end.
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

        void Watch(float dt, float dl, Vector3 toP)
        {
            Vector3 want = player.position + new Vector3(Mathf.Sin(ring), 0f, Mathf.Cos(ring)) * rad;
            want.x = Mathf.Clamp(want.x, -8.6f, 8.6f);
            Vector3 dd = want - transform.position; dd.y = 0f;
            if (dd.magnitude > 0.4f)
            {
                transform.position += dd.normalized * 2.6f * dt;
                SetSpeed(1.4f);
            }
            else SetSpeed(0f);
            if (dl > 0.1f)
            {
                float yaw = Mathf.Atan2(toP.x, toP.z) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(transform.eulerAngles.y, yaw, Mathf.Min(1f, dt * 6f)), 0f);
            }
            wt -= dt;
            if (chase && dl > 7f) { st = "chase"; ft = 6f; SetSpeed(2.2f); }
            else if (wt <= 0f || !gather) TurnAround();
        }

        void TurnAround()
        {
            st = "walk";
            dir = Random.value < 0.5f ? 1f : -1f;
            // dir > 0 walks toward Unity -z (Godot +z mirrored), so it faces 180, as at the spawn
            transform.rotation = Quaternion.Euler(0f, dir > 0f ? 180f : 0f, 0f);
            SetSpeed(1f);
        }

        void Chase(float dt, float dl, Vector3 toP)
        {
            if (dl > 2.8f) transform.position += toP.normalized * 4.8f * dt;
            else SetSpeed(0f);
            float yaw = Mathf.Atan2(toP.x, toP.z) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(transform.eulerAngles.y, yaw, Mathf.Min(1f, dt * 8f)), 0f);
            ft -= dt;
            if (ft <= 0f) { chase = false; TurnAround(); }
        }

        void Fight(float dt, float dl, Vector3 toP)
        {
            float yaw = Mathf.Atan2(toP.x, toP.z) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(transform.eulerAngles.y, yaw, Mathf.Min(1f, dt * 8f)), 0f);
            if (dl > 1.4f)
            {
                transform.position += toP.normalized * 3.2f * dt;
                SetSpeed(1.6f);
            }
            else
            {
                SetSpeed(0f);
                atk += dt;
                if (atk > 1.3f)
                {
                    atk = 0f;
                    if (root != null) root.HurtPlayer(1.5f);
                }
            }
            ft -= dt;
            if (ft <= 0f)
            {
                hp = 3f;
                TurnAround();
            }
        }

        // ko in main.gd: falls on its back over 0.25 s and gets up eight seconds later.
        public void KnockDown()
        {
            st = "down";
            t = 0f;
            downStarted = false;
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
            if (t > 8f)
            {
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                transform.position = new Vector3(p.x, 0.16f, p.z);
                hp = 3f;
                TurnAround();
            }
        }
    }
}
