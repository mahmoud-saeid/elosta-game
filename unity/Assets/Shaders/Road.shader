// His road texture carries the lane markings, the wear and the patching, and it is very dark
// (mean 0.20). Multiplying it with a tint only goes so far, so this mixes it toward a mid grey
// instead: the markings stay where they are and the base lifts to read as asphalt in daylight.
Shader "Game/Road"
{
    Properties
    {
        _MainTex ("Road", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _MidGrey ("Mid Grey", Color) = (0.55, 0.55, 0.57, 1)
        _TexKeep ("Texture Keep", Range(0,1)) = 0.65
        _Glossiness ("Smoothness", Range(0,1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _MidGrey;
        float _TexKeep;
        float _Glossiness;

        struct Input { float2 uv_MainTex; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 tex = tex2D(_MainTex, IN.uv_MainTex).rgb;
            float3 alb = lerp(_MidGrey.rgb, tex, _TexKeep);
            o.Albedo = alb * _Color.rgb;
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
