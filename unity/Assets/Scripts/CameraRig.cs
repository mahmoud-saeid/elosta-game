using UnityEngine;

namespace Elosta
{
    // Third person camera from main.gd: target + (0,1.5,0), distance 5.2 on foot,
    // offset (sin yaw cos pitch, sin pitch, cos yaw cos pitch) * dist, z negated for Unity.
    public class CameraRig : MonoBehaviour
    {
        public Transform target;
        public float yaw = 0f;
        // when the player last turned the camera by hand (the follow waits a moment after that)
        [System.NonSerialized] public float manualT = -10f;          // radians, same sign as cam_yaw in the original
        public float pitch = 0.30f;
        public float dist = 5.2f;
        public float followLerp = 10f;
        public float shakeAmp, shakeT, shakeDur;

        readonly RaycastHit[] hits = new RaycastHit[16];

        public void Shake(float amp, float dur)
        {
            shakeAmp = Mathf.Max(shakeAmp, amp);
            shakeDur = dur; shakeT = dur;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            Vector3 tgt = target.position + new Vector3(0f, 1.5f, 0f);
            Vector3 off = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), -Mathf.Cos(yaw) * Mathf.Cos(pitch)) * dist;
            // Walls stop the camera. Without this it swung straight through the shopfronts beside
            // the pavement and the screen filled with the inside of a shelf. A 0.25 m sphere is cast
            // from the head toward where the camera wants to be; the first building box it meets
            // (the world dump's colliders, named "col") pulls the camera in front of it. Tree trunks,
            // cars and people are left out, so the view does not jump at every lamp post.
            // Every hit along the way is looked at, not only the first: a person, a car or a lamp in
            // front of a wall used to be the first hit, was skipped, and the wall behind it was never
            // seen, so the camera went through it. Building boxes and the landmark meshes count.
            float want = dist;
            int nh = Physics.SphereCastNonAlloc(tgt, 0.25f, off / dist, hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nh; i++)
            {
                var hc = hits[i].collider;
                if (hc == null || !(hc is BoxCollider || hc is MeshCollider) || !hc.name.StartsWith("col") || hc.name.StartsWith("colRiver")) continue;
                if (hits[i].distance <= 0f) continue;   // started inside it: let the next one decide
                want = Mathf.Min(want, Mathf.Max(0.35f, hits[i].distance - 0.1f));
            }
            Vector3 goal = tgt + off * (want / dist);
            // pulled in at once (a lerp would show the wall's inside for a few frames), let out slowly
            if (want < dist - 0.05f && (goal - tgt).sqrMagnitude < (transform.position - tgt).sqrMagnitude)
                transform.position = goal;
            else
                transform.position = Vector3.Lerp(transform.position, goal, Mathf.Min(1f, dt * followLerp));
            transform.LookAt(tgt);
            if (shakeT > 0f)
            {
                shakeT -= dt;
                float k = Mathf.Clamp01(shakeT / Mathf.Max(shakeDur, 0.01f));
                float a = shakeAmp * k * k;
                transform.position += new Vector3(Random.Range(-a, a), Random.Range(-a, a) * 0.75f, Random.Range(-a, a));
            }
            else shakeAmp = 0f;
        }
    }
}
