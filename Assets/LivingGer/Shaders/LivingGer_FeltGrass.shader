// LivingGer/FeltGrass - the LivingGer/Felt wool shader plus wind, for the Manzmaa meadow tufts.
// Copied from LivingGer_Felt.shader (keep lighting changes in step). Differences:
//   * vertex wind: object-space height drives the sway, so roots and the shadow patch stay put;
//     slow rolling gusts sweep across the field plus a quick flutter, ~12 ALU per vertex
//   * no ShadowCaster pass (100k tufts casting realtime shadows is far too costly on Quest)
//   * DepthOnly / DepthNormals are written here so depth matches the swaying colour pass
// Original header:
// LivingGer/Felt - needle-felted wool for URP 17 (Unity 6), written for Meta Quest 3.
//
// What makes it look felted:
//   * wool colour = the felted atlas (_BaseMap) x fine fibre lightness x slow colour mottle
//   * fibre bumps from _FeltDetail (RG = normal xy, B = fibre lightness, A = mottle), projected in
//     OBJECT space along the dominant axis, so it needs no extra UVs and has no stretching
//   * matte, wrapped diffuse (soft terminator, like light scattering into wool)
//   * "fuzz": stray fibres glow softly at grazing angles, more when the light is behind them.
//     Works with baked lightmaps / light probes as well as realtime lights.
// Cost: 1 atlas sample + 2 samples of the small detail tile, one light loop. No transparency, no shells.
// Hover glow: set _EmissionColor (e.g. with a MaterialPropertyBlock).
Shader "LivingGer/FeltGrass"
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

        // Added in the Manzmaa project (not in the LivingGer package): cut-outs for leaves / flags
        // (alpha of the Wool Colour texture) and two-sided thin parts. Off = the package's behaviour.
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip (cut-outs)", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Render Face (Back = one-sided)", Float) = 2
        _GIAlbedoScale("Bounce Light Strength (baking only)", Range(0, 1)) = 1
        // VR comfort: fine fibres far away shimmer / crawl when the head moves (aliasing), which makes
        // people dizzy. Fibre lightness + bumps fade out between these distances (also skips the read).
        _DetailFadeStart("Fibre Fade Start (m)", Float) = 1.5
        _DetailFadeEnd("Fibre Fade End (m)", Float) = 6
        // Grass is only drawn out to the terrain's detail distance (30 m). Fade it into the ground before
        // that, so the edge where tufts appear / disappear while walking isn't noticed.
        [Header(Distance Fade)]
        _FarColor("Ground Colour (albedo far grass fades to)", Color) = (0.45, 0.66, 0.56, 1)
        _FarFadeStart("Fade Start (m)", Float) = 14
        _FarFadeEnd("Fade End (m, < draw distance)", Float) = 26
        _FarShrink("Sink Into Ground at Fade End (0-1)", Range(0, 1)) = 0.6
        _FarSkipV("Don't Fade Atlas Rows Above (v)", Range(0, 1)) = 0.9
        [Header(Wind)]
        _WindStrength("Wind Sway (m at tip height 1)", Range(0, 0.5)) = 0.12
        _WindSpeed("Wind Speed", Range(0, 5)) = 1.3
        _WindWaveScale("Gust Size (lower = wider waves)", Range(0.01, 1)) = 0.18
        _WindDirection("Wind Direction (xz)", Vector) = (1, 0, 0.35, 0)
        _WindHeight("Sway Height (object m)", Float) = 0.32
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
        half _GIAlbedoScale;
        float _DetailFadeStart;
        float _DetailFadeEnd;
        half _WindStrength;
        half _WindSpeed;
        half _WindWaveScale;
        float4 _WindDirection;
        float _WindHeight;
        half4 _FarColor;
        float _FarFadeStart;
        float _FarFadeEnd;
        half _FarShrink;
        half _FarSkipV;
        UNITY_TEXTURE_STREAMING_DEBUG_VARS;
    CBUFFER_END

    // World position of a grass vertex after wind. Sway grows with the square of the height in the
    // tuft's own space, so the root and the flat shadow patch never move.
    // 0 near .. 1 at the fade end: how far this point has blended into the ground.
    float GrassFarFade(float3 posWS)
    {
        float d = distance(posWS, GetCameraPositionWS());
        return saturate((d - _FarFadeStart) / max(_FarFadeEnd - _FarFadeStart, 0.01));
    }

    float3 GrassWindWS(float3 posOS)
    {
        float3 posWS = TransformObjectToWorld(posOS);
        float3 rootWS = TransformObjectToWorld(float3(0, 0, 0));
        // far tufts sink towards their root (same in every pass, so depth stays consistent)
        float far = GrassFarFade(rootWS);
        posWS.y = lerp(posWS.y, rootWS.y + (posWS.y - rootWS.y) * (1.0 - _FarShrink), far * far);
        float h = saturate(posOS.y / _WindHeight);
        h *= h;
        float2 dir = normalize(_WindDirection.xz + 1e-4);
        float t = _Time.y * _WindSpeed;
        float wave = dot(rootWS.xz, dir) * _WindWaveScale;
        float gust = sin(t - wave) * 0.5 + 0.5;                             // rolling waves across the field
        gust = gust * gust * 0.8 + 0.2;                                    // mostly calm, sharper gusts
        float flutter = sin(t * 3.1 + rootWS.x * 1.7 + rootWS.z * 2.3) * 0.25; // each tuft its own wobble
        float scale = length(TransformObjectToWorldDir(float3(0, 1, 0), false));   // instance size
        float2 off = dir * (gust + flutter) * _WindStrength * scale * h;
        posWS.xz += off;
        posWS.y -= dot(off, off) * 1.5;                                    // bend down a touch, not stretch
        return posWS;
    }

    TEXTURE2D(_FeltDetail);
    SAMPLER(sampler_FeltDetail);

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

        // fine fibres only near the viewer (fade 1 -> 0 with distance); neutral 0.5 = no change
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex FeltVertex
            #pragma fragment FeltFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON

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

                VertexPositionInputs vertexInput;
                vertexInput.positionWS = GrassWindWS(input.positionOS.xyz);
                vertexInput.positionVS = TransformWorldToView(vertexInput.positionWS);
                vertexInput.positionCS = TransformWorldToHClip(vertexInput.positionWS);
                float4 ndc = vertexInput.positionCS * 0.5f;
                vertexInput.positionNDC.xy = float2(ndc.x, ndc.y * _ProjectionParams.x) + ndc.w;
                vertexInput.positionNDC.zw = vertexInput.positionCS.zw;
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);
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

            #ifdef _ALPHATEST_ON
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
            #endif

                half4 fibre; half mottle; half3 nDetailOS;
                float viewDist = distance(input.positionWS, GetCameraPositionWS());
                half fibreFade = saturate((_DetailFadeEnd - viewDist) / max(_DetailFadeEnd - _DetailFadeStart, 0.01));
                FeltDetail(input.positionOS, normalize(input.normalOS), fibreFade, fibre, mottle, nDetailOS);

                half far = (half)GrassFarFade(input.positionWS);
                far *= step(input.uv.y, _FarSkipV);   // atlas rows above this (river pebbles on the grey shore) keep their colour

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = lerp(FeltAlbedo(input.uv, fibre.b, mottle), _FarColor.rgb, far);
                surfaceData.metallic = 0;
                surfaceData.specular = 0;
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = _EmissionColor.rgb;
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(TransformObjectToWorldNormal(nDetailOS));
                // far away, shade like the flat ground under it (blades lit side-on read lighter/darker)
                inputData.normalWS = normalize(lerp(inputData.normalWS, half3(0, 1, 0), far));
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
                MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);

                half3 N = inputData.normalWS;
                half3 V = inputData.viewDirectionWS;
                half rim = pow(1.0h - saturate(dot(N, V)), _FuzzPower) * (1.0h - far);   // no edge glow far off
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
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GrassDepthVertex
            #pragma fragment GrassDepthFragment
            #pragma multi_compile_instancing

            struct GA { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct GV { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            GV GrassDepthVertex(GA input)
            {
                GV o = (GV)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformWorldToHClip(GrassWindWS(input.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half GrassDepthFragment(GV input) : SV_TARGET { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GrassDNVertex
            #pragma fragment GrassDNFragment
            #pragma multi_compile_instancing

            struct GA { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct GV { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            GV GrassDNVertex(GA input)
            {
                GV o = (GV)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformWorldToHClip(GrassWindWS(input.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 GrassDNFragment(GV input) : SV_TARGET { return half4(NormalizeNormalPerPixel(input.normalWS), 0.0); }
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
                metaInput.Albedo = FeltAlbedo(input.uv, 0.5h, 0.5h) * _GIAlbedoScale;   // how much light it bounces
                metaInput.Emission = _EmissionColor.rgb;
                return UniversalFragmentMeta(input, metaInput);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
