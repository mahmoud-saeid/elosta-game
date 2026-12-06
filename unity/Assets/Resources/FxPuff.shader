// Particles and decals for the fire and smoke effects (car explosions, burning wrecks, damage
// smoke, the cafe shisha). His Godot used soft round billboards (_fx_soft) blended additively for
// fire and alpha for smoke; this draws the same soft disc procedurally so no texture is needed.
// _Shape: 0 soft puff with a little breakup, 1 solid (debris), 2 thin ring (shockwave), 3 leaf.
// Kept in Resources so the player build always carries it for Shader.Find.
Shader "Game/FxPuff"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Shape ("Shape", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color;
            float _Shape;
            float _SrcBlend;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            float4 frag (v2f i) : SV_Target
            {
                float a = 1.0;
                if (_Shape < 0.5)
                {
                    float2 q = i.uv * 2.0 - 1.0;
                    float d = length(q);
                    float n = noise(i.uv * 5.0) * 0.6 + noise(i.uv * 11.0) * 0.4;
                    a = saturate(1.0 - d) ;
                    a = a * a * (0.55 + 0.9 * n);
                }
                else if (_Shape > 2.5)
                {
                    // a leaf: pointed at both ends, a darker midrib
                    float2 q = i.uv * 2.0 - 1.0;
                    float w = 0.46 * (1.0 - q.y * q.y);
                    a = saturate((w - abs(q.x)) * 18.0);
                    i.color.rgb *= 1.0 - 0.35 * saturate(1.0 - abs(q.x) * 25.0);
                }
                else if (_Shape > 1.5)
                {
                    float d = length(i.uv * 2.0 - 1.0);
                    a = saturate(1.0 - abs(d - 0.86) / 0.12);
                }
                a = saturate(a * i.color.a);
                // additive (One One) wants premultiplied colour; alpha blend ignores the multiply
                return float4(i.color.rgb * (_SrcBlend < 1.5 ? a : 1.0), a);
            }
            ENDCG
        }
    }
    Fallback Off
}
