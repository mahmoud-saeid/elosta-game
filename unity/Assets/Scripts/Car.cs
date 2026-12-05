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

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            if (parked) return;
            Vector3 p = transform.position;
            float gz = -p.z + dir * speed * Time.deltaTime;
            if (gz > halfLen - 2f) gz = -halfLen + 2f;
            if (gz < -halfLen + 2f) gz = halfLen - 2f;
            transform.position = new Vector3(p.x, p.y, -gz);
        }
    }
}
