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
        // the car the player is driving: it is switched off while he drives, so it is not in All,
        // but the traffic still has to see it
        public static Car Driven;
        // a road car (RoadFollower) moves itself; Update leaves it alone
        [System.NonSerialized] public bool external;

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
                // measured in the car's own frame, so a car standing at any angle (the road cars
                // outside the street run east-west) gets a body along its length
                Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
                foreach (var r in rs)
                {
                    if (r is ParticleSystemRenderer || r.name == "blob") continue;
                    var wb = r.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = new Vector3((c & 1) == 0 ? wb.min.x : wb.max.x, (c & 2) == 0 ? wb.min.y : wb.max.y, (c & 4) == 0 ? wb.min.z : wb.max.z);
                        var l = transform.InverseTransformPoint(corner);
                        mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
                    }
                }
                localCenter = (mn + mx) * 0.5f;
                ext = (mx - mn) * 0.5f;
                if (NightLights.I != null) NightLights.I.AddCarLights(this, localCenter, ext);
                else pendingLights = true;
                if (GetComponent<Collider>() == null)
                {
                    body = gameObject.AddComponent<BoxCollider>();
                    body.center = localCenter;
                    body.size = mx - mn;
                }
            }
            Blob.ForCar(transform);   // 1.2: cars made while playing (police) get their shadow too
        }

        // 1.1: his horn. A car ahead of him that hears it pulls over to the side away from his
        // line and slows for a few seconds, then goes back to its lane.
        [System.NonSerialized] public float yieldT;
        float yieldX;

        public static int HornFrom(Vector3 at, Vector3 fwd, Car self)
        {
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) return 0;
            fwd.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            int n = 0;
            for (int i = 0; i < All.Count; i++)
            {
                var c = All[i];
                if (c == null || c == self || c.blown || c.parked || !c.enabled) continue;
                if (c.GetComponent<Cop>() != null) continue;
                Vector3 d = c.transform.position - at; d.y = 0f;
                float ahead = Vector3.Dot(d, fwd);
                if (ahead < 1f || ahead > 32f) continue;
                float lat = Vector3.Dot(d, side);
                if (Mathf.Abs(lat) > 5f) continue;
                c.Yield(lat, side);
                n++;
            }
            return n;
        }

        void Yield(float lat, Vector3 side)
        {
            float push = lat >= 0f ? 1f : -1f;
            // dead in his line: to its own kerb
            if (Mathf.Abs(lat) < 0.4f)
            {
                float own = Vector3.Dot(new Vector3(float.IsNaN(laneX) ? transform.position.x : laneX, 0f, 0f), side);
                push = own < 0f ? -1f : 1f;
            }
            yieldT = 4f;
            if (external)
            {
                var rf = GetComponent<RoadFollower>();
                if (rf != null) rf.Yield(side * push);
                return;
            }
            Vector3 p = transform.position;
            yieldX = Mathf.Clamp(p.x + side.x * push * 2.6f, -4.6f, 4.6f);
            passing = false;
            blockedT = 0f;
        }

        BoxCollider body;
        float laneX = float.NaN, cur, blockedT;
        bool pendingLights;
        bool passing;

        // metres of free road ahead of 'from' along 'fwd' in a 2 m wide lane at x = lane, bumper
        // to bumper; anything in Car.All counts, and the car he is driving
        public float GapAhead(Vector3 from, Vector3 fwd, float lane, bool laneThroughFrom = false)
        {
            Vector3 laneP = laneThroughFrom ? from : new Vector3(lane, from.y, from.z);
            float best = 99f;
            for (int i = -1; i < All.Count; i++)
            {
                var o = i < 0 ? Driven : All[i];
                if (o == null || o == this) continue;
                Vector3 d = o.transform.position + o.boundsOffset - from;
                if (Mathf.Abs(d.y) > 3f) continue;
                Vector3 side = Vector3.Cross(Vector3.up, fwd);
                float lat = Vector3.Dot(o.transform.position + o.boundsOffset - laneP, side);
                if (Mathf.Abs(lat) > 1.9f) continue;
                float ahead = Vector3.Dot(d, fwd);
                if (ahead <= 0f) continue;
                float g = ahead - ext.z - Mathf.Max(o.ext.z, o.ext.x);
                if (g < best) best = g;
            }
            return best;
        }
        Vector3 localCenter, ext;
        Vector3 boundsOffset { get { return transform.rotation * localCenter; } }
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
            if (pendingLights && NightLights.I != null) { pendingLights = false; NightLights.I.AddCarLights(this, localCenter, ext); }
            if (parked || external) return;
            float dt = Time.deltaTime;
            Vector3 p = transform.position;
            if (float.IsNaN(laneX)) { laneX = p.x; cur = speed; }
            // Traffic keeps its distance: it slows for whatever is in its lane ahead (a car, the
            // one he left in the road, a wreck) and stops behind it. In main.gd every car drove
            // straight through every other one. Held for three seconds by something that does not
            // move, it pulls out toward the centre line, passes, and goes back to its lane.
            Vector3 fwd = new Vector3(0f, 0f, -dir);
            float gap = WalkerAhead() ? 0f : GapAhead(p, fwd, p.x);
            float want = gap > 16f ? speed : speed * Mathf.Clamp01((gap - 1.2f) / 12f);
            bool yielding = yieldT > 0f;
            if (yielding) { yieldT -= dt; want *= 0.45f; }
            cur = Mathf.MoveTowards(cur, want, (want < cur ? 16f : 4f) * dt);
            if (cur < 0.4f && gap < 5f) blockedT += dt; else if (!passing) blockedT = 0f;
            float passX = laneX * -0.22f;
            if (!passing && blockedT > 3f && GapAhead(p, fwd, passX) > 9f) passing = true;
            if (passing && Mathf.Abs(p.x - passX) < 0.2f && GapAhead(p - fwd * 8f, fwd, laneX) > 16f) { passing = false; blockedT = 0f; }
            float nx = Mathf.MoveTowards(p.x, yielding ? yieldX : (passing ? passX : laneX), (yielding ? 3f : 2.2f) * dt);
            float gz = -p.z + dir * cur * dt;
            if (gz > halfLen - 2f) gz = -halfLen + 2f;
            if (gz < -halfLen + 2f) gz = halfLen - 2f;
            transform.position = new Vector3(nx, p.y, -gz);
            float steer = (nx - p.x) / Mathf.Max(0.001f, cur * dt);
            transform.rotation = Quaternion.Euler(0f, (dir > 0f ? 180f : 0f) + Mathf.Clamp(steer * -dir * 20f, -14f, 14f), 0f);

            if (wheels != null)
            {
                float metres = cur * dt;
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
