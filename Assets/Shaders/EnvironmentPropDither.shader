Shader "ExtractShaders/EnvironmentPropDither"
{
    Properties
    {
        [MainTexture] _Texture("Texture", 2D) = "white" {}
        [MainColor] _Color2("Color", Color) = (1, 1, 1, 1)
        _ColorStreng("Color Strength", Float) = 0
        _Saturate("Saturate", Float) = 0

        _Metallic("Metallic", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 0.35
        _Occlusion("Occlusion", Range(0, 1)) = 1

        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _ColorEmission("Emission Color", Color) = (1, 1, 1, 0)
        _Emission("Emission", Float) = 0

        [Toggle] _DitherEnabled("Dither Enabled", Float) = 1
        Dither("Dither", Range(0, 1)) = 0
        _Dither("Dither Fallback", Range(0, 1)) = 0
        [HideInInspector] _ZoneDitherEnabled("Zone Dither Enabled", Float) = 1
        _DitherPatternScale("Dither Pattern Scale", Range(0, 0.03)) = 0.003
        [Toggle] _DitherTextureEnabled("Texture Dissolve Enabled", Float) = 0
        _DitherTexture("Dissolve Mask (R)", 2D) = "gray" {}
        _DitherSoftness("Dissolve Edge Softness", Range(0.001, 1)) = 0.1

        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Lit"
        }

        LOD 250
        Cull [_Cull]
        ZWrite On
        ZTest LEqual
        Blend One Zero
        AlphaToMask Off

        HLSLINCLUDE
        #pragma target 3.5

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

        TEXTURE2D(_Texture);
        SAMPLER(sampler_Texture);
        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_DitherTexture);
        SAMPLER(sampler_DitherTexture);

        CBUFFER_START(UnityPerMaterial)
            float4 _Texture_ST;
            float4 _EmissionMap_ST;
            float4 _DitherTexture_ST;
            half4 _Color2;
            half4 _ColorEmission;
            half _ColorStreng;
            half _Saturate;
            half _Metallic;
            half _Smoothness;
            half _Occlusion;
            half _Emission;
            half _DitherEnabled;
            half Dither;
            half _Dither;
            half _ZoneDitherEnabled;
            float _DitherPatternScale;
            half _DitherTextureEnabled;
            half _DitherSoftness;
        CBUFFER_END

        float3 _LightDirection;
        float3 _LightPosition;
        float4 _PlayerFoliageDitherPosition;
        float4 _PlayerFoliageDitherParams;
        float4 _CursorFoliageDitherPosition;
        float4 _CursorFoliageDitherParams;

        half ScreenDither4x4(float2 positionSS)
        {
            float screenScale = max(min(_ScreenParams.x, _ScreenParams.y), 1.0);
            float cellSize = max(_DitherPatternScale * screenScale, 1.0);
            uint2 pixel = (uint2)floor(positionSS / cellSize) & 3;
            uint lowBits = (((pixel.x & 1u) ^ (pixel.y & 1u)) << 1) | (pixel.y & 1u);
            uint highBits = ((((pixel.x >> 1) & 1u) ^ ((pixel.y >> 1) & 1u)) << 1) | ((pixel.y >> 1) & 1u);
            return (half)(lowBits * 4u + highBits) * 0.0625h + 0.03125h;
        }

        half MaterialDither()
        {
            return saturate(max(Dither, _Dither)) * saturate(_DitherEnabled);
        }

        half PlayerZoneDither(float4 positionCS)
        {
            half radius = max((half)_PlayerFoliageDitherParams.x, 0.0h);
            half softness = max((half)_PlayerFoliageDitherParams.y, 0.01h);
            half amount = saturate((half)_PlayerFoliageDitherParams.z) * saturate(_ZoneDitherEnabled) * saturate(_DitherEnabled);
            float4 playerCS = TransformWorldToHClip(_PlayerFoliageDitherPosition.xyz);
            float4 playerScreen = ComputeScreenPos(playerCS);
            float2 playerPixel = playerScreen.xy / max(playerScreen.w, 0.0001) * _ScreenParams.xy;
            half dist = (half)distance(positionCS.xy, playerPixel);

            return (1.0h - smoothstep(radius, radius + softness, dist)) * amount;
        }

        half CursorZoneDither(float4 positionCS)
        {
            half radius = max((half)_CursorFoliageDitherParams.x, 0.0h);
            half softness = max((half)_CursorFoliageDitherParams.y, 0.01h);
            half amount = saturate((half)_CursorFoliageDitherParams.z) * saturate(_ZoneDitherEnabled) * saturate(_DitherEnabled);
            half dist = (half)distance(positionCS.xy, _CursorFoliageDitherPosition.xy);

            return (1.0h - smoothstep(radius, radius + softness, dist)) * amount;
        }

        void ClipDither(float4 positionCS, float2 dissolveUV, half dither)
        {
            if (dither <= 0.001h)
                return;

            if (_DitherTextureEnabled > 0.5h)
            {
                half mask = saturate(SAMPLE_TEXTURE2D(_DitherTexture, sampler_DitherTexture, dissolveUV).r);
                half softness = max(_DitherSoftness, 0.001h);
                // Sweep past both mask endpoints so 0 is intact and 1 fully dissolves.
                half threshold = lerp(-softness, 1.0h, dither);
                dither = 1.0h - smoothstep(threshold, threshold + softness, mask);
            }

            clip(ScreenDither4x4(positionCS.xy) - dither);
        }

        half3 ApplyColorControls(half3 albedo)
        {
            half luminance = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
            half saturation = max(_Saturate + 1.0h, 0.0h);
            half3 saturated = lerp(luminance.xxx, albedo, saturation);
            return lerp(saturated, saturated * _Color2.rgb, _ColorStreng);
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            half3 normalOS : NORMAL;
            half4 tangentOS : TANGENT;
            float2 texcoord : TEXCOORD0;
            float2 lightmapUV : TEXCOORD1;
            float2 dynamicLightmapUV : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fogFactor : TEXCOORD3;
            float2 dissolveUV : TEXCOORD5;
            float2 emissionUV : TEXCOORD6;
            #if defined(LIGHTMAP_ON)
            float2 lightmapUV : TEXCOORD7;
            #elif defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
            half3 vertexSH : TEXCOORD7;
            #if defined(USE_APV_PROBE_OCCLUSION)
            float4 probeOcclusion : TEXCOORD8;
            #endif
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
            float4 shadowCoord : TEXCOORD4;
            #endif
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings LitVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
            VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

            output.positionCS = positionInputs.positionCS;
            output.positionWS = positionInputs.positionWS;
            output.normalWS = normalInputs.normalWS;
            output.uv = TRANSFORM_TEX(input.texcoord, _Texture);
            output.emissionUV = TRANSFORM_TEX(input.texcoord, _EmissionMap);
            output.dissolveUV = TRANSFORM_TEX(input.texcoord, _DitherTexture);
            output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
            #if defined(LIGHTMAP_ON)
            OUTPUT_LIGHTMAP_UV(input.lightmapUV, unity_LightmapST, output.lightmapUV);
            #elif defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
            OUTPUT_SH4(positionInputs.positionWS, output.normalWS,
                GetWorldSpaceNormalizeViewDir(positionInputs.positionWS), output.vertexSH, output.probeOcclusion);
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
            output.shadowCoord = GetShadowCoord(positionInputs);
            #endif
            return output;
        }

        half4 LitFragment(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

            half dither = saturate(max(max(MaterialDither(), PlayerZoneDither(input.positionCS)), CursorZoneDither(input.positionCS)));
            ClipDither(input.positionCS, input.dissolveUV, dither);

            half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
            half3 albedo = ApplyColorControls(SAMPLE_TEXTURE2D(_Texture, sampler_Texture, input.uv).rgb);

            SurfaceData surfaceData = (SurfaceData)0;
            surfaceData.albedo = albedo;
            surfaceData.alpha = 1.0h;
            surfaceData.metallic = _Metallic;
            surfaceData.specular = 0;
            surfaceData.smoothness = _Smoothness;
            surfaceData.normalTS = half3(0, 0, 1);
            surfaceData.occlusion = _Occlusion;
            surfaceData.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.emissionUV).rgb
                * _ColorEmission.rgb * _Emission;
            surfaceData.clearCoatMask = 0;
            surfaceData.clearCoatSmoothness = 0;

            InputData inputData = (InputData)0;
            inputData.positionWS = input.positionWS;
            inputData.positionCS = input.positionCS;
            inputData.normalWS = normalWS;
            inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
            inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
            inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
            inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
            inputData.fogCoord = input.fogFactor;
            inputData.vertexLighting = VertexLighting(input.positionWS, normalWS);
            #if defined(LIGHTMAP_ON)
            inputData.bakedGI = SAMPLE_GI(input.lightmapUV, half3(0, 0, 0), normalWS);
            inputData.shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);
            #elif defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
            inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS),
                normalWS, inputData.viewDirectionWS, input.positionCS.xy,
                input.probeOcclusion, inputData.shadowMask);
            #else
            inputData.bakedGI = SampleSH(normalWS);
            inputData.shadowMask = unity_ProbesOcclusion;
            #endif
            inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

            half4 color = UniversalFragmentPBR(inputData, surfaceData);
            color.rgb = MixFog(color.rgb, inputData.fogCoord);
            color.a = 1.0h;
            return color;
        }

        struct DepthVaryings
        {
            float4 positionCS : SV_POSITION;
            half3 normalWS : TEXCOORD0;
            float2 dissolveUV : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        DepthVaryings DepthVertex(Attributes input)
        {
            DepthVaryings output = (DepthVaryings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = positionInputs.positionCS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.dissolveUV = TRANSFORM_TEX(input.texcoord, _DitherTexture);
            return output;
        }

        DepthVaryings ShadowVertex(Attributes input)
        {
            DepthVaryings output = (DepthVaryings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
            float3 lightDirectionWS = _LightDirection;
            #endif

            output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            output.positionCS = ApplyShadowClamping(output.positionCS);
            output.normalWS = normalWS;
            output.dissolveUV = TRANSFORM_TEX(input.texcoord, _DitherTexture);
            return output;
        }

        half4 DepthFragment(DepthVaryings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

            ClipDither(input.positionCS, input.dissolveUV, MaterialDither());
            return 0;
        }

        half4 DepthNormalsFragment(DepthVaryings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

            ClipDither(input.positionCS, input.dissolveUV, MaterialDither());

            float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                return half4(packedNormalWS, 0.0h);
            #else
                return half4(normalWS, 0.0h);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One Zero
            ZWrite On
            ZTest LEqual
            ColorMask RGBA
            AlphaToMask Off

            HLSLPROGRAM
            #pragma vertex LitVertex
            #pragma fragment LitFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex PropMetaVertex
            #pragma fragment PropMetaFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            struct PropMetaVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 emissionUV : TEXCOORD1;
            };

            PropMetaVaryings PropMetaVertex(Attributes input)
            {
                PropMetaVaryings output = (PropMetaVaryings)0;
                output.positionCS = MetaVertexPosition(input.positionOS, input.lightmapUV,
                    input.dynamicLightmapUV, unity_LightmapST, unity_DynamicLightmapST);
                output.uv = TRANSFORM_TEX(input.texcoord, _Texture);
                output.emissionUV = TRANSFORM_TEX(input.texcoord, _EmissionMap);
                return output;
            }

            half4 PropMetaFragment(PropMetaVaryings input) : SV_Target
            {
                half3 albedo = ApplyColorControls(SAMPLE_TEXTURE2D(_Texture, sampler_Texture, input.uv).rgb);
                BRDFData brdfData;
                half alpha = 1.0h;
                InitializeBRDFData(albedo, _Metallic, half3(0, 0, 0), _Smoothness, alpha, brdfData);
                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = brdfData.diffuse + brdfData.specular * brdfData.roughness * 0.5h;
                metaInput.Emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.emissionUV).rgb
                    * _ColorEmission.rgb * _Emission;
                return MetaFragment(metaInput);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            AlphaToMask Off

            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            AlphaToMask Off

            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            ZTest LEqual
            ColorMask RGBA
            AlphaToMask Off

            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
