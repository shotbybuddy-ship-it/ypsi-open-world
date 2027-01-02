// Everything solid in the city: roads, walls, grass, trees and cars. Like Unity's Lit, plus
//  - a relief picture (red and green = bumps, blue = shine, alpha = how much is glass) that needs no tangents,
//  - soft dirt and wear in the size of the world, so pictures never look like repeating tiles,
//  - windows and lamps that light up at night, and any number of street lamps and headlights.
// LILYPSI_RICH is on for Balanced and High. Performance leaves the bumps out, for phones.
Shader "LilYpsi/City"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _ReliefMap ("Relief", 2D) = "gray" {}
        _Bump ("Bump strength", Range(0, 3)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.1
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Coat ("Clear coat, for car paint", Range(0, 1)) = 0
        _Mixed ("Turn the picture here and there, so it does not repeat", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Own light", Color) = (0, 0, 0, 1)
        _NightGlow ("Own light only at night", Range(0, 1)) = 0
        _PictureGlow ("Own light has the colours of the picture", Range(0, 1)) = 0
        _LampUv ("Lamps are between these picture positions", Vector) = (2, 3, 0, 0)
        _Patchy ("Dirt and wear", Range(0, 1)) = 0
        _WorldMetres ("Picture laid flat over the world, metres (0 = off)", Float) = 0
        _Wets ("Gets damp patches on High", Range(0, 1)) = 0
        _Solid ("How solid. Below 1 it is glass to look through", Range(0, 1)) = 1
        [HideInInspector] _Behind ("What is behind it", Float) = 0
        [HideInInspector] _Depth ("Hides what is behind it", Float) = 1
        [Toggle(_RELIEF)] _Relief ("Use the relief picture", Float) = 0
        [Toggle(_FRONTS)] _Fronts ("Windows light up", Float) = 0
        [Toggle(_LEAVES)] _Leaves ("Trees and lamps", Float) = 0
        [Toggle(_WATER)] _Water ("Water", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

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
            #pragma shader_feature_local _RELIEF
            #pragma shader_feature_local _ _FRONTS _LEAVES _WATER
            #pragma multi_compile_fragment _ LILYPSI_RICH
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "City.hlsl"

            struct Attributes { float4 at : POSITION; half3 normal : NORMAL; float2 uv : TEXCOORD0; half4 tint : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 tint : TEXCOORD3;
                #if defined(_LEAVES)
                float3 local : TEXCOORD4;
                #endif
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.world = TransformObjectToWorld(v.at.xyz);
                #if defined(_LEAVES)
                o.local = v.at.xyz;
                o.world += CityWind(v.at.xyz, v.uv);
                #endif
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = _WorldMetres > 0 ? o.world.xz / _WorldMetres : TRANSFORM_TEX(v.uv, _BaseMap);
                #if defined(_FRONTS)
                o.tint = v.tint;
                #else
                o.tint = 1;
                #endif
                return o;
            }

            // Bends the normal without tangents: works out from the screen which way the picture runs.
            half3 Bend (half3 n, float3 world, float2 uv, half2 bump)
            {
                float3 dx = ddx(world), dy = ddy(world);
                float2 ux = ddx(uv), uy = ddy(uv);
                float3 px = cross(dy, n), py = cross(n, dx);
                float3 t = px * ux.x + py * uy.x, b = px * ux.y + py * uy.y;
                float size = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-20));
                return normalize(n + (half3)(t * size) * bump.x + (half3)(b * size) * bump.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 picture = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half turned = 0;
                float2 uv2 = float2(i.uv.y, -i.uv.x) * 0.83 + 0.37;
                #if defined(_RELIEF) && !defined(_FRONTS)
                if (_Mixed > 0)
                {
                    turned = (half)smoothstep(0.46, 0.54, CityNoise(i.world.xz * 0.13 + 3));
                    picture = lerp(picture, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv2), turned);
                }
                #endif
                half3 colour = picture.rgb * _BaseColor.rgb;
                half3 n = normalize(i.normal);
                half3 view = (half3)GetWorldSpaceNormalizeViewDir(i.world);
                half smooth = _Smoothness, ao = 1, glass = 0;
                half3 own = _EmissionColor.rgb * lerp(1, (half)_CityNight, _NightGlow) * lerp(half3(1, 1, 1), picture.rgb, _PictureGlow);

                #if defined(_FRONTS)
                colour *= i.tint.rgb * 1.25; // so a wall can also be lighter than its picture
                #endif

                #if defined(_RELIEF)
                half4 relief = SAMPLE_TEXTURE2D(_ReliefMap, sampler_ReliefMap, i.uv);
                #if !defined(_FRONTS)
                if (_Mixed > 0)
                {
                    half4 other = SAMPLE_TEXTURE2D(_ReliefMap, sampler_ReliefMap, uv2);
                    relief = lerp(relief, half4(1 - other.g, other.r, other.ba), turned);
                }
                #endif
                smooth = saturate(relief.b * _Smoothness * 2);
                #if defined(_FRONTS)
                glass = saturate(relief.a * 2 - 1);
                #endif
                #if defined(LILYPSI_RICH)
                n = Bend(n, i.world, i.uv, (relief.rg * 2 - 1) * -_Bump);
                #endif
                #endif

                if (_Patchy > 0)
                {
                    // Big soft stains and small ones. Walls use their height too, so rain streaks run down.
                    float2 flat = i.world.xz + i.world.y * 0.31;
                    half big = (half)CityNoise(flat * 0.045), small = (half)CityNoise(flat * 0.37 + 11);
                    half wear = (big * 0.65 + small * 0.35 - 0.5) * _Patchy;
                    colour *= 1 + wear * 0.9;
                    colour = lerp(colour, dot(colour, half3(0.3, 0.6, 0.1)) * half3(1.04, 1, 0.93), saturate(-wear) * 0.8);
                    smooth *= 1 - wear;
                    #if defined(LILYPSI_RICH)
                    // Close by: the fine grain of concrete, brick and paint, which no picture is sharp enough for.
                    float2 grain = abs(i.normal.y) > 0.6 ? i.world.xz : float2(i.world.x + i.world.z, i.world.y);
                    half close = (half)saturate(1.3 - 26 * length(fwidth(grain)));
                    if (close > 0)
                    {
                        half a = (half)CityNoise(grain * 15), b = (half)CityNoise(grain * 15 + float2(5.2, 11.3));
                        smooth *= 1 + (a - 0.5) * 0.5 * close;
                        n = normalize(n + half3(a - 0.5, 0, b - 0.5) * (0.16 * close * _Patchy));
                    }
                    #endif
                }

                #if defined(LILYPSI_RICH) && defined(_RELIEF) && !defined(_FRONTS)
                // After the rain: damp patches in the low spots, darker and smoother, that mirror the sky and the lamps.
                half wet = (half)_CityWet * _Wets;
                if (wet > 0)
                {
                    float pool = CityNoise(i.world.xz * 0.16 + 20) * 0.68 + CityNoise(i.world.xz * 0.71 + 7) * 0.32;
                    wet *= (half)(smoothstep(0.54, 0.70, pool) * saturate(i.normal.y * 8 - 7));
                    colour *= 1 - 0.38 * wet;
                    smooth = lerp(smooth, 0.86, wet * 0.9);
                    n = normalize(lerp(n, (half3)normalize(i.normal), wet * 0.85));
                }
                #endif

                #if defined(_FRONTS)
                // Gravel and old puddle marks on flat roofs.
                float roof = saturate(n.y * 20 - 19);
                if (roof > 0)
                {
                    half stones = (half)(CityNoise(i.world.xz * 9) * 0.5 + CityNoise(i.world.xz * 21) * 0.5), stain = (half)CityNoise(i.world.xz * 0.35 + 40);
                    colour *= lerp(1, 0.62 + stones * 0.55 + smoothstep(0.55, 0.75, stain) * 0.22, (half)roof);
                }
                #endif

                #if defined(_LEAVES)
                bool lamp = i.uv.x > _LampUv.x && i.uv.x < _LampUv.y;
                bool leaf = i.uv.x > _LampUv.z && i.uv.x < _LampUv.w;
                if (lamp) own += half3(1, 0.72, 0.4) * (3.2 * (half)_CityNight);
                if (leaf)
                {
                    float3 p = i.local * 5.5;
                    half clump = (half)CityNoise(p.xz * 0.55 + p.y * 0.4), fine = (half)CityNoise(p.zy * 2.3 + p.x * 1.4 + 5);
                    half tuft = clump * 0.55 + fine * 0.45;
                    #if defined(LILYPSI_RICH)
                    // Close by every leaf shows. Far away they melt together, or they would flicker.
                    half3 side = abs(n);
                    float2 flat = (side.y > max(side.x, side.z) ? p.xz : side.x > side.z ? p.zy : p.xy) * 1.25;
                    half near = (half)saturate(1.6 - 2.2 * length(fwidth(i.local * 5.5)));
                    half2 one = CityLeaf(flat), two = CityLeaf(flat * 1.13 + 3.37), three = CityLeaf(flat * 0.91 + 8.71);
                    half2 top = one.x > 0.5 ? one : two.x > 0.5 ? two * half2(1, 0.8) : three * half2(1, 0.55);
                    half there = max(one.x, max(two.x, three.x));
                    // Ragged edges: gaps between leaves where the crown turns away from the eye.
                    clip(lerp(tuft, there, near) + saturate(abs(dot(n, view)) * 1.5) - 0.5);
                    tuft = lerp(tuft, clump * 0.45 + there * (0.15 + top.y * 0.5), near);
                    fine = lerp(fine, top.y, near);
                    #endif
                    colour *= 0.42 + tuft * 1.15;
                    ao = 0.55 + tuft * 0.45;
                    n = normalize(n + (half3)(float3(clump, fine, tuft) - 0.5) * 0.9);
                }
                #endif

                #if defined(_WATER)
                float2 w = i.world.xz;
                float t = _Time.y;
                half2 wave = half2(CityNoise(w * 0.55 + float2(t * 0.35, t * 0.22)) - CityNoise(w * 0.62 + float2(9 - t * 0.31, 4)),
                                   CityNoise(w * 0.58 + float2(3, t * 0.38)) - CityNoise(w * 0.5 + float2(t * 0.27, 7)));
                wave += half2(CityNoise(w * 2.3 + t * 0.7) - 0.5, CityNoise(w * 2.1 - t * 0.6) - 0.5) * 0.35;
                float dots = length(fwidth(w));
                wave *= (half)saturate(1.5 - 2.5 * dots); // far away they would only flicker
                #if defined(LILYPSI_RICH)
                half3 swell = lerp(half3(0, 1, 0), CityWaves(w, t), (half)saturate(1.4 - 0.9 * dots));
                n = normalize(half3(swell.x + wave.x * 0.07, swell.y, swell.z + wave.y * 0.07));
                #else
                n = normalize(half3(wave.x * 0.16, 1, wave.y * 0.16));
                #endif
                colour *= 0.75 + 0.5 * (half)CityNoise(w * 0.05);
                #endif

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1, 1, 1, 1), true, false);
                AmbientOcclusionFactor corner = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clip), false);
                ao *= corner.indirectAmbientOcclusion;
                half3 sunlight = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation * corner.directAmbientOcclusion);

                smooth = lerp(smooth, 0.93, glass);
                half metal = _Metallic;
                half3 mirror = lerp(half3(0.04, 0.04, 0.04), colour, metal), body = colour * (1 - metal);
                half rough = max(1 - smooth, 0.045), a = max(rough * rough, 0.003), a2 = a * a;
                half nl = saturate(dot(n, sun.direction)), nv = saturate(dot(n, view));
                float3 h = SafeNormalize(float3(sun.direction) + float3(view));
                float nh = saturate(dot(float3(n), h)), lh = saturate(dot(float3(sun.direction), h));
                float d = nh * nh * (a2 - 1) + 1.00001;
                half shine = (half)min(a2 / (d * d * max(0.1, lh * lh) * (a * 4 + 2)), 60);

                half3 c = (body + mirror * shine) * sunlight * nl;
                #if defined(_LEAVES)
                if (leaf) c += body * sunlight * saturate(-dot(n, sun.direction)) * 0.35; // light through the leaves
                #if defined(LILYPSI_RICH)
                if (leaf)
                {
                    // The light creeps around a crown, and its edge glows a little when the sun is behind it.
                    half round = dot(n, sun.direction);
                    c += body * sunlight * (saturate((round + 0.4) / 1.4) - saturate(round)) * 0.45;
                    c += colour * sunlight * half3(1.1, 1, 0.7) * (pow(1 - nv, 3) * saturate(0.35 - dot(view, sun.direction)) * 0.4);
                }
                #endif
                #endif
                half3 sky = SampleSHPixel(half3(0, 0, 0), n);
                half fresnel = Pow4(1 - nv);
                half3 nightMirror = CityMirrorTint();
                half3 mirrored = GlossyEnvironmentReflection(reflect(-view, n), rough, ao, true) * nightMirror;
                half3 gloss = lerp(mirror, max(half3(smooth, smooth, smooth), mirror), fresnel) / (a2 + 1);
                c += body * sky * ao + mirrored * gloss;
                if (_Coat > 0)
                {
                    half3 clear = GlossyEnvironmentReflection(reflect(-view, normalize(i.normal)), 0.08, ao, true) * nightMirror;
                    c = c * (1 - 0.12 * _Coat) + clear * ((0.05 + 0.75 * fresnel) * _Coat);
                }

                c += CityLights(i.world, n, view, body, smooth);

                #if defined(_FRONTS)
                // tint.a is a lucky number per piece of wall. Some rooms are lit, most warm, a few blue from a TV.
                half luck = i.tint.a, on = step(luck, 0.44 * (half)_CityNight);
                half kind = frac(luck * 37);
                half3 room = kind < 0.72 ? half3(1, 0.62, 0.27) : kind < 0.88 ? half3(1, 0.86, 0.62) : half3(0.42, 0.62, 1) * 0.7;
                half behind = 0.55 + 0.45 * (half)CityNoise(i.world.xy * 1.9 + i.world.z * 1.7);
                c = lerp(c, room * (behind * (0.55 + frac(luck * 91) * 1.1)), on * glass);
                #endif

                c += own;
                c = BlendDistanceFog(c, i.clip);
                // Glass: more like a mirror at a flat angle, and solid from far away.
                return half4(c, _Solid < 1 ? saturate(_Solid + fresnel + distance(i.world, _WorldSpaceCameraPos) * 0.012) : 1);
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
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _LEAVES
            #include "City.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert (Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = TransformObjectToWorld(v.at.xyz);
                #if defined(_LEAVES)
                world += CityWind(v.at.xyz, v.uv); // the shadow moves along
                #endif
                float4 clip = TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(v.normal), _LightDirection));
                return ApplyShadowClamping(clip);
            }
            half4 frag () : SV_Target { return 0; }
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
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _LEAVES
            #include "City.hlsl"
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert (Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = TransformObjectToWorld(v.at.xyz);
                #if defined(_LEAVES)
                world += CityWind(v.at.xyz, v.uv);
                #endif
                return TransformWorldToHClip(world);
            }
            half4 frag (float4 clip : SV_POSITION) : SV_Target { return clip.z; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
