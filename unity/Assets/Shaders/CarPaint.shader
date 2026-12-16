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
//
// 1.1: the street's reflection probe can come up empty (it is rendered once, and never in the
// editor frames), and then the metallic paint has nothing to reflect and reads as flat grey by day
// and black by night. So the paint carries its own simple surroundings as a floor under the probe:
// the sky colour above, the street's colour below, a bright horizon line between them (by night a
// warm line, the street lamps), the way a car advert's studio strip lights the body.
// 1.1 round 3: with a real street in the probe the 0.55 metal turned a white taxi into grey
// chrome from above. Car paint is mostly its own colour under the varnish, so the metal is 0.22
// and the varnish (the coat term) carries the reflections.
Shader "Game/CarPaint"
{
    Properties
    {
        _Color ("Paint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _PaintMetal ("Paint Metallic", Range(0,1)) = 0.22
        _PaintGloss ("Paint Gloss", Range(0,1)) = 0.90
        _TrimGloss ("Trim Gloss", Range(0,1)) = 0.32
        _Coat ("Clear Coat", Range(0,1)) = 0.75
        _Rim ("Night Rim", Range(0,2)) = 0.8
        _Studio ("Built-in Surroundings", Range(0,2)) = 1.0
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
        half _PaintMetal, _PaintGloss, _TrimGloss, _Coat, _Rim, _Studio;
        float _GameNight;

        // the simple surroundings: sky above, street below, a bright horizon line between
        half3 Studio(float3 r)
        {
            half up = r.y;
            half3 sky = lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, saturate(up * 1.6)) * 0.7;
            half3 gnd = lerp(unity_AmbientEquator.rgb * 0.55, unity_AmbientGround.rgb * 0.35, saturate(-up * 4.0));
            half3 c = up > 0.0 ? sky : gnd;
            half hz = exp(-((up - 0.10) * (up - 0.10)) * 900.0);
            half soft = exp(-((up - 0.16) * (up - 0.16)) * 60.0);
            half3 dayLine = unity_AmbientSky.rgb * 0.9 + 0.1;
            half3 nightLine = half3(1.0, 0.70, 0.40) * 0.55;
            half n = saturate(_GameNight);
            c += hz * lerp(dayLine, nightLine, n) + soft * lerp(unity_AmbientSky.rgb * 0.25, nightLine * 0.25, n);
            return c;
        }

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
            float3 rv = WorldReflectionVector(IN, o.Normal);
            half3 probe = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, rv), unity_SpecCube0_HDR);
            // a probe that was never rendered holds garbage (it came out as minus-infinity in the
            // frames: black cars before, white ones once the surroundings were added), so keep it
            // to real light values
            // (a comparison is false for NaN, so this also drops it, which min and max may not)
            probe = (probe >= 0.0 && probe < 6.0) ? probe : 0.0;
            half3 studio = Studio(rv) * _Studio;
            // what the probe misses, the built-in surroundings fill; where the probe has the street,
            // it wins and this adds next to nothing
            half3 missing = max(studio - probe, 0.0);
            half3 env = probe + missing;
            // dielectric varnish: about 5 % face on, nearly all of it at the edge
            half coat = (0.06 + 0.94 * fres) * _Coat * paint;
            o.Emission = env * coat
                       // the metal flake under the varnish reflects in the paint's own colour; the
                       // standard lighting already does this from the probe, so only what it misses
                       + missing * o.Albedo * o.Metallic * 0.45
                       + unity_AmbientSky.rgb * fres * _Rim * paint * 0.6;
            o.Emission = (o.Emission >= 0.0 && o.Emission < 8.0) ? o.Emission : 0.0;
            // never more than a varnish can give back: the frames showed whole cars burnt to white
            o.Emission = min(o.Emission, 0.6);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
