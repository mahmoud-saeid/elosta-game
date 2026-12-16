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
        public float threshold = 0.78f;
        public float bloom = 0.32f;
        public float exposure = 1.05f;
        public float ao = 0.35f;
        public float aoRadius = 0.9f;
        public float vignette = 0.18f;
        public float saturation = 1.16f;
        public float contrast = 1.12f;
        public float warmth = 0.035f;
        public bool tonemap = false;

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
            Graphics.Blit(src, dst, mat, 3);

            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
        }
    }
}
