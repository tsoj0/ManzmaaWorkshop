// Manzmaa/FeltFuzz: the thin "loose fibre" shell around a needle-felted object (URP, Quest).
// Used by M_Felt_Fuzz on the Board_Fuzz mesh of StationBoard_v3_Felt.
//   colour = mesh vertex colour (the wool colour underneath, already linear) x _Tint
//   alpha  = _FuzzMap (white fibres on black) x (faint face-on + strong at grazing angles)
//   light  = soft wrap diffuse + a glow when the light is behind the fibres (back-lit fuzz)
// Transparent, no depth write, casts no shadow. Not compiled in Unity yet: if your URP version
// complains, fix the includes/keywords and keep the math.
Shader "Manzmaa/FeltFuzz"
{
    Properties
    {
        _FuzzMap ("Fuzz Mask (fibres)", 2D) = "black" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Strength ("Fuzz Strength", Range(0, 2)) = 1
        _EdgePower ("Edge Power", Range(0.5, 4)) = 1.2
        _FaceAlpha ("Face-on Fuzz", Range(0, 1)) = 0.12
        _BackGlow ("Back-light Glow", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FuzzForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_FuzzMap); SAMPLER(sampler_FuzzMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _FuzzMap_ST;
                half4 _Tint;
                half _Strength;
                half _EdgePower;
                half _FaceAlpha;
                half _BackGlow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _FuzzMap);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half3 N = normalize(i.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half facing = 1.0h - saturate(abs(dot(N, V)));
                half mask = SAMPLE_TEXTURE2D(_FuzzMap, sampler_FuzzMap, i.uv).r;
                half alpha = saturate(mask * (_FaceAlpha + 1.1h * pow(facing, _EdgePower)) * _Strength);

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                half wrap = saturate((dot(N, light.direction) + 0.5h) / 1.5h);
                half back = pow(saturate(dot(V, -light.direction)), 4.0h) * _BackGlow;   // fibres glow against the light
                half3 wool = i.color.rgb * _Tint.rgb;
                half3 color = wool * (light.color * atten * (wrap + back) + SampleSH(N));

                color = MixFog(color, i.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
