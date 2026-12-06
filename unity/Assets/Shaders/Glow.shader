// His mission-giver beacon material, from missions.gd _build_giver(): albedo (1, 0.8, 0.2, 0.28),
// emission (1, 0.72, 0.12) at energy 2, unshaded, cull disabled. Unlit so the cylinder reads as a
// glow from every side instead of shading like a solid post, and bright enough for the bloom pass.
Shader "Game/Glow"
{
    Properties
    {
        _Color ("Albedo", Color) = (1, 0.8, 0.2, 0.28)
        _Emission ("Emission", Color) = (1, 0.72, 0.12, 1)
        _Energy ("Emission Energy", Float) = 2.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color;
            float4 _Emission;
            float _Energy;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                // His Godot added emission above 1 and let bloom carry it. With no bloom the sum
                // clips to white and his translucent yellow marker rendered as a flat pale disc, so
                // the unlit path returns his albedo at his alpha and nothing else.
                return float4(_Color.rgb, _Color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
