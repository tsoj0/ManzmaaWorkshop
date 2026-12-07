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
        _PosterizeSteps ("Posterize Steps", Range(2, 64)) = 4
        _NoiseScale ("Fiber Noise Scale", Range(1, 60)) = 15
        _NoiseStrength ("Fiber Noise Strength", Range(0, 1)) = 0.25
        [HDR] _FuzzColor ("Fuzz / Fiber Color", Color) = (1, 0.949, 0.886, 1)
        _FresnelPower ("Fuzz Power", Range(0.5, 8)) = 3.5
        _FuzzStrength ("Fuzz Strength", Range(0, 1)) = 0.18
        [HDR] _EmissionColor ("Emission (idle glow)", Color) = (0, 0, 0, 0)

        [Header(Fluffy wool (all off by default))]
        [Toggle(_CURLS)] _Curls ("Wool Curls (object-space bumps)", Float) = 0
        _CurlScale ("Curl Scale (per object unit)", Range(1, 200)) = 45
        _CurlBump ("Curl Bump", Range(0, 2)) = 0.6
        _CurlShade ("Curl Gaps Darker", Range(0, 1)) = 0.3
        _CurlFade ("Curl Fade Distance (m)", Range(1, 30)) = 8
        _Wrap ("Wrap Lighting (soft, light-scattering wool)", Range(0, 1)) = 0
        [HDR] _SheenColor ("Sunlit Sheen Color", Color) = (1, 0.95, 0.85, 1)
        _SheenStrength ("Sunlit Sheen (glowing fuzzy edges)", Range(0, 2)) = 0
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
            float4 _EmissionColor;
            float _CurlScale;
            float _CurlBump;
            float _CurlShade;
            float _CurlFade;
            float _Wrap;
            float4 _SheenColor;
            float _SheenStrength;
            float _Curls;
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

        // --- 3D value noise for wool curls (object space, so curls stay on the sheep as it walks) ---
        float Felt_Hash3(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }
        float Felt_ValueNoise3D(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            float a = lerp(Felt_Hash3(i + float3(0, 0, 0)), Felt_Hash3(i + float3(1, 0, 0)), f.x);
            float b = lerp(Felt_Hash3(i + float3(0, 1, 0)), Felt_Hash3(i + float3(1, 1, 0)), f.x);
            float c = lerp(Felt_Hash3(i + float3(0, 0, 1)), Felt_Hash3(i + float3(1, 0, 1)), f.x);
            float d = lerp(Felt_Hash3(i + float3(0, 1, 1)), Felt_Hash3(i + float3(1, 1, 1)), f.x);
            return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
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
            #pragma shader_feature_local _CURLS

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 positionWS  : TEXCOORD2;
                float  fogCoord    : TEXCOORD3;
                #ifdef _CURLS
                float3 positionOS  : TEXCOORD4;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs   nrmInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS  = posInputs.positionWS;
                OUT.normalWS    = nrmInputs.normalWS;
                OUT.uv          = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord    = ComputeFogFactor(posInputs.positionCS.z);
                #ifdef _CURLS
                OUT.positionOS  = IN.positionOS.xyz;
                #endif
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                half3 baseCol = _BaseColor.rgb;
                half woolMask = 1.0;      // 1 = wool; textured faces/legs (dark) get less curl and sheen
                #ifdef _USEMAP
                    half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                    baseCol *= tex;
                    woolMask = saturate((dot(tex, half3(0.299, 0.587, 0.114)) - 0.45) * 3.0);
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

                #ifdef _CURLS
                    // Small rounded wool curls: 2 octaves of object-space value noise (~100 ALU per pixel;
                    // only the wool materials with Wool Curls on pay for it). Fades out with distance,
                    // where the curls would only shimmer.
                    float3 cp = IN.positionOS * _CurlScale;
                    float curl = Felt_ValueNoise3D(cp) * 0.65 + Felt_ValueNoise3D(cp * 2.17 + 7.3) * 0.35;
                    float fade = saturate(1.0 - distance(IN.positionWS, GetCameraPositionWS()) / _CurlFade) * woolMask;
                    baseCol *= lerp(1.0, lerp(1.0 - _CurlShade, 1.0, curl), fade);   // gaps between curls darker
                    // Bump from the curl height with screen-space derivatives (no UVs/tangents needed).
                    float3 dPdx = ddx(IN.positionWS), dPdy = ddy(IN.positionWS);
                    float  h    = curl * _CurlBump * 0.01 * fade;
                    float3 r1 = cross(dPdy, N), r2 = cross(N, dPdx);
                    float  det = dot(dPdx, r1);
                    float3 surfGrad = (det < 0 ? -1.0 : 1.0) * (ddx(h) * r1 + ddy(h) * r2);
                    N = normalize(abs(det) * N - surfGrad);
                #endif

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half  NdotLraw = dot(N, mainLight.direction);
                half  NdotL    = saturate((NdotLraw + _Wrap) / (1.0 + _Wrap));   // wrap: soft wool light
                half3 diffuse  = mainLight.color * (NdotL * mainLight.shadowAttenuation);

                half3 ambient = SampleSH(N);
                half3 litColor = baseCol * (ambient + diffuse);

                half fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower);
                litColor += fresnel * _FuzzColor.rgb * _FuzzStrength;

                // Sunlit sheen: fuzzy edges glow on the lit side and when the sun is behind the wool.
                half lit  = saturate(NdotLraw * 0.5 + 0.5);
                half back = saturate(dot(-V, mainLight.direction));
                litColor += fresnel * mainLight.color * mainLight.shadowAttenuation * _SheenColor.rgb
                            * (lit + back * back * 1.5) * _SheenStrength * woolMask;

                // Idle-glow emission (driven by IdleGlowController via _EmissionColor; black = off).
                litColor += _EmissionColor.rgb;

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

            struct ShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct ShadowVaryings   { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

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
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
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

            struct DepthAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct DepthVaryings   { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            DepthVaryings depthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 depthFrag(DepthVaryings input) : SV_TARGET { return 0; }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
