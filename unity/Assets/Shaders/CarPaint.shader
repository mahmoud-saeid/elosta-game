// The cars' paint. The CC0 car textures are an atlas of white panels (painted at runtime by
// PaintBody through _Color) and dark trim, rubber and grilles. Through the import shader all of
// it came out the same half-matte, so a car read as a grey box. Here the light panels become a
// glossy metallic paint under a clear coat (sharp reflections of the sky and street from the
// reflection probe, a bright fresnel edge), and the dark parts stay satin black plastic.
//
// The coat used to reflect only at the very edge, and only as much as the paint was light: a
// black or dark red car at night came out as a flat black shape. A clear coat is the same
// varnish whatever colour lies under it, so now it reflects the street a little face on and
// strongly at grazing angles on every panel, and the edges catch a soft rim of the sky light,
// so a dark car keeps its shape at night.
Shader "Game/CarPaint"
{
    Properties
    {
        _Color ("Paint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _PaintMetal ("Paint Metallic", Range(0,1)) = 0.55
        _PaintGloss ("Paint Gloss", Range(0,1)) = 0.93
        _TrimGloss ("Trim Gloss", Range(0,1)) = 0.32
        _Coat ("Clear Coat", Range(0,1)) = 0.75
        _Rim ("Night Rim", Range(0,2)) = 0.8
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        half _PaintMetal, _PaintGloss, _TrimGloss, _Coat, _Rim;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
            float3 worldRefl;
            INTERNAL_DATA
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex);
            half lum = dot(t.rgb, half3(0.30, 0.59, 0.11));
            // the painted panels are the light half of the atlas
            half paint = smoothstep(0.42, 0.72, lum);
            o.Albedo = t.rgb * lerp(half3(1, 1, 1), _Color.rgb, paint);
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Metallic = _PaintMetal * paint;
            o.Smoothness = lerp(_TrimGloss, _PaintGloss, paint);
            // a clear coat catches the light at grazing angles whatever the paint underneath
            half fres = pow(1.0 - saturate(dot(normalize(IN.viewDir), o.Normal)), 5.0);
            half3 env = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, WorldReflectionVector(IN, o.Normal)), unity_SpecCube0_HDR);
            // dielectric varnish: about 5 % face on, nearly all of it at the edge
            half coat = (0.05 + 0.95 * fres) * _Coat * paint;
            o.Emission = env * coat
                       + unity_AmbientSky.rgb * fres * _Rim * paint * 0.6;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
