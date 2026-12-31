// The water of the big map. The picture holds depths, and the shore is where they pass the middle, so it stays sharp at every zoom.
Shader "LilYpsi/MapWater"
{
    Properties { _MainTex ("Depths", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct v2f { float4 pos : SV_POSITION; half4 colour : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.colour = v.color;
                o.uv = v.texcoord.xy;
                return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                float depth = tex2D(_MainTex, i.uv).r;
                i.colour.a *= saturate((depth - 0.5) / max(fwidth(depth), 0.004) + 0.5);
                return i.colour;
            }
            ENDHLSL
        }
    }
}
