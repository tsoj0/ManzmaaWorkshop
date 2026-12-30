// LivingGer/Felt Wind - the same felt as LivingGer/Felt, for ropes and cloth that move in the wind.
//
// The wind itself (direction, strength, gusts) comes from the LivingGerWind script: one per scene. Without it nothing moves.
// How each point moves is stored in the mesh, in the vertex colour "Wind":
//   A = 1          hangs loose (rope, scarf, washing):  R = how far it sways (1 = 0.5 m), G = its rhythm
//   A = 0          flag:             R = how far it waves (1 = 0.5 m), G = the way from the pole (0) to the tip (1)
//   A = 0.3 - 0.7  stretched cloth:  B = how far it lifts (1 = 8 cm), G = its rhythm, R = compass direction, A = 0.3 sideways .. 0.7 straight up
// A mesh without vertex colours reads as white and stays still.
// Extra cost over LivingGer/Felt: a few sines per vertex, nothing per pixel.
Shader "LivingGer/Felt Wind"
{
    Properties
    {
        [MainTexture] _BaseMap("Wool Colour (atlas)", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _FeltDetail("Felt Detail (T_Felt_Detail, sRGB off)", 2D) = "grey" {}
        _DetailTiles("Fibre Tiles per Metre", Float) = 2
        _MottleTiles("Mottle Tiles per Metre", Float) = 0.35
        _FibreContrast("Fibre Contrast", Range(0, 0.6)) = 0.3
        _MottleContrast("Mottle Contrast", Range(0, 0.5)) = 0.14
        _FibreNormal("Fibre Bumpiness", Range(0, 2)) = 1
        _Wrap("Soft Light Wrap", Range(0, 1)) = 0.4
        _Smoothness("Smoothness", Range(0, 0.3)) = 0.05
        _FuzzStrength("Fuzz (edge glow)", Range(0, 2)) = 0.6
        _FuzzPower("Fuzz Width (higher = thinner)", Range(1, 8)) = 3
        _FuzzWhiten("Fuzz Whiteness", Range(0, 1)) = 0.35
        [HDR] _EmissionColor("Emission (hover glow)", Color) = (0, 0, 0, 1)
        _WindSway("Wind: Sway (ropes, hanging cloth, flag)", Range(0, 3)) = 1
        _WindLift("Wind: Lift (stretched cloth)", Range(0, 3)) = 1
        // Added in the Manzmaa project, as in its LivingGer/Felt: fine fibres shimmer far away in VR, so they fade out.
        _DetailFadeStart("Fibre Fade Start (m)", Float) = 1.5
        _DetailFadeEnd("Fibre Fade End (m)", Float) = 6

        // used by URP's shadow / depth passes
        [HideInInspector] _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _Surface("__surface", Float) = 0.0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        float4 _BaseMap_TexelSize;
        half4 _BaseColor;
        half4 _EmissionColor;
        float _DetailTiles;
        float _MottleTiles;
        half _FibreContrast;
        half _MottleContrast;
        half _FibreNormal;
        half _Wrap;
        half _Smoothness;
        half _FuzzStrength;
        half _FuzzPower;
        half _FuzzWhiten;
        half _Cutoff;
        half _Surface;
        float _WindSway;
        float _WindLift;
        float _DetailFadeStart;
        float _DetailFadeEnd;
        UNITY_TEXTURE_STREAMING_DEBUG_VARS;
    CBUFFER_END

    half4 _BakedLightTint;   // global: how much darker the lightmaps are, 0 = as baked

    TEXTURE2D(_FeltDetail);
    SAMPLER(sampler_FeltDetail);

    // Set every frame by LivingGerWind.cs: xy = the way the wind blows (world x and z) times its strength 0..1,
    // z = a clock that runs faster in strong wind, w = how much the wind comes in gusts 0..1.
    float4 _LivingGerWind;

    void MoveInWind(inout float3 positionWS, inout float3 normalWS, float4 mark)
    {
        float strength = length(_LivingGerWind.xy);
        if (strength < 0.001 || mark.r + mark.g + mark.b > 2.99) return;        // calm, or a mesh without wind marks

        float3 dir = float3(_LivingGerWind.x, 0, _LivingGerWind.y) / strength;
        float3 side = float3(dir.z, 0, -dir.x);
        float t = _LivingGerWind.z;
        float along = dot(positionWS, dir);
        float gust = 0.5 + 0.25 * (sin(t * 0.55 - along * 0.25) + sin(t * 0.23 - along * 0.11 + 1.7));      // gusts travel over the camp
        float force = strength * lerp(1.0, gust, _LivingGerWind.w);
        float sway = mark.r * 0.5 * _WindSway;

        if (mark.a < 0.25)          // flag: waves run from the pole to the tip
        {
            float size = sway * sqrt(force);
            float wave = t * 6.0 - mark.g * 6.9;
            float slope = size * 0.85 * cos(wave) * -7.4;
            normalWS = normalize(normalWS - dir * (slope * dot(normalWS, side)));
            positionWS += side * (size * (0.85 * sin(wave) + 0.15 * sin(wave * 1.7 + positionWS.y * 3.0)));
            return;
        }

        float beat = mark.g * 6.2832 + positionWS.x * 0.9 + positionWS.z * 0.6;
        if (mark.a > 0.75)          // hangs loose: leans with the wind and swings
        {
            float lean = sway * force * (0.55 + 0.30 * sin(t * 1.9 + beat) + 0.12 * sin(t * 3.1 + beat * 1.7) + 0.06 * sin(t * 6.3 + beat * 2.3 + positionWS.y * 4.0));
            float swing = sway * force * 0.25 * sin(t * 1.3 + beat * 1.3 + 1.0);
            positionWS += dir * lean + side * swing;
            positionWS.y += (lean * lean + swing * swing) * 0.9;                // what swings out also rises a little
        }
        else                        // stretched cloth: lifts off and settles again, more on the side away from the wind
        {
            float compass = mark.r * 6.2832;
            float up = (mark.a - 0.3) * 3.927;
            float3 lift = TransformObjectToWorldDir(float3(sin(compass) * cos(up), sin(up), cos(compass) * cos(up)));
            positionWS += lift * (mark.b * 0.08 * _WindLift * force * (0.55 + 0.45 * sin(t * 2.4 + beat)) * (0.75 + 0.25 * dot(lift, dir)));
        }
    }

    // Wool colour (no lighting). Also used by the Meta pass for lightmap bounce.
    half3 FeltAlbedo(float2 uv, half fibre, half mottle)
    {
        half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
        return base * lerp(1.0h - _FibreContrast, 1.0h + _FibreContrast, fibre)
                    * lerp(1.0h - _MottleContrast, 1.0h + _MottleContrast, mottle);
    }

    // Dominant-axis planar projection in object space. Gradients come from the position, so mip
    // selection stays smooth where the projection axis switches.
    void FeltDetail(float3 posOS, half3 nOS, half fade, out half4 fibre, out half mottle, out half3 nDetailOS)
    {
        half3 a = abs(nOS);
        bool px = a.x >= a.y && a.x >= a.z;
        bool py = !px && a.y >= a.z;
        float3 dx = ddx(posOS);
        float3 dy = ddy(posOS);
        float2 uv  = px ? posOS.zy : (py ? posOS.xz : posOS.xy);
        float2 gx  = px ? dx.zy    : (py ? dx.xz    : dx.xy);
        float2 gy  = px ? dy.zy    : (py ? dy.xz    : dy.xy);
        half3 t    = px ? half3(0, 0, 1) : half3(1, 0, 0);
        half3 b    = py ? half3(0, 0, 1) : half3(0, 1, 0);

        fibre = half4(0.5h, 0.5h, 0.5h, 0.5h);
        UNITY_BRANCH if (fade > 0.001h)
            fibre = SAMPLE_TEXTURE2D_GRAD(_FeltDetail, sampler_FeltDetail, uv * _DetailTiles, gx * _DetailTiles, gy * _DetailTiles);
        fibre.b = lerp(0.5h, fibre.b, fade);
        mottle = SAMPLE_TEXTURE2D_GRAD(_FeltDetail, sampler_FeltDetail, uv * _MottleTiles, gx * _MottleTiles, gy * _MottleTiles).a;
        half2 nxy = (fibre.rg * 2.0h - 1.0h) * (_FibreNormal * fade);
        nDetailOS = normalize(nOS + t * nxy.x + b * nxy.y);
    }
    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex FeltVertex
            #pragma fragment FeltFragment

            // URP keywords (same set as URP 17 Lit, minus debug/DOTS)
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS        : POSITION;
                float3 normalOS          : NORMAL;
                float2 texcoord          : TEXCOORD0;
                float2 staticLightmapUV  : TEXCOORD1;
                float2 dynamicLightmapUV : TEXCOORD2;
                float4 windMark          : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv               : TEXCOORD0;
                float3 positionWS       : TEXCOORD1;
                float3 normalWS         : TEXCOORD2;
                float3 positionOS       : TEXCOORD3;
                half3  normalOS         : TEXCOORD4;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD5;
            #else
                half  fogFactor         : TEXCOORD5;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord      : TEXCOORD6;
            #endif
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
            #ifdef DYNAMICLIGHTMAP_ON
                float2 dynamicLightmapUV : TEXCOORD9;
            #endif
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion   : TEXCOORD10;
            #endif
                float4 positionCS       : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings FeltVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);
                MoveInWind(vertexInput.positionWS, normalInput.normalWS, input.windMark);
                vertexInput.positionVS = TransformWorldToView(vertexInput.positionWS);
                vertexInput.positionCS = TransformWorldToHClip(vertexInput.positionWS);
                float4 ndc = vertexInput.positionCS * 0.5f;
                vertexInput.positionNDC.xy = float2(ndc.x, ndc.y * _ProjectionParams.x) + ndc.w;
                vertexInput.positionNDC.zw = vertexInput.positionCS.zw;
                half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
                half fogFactor = 0;
            #if !defined(_FOG_FRAGMENT)
                fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #endif

                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.positionWS = vertexInput.positionWS;
                output.normalWS = normalInput.normalWS;
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
            #ifdef DYNAMICLIGHTMAP_ON
                output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
            #endif
                OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
            #else
                output.fogFactor = fogFactor;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            // one light on wool: wrapped diffuse + fuzz (no specular highlight - felt has none)
            half3 FeltLight(BRDFData brdf, Light light, half3 N, half3 V, half3 fuzzCol, half rim)
            {
                half NdotL = dot(N, light.direction);
                half wrap = saturate((NdotL + _Wrap) / (1.0h + _Wrap));
                half back = 1.0h + saturate(dot(-V, light.direction));
                half3 fuzz = fuzzCol * (rim * _FuzzStrength * 0.5h * back * saturate(NdotL * 0.5h + 0.5h));
                return (brdf.diffuse * wrap + fuzz) * light.color * (light.distanceAttenuation * light.shadowAttenuation);
            }

            void FeltFragment(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out float4 outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 fibre; half mottle; half3 nDetailOS;
                float viewDist = distance(input.positionWS, GetCameraPositionWS());
                half fibreFade = saturate((_DetailFadeEnd - viewDist) / max(_DetailFadeEnd - _DetailFadeStart, 0.01));
                FeltDetail(input.positionOS, normalize(input.normalOS), fibreFade, fibre, mottle, nDetailOS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = FeltAlbedo(input.uv, fibre.b, mottle);
                surfaceData.metallic = 0;
                surfaceData.specular = 0;
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = _EmissionColor.rgb;
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                // the fibres stay in place on the cloth; the tilt of a waving flag is added on top
                float3 tilt = input.normalWS - TransformObjectToWorldNormal(input.normalOS);
                inputData.normalWS = NormalizeNormalPerPixel(TransformObjectToWorldNormal(nDetailOS) + tilt);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
            #else
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
            #endif
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                // baked GI (lightmaps / probes / APV), as URP Lit does it
            #if defined(DYNAMICLIGHTMAP_ON)
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS,
                    inputData.viewDirectionWS, input.positionCS.xy, input.probeOcclusion, inputData.shadowMask);
            #else
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #endif

                BRDFData brdfData;
                InitializeBRDFData(surfaceData, brdfData);
                BRDFData brdfDataClearCoat = CreateClearCoatBRDFData(surfaceData, brdfData);
                half4 shadowMask = CalculateShadowMask(inputData);
                AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData, surfaceData);
                uint meshRenderingLayers = GetMeshRenderingLayer();
                Light mainLight = GetMainLight(inputData, shadowMask, aoFactor);
            #if defined(LIGHTMAP_ON)
                inputData.bakedGI *= 1.0h + _BakedLightTint.rgb;   // clouding over, before the rainy light takes over (GerCoverState)
            #endif
                MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);

                half3 N = inputData.normalWS;
                half3 V = inputData.viewDirectionWS;
                half rim = pow(1.0h - saturate(dot(N, V)), _FuzzPower);
                half3 fuzzCol = lerp(surfaceData.albedo, half3(1, 1, 1), _FuzzWhiten);

                half3 color = GlobalIllumination(brdfData, brdfDataClearCoat, 0, inputData.bakedGI, aoFactor.indirectAmbientOcclusion,
                                                 inputData.positionWS, N, V, inputData.normalizedScreenSpaceUV);
                color += fuzzCol * rim * _FuzzStrength * inputData.bakedGI * aoFactor.indirectAmbientOcclusion;   // fuzz in baked light

            #ifdef _LIGHT_LAYERS
                if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
            #endif
                    color += FeltLight(brdfData, mainLight, N, V, fuzzCol, rim);

            #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
            #if USE_FORWARD_PLUS
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
            #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
            #endif
                        color += FeltLight(brdfData, light, N, V, fuzzCol, rim);
                }
            #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
            #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
            #endif
                        color += FeltLight(brdfData, light, N, V, fuzzCol, rim);
                LIGHT_LOOP_END
            #endif
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                color += inputData.vertexLighting * brdfData.diffuse;
            #endif

                color += surfaceData.emission;
                color = MixFog(color, inputData.fogCoord);
                outColor = half4(min(color, HALF_MAX), 1.0h);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = float4(EncodeMeshRenderingLayer(GetMeshRenderingLayer()), 0, 0, 0);
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WindShadowVertex
            #pragma fragment WindShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;         // set by URP for each shadow-casting light
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 windMark   : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings WindShadowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                MoveInWind(positionWS, normalWS, input.windMark);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                output.positionCS.z = min(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                output.positionCS.z = max(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return output;
            }

            half4 WindShadowFragment(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WindDepthVertex
            #pragma fragment WindDepthFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 windMark   : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WindDepthVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                MoveInWind(positionWS, normalWS, input.windMark);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half WindDepthFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WindDepthNormalsVertex
            #pragma fragment WindDepthNormalsFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 windMark   : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WindDepthNormalsVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                MoveInWind(positionWS, normalWS, input.windMark);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = normalWS;
                return output;
            }

            half4 WindDepthNormalsFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }

        // lightmap baking: wool colour (no fibre detail) + emission
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex UniversalVertexMeta
            #pragma fragment FeltFragmentMeta
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

            half4 FeltFragmentMeta(Varyings input) : SV_Target
            {
                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = FeltAlbedo(input.uv, 0.5h, 0.5h);
                metaInput.Emission = _EmissionColor.rgb;
                return UniversalFragmentMeta(input, metaInput);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
