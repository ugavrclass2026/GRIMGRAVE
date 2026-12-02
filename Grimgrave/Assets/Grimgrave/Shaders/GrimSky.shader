// Procedural night sky: a gradient that melts into the fog colour, twinkling stars and a haloed moon.
Shader "Grimgrave/Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.02, 0.025, 0.05, 1)
        _HorizonColor ("Horizon", Color) = (0.12, 0.13, 0.18, 1)
        _GroundColor ("Below Horizon", Color) = (0.05, 0.05, 0.07, 1)
        _MoonColor ("Moon", Color) = (0.85, 0.88, 1, 1)
        _MoonDirection ("Moon Direction", Vector) = (0.3, 0.45, 0.85, 0)
        _MoonSize ("Moon Size", Range(0.005, 0.2)) = 0.045
        _StarDensity ("Star Density", Float) = 220
        _StarBrightness ("Star Brightness", Float) = 1.2
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _MoonColor;
                float4 _MoonDirection;
                float _MoonSize;
                float _StarDensity;
                half _StarBrightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 dir = normalize(input.direction);
                float height = dir.y;

                half3 color = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(height), 0.55));
                color = lerp(color, _GroundColor.rgb, saturate(-height * 6.0));

                float3 cell = floor(dir * _StarDensity);
                float star = Hash(cell);
                float twinkle = 0.6 + 0.4 * sin(_Time.y * (1.5 + star * 4.0) + star * 40.0);
                float starMask = step(0.992, star) * saturate(height * 3.0);
                color += starMask * twinkle * _StarBrightness * (0.4 + Hash(cell + 7.0));

                float3 moonDir = normalize(_MoonDirection.xyz);
                float alignment = dot(dir, moonDir);
                float edge = cos(_MoonSize);
                float disc = smoothstep(edge - 0.0004, edge + 0.0004, alignment);
                float craters = 0.82 + 0.18 * Hash(floor(dir * 900.0));
                color = lerp(color, _MoonColor.rgb * craters, disc);
                color += _MoonColor.rgb * (pow(saturate(alignment), 900.0) * 0.6 + pow(saturate(alignment), 40.0) * 0.12);

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
