Shader "Custom/SkyPortalGlow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.35, 0.85, 1.5, 1)
        _GlowPower ("Glow Power", Float) = 2.5
        _GlowStrength ("Glow Strength", Float) = 1.5
        _PulseSpeed ("Pulse Speed", Float) = 3
        _Alpha ("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+110" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SkyPortalGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float _GlowPower;
                float _GlowStrength;
                float _PulseSpeed;
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDir = normalize(GetCameraPositionWS() - input.positionWS);
                float facing = saturate(dot(normalize(input.normalWS), viewDir));
                float halo = pow(facing, _GlowPower) * (1.0 - facing) * 4.0;
                float pulse = 0.8 + 0.2 * sin(_Time.y * _PulseSpeed);
                half3 color = _GlowColor.rgb * halo * _GlowStrength * pulse * _Alpha;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
