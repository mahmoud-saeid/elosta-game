// 1.1: the hero's own look. His Mixamo export came in with metallic 1 and the body as a
// see-through (BLEND) material, so he read as dull grey metal and cast no shadow. This keeps
// his textures and gives him: no metal, skin found by colour (a little sheen and a warm
// soft glow, like light under the skin), cloth matte, a cool rim light round his edge so he
// stands out from the street, and a solid body that casts and takes shadows.
Shader "Game/Hero"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SkinGloss ("Skin smoothness", Range(0,1)) = 0.42
        _ClothGloss ("Cloth smoothness", Range(0,1)) = 0.18
        _SkinGlow ("Skin glow", Range(0,0.3)) = 0.07
        _RimCol ("Rim", Color) = (0.55,0.62,0.75,1)
        _RimPow ("Rim power", Range(1,8)) = 3.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        sampler2D _MainTex, _BumpMap;
        fixed4 _Color, _RimCol;
        half _SkinGloss, _ClothGloss, _SkinGlow, _RimPow;
        struct Input { float2 uv_MainTex; float3 viewDir; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed3 c = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            // skin: warm, red over green over blue, not too dark, not grey
            half warm = saturate((c.r - c.b) * 5.0 - 0.45) * saturate((c.r - c.g) * 8.0 + 0.2);
            half skin = warm * saturate(c.r * 4.0 - 0.6);
            o.Albedo = c;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Metallic = 0;
            o.Smoothness = lerp(_ClothGloss, _SkinGloss, skin);
            half rim = pow(1.0 - saturate(dot(normalize(IN.viewDir), o.Normal)), _RimPow);
            o.Emission = c * float3(1.0, 0.55, 0.45) * _SkinGlow * skin + _RimCol.rgb * rim * 0.22;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
