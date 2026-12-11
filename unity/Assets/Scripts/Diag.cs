using UnityEngine;

namespace Elosta
{
    // Runtime facts printed into the frame itself. The phone is the only place a device-only
    // fault can be seen, and a screenshot is the only channel back, so the numbers that explain
    // a wrong frame go on the frame: where the camera is, where the player is and whether he is
    // standing on anything, how fast he really moves, what the light is, and how many renderers
    // and colliders the scene has. White text on a dark box: black text on a dark street was
    // there in the last screenshot and could not be read.
    public class Diag : MonoBehaviour
    {
        public Camera gameCam;
        public PlayerController player;
        GUIStyle st;
        int rend, cols;
        // bumped with every device build, so a screenshot says which build is on the phone
        string build = "b4";
        string s = "";
        float nextText, nextCount;
        int frames;
        float fpsT, fps;

        // The text is rebuilt twice a second and the renderer count every five seconds, here and not
        // in OnGUI: OnGUI runs for every GUI event (two or more a frame), and walking ~1,400
        // renderers in it every 30 calls put a hitch into the frame rate it was measuring.
        void Update()
        {
            frames++;
            fpsT += Time.unscaledDeltaTime;
            if (fpsT >= 0.5f) { fps = frames / fpsT; frames = 0; fpsT = 0f; }
            if (Time.unscaledTime < nextText) return;
            nextText = Time.unscaledTime + 0.5f;
            var cam = gameCam != null ? gameCam : Camera.main;
            if (Time.unscaledTime >= nextCount)
            {
                nextCount = Time.unscaledTime + 5f;
                rend = 0;
                foreach (var r in Object.FindObjectsOfType<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) rend++;
                cols = Object.FindObjectsOfType<Collider>().Length;
            }
            Vector3 pp = player != null && player.model != null ? player.model.position : Vector3.zero;
            float py = player != null && player.transform != null ? player.transform.position.y : 0f;
            s =
                "DIAG " + build + " " + SystemInfo.graphicsDeviceType + " " + QualitySettings.activeColorSpace + " " + Screen.width + "x" + Screen.height
                + " fps " + fps.ToString("F0") + " cap " + Application.targetFrameRate + " q " + QualitySettings.names[QualitySettings.GetQualityLevel()] + "\n"
                + "cam " + (cam != null ? cam.transform.position.ToString("F1") : "none") + " hdr " + (cam != null && cam.allowHDR)
                + " msaa " + (cam != null && cam.allowMSAA) + " postfx " + (cam != null && cam.GetComponent<PostFX>() != null && cam.GetComponent<PostFX>().enabled) + "\n"
                + "player y " + py.ToString("F2") + " model " + pp.ToString("F2") + " ground " + (player != null && player.Grounded)
                + " vy " + (player != null ? player.VertSpeed.ToString("F1") : "-") + " speed " + (player != null ? player.HorizSpeed.ToString("F1") : "-") + " m/s\n"
                + (player != null ? player.FootInfo : "") + "\n"
                + "amb " + RenderSettings.ambientMode + " sky " + RenderSettings.ambientSkyColor.ToString("F2") + " eq " + RenderSettings.ambientEquatorColor.ToString("F2") + " gnd " + RenderSettings.ambientGroundColor.ToString("F2") + "\n"
                + "fog " + RenderSettings.fog + " " + RenderSettings.fogMode + " " + RenderSettings.fogDensity.ToString("F4")
                + " renderers " + rend + " colliders " + cols + " cars " + Car.All.Count;
        }

        // the numbers panel is for testing: off unless the settings switch it on
        public static bool Show;

        void OnGUI()
        {
            if (!Show) return;
            if (Event.current.type != EventType.Repaint) return;
            if (st == null)
            {
                st = new GUIStyle(GUI.skin.label);
                st.fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.022f));
                st.normal.textColor = Color.white;
                st.wordWrap = false;
            }
            float lh = st.fontSize * 1.25f;
            float h = lh * 7f;
            float w = Screen.width * 0.62f;
            var box = new Rect(6f, Screen.height - h - 6f, w, h);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(box.x + 6f, box.y + 2f, box.width - 12f, box.height - 4f), s, st);
        }
    }
}
