// 1.2: a soft dark patch on the ground under every car and person, so they sit on the street
// instead of floating over it where the sun's shadow is thin, far, or off (night, low settings).
// It darkens what is under it (multiply), fades out at its edge, and fades with the fog.
Shader "Game/BlobShadow"
{
    Properties
    {
        _Strength ("Strength", Range(0,1)) = 0.55
    }
    SubShader
    {
        Tags { "Queue"="Transparent-60" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Blend DstColor Zero
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            float _Strength;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float r = length((i.uv - 0.5) * 2.0);
                float a = saturate(1.0 - r);
                a = a * a * (3.0 - 2.0 * a);
                a = sqrt(a) * _Strength;
                fixed4 col = fixed4(1.0 - a, 1.0 - a, 1.0 - a, 1.0);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(1, 1, 1, 1));
                return col;
            }
            ENDCG
        }
    }
}
