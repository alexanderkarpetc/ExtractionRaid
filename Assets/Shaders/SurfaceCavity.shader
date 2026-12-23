Shader "ExtractShaders/SurfaceCavity"
{
    Properties
    {
        [Enum(Baked SDF,0,Grayscale,1)] _MaskMode("Shape source", Float) = 0
        _Threshold("Grayscale threshold", Range(0,1)) = 0.502
        _MaskBlur("Grayscale smoothing (mip)", Range(0,4)) = 1
        _EdgeAA("Contour softness (pixels)", Range(0.5,3)) = 1.2
        [NoScaleOffset] _Opening("Shape Mask (R)", 2D) = "black" {}
        _Depth("Depth (quad widths)", Range(0.01, 2)) = 0.15
        _Falloff("Darkening per quad width", Range(0, 64)) = 2.5
        _Softness("Rim softness", Range(0.001, 0.05)) = 0.012
        _Rim("Rim brightness", Range(0, 2)) = 0.75
        _Margin("Opening expansion", Range(-0.01, 0.01)) = 0.002
        _Slope("Wall slope (inward)", Range(0, 1)) = 0
        _Noise("Edge noise", Range(0, 0.01)) = 0
        _AO("Contact shading", Range(0, 1)) = 0.52
        _WallMap("Wall Texture", 2D) = "white" {}
        _Wall("Wall Tint", Color) = (0.32, 0.24, 0.19, 1)
        _BottomMap("Bottom Texture", 2D) = "white" {}
        _Bottom("Bottom Tint", Color) = (1, 1, 1, 1)
        _Scale("Rock scale", Range(1, 120)) = 14
        _WaterLevel("Water level (fraction filled)", Range(0, 1)) = 0
        _WaterColor("Water tint and opacity", Color) = (0.17, 0.29, 0.32, 0.85)
        _WaveMap("Wave Texture (height, R)", 2D) = "gray" {}
        _WaveScroll("Wave velocities (XY and ZW)", Vector) = (0.024, 0.008, -0.012, 0.018)
        _WaveStrength("Wave strength", Range(0, 1)) = 0.22
        [NoScaleOffset] _ReflectionCube("Reflection Cubemap", Cube) = "black" {}
        _ReflectionStrength("Reflection strength", Range(0, 2)) = 0.35
        _ReflectionBlur("Reflection blur (mip)", Range(0, 7)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_Opening);
        SAMPLER(sampler_Opening);
        TEXTURE2D(_BottomMap);
        SAMPLER(sampler_BottomMap);
        TEXTURE2D(_WallMap);
        SAMPLER(sampler_WallMap);
        TEXTURE2D(_WaveMap);
        SAMPLER(sampler_WaveMap);
        TEXTURECUBE(_ReflectionCube);
        SAMPLER(sampler_ReflectionCube);
        CBUFFER_START(UnityPerMaterial)
            float4 _Opening_TexelSize;
            float4 _WaveMap_ST, _WaveScroll;
            float _MaskMode, _Threshold, _MaskBlur, _EdgeAA;
            float _WaveStrength, _ReflectionStrength, _ReflectionBlur;
            float4 _WallMap_ST, _WaterColor;
            float _Margin, _Slope, _Noise, _AO, _WaterLevel, _Rim;
            float4 _Wall, _Bottom, _BottomMap_ST;
            float _Depth, _Falloff, _Softness, _Scale;
        CBUFFER_END

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float2 uv : TEXCOORD1;
            float fog : TEXCOORD2;
        };

        Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(positionOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uv = uv;
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }

        // Unity Quad faces local -Z. SDF stores 480 levels per quad width, positive inside.
        float DistanceToWall(float2 uv)
        {
            float2 warp = _Noise * sin(uv.yx * float2(173, 211) + sin(uv * 97));
            float value = SAMPLE_TEXTURE2D_LOD(_Opening, sampler_Opening, uv + warp, _MaskMode * _MaskBlur).r;
            if (_MaskMode > 0.5)
                return (value - _Threshold + _Margin * (480.0 / 255.0)) * 0.22;
            return (value * 255 - 128) / 480 + _Margin;
        }

        // Sample two moving height fields. Constant maps have zero slope.
        float2 WaveSlope(float2 uv)
        {
            const float d = 0.006;
            float2 x = float2(d, 0);
            float2 y = x.yx;
            return float2(
                SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, uv + x).r -
                SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, uv - x).r,
                SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, uv + y).r -
                SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, uv - y).r);
        }
        ENDHLSL

        // Draw after the road so subpixel coverage blends over its actual color.
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            float Rock(float3 p)
            {
                p = frac(floor(p) * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float edge = DistanceToWall(i.uv);
                float aa = max(fwidth(edge) * _EdgeAA, 0.00001);
                float coverage = smoothstep(-aa * 0.5, aa * 0.5, edge);
                clip(coverage - 0.001);
                float3 ray = TransformWorldToObjectDir(-GetWorldSpaceViewDir(i.positionWS));
                float depth = max(0.0001, _Depth * (1 - _WaterLevel));
                float limit = depth / max(ray.z, 0.0001);
                // Account for the narrowing cross-section and the noise gradient when stepping.
                float speed = length(ray.xy) * (1.09 + 320 * _Noise) + ray.z * _Slope;
                float travel = 0;
                float gap = edge;
                if (_MaskMode > 0.5)
                {
                    // Luminance is not a distance. March in texels and refine the first crossing.
                    float texels = length(ray.xy * _Opening_TexelSize.zw) * exp2(-_MaskBlur);
                    float stride = max(limit / 48, 0.65 / max(texels, 0.001));
                    [loop] for (int j = 0; j < 48 && travel < limit && gap > 0; ++j)
                    {
                        float lo = travel;
                        travel = min(limit, travel + stride);
                        gap = DistanceToWall(i.uv + ray.xy * travel) - ray.z * travel * _Slope;
                        if (gap <= 0)
                        {
                            [unroll] for (int k = 0; k < 4; ++k)
                            {
                                float mid = (lo + travel) * 0.5;
                                if (DistanceToWall(i.uv + ray.xy * mid) > ray.z * mid * _Slope)
                                    lo = mid;
                                else travel = mid;
                            }
                            break;
                        }
                    }
                }
                else
                {
                    [loop] for (int s = 0; s < 32; ++s)
                    {
                        if (gap < 0.00025 || travel >= limit) break;
                        travel = min(limit, travel + gap / max(speed, 0.0001));
                        gap = DistanceToWall(i.uv + ray.xy * travel) - ray.z * travel * _Slope;
                    }
                }

                float3 hit = float3(i.uv, 0) + ray * travel;
                float3 rock = hit * _Scale;
                rock.z = rock.z * 2.4 + dot(rock.xy, float2(0.14, -0.18));
                rock.xy += rock.z * float2(0.23, -0.31);
                float detail = 0.85 + 0.72 * Rock(rock) + 0.36 * Rock(rock * 3.7);
                // Project onto the virtual floor so the stones stay fixed as the camera moves.
                float2 floorUV = i.uv + ray.xy * limit;
                half3 bottom = SAMPLE_TEXTURE2D(_BottomMap, sampler_BottomMap,
                    TRANSFORM_TEX(floorUV, _BottomMap)).rgb * _Bottom.rgb;
                half3 reflection = 0;
                if (_WaterLevel > 0)
                {
                    float2 uv = TRANSFORM_TEX(floorUV, _WaveMap);
                    float2 slope = WaveSlope(uv + _Time.y * _WaveScroll.xy)
                                 + WaveSlope(uv.yx * 1.63 + _Time.y * _WaveScroll.zw).yx;
                    slope *= _WaveStrength;
                    float3 normalWS = TransformObjectToWorldNormal(float3(-slope, -1));
                    float3 viewWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    float3 reflected = reflect(-viewWS, normalWS);
                    half fresnel = 0.3 + 0.7 * pow(1 - saturate(dot(normalWS, viewWS)), 4);
                    reflection = SAMPLE_TEXTURECUBE_LOD(_ReflectionCube, sampler_ReflectionCube,
                        reflected, _ReflectionBlur).rgb * (_ReflectionStrength * fresnel);
                    bottom = lerp(bottom, _WaterColor.rgb, _WaterColor.a) * (1 + clamp(slope.y, -0.3, 0.3));
                }
                bottom *= 1 - _AO * (1 - smoothstep(0, 0.045, gap));
                float2 wallUV = float2(hit.x + hit.y * 0.73, hit.z);
                half3 stone = SAMPLE_TEXTURE2D(_WallMap, sampler_WallMap, TRANSFORM_TEX(wallUV, _WallMap)).rgb;
                float wall = smoothstep(0, min(0.008, depth), depth - hit.z);
                half3 surface = lerp(bottom, _Wall.rgb * stone * detail, wall);
                surface *= exp2(-hit.z * _Falloff);
                float interior = smoothstep(0, _Softness, edge);
                surface = lerp(_Wall.rgb * _Rim, surface, interior);

                half3 up = TransformObjectToWorldNormal(float3(0, 0, -1));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 light = SampleSH(up) + sun.color * saturate(dot(up, sun.direction))
                    * sun.shadowAttenuation;
                half3 color = surface * max(light, 0.035) + reflection * (1 - wall) * interior;
                return half4(MixFog(color, i.fog), coverage);
            }
            ENDHLSL
        }
    }
}
