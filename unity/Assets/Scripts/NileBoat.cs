using UnityEngine;

namespace Elosta
{
    // A felucca (or a rowing boat) on the Nile: sails between two points, comes about slowly at
    // each end, and rides the water with a small bob, pitch and heel. A zero-length run is moored.
    public class NileBoat : MonoBehaviour
    {
        public Vector3 a, b;
        public float speed = 1.3f;
        public float phase;
        float yawNow;
        bool toB = true, begun;

        void Update()
        {
            float t = Time.time + phase;
            Vector3 p = transform.position;
            Vector3 goal = toB ? b : a;
            Vector3 d = goal - p; d.y = 0f;
            bool moored = (b - a).sqrMagnitude < 0.01f;
            if (!begun) { begun = true; yawNow = transform.eulerAngles.y; }
            if (!moored)
            {
                if (d.magnitude < 4f) { toB = !toB; }
                float wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                yawNow = Mathf.MoveTowardsAngle(yawNow, wantYaw, 9f * Time.deltaTime);
                Vector3 fwd = Quaternion.Euler(0f, yawNow, 0f) * Vector3.forward;
                p += fwd * (speed * Time.deltaTime);
            }
            p.y = a.y + Mathf.Sin(t * 0.9f) * 0.05f;
            transform.position = p;
            transform.rotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 1.3f, yawNow, 2.5f + Mathf.Sin(t * 0.55f) * 1.8f);
        }
    }
}
