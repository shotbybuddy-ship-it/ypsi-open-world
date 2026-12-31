// A soft round glow that adds light, for lamps. Always the same size, never lit by the sun.
Shader "LilYpsi/Glow"
{
    Properties { [HDR] _Color ("Colour", Color) = (1, 0.1, 0.05, 1) }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Color;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = uv * 2 - 1;
                return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                half fade = saturate(1 - length(i.uv));
                return half4(_Color.rgb * fade * fade, 1);
            }
            ENDHLSL
        }
    }
}
