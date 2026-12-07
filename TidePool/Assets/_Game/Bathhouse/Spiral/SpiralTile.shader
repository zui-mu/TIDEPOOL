Shader "TidePool/Bathhouse/Spiral Tile"
{
    Properties
    {
        _BaseColor ("Tile glaze", Color) = (.7,.5,.54,1)
        _JointColor ("Grout", Color) = (.48,.38,.41,1)
        _TileSize ("Tile size in mesh UV metres", Float) = .21
        _Smoothness ("Glaze smoothness", Range(0,1)) = .42
        _DampA ("Damp center and strength A", Vector) = (0,0,0,0)
        _DampB ("Damp center and strength B", Vector) = (0,0,0,0)
        _DampC ("Damp center and strength C", Vector) = (0,0,0,0)
        _DampD ("Damp center and strength D", Vector) = (0,0,0,0)
        _RunoffPathCount ("Active runoff paths", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _JointColor;
                float _TileSize, _Smoothness;
                float4 _DampA, _DampB, _DampC, _DampD;
                float _RunoffPathCount;
                float4 _RunoffPaths[64];
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.position.z);
                return output;
            }

            half DampPatch(float3 world, float4 center, float grain)
            {
                float3 offset = (world - center.xyz) * float3(1.35, 1.02, 1.35);
                return center.w * (1 - smoothstep(.15, 1.1, length(offset) + grain));
            }

            half RunoffFilm(float3 world)
            {
                half runoff = 0;
                for (int i = 0; i < (int)_RunoffPathCount; i++)
                {
                    float4 path = _RunoffPaths[i];
                    if (abs(world.y - path.y) > .155) continue;
                    float2 radial = normalize(path.xz);
                    float2 tangent = float2(-radial.y, radial.x);
                    float2 offset = world.xz - path.xz;
                    float along = -dot(offset, radial);
                    float wobble = sin(along * 2.7 + path.w) * .075 + sin(along * 4.3 - path.w) * .035;
                    float across = abs(dot(offset, tangent) + wobble);
                    float width = .14 + .14 * exp(-max(along, 0) * 2.4) + .045 * sin(along * 4.7 + path.w);
                    float mask = smoothstep(-.38, .08, along) * (1 - smoothstep(width * .48, width, across)) *
                        (1 - smoothstep(2.8, 3.2, along));
                    float ripples = .88 + .12 * sin(along * 34 + across * 16 - _Time.y * 4 + path.w);
                    runoff = max(runoff, mask * ripples);
                }
                return runoff;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 cell = input.uv / max(_TileSize, .01);
                float2 edges = min(frac(cell), 1 - frac(cell)) * _TileSize;
                float2 antialias = clamp(fwidth(input.uv), .0003, _TileSize * .22);
                float2 tile = smoothstep(.0016 - antialias, .0016 + antialias, edges);
                half inside = tile.x * tile.y;
                half variation = frac(sin(dot(floor(cell), float2(12.9898, 78.233))) * 43758.5453);
                half level = saturate(input.world.y / 22.4);
                half3 tint = lerp(half3(1.04, .95, .96), half3(.66, .73, 1.11), level);
                half3 glaze = _BaseColor.rgb * tint * lerp(.96, 1.035, variation);
                float grain = .12 * sin(dot(input.world, float3(9.3, 2.2, 5.4))) +
                              .07 * sin(dot(input.world, float3(4.5, 7.0, -13.3))) + .12 * variation;
                half damp = max(max(DampPatch(input.world, _DampA, grain), DampPatch(input.world, _DampB, grain)),
                                max(DampPatch(input.world, _DampC, grain), DampPatch(input.world, _DampD, grain)));
                half runoff = RunoffFilm(input.world);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(_JointColor.rgb * tint, glaze, inside) * (1 - .18h * max(damp, runoff));
                surface.smoothness = lerp(.19h, _Smoothness + .07h * damp, inside);
                surface.smoothness = lerp(surface.smoothness, .49h, runoff);
                surface.occlusion = 1;
                surface.normalTS = half3(0,0,1);
                surface.alpha = 1;

                InputData light = (InputData)0;
                light.positionWS = input.world;
                light.positionCS = input.position;
                light.normalWS = NormalizeNormalPerPixel(input.normal);
                light.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                light.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.position);
                light.vertexLighting = VertexLighting(input.world, light.normalWS);
                light.bakedGI = SampleSH(light.normalWS);
                light.shadowMask = 1;
                half4 color = UniversalFragmentPBR(light, surface);
                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
