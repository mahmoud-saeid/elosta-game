using UnityEngine;

namespace Elosta
{
    // Owns the frame to frame state that main.gd kept on the scene root, and routes
    // HUD button taps to the player. Gameplay systems attach here as they are ported.
    public class GameRoot : MonoBehaviour
    {
        public Hud hud;
        public PlayerController player;
        public CameraRig rig;
        public TouchPad pad;

        void Awake()
        {
            if (hud == null) hud = FindObjectOfType<Hud>();
            if (player == null) player = FindObjectOfType<PlayerController>();
            if (rig == null) rig = FindObjectOfType<CameraRig>();
            if (pad == null) pad = FindObjectOfType<TouchPad>();
            if (hud != null)
            {
                hud.st.title_on = true;
                hud.st.health = 100f;
                hud.st.cash = 250;
                hud.st.stars = 2;
                hud.st.mode = "foot";
            }
        }

        void Update()
        {
            if (hud == null) return;
            var st = hud.st;
            st.mode = player != null ? player.mode : "foot";
            st.run_toggle = player != null && player.runToggle;
            st.health = player != null ? player.health : 100f;
            if (st.msg_t > 0f) st.msg_t -= Time.deltaTime;
            if (st.stars_flash_t > 0f) st.stars_flash_t -= Time.deltaTime;
            if (st.title_on)
            {
                if (rig != null) rig.yaw += Time.deltaTime * 0.10f;
                if (pad != null) pad.move = Vector2.zero;
            }
        }

        public void Button(string key)
        {
            if (hud != null && hud.st.title_on) return;
            switch (key)
            {
                case "run": if (player != null) player.runToggle = !player.runToggle; break;
                case "punch": if (player != null) player.Attack("Punch"); break;
                case "kick": if (player != null) player.Attack("Kick"); break;
                default: break;   // act, tea, shisha, stand, phone arrive with traffic and missions
            }
        }

        public void Toast(string m)
        {
            if (hud == null) return;
            hud.st.msg = m;
            hud.st.msg_t = 2.2f;
        }
    }
}
