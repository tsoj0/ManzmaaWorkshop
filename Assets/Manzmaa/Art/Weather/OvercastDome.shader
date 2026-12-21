// A grey sky that fades in over the skybox as the weather turns (DayProgression). One cheap pass,
// only where the sky shows; DayProgression switches it off when the sky is clear.
Shader "LivingGer/OvercastDome"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.50, 0.53, 0.57, 1)
        _Horizon ("Horizon", Color) = (0.55, 0.59, 0.63, 1)
        _Amount ("Amount", Range(0, 1)) = 0
        _Thin ("See-through at the top", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Dome"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half _Amount;
                half _Thin;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half up : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.up = (half)normalize(input.positionOS.xyz).y;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half t = saturate(input.up * 2.5h);
                half4 c = lerp(_Horizon, _Zenith, t);
                c.a = _Amount * (1.0h - _Thin * t);
                return c;
            }
            ENDHLSL
        }
    }
}
