using UnityEngine;

namespace Elosta
{
    // The small post chain: bloom, depth occlusion, tonemap, grade. Two half-resolution buffers,
    // four blits, no per-frame allocations beyond the temporaries.
    [RequireComponent(typeof(Camera))]
    public class PostFX : MonoBehaviour
    {
        public Material mat;
        public float threshold = 0.72f;
        public float bloom = 0.35f;
        public float exposure = 1.35f;
        public float ao = 0.4f;
        public float aoRadius = 0.9f;
        public float vignette = 0.20f;
        public float saturation = 1.10f;
        public float contrast = 1.16f;
        public float warmth = 0.11f;

        Camera cam;
        static bool logged;

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            if (!logged)
            {
                logged = true;
                Debug.Log("POSTFX active on " + cam.name + " mat=" + mat.name + " shader=" + mat.shader.name
                    + " exposure=" + exposure + " bloom=" + bloom + " ao=" + ao + " contrast=" + contrast);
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
            Graphics.Blit(src, dst, mat, 3);

            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
        }
    }
}
