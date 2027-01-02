// People and what they wear. The light is URP Lit's own (the same BRDF, shadows, sky and reflections), and on top of that:
//  - the street lamps and headlights of the city, which are not Unity lights and which URP Lit cannot see,
//  - the colourway: only points marked as cloth in the mesh change colour, never skin, hair or shoes,
//  - hair and a cap of their own disappear under a hat.
// Colours of the mesh, _GEAR off: red = top, green = bottoms, blue = how light that cloth is (root), alpha 0 = under a hat.
// _GEAR on (hats, chains, bags): the colour itself, and alpha = how smooth.
Shader "LilYpsi/Fit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "white" {}
        [NoScaleOffset][Normal] _BumpMap ("Bumps", 2D) = "bump" {}
        [NoScaleOffset] _HoleMap ("Holes, when they are not in the picture", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Weave ("Threads of the cloth", Range(0, 1)) = 0
        _GearColour ("Colour of a hat", Color) = (1, 1, 1, 1)
        _LetterTint ("Tint of the letter on a hat", Color) = (1, 1, 1, 1)
        _TopTint ("Colourway of the top, alpha = how much", Color) = (1, 1, 1, 0)
        _BottomTint ("Colourway of the bottoms", Color) = (1, 1, 1, 0)
        _UnderHat ("Wears a hat", Float) = 0
        _Studio ("In the studio of the Character Creator", Float) = 0
        _Solid ("Below 1 it is glass", Range(0, 1)) = 1
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Hair: cut out", Float) = 0
        [Toggle(_GEAR)] _Gear ("Something worn", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [HideInInspector] _Behind ("What is behind it", Float) = 0
        [HideInInspector] _Depth ("Hides what is behind it", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #define LILYPSI_OWN_MATERIAL
        #include "City.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_HoleMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _GearColour, _LetterTint, _TopTint, _BottomTint;
        half _Smoothness, _Metallic, _Weave, _UnderHat, _Studio, _Solid;
        CBUFFER_END

        // Throws away what is under the hat, and the holes between hairs.
        void Cut (half4 mark, float2 uv, half alpha)
        {
            #if !defined(_GEAR)
            clip(mark.a - 0.5 * _UnderHat);
            #endif
            #if defined(_ALPHATEST_ON)
            clip(alpha * SAMPLE_TEXTURE2D(_HoleMap, sampler_BaseMap, uv).r - 0.35);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One [_Behind]
            ZWrite [_Depth]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _GEAR
            #pragma multi_compile_fragment _ LILYPSI_RICH
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct Attributes { float4 at : POSITION; half3 normal : NORMAL; half4 tangent : TANGENT; float2 uv : TEXCOORD0; half4 mark : COLOR; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half4 mark : TEXCOORD4;
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                o.world = TransformObjectToWorld(v.at.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tangent = half4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.mark = v.mark;
                return o;
            }

            // The cloth gets a new colour and keeps its folds, seams and prints, as lighter and darker than usual.
            half3 Dye (half3 colour, half4 tint, half much, half usual)
            {
                half light = dot(colour, half3(0.3, 0.59, 0.11)), ratio = light / max(usual * usual, 0.004);
                return lerp(colour, tint.rgb * clamp(pow(max(ratio, 0.001), 0.75), 0.35, 2.2), much * tint.a);
            }

            half4 frag (Varyings i, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 picture = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                Cut(i.mark, i.uv, picture.a);
                half3 n = normalize(i.normal), view = (half3)GetWorldSpaceNormalizeViewDir(i.world), colour = picture.rgb;
                half smooth = _Smoothness, metal = _Metallic;
                #if defined(_GEAR)
                colour *= i.mark.rgb * lerp(_GearColour.rgb, _LetterTint.rgb, step(1.5, i.uv.x)); // past 1.5: a colour of its own
                smooth = i.mark.a;
                if (_Weave > 0)
                {
                    half near = (half)saturate(1.5 - 420 * length(fwidth(i.uv)));
                    colour *= 1 + _Weave * (((half)CityNoise(i.uv * float2(900, 420)) - 0.5) * 0.5 * near + ((half)CityNoise(i.uv * 23) - 0.5) * 0.08);
                }
                #else
                colour = Dye(colour, _TopTint, i.mark.r, i.mark.b);
                colour = Dye(colour, _BottomTint, i.mark.g, i.mark.b);
                #if defined(LILYPSI_RICH) && !defined(_ALPHATEST_ON)
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                half3 t = normalize(i.tangent.xyz), b = cross(n, t) * i.tangent.w;
                n = normalize(t * bump.x + b * bump.y + n * bump.z);
                #endif
                #endif
                n *= IS_FRONT_VFACE(side, 1, -1);

                if (_Studio > 0)
                {
                    // A big soft lamp beside the camera and a cool one behind. Never the sun.
                    half3 lamp = normalize(view + half3(0.55, 0.75, 0)), edge = normalize(half3(-view.x, 0.45, -view.z) + half3(0.35, 0, 0));
                    half front = saturate(dot(n, lamp) * 0.6 + 0.4), rim = pow(1 - saturate(dot(n, view)), 3) * saturate(dot(n, edge) + 0.6);
                    half spot = pow(saturate(dot(n, normalize(lamp + view))), 4 + 90 * smooth * smooth) * smooth * smooth;
                    half3 lit = colour * half3(1.25, 1.2, 1.12) * (0.16 + 0.95 * front * front);
                    half3 up = reflect(-view, n);
                    half3 room = lerp(half3(0.05, 0.055, 0.07), half3(1.5, 1.45, 1.35), smoothstep(-0.1, 0.9, up.y * 0.7 + up.z * 0.35)) + spot * 3;
                    lit = lerp(lit + half3(0.16, 0.2, 0.26) * rim * (1 - smooth * 0.5) + spot * 0.5, colour * room, metal);
                    return half4(lit, _Solid < 1 ? saturate(_Solid + spot) : 1);
                }

                BRDFData brdf;
                half alpha = 1;
                InitializeBRDFData(colour, metal, half3(0, 0, 0), smooth, alpha, brdf);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1, 1, 1, 1), true, false);
                AmbientOcclusionFactor corner = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip), false);
                sun.color *= corner.directAmbientOcclusion;
                half3 c = GlobalIllumination(brdf, SampleSHPixel(half3(0, 0, 0), n), corner.indirectAmbientOcclusion, i.world, n, view);
                c += LightingPhysicallyBased(brdf, sun, n, view);
                #if defined(LILYPSI_RICH) && !defined(_GEAR) && !defined(_ALPHATEST_ON)
                // Skin: the light runs on a little past the edge of the shade, warm, and glows at the rim. Cloth stays matt.
                half skin = (1 - saturate(i.mark.r + i.mark.g)) * smoothstep(0.02, 0.10, picture.r - picture.b);
                half round = dot(n, sun.direction);
                half3 warm = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation * skin);
                c += brdf.diffuse * half3(1, 0.62, 0.45) * warm * ((saturate((round + 0.45) / 1.45) - saturate(round)) * 0.55);
                c += brdf.diffuse * half3(1, 0.8, 0.62) * (pow(1 - saturate(dot(n, view)), 3) * skin * 0.35) * (warm * saturate(round + 0.5) + SampleSHPixel(half3(0, 0, 0), n));
                #endif
                c += CityLights(i.world, n, view, lerp(brdf.diffuse, colour, metal * 0.5), smooth * smooth); // squared: under a street lamp cloth and skin stay matt, and metal and glass still shine
                c = BlendDistanceFog(c, i.clip);
                return half4(c, _Solid < 1 ? saturate(_Solid + Pow4(1 - saturate(dot(n, view)))) : 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _GEAR
            float3 _LightDirection;
            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; half4 mark : COLOR; };
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; half4 mark : TEXCOORD1; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                o.clip = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.at.xyz), TransformObjectToWorldNormal(v.normal), _LightDirection)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.mark = v.mark;
                return o;
            }
            half4 frag (Varyings i) : SV_Target { Cut(i.mark, i.uv, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _GEAR
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; half4 mark : COLOR; };
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; half4 mark : TEXCOORD1; };
            Varyings vert (Attributes v) { Varyings o; o.clip = TransformObjectToHClip(v.at.xyz); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.mark = v.mark; return o; }
            half4 frag (Varyings i) : SV_Target { Cut(i.mark, i.uv, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a); return i.clip.z; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
