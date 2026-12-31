// A soft daytime sky: a colour fade from the horizon up, a hazy sun and a few slow clouds.
Shader "LilYpsi/Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.80, 0.85, 0.88, 1)
        _Middle ("Middle", Color) = (0.56, 0.70, 0.83, 1)
        _Top ("Top", Color) = (0.33, 0.50, 0.70, 1)
        _Ground ("Below the horizon", Color) = (0.62, 0.65, 0.62, 1)
        _SunColour ("Sun", Color) = (1, 0.94, 0.82, 1)
        _CloudColour ("Clouds", Color) = (0.97, 0.97, 0.96, 1)
        _CloudAmount ("Cloud amount", Range(0, 1)) = 0.45
        _CloudSpeed ("Cloud speed", Float) = 0.004
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Horizon, _Middle, _Top, _Ground, _SunColour, _CloudColour;
            half _CloudAmount;
            float _CloudSpeed;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }

            float hash (float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                half3 c = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0, 0.25, up));
                c = lerp(c, _Top.rgb, smoothstep(0.2, 0.9, up));

                float2 at = d.xz / (d.y + 0.18) * 1.6 + _Time.y * _CloudSpeed;
                float n = noise(at) * 0.55 + noise(at * 2.3 + 7.1) * 0.28 + noise(at * 5.1 + 3.7) * 0.17;
                float cloud = smoothstep(1 - _CloudAmount, 1.25 - _CloudAmount * 0.8, n) * smoothstep(0.03, 0.22, d.y);
                c = lerp(c, _CloudColour.rgb, cloud * 0.75);

                float sun = saturate(dot(d, normalize(_WorldSpaceLightPos0.xyz)));
                c += _SunColour.rgb * (pow(sun, 12) * 0.10 + pow(sun, 900) * 0.9);
                c = lerp(c, _Ground.rgb, smoothstep(0.0, -0.06, d.y));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
