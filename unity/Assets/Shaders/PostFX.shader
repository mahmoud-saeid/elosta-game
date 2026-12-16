// A small post chain for the built-in pipeline: bloom, depth-based ambient occlusion, ACES
// tonemapping and a warm filmic grade. Four passes, no keywords, no variants, so the PowerVR
// shader compiler has almost nothing to chew on compared with a full post stack.
Shader "Game/PostFX"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
        _BloomTex ("Bloom", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // 0: bright pass, downsample
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Threshold;
            float4 frag (v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float l = max(c.r, max(c.g, c.b));
                float k = saturate((l - _Threshold) / max(_Threshold, 1e-3));
                return float4(c * k, 1.0);
            }
            ENDCG
        }

        // 1: blur across
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 frag (v2f_img i) : SV_Target
            {
                float2 o = float2(_MainTex_TexelSize.x, 0.0) * 1.5;
                float3 c = tex2D(_MainTex, i.uv).rgb * 0.25;
                c += tex2D(_MainTex, i.uv + o).rgb * 0.25;
                c += tex2D(_MainTex, i.uv - o).rgb * 0.25;
                c += tex2D(_MainTex, i.uv + o * 2.0).rgb * 0.125;
                c += tex2D(_MainTex, i.uv - o * 2.0).rgb * 0.125;
                return float4(c, 1.0);
            }
            ENDCG
        }

        // 2: blur down
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 frag (v2f_img i) : SV_Target
            {
                float2 o = float2(0.0, _MainTex_TexelSize.y) * 1.5;
                float3 c = tex2D(_MainTex, i.uv).rgb * 0.25;
                c += tex2D(_MainTex, i.uv + o).rgb * 0.25;
                c += tex2D(_MainTex, i.uv - o).rgb * 0.25;
                c += tex2D(_MainTex, i.uv + o * 2.0).rgb * 0.125;
                c += tex2D(_MainTex, i.uv - o * 2.0).rgb * 0.125;
                return float4(c, 1.0);
            }
            ENDCG
        }

        // 3: bloom, occlusion, tonemap, grade, vignette
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _BloomTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float _Bloom;
            float _Exposure;
            float _AoStrength;
            float _AoRadius;
            float _Vignette;
            float _Saturation;
            float _Contrast;
            float _Warmth;
            float _Tonemap;
            float4 _SunPos;
            float4 _SunCol;

            float3 Aces(float3 x)
            {
                // the Narkowicz fit, cheap and close enough at this size
                float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            float4 frag (v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float3 bl = tex2D(_BloomTex, i.uv).rgb;
                // a broken pixel (NaN) from any material must not turn white through the grade
                c = (c >= 0.0 && c < 64.0) ? c : 0.0;
                bl = (bl >= 0.0 && bl < 64.0) ? bl : 0.0;
                c += bl * _Bloom;

                // 1.1: glare round the sun, only where the sky is open at its spot
                if (_SunPos.z > 0.001)
                {
                    float2 sp = saturate(_SunPos.xy);
                    float2 o = float2(0.012, 0.02);
                    float sky = 0.0;
                    sky += step(0.985, Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sp)));
                    sky += step(0.985, Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sp + float2(o.x, 0))));
                    sky += step(0.985, Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sp - float2(o.x, 0))));
                    sky += step(0.985, Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sp + float2(0, o.y))));
                    sky += step(0.985, Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sp - float2(0, o.y))));
                    sky = 0.25 + 0.75 * (sky / 5.0);
                    // the aspect comes from the script: inside a blit _ScreenParams can be zero, and 0/0 made
                    // every pixel NaN, which the grade turned into a black frame
                    float2 sd = (i.uv - _SunPos.xy) * float2(max(_SunPos.w, 0.1), 1.0);
                    float r = length(sd);
                    // the wide haze only over open sky and far away: on a near wall or the road it laid a
                    // brown veil over the middle of the street when the sun sat low at its end
                    float pd = Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv));
                    float farK = saturate((pd - 0.02) * 12.0);
                    float g = exp(-r * 2.5) * 0.14 * farK + exp(-r * 12.0) * 0.55 + exp(-r * 55.0) * 0.9;
                    float3 gl = _SunCol.rgb * g * _SunPos.z * sky;
                    c += (gl >= 0.0 && gl < 64.0) ? gl : 0.0;
                }

                // ambient occlusion from the depth buffer, a crease test on opposite pairs.
                // The old test darkened a pixel whenever one neighbour was closer, so on the open
                // road (where the pixel below is always nearer) and under every car and kerb it laid
                // a shifted dark copy of the next object 1 m away, stepped row by row as the radius
                // shrank with distance: the stripes across the asphalt. On a flat surface 1/depth is
                // a straight line across the screen, so two opposite neighbours average to this
                // pixel; only a real inside corner (both sides nearer) counts now, and a neighbour
                // more than 1.5 m in front (a car over the road) counts for nothing.
                if (_AoStrength > 0.0)
                {
                    float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv));
                    float occ = 0.0;
                    float2 px = _AoRadius / max(d, 0.5) * float2(0.5625, 1.0);
                    float2 offs[3] = { float2(1.0, 0.0), float2(0.0, 1.0), float2(0.7, 0.7) };
                    [unroll]
                    for (int k = 0; k < 3; k++)
                    {
                        float d1 = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv + offs[k] * px));
                        float d2 = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv - offs[k] * px));
                        float crease = d * (1.0 / d1 + 1.0 / d2) - 2.0;
                        float nearOk = step(d - min(d1, d2), 1.5);
                        occ += saturate(crease * 6.0) * nearOk;
                    }
                    c *= saturate(1.0 - (occ / 3.0) * _AoStrength);
                }

                c *= _Exposure;
                // the film curve only where there is HDR light to compress; on a 0..1 picture it
                // lifts the shade into haze
                if (_Tonemap > 0.5) c = Aces(c);
                c = saturate(c);

                // the grade, in gamma (as the eye sees it) so contrast pivots on the real middle grey
                #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);
                #endif
                c.r += _Warmth * (1.0 - c.r);
                c.b *= 1.0 - _Warmth * 0.5;
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = lerp(float3(l, l, l), c, _Saturation);
                c = saturate((c - 0.5) * _Contrast + 0.5);
                #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);
                #endif

                float2 q = i.uv - 0.5;
                float v = saturate(1.0 - dot(q, q) * _Vignette * 2.4);
                c *= lerp(1.0, v, saturate(_Vignette));

                return float4(c, 1.0);
            }
            ENDCG
        }
    }
}
