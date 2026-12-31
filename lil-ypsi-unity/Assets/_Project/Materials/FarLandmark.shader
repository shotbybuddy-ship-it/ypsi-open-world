// A landmark seen from far away. Haze hides the ground there, but a tall tower still shows through it,
// like on a real hazy day. Close by, the haze is the same as everywhere else, so nothing jumps.
Shader "LilYpsi/Far Landmark"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.7, 0.65, 0.55, 1)
        _MostHaze ("Most haze", Range(0, 1)) = 0.6
        _HiddenFoot ("Metres of the foot hidden far away", Float) = 5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _BaseColor;
            half _MostHaze, _HiddenFoot;
            float4 _MainLightPosition;
            half4 _MainLightColor;

            struct v2f { float4 pos : SV_POSITION; half3 colour : TEXCOORD0; float2 far : TEXCOORD1; };

            v2f vert (float4 vertex : POSITION, float3 normal : NORMAL)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, vertex).xyz;
                o.pos = UnityObjectToClipPos(vertex);
                half3 n = UnityObjectToWorldNormal(normal);
                o.colour = _BaseColor.rgb * (saturate(dot(n, _MainLightPosition.xyz)) * _MainLightColor.rgb + lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, saturate(n.y)));
                o.far = float2(-UnityObjectToViewPos(vertex).z, world.y - unity_ObjectToWorld._m13);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float haze = saturate(1 - (i.far.x * unity_FogParams.z + unity_FogParams.w));
                float solid = smoothstep(0.7, 1.0, haze);
                haze = min(haze, lerp(1, _MostHaze, solid));
                haze = lerp(haze, 1, solid * (1 - smoothstep(0, _HiddenFoot, i.far.y)));
                return half4(lerp(i.colour, unity_FogColor.rgb, haze), 1);
            }
            ENDHLSL
        }
    }
}
