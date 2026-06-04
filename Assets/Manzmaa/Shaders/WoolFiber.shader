// WoolFiber - FeltMaster variant for wool piles and sheep.
// Adds Simple Noise (value-noise, matches Shader Graph) multiplied into base color for lumpy fibers,
// and a stronger Fresnel fuzz. Same single-pass, matte, Quest 3 friendly setup as FeltMaster.
Shader "Manzmaa/WoolFiber"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (0.961, 0.941, 0.910, 1)
        [Toggle(_USEMAP)] _UseMap ("Use Texture", Float) = 0
        [MainTexture] _BaseMap ("Base Texture (optional)", 2D) = "white" {}
        _PosterizeSteps ("Posterize Steps", Range(2, 16)) = 4
        _NoiseScale ("Fiber Noise Scale", Range(1, 60)) = 15
        _NoiseStrength ("Fiber Noise Strength", Range(0, 1)) = 0.25
        [HDR] _FuzzColor ("Fuzz / Fiber Color", Color) = (1, 0.949, 0.886, 1)
        _FresnelPower ("Fuzz Power", Range(0.5, 8)) = 3.5
        _FuzzStrength ("Fuzz Strength", Range(0, 1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _FuzzColor;
            float _PosterizeSteps;
            float _NoiseScale;
            float _NoiseStrength;
            float _FresnelPower;
            float _FuzzStrength;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // --- Simple Noise (value noise), mirrors Unity Shader Graph's Simple Noise node ---
        float Felt_RandomValue(float2 uv)
        {
            return frac(sin(dot(uv, float2(12.9898, 78.233))) * 43758.5453);
        }
        float Felt_Interp(float a, float b, float t) { return (1.0 - t) * a + t * b; }
        float Felt_ValueNoise(float2 uv)
        {
            float2 i = floor(uv);
            float2 f = frac(uv);
            f = f * f * (3.0 - 2.0 * f);
            float r0 = Felt_RandomValue(i + float2(0.0, 0.0));
            float r1 = Felt_RandomValue(i + float2(1.0, 0.0));
            float r2 = Felt_RandomValue(i + float2(0.0, 1.0));
            float r3 = Felt_RandomValue(i + float2(1.0, 1.0));
            float bottom = Felt_Interp(r0, r1, f.x);
            float top    = Felt_Interp(r2, r3, f.x);
            return Felt_Interp(bottom, top, f.y);
        }
        float Felt_SimpleNoise(float2 uv, float scale)
        {
            float t = 0.0;
            t += Felt_ValueNoise(uv * scale)        * 0.125;
            t += Felt_ValueNoise(uv * scale * 0.5)  * 0.25;
            t += Felt_ValueNoise(uv * scale * 0.25) * 0.5;
            return t;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma shader_feature_local _USEMAP

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 positionWS  : TEXCOORD2;
                float  fogCoord    : TEXCOORD3;
            };

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs   nrmInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS  = posInputs.positionWS;
                OUT.normalWS    = nrmInputs.normalWS;
                OUT.uv          = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord    = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                half3 baseCol = _BaseColor.rgb;
                #ifdef _USEMAP
                    baseCol *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                #endif

                // Lumpy fiber texture: noise modulates brightness, then posterize bands it.
                float noise = Felt_SimpleNoise(IN.uv, _NoiseScale);
                baseCol *= lerp(1.0 - _NoiseStrength, 1.0, noise);

                // Posterize in gamma space (cheap gamma-2 approx via sqrt) so banding stays soft
                // and keeps the hue, rather than over-saturating as linear-space banding would.
                half steps = max(_PosterizeSteps, 1.0);
                half3 banded = sqrt(max(baseCol, 0.0));
                banded = floor(banded * steps) / steps;
                baseCol = banded * banded;

                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half  NdotL    = saturate(dot(N, mainLight.direction));
                half3 diffuse  = mainLight.color * (NdotL * mainLight.shadowAttenuation);

                half3 ambient = SampleSH(N);
                half3 litColor = baseCol * (ambient + diffuse);

                half fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower);
                litColor += fresnel * _FuzzColor.rgb * _FuzzStrength;

                litColor = MixFog(litColor, IN.fogCoord);
                return half4(litColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct ShadowVaryings   { float4 positionCS : SV_POSITION; };

            float4 GetShadowPositionHClip(ShadowAttributes input)
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            ShadowVaryings shadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                output.positionCS = GetShadowPositionHClip(input);
                return output;
            }

            half4 shadowFrag(ShadowVaryings input) : SV_TARGET { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag

            struct DepthAttributes { float4 positionOS : POSITION; };
            struct DepthVaryings   { float4 positionCS : SV_POSITION; };

            DepthVaryings depthVert(DepthAttributes input)
            {
                DepthVaryings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 depthFrag(DepthVaryings input) : SV_TARGET { return 0; }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
