Shader "TidePool/Bathhouse/Tear Light"
{
    Properties
    {
        [HDR] _GlowColor ("Tear light", Color) = (4.2, 3.3, 2.6, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varyings { float4 position : SV_POSITION; half normalY : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.normalY = TransformObjectToWorldNormal(input.normal).y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half strength = lerp(.48h, 1.0h, saturate(input.normalY + .55h));
                return half4(_GlowColor.rgb * strength, 1);
            }
            ENDHLSL
        }
    }
}
