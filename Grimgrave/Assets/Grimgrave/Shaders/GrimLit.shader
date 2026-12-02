// Stylised lit shader used by every procedural mesh in Grimgrave.
// Vertex colour supplies albedo, UV1.x supplies emission strength, and an object-space triplanar noise
// adds surface grain so flat-shaded geometry reads as stone, wood and cloth.
Shader "Grimgrave/Lit"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _DetailMap ("Detail Noise", 2D) = "gray" {}
        _DetailScale ("Detail Scale", Float) = 1.5
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0.35
        _EmissionStrength ("Emission Strength", Float) = 2.5
        _RimColor ("Rim Color", Color) = (0.3, 0.4, 0.65, 1)
        _RimPower ("Rim Power", Float) = 3
        _Flash ("Hit Flash", Range(0, 1)) = 0
        _FlashColor ("Flash Color", Color) = (1, 0.92, 0.85, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _DetailScale;
                half _DetailStrength;
                half _EmissionStrength;
                half4 _RimColor;
                half _RimPower;
                half _Flash;
                half4 _FlashColor;
            CBUFFER_END

            // Hemisphere ambient, set globally by EnvironmentController.
            half4 _GrimAmbientSky;
            half4 _GrimAmbientGround;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 glow : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float2 uv : TEXCOORD4;
                half2 glowFog : TEXCOORD5;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.glowFog = half2(input.glow.x, ComputeFogFactor(positions.positionCS.z));
                return output;
            }

            half SampleDetail(float3 positionOS, float3 normalOS)
            {
                float3 weights = abs(normalOS) + 0.001;
                weights /= dot(weights, 1.0);
                float3 p = positionOS * _DetailScale;
                half x = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.zy).r;
                half y = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xz).r;
                half z = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xy).r;
                return x * weights.x + y * weights.y + z * weights.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 albedo = input.color.rgb * _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half detail = SampleDetail(input.positionOS, normalize(input.normalOS));
                albedo *= lerp(1.0, detail * 2.0, _DetailStrength);

                float3 normal = normalize(input.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));

                // Wrapped diffuse keeps shapes readable under dim moonlight.
                Light mainLight = GetMainLight();
                half wrap = saturate(dot(normal, mainLight.direction) * 0.5 + 0.5);
                half3 lighting = mainLight.color * (wrap * wrap) * mainLight.distanceAttenuation;
                lighting += lerp(_GrimAmbientGround.rgb, _GrimAmbientSky.rgb, normal.y * 0.5 + 0.5);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                    half facing = saturate(dot(normal, light.direction) * 0.7 + 0.3);
                    lighting += light.color * light.distanceAttenuation * facing;
                LIGHT_LOOP_END
                #endif

                half rim = pow(saturate(1.0 - dot(normal, viewDir)), _RimPower);
                half3 color = albedo * lighting + _RimColor.rgb * rim * 0.5;
                color += albedo * input.glowFog.x * _EmissionStrength;
                color = lerp(color, _FlashColor.rgb, _Flash);
                color = MixFog(color, input.glowFog.y);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
