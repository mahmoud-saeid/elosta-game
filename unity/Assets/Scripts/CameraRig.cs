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
            transform.position = Vector3.Lerp(transform.position, tgt + off, Mathf.Min(1f, dt * followLerp));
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
