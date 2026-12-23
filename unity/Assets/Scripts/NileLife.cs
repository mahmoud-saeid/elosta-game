using UnityEngine;

namespace Elosta
{
    // The river's colours for the hour, and how far the camera sees along it. The Nile runs west
    // for 450 m; the rest of the map is drawn to 220 m, so the far plane only goes out while the
    // camera is down by the river.
    [ExecuteAlways]
    public class NileLife : MonoBehaviour
    {
        const float NearFar = 220f, RiverFar = 480f;

        static Vector4 Lin(Color c) { c = c.linear; return new Vector4(c.r, c.g, c.b, 1f); }

        // called by Tod whenever the light changes (and so in the CI frames too)
        public static void SetLight(Light sun, float day, float dusk, float night)
        {
            Color zen = Color.Lerp(Color.Lerp(new Color(0.33f, 0.52f, 0.76f), new Color(0.44f, 0.46f, 0.66f), dusk), new Color(0.05f, 0.07f, 0.20f), night);
            Color hor = Color.Lerp(Color.Lerp(new Color(0.78f, 0.84f, 0.88f), new Color(1f, 0.68f, 0.46f), dusk), new Color(0.17f, 0.17f, 0.34f), night);
            Color deep = Color.Lerp(Color.Lerp(new Color(0.13f, 0.33f, 0.36f), new Color(0.20f, 0.27f, 0.32f), dusk), new Color(0.03f, 0.07f, 0.13f), night);
            Color bank = Color.Lerp(Color.Lerp(new Color(0.70f, 0.60f, 0.46f), new Color(0.62f, 0.44f, 0.36f), dusk), new Color(0.09f, 0.09f, 0.15f), night);
            Shader.SetGlobalVector("_NileZenith", Lin(zen));
            Shader.SetGlobalVector("_NileHorizon", Lin(hor));
            Shader.SetGlobalVector("_NileDeep", Lin(deep));
            Shader.SetGlobalVector("_NileBank", Lin(bank));
            Color s = sun != null ? sun.color.linear * Mathf.Min(sun.intensity, 1.6f) : Color.white;
            float k = Mathf.Lerp(1f, 0.35f, night);
            Shader.SetGlobalVector("_NileSun", new Vector4(s.r * k, s.g * k, s.b * k, night));
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            var cam = Camera.main;
            if (cam == null) return;
            float want = cam.transform.position.z > 66f ? RiverFar : NearFar;
            if (Mathf.Abs(cam.farClipPlane - want) > 1f) cam.farClipPlane = want;
        }
    }
}
