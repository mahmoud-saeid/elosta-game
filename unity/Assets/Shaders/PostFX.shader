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

            float3 Aces(float3 x)
            {
                // the Narkowicz fit, cheap and close enough at this size
                float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            float4 frag (v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                c += tex2D(_BloomTex, i.uv).rgb * _Bloom;

                // ambient occlusion from the depth buffer: a neighbour that sits closer than this
                // pixel is geometry in front of it, so this pixel is in a corner
                if (_AoStrength > 0.0)
                {
                    float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv));
                    float occ = 0.0;
                    float2 px = _AoRadius / max(d, 0.5) * float2(0.5625, 1.0);
                    float2 offs[6] = {
                        float2( 1.0,  0.0), float2(-1.0,  0.0),
                        float2( 0.0,  1.0), float2( 0.0, -1.0),
                        float2( 0.7,  0.7), float2(-0.7, -0.7)
                    };
                    [unroll]
                    for (int k = 0; k < 6; k++)
                    {
                        float dn = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv + offs[k] * px));
                        occ += saturate((d - dn) / (0.25 * d));
                    }
                    c *= saturate(1.0 - (occ / 6.0) * _AoStrength);
                }

                c *= _Exposure;
                c = Aces(c);

                // warm, slightly filmic: lift the reds, pull the blues, a touch more contrast
                c.r += _Warmth * (1.0 - c.r);
                c.b *= 1.0 - _Warmth * 0.5;
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = lerp(float3(l, l, l), c, _Saturation);
                c = saturate((c - 0.5) * _Contrast + 0.5);

                float2 q = i.uv - 0.5;
                float v = saturate(1.0 - dot(q, q) * _Vignette * 2.4);
                c *= lerp(1.0, v, saturate(_Vignette));

                return float4(c, 1.0);
            }
            ENDCG
        }
    }
}
