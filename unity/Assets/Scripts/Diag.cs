using UnityEngine;

namespace Elosta
{
    // Runtime facts printed into the frame itself. The phone is the only place a device-only
    // fault can be seen, and a screenshot is the only channel back, so the numbers that explain
    // a wrong frame go on the frame: where the camera is, where the player is and whether he is
    // standing on anything, what the fog and sky are set to, and how many renderers and
    // colliders the scene actually has.
    public class Diag : MonoBehaviour
    {
        public Camera gameCam;
        public PlayerController player;
        GUIStyle st;
        int rend, cols, frame;

        void OnGUI()
        {
            if (st == null)
            {
                st = new GUIStyle(GUI.skin.label);
                st.fontSize = Mathf.Max(11, Mathf.RoundToInt(Screen.height * 0.019f));
                st.normal.textColor = Color.black;
            }
            var cam = gameCam != null ? gameCam : Camera.main;
            // counting the scene is not free, and the numbers move slowly: twice a second is enough
            if (frame++ % 30 == 0)
            {
                rend = 0;
                foreach (var r in Object.FindObjectsOfType<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) rend++;
                cols = Object.FindObjectsOfType<Collider>().Length;
            }
            Vector3 pp = player != null && player.model != null ? player.model.position : Vector3.zero;
            float py = player != null && player.transform != null ? player.transform.position.y : 0f;
            string s =
                "api " + SystemInfo.graphicsDeviceType + " cs " + QualitySettings.activeColorSpace + " " + Screen.width + "x" + Screen.height + "\n"
                + "cam " + (cam != null ? cam.transform.position.ToString("F1") : "none") + " hdr " + (cam != null && cam.allowHDR)
                + " msaa " + (cam != null && cam.allowMSAA) + " post " + (cam != null && cam.GetComponent<PostFX>() != null) + "\n"
                + "player y " + py.ToString("F2") + " model " + pp.ToString("F1") + " ground " + (player != null && player.Grounded)
                + " vy " + (player != null ? player.VertSpeed.ToString("F1") : "-") + "\n"
                + "fog " + RenderSettings.fog + " " + RenderSettings.fogMode + " " + RenderSettings.fogDensity.ToString("F4")
                + " sky " + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null") + "\n"
                + "renderers " + rend + " colliders " + cols + " amb " + RenderSettings.ambientIntensity.ToString("F2");
            float h = st.fontSize * 6.2f;
            GUI.Label(new Rect(8f, Screen.height - h - 8f, Screen.width * 0.75f, h), s, st);
        }
    }
}
