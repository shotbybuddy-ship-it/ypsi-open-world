// A round wall of light on the street. Bright at the bottom, fading out high above the houses. The haze does not hide it.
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
            float _CityCleanFeed; // 1 while filming without anything drawn over the city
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
                half far = smoothstep(13, 32, i.away);
                half alpha = fade * fade * lerp(0.42, 0.7, smoothstep(40, 220, i.away)) + 0.14 * wave * fade + 0.6 * band; // stronger from far away
                alpha *= lerp(0.22, 1, far); // thin close by, so the driver can see out
                return half4(lerp(_Color.rgb, 1, band * 0.25), saturate(alpha) * (1 - _CityCleanFeed));
            }
            ENDHLSL
        }
    }
}
