Shader "TidePool/Bathhouse/Spiral Atmosphere"
{
    Properties
    {
        _Steam ("Steam blend", Range(0, 1)) = 1
        _SoftDistance ("Depth fade distance", Float) = .6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Steam, _SoftDistance;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
                half fog : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertex = GetVertexPositionInputs(input.position);
                output.position = vertex.positionCS;
                output.eyeDepth = -vertex.positionVS.z;
                output.fog = ComputeFogFactor(vertex.positionCS.z);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float Hash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 uv)
            {
                float2 cell = floor(uv);
                float2 t = smoothstep(0, 1, frac(uv));
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), t.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), t.x), t.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv * 2 - 1;
                float edge = 1 - smoothstep(.13, 1, length(centered));
                float cloud = lerp(.25, 1, Noise(input.uv * 4.4 + .7) * .65 + Noise(input.uv * 10.7) * .35);
                float streak = (1 - smoothstep(.12, 1, abs(centered.x))) *
                               (1 - smoothstep(.60, 1, abs(centered.y)));
                float2 screenUV = GetNormalizedScreenSpaceUV(input.position);
                float depth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float soft = saturate((depth - input.eyeDepth) / max(.01, _SoftDistance));
                half alpha = input.color.a * lerp(streak, edge * cloud, _Steam) * soft;
                return half4(MixFog(input.color.rgb, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
