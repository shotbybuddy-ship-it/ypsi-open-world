// A soft dark patch under a car, so it stands on the road instead of floating.
Shader "LilYpsi/Shade"
{
    Properties { _Dark ("How dark", Range(0, 1)) = 0.75 }
    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        ZWrite Off
        Offset -2, -2
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Dark;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float far : TEXCOORD1; };
            v2f vert (float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = uv * 2 - 1;
                o.far = saturate(1 - o.pos.w / 160);
                return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                // A box with round, soft edges.
                float2 d = max(abs(i.uv) - float2(0.52, 0.70), 0) / float2(0.48, 0.30);
                half shade = pow(saturate(1 - length(d)), 1.6) * _Dark * i.far;
                return half4((1 - shade).xxx, 1);
            }
            ENDHLSL
        }
    }
}
