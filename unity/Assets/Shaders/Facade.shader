// The tall blocks outside the street are plain boxes in his dump: only the face toward the ring
// road carries a painted facade quad, so from every other side, and close up, they read as
// unfinished grey-beige slabs. This draws the building on them instead, in world space, so it
// needs no UVs and survives static batching (which bakes the meshes into world space and leaves
// no object matrix to read):
//   - the same CC0 plaster as CityTri, tinted with his colour
//   - a floor every 3.2 m, a bay every 3.6 m, a window in each, set into a lighter surround
//   - wooden shutters, closed or half open, on some windows, the way Cairo blocks look
//   - a thin slab line at each floor and a darker shopfront band at street level
// Roofs (faces pointing up or down) keep the plain plaster.
Shader "Game/Facade"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Scale ("World Tiling", Float) = 0.28
        _TexStrength ("Texture Strength", Range(0,1)) = 0.5
        _Floor ("Floor Height", Float) = 3.2
        _Bay ("Bay Width", Float) = 3.6
        _Glossiness ("Smoothness", Range(0,1)) = 0.1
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
        float _Scale;
        float _TexStrength;
        float _Floor;
        float _Bay;
        float _Glossiness;
        // 0 by day, 1 at night (Tod / NightLights): about half the windows and the shops light up
        float _GameNight;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        float hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        // 1 inside [a, b], 0 outside, with a soft edge of width e so distant windows do not shimmer
        float band(float x, float a, float b, float e)
        {
            return smoothstep(a - e, a + e, x) * (1.0 - smoothstep(b - e, b + e, x));
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = normalize(IN.worldNormal);
            float3 an = abs(n);
            float3 w = pow(an, 4.0);
            w /= max(w.x + w.y + w.z, 1e-4);
            float3 wp = IN.worldPos;

            float3 tex = tex2D(_MainTex, wp.zy * _Scale).rgb * w.x
                       + tex2D(_MainTex, wp.xz * _Scale).rgb * w.y
                       + tex2D(_MainTex, wp.xy * _Scale).rgb * w.z;
            float3 wall = lerp(float3(1.0, 1.0, 1.0), tex, _TexStrength) * _Color.rgb;
            float3 alb = wall;
            float smooth = _Glossiness;
            float3 emit = float3(0.0, 0.0, 0.0);

            if (an.y < 0.5)
            {
                // the horizontal coordinate along this face, and which way the face looks
                float u = an.x > an.z ? wp.z : wp.x;
                float side = an.x > an.z ? sign(n.x) : 2.0 + sign(n.z);
                float v = wp.y;
                float2 cell = float2(u / _Bay, v / _Floor);
                float2 id = floor(cell);
                float2 f = frac(cell);
                // edge softness grows with distance from the window grid's own scale on screen
                float e = clamp(fwidth(cell.x) * 1.5, 0.004, 0.08);

                if (id.y >= 1.0)
                {
                    float h = hash21(id + float2(side * 17.0, side * 5.0));
                    float win = band(f.x, 0.26, 0.74, e) * band(f.y, 0.24, 0.78, e);
                    float sur = band(f.x, 0.21, 0.79, e) * band(f.y, 0.19, 0.83, e) - win;
                    // glass: dark, cool, a little sky in it; a few with a warm curtain behind
                    float3 glass = lerp(float3(0.10, 0.12, 0.15), float3(0.30, 0.25, 0.19), step(0.82, h));
                    // wooden shutters on about a third, brown or green, some only half closed
                    float shut = step(h, 0.34);
                    float halfOpen = step(h, 0.16);
                    float3 wood = lerp(float3(0.36, 0.25, 0.15), float3(0.22, 0.30, 0.22), step(0.25, frac(h * 7.0)));
                    float slats = 0.85 + 0.15 * step(0.5, frac(f.y * 26.0));
                    float shutMask = shut * (halfOpen > 0.5 ? step(0.5, f.x) : 1.0);
                    float3 pane = lerp(glass, wood * slats, shutMask);
                    alb = lerp(alb, wall * 1.12, saturate(sur));
                    alb = lerp(alb, pane, win);
                    smooth = lerp(smooth, 0.55, win * (1.0 - shutMask));
                    // at night a lamp behind about half the windows, warm or the blue of a TV;
                    // closed shutters let a little through their slats
                    float lit = step(0.48, frac(h * 13.7));
                    float3 lampCol = lerp(float3(1.0, 0.72, 0.38), float3(0.55, 0.65, 0.95), step(0.88, frac(h * 31.1)));
                    emit += lampCol * win * lit * lerp(1.0, 0.25, shutMask) * (0.9 + 0.6 * frac(h * 5.3)) * _GameNight;
                    // the floor slab line
                    alb *= 1.0 - 0.18 * band(f.y, 0.0, 0.035, e);
                }
                else
                {
                    // street level: a darker shopfront band with shutter doors every bay
                    float door = band(f.x, 0.10, 0.90, e) * band(f.y, 0.0, 0.80, e);
                    float ribs = 0.88 + 0.12 * step(0.5, frac(v * 6.0));
                    alb = lerp(alb * 0.92, float3(0.40, 0.40, 0.42) * ribs, door);
                    // most shops stay open into the night
                    float open = step(0.3, hash21(float2(floor(u / _Bay), side * 3.0)));
                    emit += float3(1.0, 0.82, 0.55) * door * open * 0.7 * _GameNight * band(f.y, 0.05, 0.75, e);
                }
            }

            o.Albedo = alb;
            o.Emission = emit;
            o.Metallic = 0.0;
            o.Smoothness = smooth;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
