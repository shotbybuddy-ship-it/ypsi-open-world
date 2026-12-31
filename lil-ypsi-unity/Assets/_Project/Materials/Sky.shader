// The sky at any hour: a colour fade from the horizon up, the sun or the moon, layered Midwest clouds and
// a few stars. DayNight changes the colours.
Shader "LilYpsi/Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.66, 0.69, 0.71, 1)
        _Middle ("Middle", Color) = (0.50, 0.56, 0.62, 1)
        _Top ("Top", Color) = (0.34, 0.41, 0.49, 1)
        _Ground ("Below the horizon", Color) = (0.62, 0.65, 0.62, 1)
        _SunColour ("Sun or moon", Color) = (1, 0.94, 0.82, 1)
        _CloudColour ("Clouds", Color) = (0.80, 0.81, 0.81, 1)
        _CloudShade ("Underside of the clouds", Color) = (0.47, 0.50, 0.54, 1)
        _CloudAmount ("Cloud amount", Range(0, 1)) = 0.8
        _CloudSpeed ("Cloud speed", Float) = 0.004
        _Stars ("Stars", Range(0, 1)) = 0
        _Moon ("The disc is the moon", Range(0, 1)) = 0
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

            half4 _Horizon, _Middle, _Top, _Ground, _SunColour, _CloudColour, _CloudShade;
            half _CloudAmount, _Stars, _Moon;
            float _CloudSpeed;
            float4 _MainLightPosition;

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

            float clouds (float2 at) { return noise(at) * 0.52 + noise(at * 2.3 + 7.1) * 0.27 + noise(at * 5.1 + 3.7) * 0.14 + noise(at * 11.3 + 1.9) * 0.07; }

            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                half3 c = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0, 0.25, up));
                c = lerp(c, _Top.rgb, smoothstep(0.2, 0.9, up));

                float2 cell = d.xz / (d.y + 0.4) * 90;
                float star = hash(floor(cell));
                c += step(0.9945, star) * smoothstep(0.24, 0.03, length(frac(cell) - 0.5)) * _Stars * smoothstep(0.05, 0.4, d.y) * (0.3 + star * 0.5);

                float sun = saturate(dot(d, normalize(_MainLightPosition.xyz)));
                half3 halo = _SunColour.rgb * pow(sun, 10) * 0.14;
                half3 disc = _SunColour.rgb * lerp(pow(sun, 900) * 0.9, smoothstep(0.99965, 0.9998, sun) * 1.4 + pow(sun, 300) * 0.12, _Moon);

                float2 at = d.xz / (d.y + 0.16) * 1.3 + _Time.y * _CloudSpeed;
                float n = clouds(at), lit = clouds(at + _MainLightPosition.xz * 0.12);
                float cover = smoothstep(0.98 - _CloudAmount, 1.28 - _CloudAmount * 0.86, n) * smoothstep(0.0, 0.16, d.y);
                half3 cloud = lerp(_CloudShade.rgb, _CloudColour.rgb, saturate(0.5 + (n - lit) * 2.6 + (0.62 - n) * 1.1));
                c += disc * (1 - cover);
                c = lerp(c, cloud, cover * 0.88) + halo;
                c = lerp(c, _Ground.rgb, smoothstep(0.0, -0.06, d.y));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
