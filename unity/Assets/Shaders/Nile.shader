// The Nile. One flat sheet of water, and everything that makes it read as water is worked out per
// pixel, with no second camera and no probe (the phone's probe has come out wrong before):
//   - two scrolling layers of waves, a third close to the camera, flattening out with distance
//   - the sky in it by the angle you look at, from the colours NileLife sets for the hour
//   - the far bank's buildings, their lit windows, the Cairo Tower and the bridge's lamps, each
//     found by following the reflected ray to where that thing stands
//   - the sun's path of glitter, the bridge's shade, and a thin wash along the stone banks
Shader "Game/Nile"
{
    Properties
    {
        _Waves ("Wave slopes (rg) and height (b)", 2D) = "grey" {}
        _Amp ("Wave strength", Range(0,1)) = 0.30
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" }
        LOD 100
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _Waves;
            float _Amp;
            // set by NileLife, linear colours; w of _NileSun is the night, 0 to 1
            float4 _NileZenith, _NileHorizon, _NileDeep, _NileBank, _NileSun;

            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; UNITY_FOG_COORDS(1) };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float hash1(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 4375.85); }

            // 1 on the water under the deck (16 m wide, z 92 to 136), soft at its edges
            float deck(float2 p) { return smoothstep(9.0, 7.6, abs(p.x)) * step(91.0, p.y) * smoothstep(137.0, 136.0, p.y); }

            float4 frag (v2f i) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - i.wp;
                float dist = length(toCam);
                float3 V = toCam / dist;
                float2 p = i.wp.xz;
                float t = _Time.y;
                float night = _NileSun.w;

                float3 w1 = tex2D(_Waves, p * 0.028 + t * float2(0.0075, 0.0032)).rgb - 0.5;
                float3 w2 = tex2D(_Waves, p.yx * 0.075 + t * float2(-0.012, 0.016)).rgb - 0.5;
                float3 w3 = tex2D(_Waves, p * 0.24 + t * float2(0.045, -0.03)).rgb - 0.5;
                float near = saturate(1.0 - dist / 55.0);
                float2 slope = w1.xy + w2.yx * 0.7 + w3.xy * 0.55 * near;
                slope *= _Amp / (1.0 + dist * 0.012);
                float3 N = normalize(float3(-slope.x, 1.0, -slope.y));

                float ndv = saturate(dot(N, V));
                float fres = 0.05 + 0.95 * pow(1.0 - ndv, 4.5);

                float3 R = reflect(-V, N);
                R.y = abs(R.y) + 0.004;
                float flatLen = max(length(R.xz), 1e-3);
                float rise = R.y / flatLen;
                float3 refl = lerp(_NileHorizon.rgb, _NileZenith.rgb, pow(saturate(rise * 1.5), 0.55));

                // the bank the reflected ray meets: buildings on the city side, low trees on the others
                bool city = R.z < 0.0;
                float bankZ = city ? 78.0 : ((abs(p.x) < 52.0 && p.y < 136.0) ? 139.0 : 197.0);
                float hitT = (bankZ - p.y) / (abs(R.z) < 1e-3 ? 1e-3 : R.z);
                float hitX = p.x + R.x * hitT;
                float hitH = R.y * hitT - 1.9;
                float cell = floor(hitX / 21.0);
                float tall = city ? 12.0 + 11.0 * hash1(float2(cell, 3.0)) : 1.5 + 3.5 * hash1(float2(floor(hitX / 7.0), 5.0));
                float onBank = step(0.0, hitT) * smoothstep(tall + 1.2, tall - 0.4, hitH) * saturate(1.6 - hitT / 260.0);
                float3 bankCol = _NileBank.rgb * (city ? 0.8 + 0.4 * hash1(float2(cell, 9.0)) : 0.0) + (city ? 0.0 : 1.0) * _NileBank.rgb * float3(0.42, 0.62, 0.30);
                float win = step(0.55, hash1(floor(float2(hitX / 2.6, hitH / 3.0)))) * (city ? 1.0 : 0.0) * step(0.0, hitH);
                bankCol += win * night * float3(0.85, 0.52, 0.20);
                refl = lerp(refl, bankCol, onBank);

                // the Cairo Tower at (0, 160), 74 m to its top
                float2 rd = R.xz / flatLen;
                float2 tp = float2(0.0, 160.0) - p;
                float along = dot(tp, rd);
                float off = abs(tp.x * rd.y - tp.y * rd.x);
                float th = along * rise - 1.9;
                float wide = th > 56.0 ? 7.0 : 4.2;
                float tower = step(0.0, along) * smoothstep(wide, wide - 1.6, off) * smoothstep(75.0, 72.0, th);
                refl = lerp(refl, lerp(_NileBank.rgb * 1.15, float3(1.0, 0.62, 0.24), night), tower * 0.9);

                // lamps on the bridge's two rails: ten metres apart, 4.9 m up
                float railX = p.x > 0.0 ? 7.8 : -7.8;
                float lt = (railX - p.x) / (abs(R.x) < 1e-3 ? 1e-3 : R.x);
                float lz = p.y + R.z * lt, lh = R.y * lt - 1.9;
                float dz = abs(frac((lz - 94.0) / 10.0 + 0.5) - 0.5) * 10.0;
                float lamp = step(0.0, lt) * step(90.0, lz) * step(lz, 137.0) * exp(-dz * dz * 0.9 - (lh - 4.9) * (lh - 4.9) * 0.10);
                refl += lamp * night * float3(2.0, 1.25, 0.55);
                // and the bridge itself, a dark band between the water and the rail
                float brg = step(0.0, lt) * step(91.0, lz) * step(lz, 137.0) * smoothstep(1.9, 1.4, lh);
                refl = lerp(refl, _NileBank.rgb * 0.45, brg * 0.85);

                // the water's own colour: lighter where a wave stands up, darker under the deck
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float2 shadeAt = p + L.xz * (2.1 / max(L.y, 0.2));
                float under = deck(p);
                float shade = max(under, deck(shadeAt) * (1.0 - night));
                float3 body = _NileDeep.rgb * (1.0 + (w1.z + w2.z) * 0.9);
                body *= 1.0 - 0.55 * shade;
                refl *= 1.0 - 0.65 * under;

                float3 col = lerp(body, refl, fres);

                // the sun (or the moon) broken up on the waves
                float3 H = normalize(L + V);
                float ndh = saturate(dot(N, H));
                float glint = pow(ndh, 420.0) * 3.0 + pow(ndh, 60.0) * 0.16;
                col += _NileSun.rgb * glint * (1.0 - shade);

                // a thin broken wash where the water meets the stone
                float edge = min(min(abs(p.y - 94.0), abs(p.y - 188.0)), abs(p.x - 68.0));
                float2 isl = max(abs(p - float2(0.0, 163.0)) - float2(52.0, 27.0), 0.0);
                edge = min(edge, length(isl));
                float foam = smoothstep(0.9, 0.0, edge + w2.z * 1.6 + sin(t * 0.8 + p.x * 0.3 + p.y * 0.25) * 0.15);
                col = lerp(col, _NileBank.rgb * 0.9 + 0.02, foam * 0.35);

                UNITY_APPLY_FOG(i.fogCoord, col);
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
