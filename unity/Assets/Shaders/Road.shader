// His road texture carries the lane markings, the wear and the patching, and it is very dark
// (mean 0.20). Multiplying it with a tint only goes so far, so this mixes it toward a mid grey
// instead: the markings stay where they are and the base lifts to read as asphalt in daylight.
//
// Close up that left a smooth grey sheet. A detail map drawn in tools/asphalt_detail.py now lies
// over it in world space, twice at two scales so its 4 m tile does not repeat: stones and grain,
// hairline cracks, darker repair patches and stains. Its height gives the surface a small bump
// (the road is Unity's plane primitive, which carries tangents), and the gloss changes with it,
// so a low sun throws a broken sheen down the road instead of a flat colour. The markings are
// picked out of his texture by their brightness and kept clean and a little brighter.
Shader "Game/Road"
{
    Properties
    {
        _MainTex ("Road", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _MidGrey ("Mid Grey", Color) = (0.55, 0.55, 0.57, 1)
        _TexKeep ("Texture Keep", Range(0,1)) = 0.65
        _Glossiness ("Smoothness", Range(0,1)) = 0.12
        _DetailTex ("Detail (albedo, height, gloss)", 2D) = "grey" {}
        _DetailScale ("Detail metres per tile", Float) = 4
        _DetailAmt ("Detail strength", Range(0,2)) = 1
        _Bump ("Bump", Range(0,4)) = 1.4
        _Sheen ("Gloss from detail", Range(0,1)) = 0.32
        _LineBoost ("Marking brightness", Range(0,1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _DetailTex;
        float4 _DetailTex_TexelSize;
        fixed4 _Color;
        fixed4 _MidGrey;
        float _TexKeep;
        float _Glossiness;
        float _DetailScale, _DetailAmt, _Bump, _Sheen, _LineBoost;
        // set by the weather (0 dry, 1 soaked); unset it reads 0
        float _GameWet;

        struct Input { float2 uv_MainTex; float3 worldPos; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 tex = tex2D(_MainTex, IN.uv_MainTex).rgb;
            float3 alb = lerp(_MidGrey.rgb, tex, _TexKeep);

            // the markings are the bright parts of his texture
            float lum = dot(tex, float3(0.3, 0.59, 0.11));
            float mark = smoothstep(0.32, 0.55, lum);

            float2 p = IN.worldPos.xz / _DetailScale;
            float3 d1 = tex2D(_DetailTex, p).rgb;
            float3 d2 = tex2D(_DetailTex, p * 0.37 + float2(0.31, 0.17)).rgb;
            float3 d = lerp(d1, d2, 0.35);

            float amt = _DetailAmt * (1.0 - mark * 0.7);
            alb *= 1.0 + (d.r - 0.5) * 1.1 * amt;
            alb = lerp(alb, alb * (1.0 + _LineBoost), mark);

            // a normal from the height channel, three taps on the near layer
            float e = _DetailTex_TexelSize.x * 1.5;
            float hx = tex2D(_DetailTex, p + float2(e, 0)).g - d1.g;
            float hy = tex2D(_DetailTex, p + float2(0, e)).g - d1.g;
            // the bumps and the gloss grain fade out with distance: far off they are smaller than a
            // pixel and the sun caught them as glitter
            float dist = distance(_WorldSpaceCameraPos, IN.worldPos);
            float near = saturate(1.0 - (dist - 4.0) / 12.0);
            float k = _Bump * amt * (1.0 - _GameWet * 0.6) * near;
            o.Normal = normalize(float3(-hx * k * 4.0, -hy * k * 4.0, 1.0));

            // 1.1 round 2: the grain's sheen halved, it read as glitter in the close shots
            float gloss = _Glossiness + (d.b - 0.5) * _Sheen * near * 0.5 + _Sheen * 0.25;
            // wet: the low spots of the height map hold water and go mirror smooth first
            float puddle = smoothstep(0.50, 0.34, d2.g);
            float wet = saturate(_GameWet * (0.75 + 0.6 * puddle));
            gloss = lerp(gloss, 0.93, wet * (1.0 - mark * 0.3));
            o.Albedo = alb * _Color.rgb * lerp(1.0, 0.55, wet);
            o.Metallic = 0;
            o.Smoothness = saturate(gloss);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
