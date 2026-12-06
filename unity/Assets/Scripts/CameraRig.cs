using UnityEngine;

namespace Elosta
{
    // Third person camera from main.gd: target + (0,1.5,0), distance 5.2 on foot,
    // offset (sin yaw cos pitch, sin pitch, cos yaw cos pitch) * dist, z negated for Unity.
    public class CameraRig : MonoBehaviour
    {
        public Transform target;
        public float yaw = 0f;          // radians, same sign as cam_yaw in the original
        public float pitch = 0.30f;
        public float dist = 5.2f;
        public float followLerp = 10f;
        public float shakeAmp, shakeT, shakeDur;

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
            float want = dist;
            RaycastHit hit;
            if (Physics.SphereCast(tgt, 0.25f, off / dist, out hit, dist, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider is BoxCollider && hit.collider.name.StartsWith("col"))
                want = Mathf.Max(0.35f, hit.distance - 0.1f);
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
