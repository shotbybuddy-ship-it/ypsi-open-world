// A round wall of light on the street. Bright at the bottom, fading out upward. The haze does not hide it.
Shader "LilYpsi/Beacon"
{
    Properties { _Color ("Colour", Color) = (1, 0.8, 0.15, 1) }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Color;
            struct v2f { float4 pos : SV_POSITION; half up : TEXCOORD0; float high : TEXCOORD1; float away : TEXCOORD2; };
            v2f vert (float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.up = uv.y;
                o.high = vertex.y;
                o.away = distance(_WorldSpaceCameraPos, mul(unity_ObjectToWorld, vertex).xyz);
                return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                half fade = 1 - i.up;
                half band = smoothstep(1.3, 0.2, i.high);                          // a bright edge along the street
                half wave = smoothstep(0.75, 1, frac(i.high * 0.22 - _Time.y * 0.5)); // rings that rise
                half alpha = fade * fade * (0.34 + 0.12 * wave) + 0.45 * band;
                alpha *= lerp(0.3, 1, smoothstep(9, 24, i.away)); // thin close by, so the driver can see out
                return half4(lerp(_Color.rgb, 1, band * 0.25), saturate(alpha));
            }
            ENDHLSL
        }
    }
}
