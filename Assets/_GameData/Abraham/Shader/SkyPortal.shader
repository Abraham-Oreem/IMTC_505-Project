Shader "Custom/SkyPortal"
{
    Properties
    {
        [NoScaleOffset] _SkyCube ("Sky Cubemap", Cube) = "" {}
        _SkyExposure ("Sky Exposure", Float) = 1
        [HDR] _RimColor ("Rim Color", Color) = (0.4, 0.9, 1.6, 1)
        _RimPower ("Rim Power", Float) = 3
        _RimStrength ("Rim Strength", Float) = 2
        _SwirlSpeed ("Swirl Speed", Float) = 1.5
        _SwirlAmount ("Swirl Amount", Float) = 0.35
        _Alpha ("Alpha", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SkyPortal"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_SkyCube);
            SAMPLER(sampler_SkyCube);

            CBUFFER_START(UnityPerMaterial)
                float _SkyExposure;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _SwirlSpeed;
                float _SwirlAmount;
                float _Alpha;
                float _ZTest;
            CBUFFER_END

            float4x4 _SkyRotation;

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
                float3 objectPos : TEXCOORD2;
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
                output.objectPos = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDir = normalize(input.positionWS - GetCameraPositionWS());
                float3 skyDir = mul((float3x3)_SkyRotation, viewDir);
                half3 sky = SAMPLE_TEXTURECUBE(_SkyCube, sampler_SkyCube, skyDir).rgb * _SkyExposure;

                float3 normal = normalize(input.normalWS);
                float facing = saturate(abs(dot(normal, -viewDir)));
                float rim = pow(1.0 - facing, _RimPower);

                float3 p = normalize(input.objectPos);
                float swirl = sin(atan2(p.z, p.x) * 6.0 + p.y * 8.0 + _Time.y * _SwirlSpeed * 4.0) * 0.5 + 0.5;
                rim *= 1.0 + swirl * _SwirlAmount;

                float edge = isFrontFace ? 1.0 : 0.35;
                half3 color = sky + _RimColor.rgb * rim * _RimStrength * edge;

                return half4(color, _Alpha);
            }
            ENDHLSL
        }
    }
}
