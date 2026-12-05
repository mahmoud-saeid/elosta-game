using UnityEngine;

namespace Elosta
{
    // A traffic car: drives along the street at 7 m/s in its own direction and wraps
    // at the ends, exactly like the traffic loop in main.gd.
    public class Car : MonoBehaviour
    {
        public float dir = 1f;          // +1 drives toward Godot +z, which is Unity -z
        public float speed = 7f;
        public float halfLen = 72f;
        public float hp = 100f;
        public bool parked;
        public static readonly System.Collections.Generic.List<Car> All = new System.Collections.Generic.List<Car>();

        Transform[] wheels;
        float[] radius;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }

        // The cars carry their wheels as separate meshes named <model>_wheel_fl/fr/rl/rr, pivot
        // at the hub, rotation axis X. The tuk-tuk has one front wheel, tuk-tuk_wheel_f.
        void Start()
        {
            var list = new System.Collections.Generic.List<Transform>();
            var rad = new System.Collections.Generic.List<float>();
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (!n.Contains("_wheel_")) continue;
                list.Add(t);
                var r = t.GetComponentInChildren<Renderer>();
                rad.Add(r != null ? Mathf.Max(0.12f, r.bounds.extents.y) : 0.33f);
            }
            wheels = list.ToArray();
            radius = rad.ToArray();
        }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            if (parked) return;
            Vector3 p = transform.position;
            float gz = -p.z + dir * speed * Time.deltaTime;
            if (gz > halfLen - 2f) gz = -halfLen + 2f;
            if (gz < -halfLen + 2f) gz = halfLen - 2f;
            transform.position = new Vector3(p.x, p.y, -gz);

            if (wheels != null)
            {
                float metres = speed * Time.deltaTime;
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] == null) continue;
                    float deg = metres / radius[i] * Mathf.Rad2Deg;
                    wheels[i].Rotate(dir > 0f ? -deg : deg, 0f, 0f, Space.Self);
                }
            }
        }
    }
}
