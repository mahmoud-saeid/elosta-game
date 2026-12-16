using UnityEngine;

namespace Elosta
{
    // The small post chain: bloom, depth occlusion, tonemap, grade. Two half-resolution buffers,
    // four blits, no per-frame allocations beyond the temporaries.
    [RequireComponent(typeof(Camera))]
    public class PostFX : MonoBehaviour
    {
        public Material mat;
        // 1.1: the chain was switched off after it turned the phone's sky white and the frame orange.
        // The cause was the film tonemap on a camera without HDR: the picture is already 0..1, so
        // the curve lifted every dark into haze and squashed the whites. Now, without HDR, the
        // tonemap is skipped and the grade (warmth, saturation, contrast) works on the picture as
        // the eye sees it (gamma), so the contrast deepens shade without crushing the middle.
        public float threshold = 0.72f;
        public float bloom = 0.38f;
        public float exposure = 1.10f;
        public float ao = 0.35f;
        public float aoRadius = 0.9f;
        public float vignette = 0.18f;
        public float saturation = 1.18f;
        public float contrast = 1.15f;
        public float warmth = 0.035f;
        public bool tonemap = false;
        // 1.1: a glare round the sun when the camera looks into it, like a phone lens facing a low
        // sun. Only where the sky is open at the sun's spot, so a building in front hides it.
        public float sunGlare = 0.55f;
        Light sunLight;

        Camera cam;
        static bool logged;

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            Process(src, dst);
        }

        // also called by the editor's frame capture, which never gets OnRenderImage, so the
        // pictures he approves are the pictures the phone shows
        public void Process(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            if (cam == null) cam = GetComponent<Camera>();
            if (!logged)
            {
                logged = true;
                Debug.Log("POSTFX active on " + cam.name + " mat=" + mat.name + " shader=" + mat.shader.name
                    + " exposure=" + exposure + " bloom=" + bloom + " ao=" + ao + " contrast=" + contrast
                    + " tonemap=" + tonemap);
            }

            int w = Mathf.Max(1, src.width / 2), h = Mathf.Max(1, src.height / 2);
            var a = RenderTexture.GetTemporary(w, h, 0, src.format);
            var b = RenderTexture.GetTemporary(w, h, 0, src.format);

            mat.SetFloat("_Threshold", threshold);
            Graphics.Blit(src, a, mat, 0);
            Graphics.Blit(a, b, mat, 1);
            Graphics.Blit(b, a, mat, 2);

            mat.SetTexture("_BloomTex", a);
            mat.SetFloat("_Bloom", bloom);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_AoStrength", ao);
            mat.SetFloat("_AoRadius", aoRadius);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Warmth", warmth);
            mat.SetFloat("_Tonemap", tonemap || cam.allowHDR ? 1f : 0f);
            SetSun((float)src.width / Mathf.Max(1, src.height));
            Graphics.Blit(src, dst, mat, 3);

            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
        }

        void SetSun(float aspect)
        {
            if (sunLight == null)
            {
                var td = FindFirstObjectByType<Tod>();
                if (td != null) sunLight = td.sun;
            }
            if (sunLight == null || sunGlare <= 0f) { mat.SetVector("_SunPos", Vector4.zero); return; }
            Vector3 toSun = -sunLight.transform.forward;
            Vector3 vp = cam.WorldToViewportPoint(cam.transform.position + toSun * 500f);
            float vis = 0f;
            if (vp.z > 0f)
            {
                float off = Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f)) - 0.5f;
                vis = Mathf.Clamp01(1f - off * 2.5f);
            }
            // by day only: at night the same light is the moon
            vis *= Mathf.Clamp01(1f - Shader.GetGlobalFloat("_GameNight") * 2f) * Mathf.Clamp01(toSun.y * 5f);
            if (float.IsNaN(vp.x) || float.IsNaN(vp.y) || float.IsInfinity(vp.x) || float.IsInfinity(vp.y)) vis = 0f;
            mat.SetVector("_SunPos", new Vector4(vp.x, vp.y, vis, aspect));
            mat.SetColor("_SunCol", sunLight.color * sunGlare);
        }
    }
}
