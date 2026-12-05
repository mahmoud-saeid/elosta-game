using UnityEngine;

namespace Elosta
{
    // Touch controls from main.gd _input: a stick anywhere in the left 45% of the
    // screen, look-drag anywhere else. Keyboard kept for desktop checks.
    public class TouchPad : MonoBehaviour
    {
        public Vector2 move;
        public Vector2 lookDelta;
        public CameraRig rig;

        int stickId = -1, lookId = -1;
        Vector2 stickOrigin, stickPos;

        void Awake() { if (rig == null) rig = FindObjectOfType<CameraRig>(); }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 vp = new Vector2(Screen.width, Screen.height);

            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    Vector2 p = t.position;
                    if (t.phase == TouchPhase.Began)
                    {
                        if (p.x < vp.x * 0.45f && stickId == -1)
                        {
                            stickId = t.fingerId; stickOrigin = p; stickPos = p; move = Vector2.zero;
                        }
                        else if (lookId == -1) lookId = t.fingerId;
                    }
                    else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                    {
                        if (t.fingerId == stickId)
                        {
                            stickPos = p;
                            Vector2 off = stickPos - stickOrigin;
                            Vector2 v = off / 90f;
                            move = Vector2.ClampMagnitude(v, 1f);
                        }
                        else if (t.fingerId == lookId && rig != null)
                        {
                            rig.yaw -= t.deltaPosition.x * 0.006f;
                            rig.pitch = Mathf.Clamp(rig.pitch + t.deltaPosition.y * 0.004f, 0.08f, 0.9f);
                        }
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    {
                        if (t.fingerId == stickId) { stickId = -1; move = Vector2.zero; }
                        if (t.fingerId == lookId) lookId = -1;
                    }
                }
            }
            else
            {
                float kx = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                float ky = (Input.GetKey(KeyCode.S) ? 1f : 0f) - (Input.GetKey(KeyCode.W) ? 1f : 0f);
                move = new Vector2(kx, ky);
                if (rig != null)
                {
                    if (Input.GetKey(KeyCode.Q)) rig.yaw += dt * 1.8f;
                    if (Input.GetKey(KeyCode.E)) rig.yaw -= dt * 1.8f;
                }
            }
        }
    }
}
