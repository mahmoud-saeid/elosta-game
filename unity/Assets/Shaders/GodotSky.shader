// Port of the game's Godot sky shader (assets/sky/panorama_sky.gdshader):
// panorama sampled by direction, blended into a warm horizon colour below the skyline.
Shader "Game/GodotSky"
{
    Properties
    {
        _MainTex ("Panorama", 2D) = "white" {}
        _HorizonCol ("Horizon Colour", Color) = (0.86, 0.79, 0.67, 1)
        _Soft ("Horizon Softness", Float) = 0.10
        _Exposure ("Exposure", Float) = 1.0
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Glow ("Horizon glow", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _HorizonCol;
            float _Soft;
            float _Exposure;
            float4 _Tint;
            float4 _Glow;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float u = atan2(d.x, d.z) / 6.2831853 + 0.5;
                float v = 1.0 - acos(clamp(d.y, -1.0, 1.0)) / 3.14159265;
                float3 c = tex2D(_MainTex, float2(u, v)).rgb;
                float k = smoothstep(-_Soft, _Soft * 1.6, d.y);
                float3 col = lerp(_HorizonCol.rgb, c * _Tint.rgb, k);
                // 1.1: the city's own light low on the night horizon, fading up into the sky
                col += _Glow.rgb * exp(-max(d.y, 0.0) * 7.0) * k;
                return float4(col * _Exposure, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
