Shader "TidePool/Bathhouse/Tear Light"
{
    Properties
    {
        [HDR] _GlowColor ("Tear light", Color) = (4.2, 3.3, 2.6, 1)
        _Crystal ("Crystal finish", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 0
        [Toggle] _DepthWrite ("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_DepthWrite]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half _Crystal;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.position);
                output.position = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normal);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half strength = lerp(.48h, 1.0h, saturate(normal.y + .55h));
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1 - saturate(dot(normal, viewDir)), 2.1h);
                half glint = pow(saturate(dot(normal, normalize(viewDir + half3(-.5h, .75h, .3h)))), 16);
                half3 crystal = _GlowColor.rgb * (.30h + .60h * rim) + glint * half3(2.6h, 2.7h, 2.8h);
                return half4(lerp(_GlowColor.rgb * strength, crystal, _Crystal),
                    lerp(1, .42h + .47h * saturate(rim + glint), _Crystal));
            }
            ENDHLSL
        }
    }
}
