Shader "TidePool/Bathhouse/Spiral Tile"
{
    Properties
    {
        _BaseColor ("Tile glaze", Color) = (.7,.5,.54,1)
        _JointColor ("Grout", Color) = (.48,.38,.41,1)
        _TileSize ("Tile size in mesh UV metres", Float) = .21
        _Smoothness ("Glaze smoothness", Range(0,1)) = .42
        [Toggle(_WET_SAMPLE_ON)] _WetSampleEnabled ("Wet porcelain sample", Float) = 0
        _WetSampleStrength ("Sample strength", Range(0,1)) = 0
        _WetSampleSector ("Sector (start rad, span rad, base Y, rise per rad)", Vector) = (0,0,0,0)
        _WetSampleHeight ("Height (lower Y, upper Y, angle feather, height feather)", Vector) = (-.18,2.50,.11,.26)
        [NoScaleOffset] _WetSampleReflection ("Optional sample reflection", Cube) = "" {}
        _WetSampleReflectionHDR ("Sample reflection HDR decode", Vector) = (1,1,0,0)
        _WetSampleReflectionStrength ("Sample reflection strength", Range(0,1)) = 0
        _WetSampleKey ("Local light position and glaze intensity", Vector) = (0,0,0,0)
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
            #pragma shader_feature_local_fragment _ _WET_SAMPLE_ON
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _JointColor;
                float _TileSize, _Smoothness;
                float _WetSampleEnabled, _WetSampleStrength, _WetSampleReflectionStrength;
                float4 _WetSampleSector, _WetSampleHeight, _WetSampleReflectionHDR, _WetSampleKey;
            CBUFFER_END
            TEXTURECUBE(_WetSampleReflection);
            SAMPLER(sampler_WetSampleReflection);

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

            #if defined(_WET_SAMPLE_ON)
            float PorcelainHash(float2 p)
            {
                // Stable per-cell variation from the mesh UVs, with no texture dependency.
                float3 hash = frac(p.xyx * float3(.1031, .1030, .0973));
                hash += dot(hash, hash.yzx + 33.33);
                return frac((hash.x + hash.y) * hash.z);
            }

            float PorcelainNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 fraction = frac(p);
                fraction = fraction * fraction * (3.0 - 2.0 * fraction);
                float a = PorcelainHash(cell);
                float b = PorcelainHash(cell + float2(1, 0));
                float c = PorcelainHash(cell + float2(0, 1));
                float d = PorcelainHash(cell + float2(1, 1));
                return lerp(lerp(a, b, fraction.x), lerp(c, d, fraction.x), fraction.y);
            }

            float WetSampleRegion(float3 world, out float offsetAngle)
            {
                // Polar() in SpiralBathhouseGeometry defines +angle around -Z.
                float worldAngle = atan2(world.x, -world.z);
                float difference = worldAngle - _WetSampleSector.x;
                offsetAngle = atan2(sin(difference), cos(difference));
                float relativeY = world.y - _WetSampleSector.z - offsetAngle * _WetSampleSector.w;
                float2 distances = min(float2(offsetAngle, relativeY - _WetSampleHeight.x),
                    float2(_WetSampleSector.y - offsetAngle, _WetSampleHeight.y - relativeY));
                float2 region = smoothstep(0, max(_WetSampleHeight.zw, .001), distances);
                return region.x * region.y * _WetSampleStrength;
            }

            float PorcelainWetness(float2 uv, float footprint, float offsetAngle, float upFacing)
            {
                float dampPatch = smoothstep(.36, .70, PorcelainNoise(uv * float2(.91, 1.12)));
                float faceWetness = dampPatch * .84;
                if (upFacing > .55)
                {
                    // A brief bright strip catches light at the ascending edge of each 16 cm riser.
                    float treadPhase = frac(offsetAngle * _WetSampleSector.w / .16);
                    float frontLip = 1.0 - smoothstep(.022, .081, treadPhase);
                    float lipBreakup = lerp(.48, .87, PorcelainNoise(uv * 3.5));
                    return max(faceWetness, frontLip * lipBreakup) * .93;
                }

                // Broken runs on the wall use almost vertical, softly warped tracks.
                float warpedU = uv.x + .022 * PorcelainNoise(uv * float2(.82, .65));
                float track = warpedU * 5.7;
                float stripe = floor(track);
                float choice = PorcelainHash(float2(stripe, 9.1));
                float center = lerp(.23, .77, PorcelainHash(float2(stripe, 1.7)));
                float streakDistance = abs(frac(track) - center);
                float width = lerp(.043, .092, choice);
                float streak = 1.0 - smoothstep(width, width + max(footprint * 5.7, .016), streakDistance);
                float broken = smoothstep(.42, .67, PorcelainNoise(float2(stripe * .35, uv.y * .73)));
                float selected = smoothstep(.40, .60, choice);
                float nearShower = 1.0 - smoothstep(.26, .75, abs(offsetAngle - _WetSampleSector.y * .55));
                return max(faceWetness * lerp(.69, 1.0, nearShower), streak * broken * selected);
            }

            float2 PorcelainHeightGradient(float2 uv, float2 edgeDistance, float2 fraction, float footprint)
            {
                // The derivatives of a rounded height profile make corners catch grazed light.
                const float roundingStart = .0022;
                const float roundingWidth = .0088;
                float2 t = saturate((edgeDistance - roundingStart) / roundingWidth);
                float2 height = t * t * (3.0 - 2.0 * t);
                float2 slope = 6.0 * t * (1.0 - t) / roundingWidth;
                float2 direction = 1.0 - 2.0 * step(.5, fraction);
                float2 bevel = .00104 * slope * direction * height.yx;
                float2 rippleVector = float2(29.0, 21.0);
                float phase = dot(uv, rippleVector);
                float2 ripple = .00017 * cos(phase) * rippleVector * height.x * height.y;
                float detailFade = 1.0 - smoothstep(.008, .027, footprint);
                return (bevel + ripple) * detailFade;
            }
            #endif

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
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(_JointColor.rgb * tint, glaze, inside);
                surface.smoothness = lerp(.19h, _Smoothness, inside);
                surface.occlusion = 1;
                surface.normalTS = half3(0,0,1);
                surface.alpha = 1;

                half3 normal = NormalizeNormalPerPixel(input.normal);
                #if defined(_WET_SAMPLE_ON)
                float offsetAngle;
                float wetRegion = WetSampleRegion(input.world, offsetAngle);
                float wetness = 0.0;
                // Evaluate screen derivatives first so the region boundary never straddles
                // a derivative operation inside a divergent fragment branch.
                float3 worldDx = ddx(input.world);
                float3 worldDy = ddy(input.world);
                float2 uvDx = ddx(input.uv);
                float2 uvDy = ddy(input.uv);
                float footprint = max(antialias.x, antialias.y);
                [branch] if (wetRegion > .0001)
                {
                    wetness = PorcelainWetness(input.uv, footprint, offsetAngle, normal.y);
                    half gloss = lerp(.48h, .76h, wetness);
                    surface.smoothness = lerp(surface.smoothness, lerp(.18h, gloss, inside), wetRegion);
                    surface.albedo *= 1.0h - .095h * wetness * wetRegion * inside;

                    float2 slope = PorcelainHeightGradient(input.uv, edges, frac(cell), footprint) * wetRegion;
                    float3 right = cross(worldDy, normal);
                    float3 up = cross(normal, worldDx);
                    float determinant = dot(worldDx, right);
                    float3 heightGradient = sign(determinant) * (right * dot(slope, uvDx) + up * dot(slope, uvDy));
                    normal = normalize(max(abs(determinant), .000001) * normal - heightGradient);
                }
                #endif

                InputData light = (InputData)0;
                light.positionWS = input.world;
                light.positionCS = input.position;
                light.normalWS = normal;
                light.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                light.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.position);
                light.vertexLighting = VertexLighting(input.world, light.normalWS);
                light.bakedGI = SampleSH(light.normalWS);
                light.shadowMask = 1;
                half4 color = UniversalFragmentPBR(light, surface);
                #if defined(_WET_SAMPLE_ON)
                [branch] if (_WetSampleReflectionStrength > 0.0 && wetness > 0.0 && wetRegion > 0.0)
                {
                    half3 reflected = reflect(-light.viewDirectionWS, normal);
                    half mip = PerceptualRoughnessToMipmapLevel(1.0h - surface.smoothness);
                    half4 encoded = SAMPLE_TEXTURECUBE_LOD(_WetSampleReflection, sampler_WetSampleReflection, reflected, mip);
                    half3 probe = DecodeHDREnvironment(encoded, _WetSampleReflectionHDR);
                    half fresnel = Pow4(1.0h - saturate(dot(normal, light.viewDirectionWS)));
                    half wetFresnel = lerp(.045h, .52h, fresnel) * wetness * wetRegion * inside;
                    color.rgb += probe * wetFresnel * _WetSampleReflectionStrength;
                    // Approximate the broad reflection of the nearby fixture through the thin water film.
                    float3 toKey = _WetSampleKey.xyz - input.world;
                    half alignment = saturate(dot(reflected, SafeNormalize(toKey)));
                    half flare = smoothstep(.79h, .99h, alignment) * rcp(1.0h + .055h * dot(toKey, toKey));
                    half film = smoothstep(.36h, .92h, wetness) * wetRegion * inside;
                    color.rgb += half3(1.0h, .89h, .81h) * (_WetSampleKey.w * flare * film);
                }
                #endif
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
