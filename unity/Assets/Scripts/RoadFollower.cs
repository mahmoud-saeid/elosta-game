using UnityEngine;

namespace Elosta
{
    // Traffic on the roads outside the street: the corniche, the desert road and the pyramids
    // link. Each car runs one lane from end to end and comes back in at the start, keeps its
    // distance from whatever is ahead in the lane (the same rule as the street traffic) and is
    // a Car like any other: it can be rammed, taken, set on fire. Taking it removes this.
    public class RoadFollower : MonoBehaviour
    {
        public Vector3 a, b;          // lane start and end, Unity space, y ignored
        public float speed = 9f;
        Car car;
        float cur;
        Transform[] wheels;
        // 1.1: pulled aside by his horn, metres off the lane's middle
        float off, offTarget, yieldT;

        public void Yield(Vector3 away)
        {
            Vector3 dir = b - a; dir.y = 0f;
            if (dir.sqrMagnitude < 1f) return;
            Vector3 side = Vector3.Cross(Vector3.up, dir.normalized);
            offTarget = Vector3.Dot(away, side) < 0f ? -2.4f : 2.4f;
            yieldT = 4f;
        }

        // the lanes, Godot roads mirrored (z = -gz): corniche along z 84, the desert road along
        // x -196, the pyramids link along z 212; two lanes each, 2.5 m either side of the middle
        public static readonly Vector3[][] Lanes = {
            new[] { new Vector3(-200f, 0f, 81.5f), new Vector3(200f, 0f, 81.5f) },
            new[] { new Vector3(200f, 0f, 86.5f), new Vector3(-200f, 0f, 86.5f) },
            new[] { new Vector3(-198.5f, 0f, 92f), new Vector3(-198.5f, 0f, 250f) },
            new[] { new Vector3(-193.5f, 0f, 250f), new Vector3(-193.5f, 0f, 92f) },
            new[] { new Vector3(-190f, 0f, 209.5f), new Vector3(-102f, 0f, 209.5f) },
            new[] { new Vector3(-102f, 0f, 214.5f), new Vector3(-190f, 0f, 214.5f) },
        };

        void Start()
        {
            car = GetComponent<Car>();
            if (car != null) { car.external = true; car.parked = false; }
            cur = speed;
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>())
                if (t.name.ToLowerInvariant().Contains("_wheel_")) list.Add(t);
            wheels = list.ToArray();
        }

        void Update()
        {
            if (car == null || car.blown || !car.enabled) return;
            float dt = Time.deltaTime;
            Vector3 dir = b - a; dir.y = 0f;
            float len = dir.magnitude;
            if (len < 1f) return;
            dir /= len;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            if (yieldT > 0f) { yieldT -= dt; if (yieldT <= 0f) offTarget = 0f; }
            Vector3 p = transform.position - side * off;
            float gap = car.GapAhead(p, dir, 0f, true);
            float want = gap > 18f ? speed : speed * Mathf.Clamp01((gap - 1.5f) / 14f);
            if (yieldT > 0f) want *= 0.45f;
            cur = Mathf.MoveTowards(cur, want, (want < cur ? 18f : 4f) * dt);
            p += dir * cur * dt;
            // at the end of the lane it comes back in at the start, behind whatever is there
            if (Vector3.Dot(p - a, dir) > len)
            {
                Vector3 back = new Vector3(a.x, p.y, a.z);
                if (car.GapAhead(back - dir * 6f, dir, 0f, true) > 10f) p = back;
                else cur = 0f;
            }
            off = Mathf.MoveTowards(off, offTarget, 3f * dt);
            transform.position = p + side * off;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            if (wheels != null)
                foreach (var w in wheels) if (w != null) w.Rotate(cur * dt / 0.33f * Mathf.Rad2Deg, 0f, 0f, Space.Self);
        }
    }
}
