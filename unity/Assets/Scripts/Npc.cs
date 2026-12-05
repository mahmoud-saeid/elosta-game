using UnityEngine;

namespace Elosta
{
    // Pedestrian from main.gd: walks along the street, turns round at the ends, and
    // when the player is near it drifts to a ring around him and watches.
    public class Npc : MonoBehaviour
    {
        public float dir = 1f;
        public float speed = 1.2f;
        public float halfLen = 72f;
        public string st = "walk";
        public float ring, rad = 3.5f, wt, hp = 3f;
        public Transform player;
        public Animator animator;

        void Update()
        {
            float dt = Time.deltaTime;
            if (player == null) return;
            Vector3 p = transform.position;
            float gz = -p.z;
            Vector3 toP = player.position - p; toP.y = 0f;
            float dl = toP.magnitude;

            if (st == "walk")
            {
                gz += dir * speed * dt;
                if (Mathf.Abs(gz) > halfLen - 3f)
                {
                    dir = -dir;
                    transform.rotation = Quaternion.Euler(0f, dir < 0f ? 180f : 0f, 0f);
                }
                if (dl < 26f)
                {
                    st = "watch";
                    wt = Random.Range(9f, 16f);
                }
            }
            else if (st == "watch")
            {
                Vector3 want = player.position + new Vector3(Mathf.Sin(ring), 0f, Mathf.Cos(ring)) * rad;
                want.x = Mathf.Clamp(want.x, -8.6f, 8.6f);
                Vector3 dd = want - transform.position; dd.y = 0f;
                if (dd.magnitude > 0.4f)
                {
                    transform.position += dd.normalized * 2.6f * dt;
                    if (animator != null) animator.speed = 1.4f;
                }
                else if (animator != null) animator.speed = 0f;
                if (dl > 0.1f)
                {
                    float yaw = Mathf.Atan2(toP.x, toP.z) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(transform.eulerAngles.y, yaw, Mathf.Min(1f, dt * 6f)), 0f);
                }
                wt -= dt;
                if (wt <= 0f) st = "walk";
                return;
            }

            p = transform.position;
            transform.position = new Vector3(p.x, p.y, -gz);
        }
    }
}
