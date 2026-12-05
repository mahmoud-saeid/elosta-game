// The city is Godot primitives (boxes, cylinders, spheres) with flat colours, and their UVs are
// per-face, so a normal texture would stretch differently on every wall. This maps in world space
// instead: one texture density everywhere, no UV work, and the material's own colour stays as the
// tint so his palette and his layout are untouched.
Shader "Game/CityTri"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _GlossMap ("Roughness", 2D) = "white" {}
        _Scale ("World Tiling", Float) = 0.28
        _TexStrength ("Texture Strength", Range(0,1)) = 0.9
        _Glossiness ("Smoothness", Range(0,1)) = 0.15
        _Metallic ("Metallic", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _GlossMap;
        fixed4 _Color;
        float _Scale;
        float _TexStrength;
        float _Glossiness;
        float _Metallic;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = normalize(IN.worldNormal);
            float3 w = pow(abs(n), 4.0);
            w /= max(w.x + w.y + w.z, 1e-4);

            float2 ux = IN.worldPos.zy * _Scale;
            float2 uy = IN.worldPos.xz * _Scale;
            float2 uz = IN.worldPos.xy * _Scale;

            float3 alb = tex2D(_MainTex, ux).rgb * w.x
                       + tex2D(_MainTex, uy).rgb * w.y
                       + tex2D(_MainTex, uz).rgb * w.z;
            float rg = tex2D(_GlossMap, ux).r * w.x
                     + tex2D(_GlossMap, uy).r * w.y
                     + tex2D(_GlossMap, uz).r * w.z;

            alb = lerp(float3(1.0, 1.0, 1.0), alb, _TexStrength);
            o.Albedo = alb * _Color.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = saturate(_Glossiness * (1.0 - rg * 0.8));
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
