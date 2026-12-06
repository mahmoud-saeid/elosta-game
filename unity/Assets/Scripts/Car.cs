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
        // car_explode: blown once, then a burnt wreck that stays parked; the smoke under 45 hp
        [System.NonSerialized] public bool blown;
        [System.NonSerialized] public GameObject smokeFx;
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

            // Solid body so a walker cannot step into a car. In main.gd the traffic is moved by
            // position only and nothing stops it on a walker; this is new, asked for by him.
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                boundsOffset = b.center - transform.position;
                ext = b.extents;
                if (GetComponent<Collider>() == null)
                {
                    body = gameObject.AddComponent<BoxCollider>();
                    body.center = transform.InverseTransformPoint(b.center);
                    // the car is turned 0 or 180 degrees, so local and world sizes match
                    body.size = new Vector3(b.size.x, b.size.y, b.size.z);
                }
            }
        }

        BoxCollider body;
        Vector3 boundsOffset, ext;
        PlayerController walker;

        // A walker in front of a moving car holds it still instead of being driven through.
        bool WalkerAhead()
        {
            if (walker == null) walker = Object.FindObjectOfType<PlayerController>();
            if (walker == null || walker.mode != "foot") return false;
            Vector3 c = transform.position + boundsOffset;
            Vector3 d = walker.transform.position - c;
            if (Mathf.Abs(d.y) > 2.5f) return false;
            float ahead = -dir * d.z;
            return ahead > 0f && ahead < ext.z + 1.2f && Mathf.Abs(d.x) < ext.x + 0.5f;
        }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            bool foot = true;
            if (body != null)
            {
                if (walker == null) walker = Object.FindObjectOfType<PlayerController>();
                foot = walker != null && walker.mode == "foot";
                body.enabled = foot;
            }
            if (parked) return;
            if (WalkerAhead()) return;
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
