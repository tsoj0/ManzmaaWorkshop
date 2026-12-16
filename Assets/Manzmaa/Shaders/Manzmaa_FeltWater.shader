// Manzmaa/FeltWater - a felted-wool stream for the meadow river, written for Quest (URP 17).
//
// The water is opaque wool, not glass: soft blue felt, deeper in the middle, with pale fibre streaks
// that drift downstream and a gentle bob. One pass, two samples of the small felt detail tile, no
// transparency, no reflections, no depth texture: cheap enough to run on a long ribbon on Quest.
// The mesh is built by FeltRiver.cs: uv.x = metres along the river (downstream), uv.y = 0..1 across.
Shader "Manzmaa/FeltWater"
{
    Properties
    {
        _ShallowColor("Shallow (edges)", Color) = (0.62, 0.84, 0.88, 1)
        _DeepColor("Deep (middle)", Color) = (0.34, 0.60, 0.78, 1)
        _StreakColor("Streaks", Color) = (0.90, 0.97, 1.0, 1)
        [NoScaleOffset] _FeltDetail("Felt Detail (T_Felt_Detail, sRGB off)", 2D) = "grey" {}
        _DetailTiles("Fibre Tiles per Metre", Float) = 2.5
        _StreakTiles("Streak Tiles per Metre", Float) = 0.35
        _FlowSpeed("Flow Speed (m/s)", Float) = 0.45
        _StreakAmount("Streak Amount", Range(0, 1)) = 0.55
        _FibreContrast("Fibre Contrast", Range(0, 0.6)) = 0.18
        _Wrap("Soft Light Wrap", Range(0, 1)) = 0.6
        _Glint("Sun Glint", Range(0, 1)) = 0.25
        _Bob("Ripple Height (m)", Float) = 0.012
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _ShallowColor;
        half4 _DeepColor;
        half4 _StreakColor;
        float _DetailTiles;
        float _StreakTiles;
        float _FlowSpeed;
        half _StreakAmount;
        half _FibreContrast;
        half _Wrap;
        half _Glint;
        float _Bob;
    CBUFFER_END

    TEXTURE2D(_FeltDetail);
    SAMPLER(sampler_FeltDetail);

    float3 WaterBob(float3 posOS, float2 uv)
    {
        float edge = 1.0 - abs(uv.y * 2.0 - 1.0);           // banks stay tucked under the felt
        posOS.y += sin(_Time.y * 2.1 - uv.x * 1.4) * sin(_Time.y * 1.3 + uv.y * 5.0) * _Bob * edge;
        return posOS;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half3  sh         : TEXCOORD3;
                half   fog        : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = WaterBob(v.positionOS.xyz, v.uv);
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.sh = SampleSH(o.normalWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float flow = _Time.y * _FlowSpeed;
                float across = i.uv.y;
                float mid = 1.0 - abs(across * 2.0 - 1.0);         // 0 at the banks, 1 mid-stream
                half3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0.0, 0.9, mid));

                // soft wool fibres drifting downstream (blurred a couple of mips: calm, no shimmer)
                float width = 3.0;                                  // ~metres across, keeps fibres square
                float2 fuv = float2(i.uv.x - flow, across * width) * _DetailTiles;
                // VR comfort: fine detail shimmers when far away, so fade it out like LivingGer/Felt does
                half near = 1.0h - saturate((distance(i.positionWS, _WorldSpaceCameraPos) - 2.0) / 10.0);
                half4 fibre = SAMPLE_TEXTURE2D_BIAS(_FeltDetail, sampler_FeltDetail, fuv, 1.5);
                col *= lerp(1.0h - _FibreContrast, 1.0h + _FibreContrast, lerp(0.5h, fibre.b, near));

                // pale streaks: a few wavy lanes, broken into long dashes, sliding downstream
                // (procedural and low-frequency, so nothing to alias)
                float x = i.uv.x;
                float lanes = across * 6.2832 * 2.5
                            + sin((x - flow * 0.8) * 0.45) * 1.4
                            + sin((x - flow) * 0.19 + across * 3.0) * 0.9;
                half band = sin(lanes) * 0.5h + 0.5h;
                half dash = sin((x - flow * 1.15) * 0.9 + across * 7.0) * 0.5h + 0.5h;   // (speed must not vary across: time is huge)
                half streak = smoothstep(0.55h, 0.95h, band * (0.45h + 0.55h * dash));
                streak *= _StreakAmount * (0.3h + 0.7h * mid);
                col = lerp(col, _StreakColor.rgb, streak);

                // soft wrapped wool light + ambient, a little sun glint
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord);
                half3 n = normalize(i.normalWS);
                half ndl = saturate((dot(n, sun.direction) + _Wrap) / (1.0h + _Wrap));
                half3 lit = col * (sun.color * ndl * sun.shadowAttenuation + i.sh);
                half3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 h = normalize(sun.direction + viewDir);
                half glint = pow(saturate(dot(n, h)), 40.0h) * _Glint * (0.4h + streak) * sun.shadowAttenuation;
                lit += sun.color * glint;
                lit = MixFog(lit, i.fog);
                return half4(lit, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DVert
            #pragma fragment DFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            V DVert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(WaterBob(v.positionOS.xyz, v.uv));
                return o;
            }
            half DFrag(V i) : SV_TARGET { return i.positionCS.z; }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
