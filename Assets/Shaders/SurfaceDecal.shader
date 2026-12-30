Shader "ExtractionRaid/Surface Decal"
{
    Properties
    {
        _MainTex("Atlas", 2D) = "white" {}
        [HideInInspector] _SrcBlend("Source", Float) = 2
        [HideInInspector] _DstBlend("Destination", Float) = 0
        [HideInInspector] _AlphaBlend("Alpha Blend", Float) = 0
        _DitherTexture("Dissolve", 2D) = "gray" {}
        _DitherEnabled("Dither Enabled", Float) = 0
        _ZoneDitherEnabled("Zones", Float) = 1
        _DitherPatternScale("Scale", Float) = 0.003
        _DitherTextureEnabled("Texture", Float) = 0
        _DitherSoftness("Softness", Float) = 0.1
        Dither("Dither", Float) = 0
        [HideInInspector] _RoofFade("Roof fade", Float) = 0
        _Dither("Dither Fallback", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+498" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend [_SrcBlend] [_DstBlend]
            ColorMask RGB
            Cull Back
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma shader_feature_local _DECAL_PREVIEW_LM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_DitherTexture);
            SAMPLER(sampler_DitherTexture);
            #if defined(_DECAL_PREVIEW_LM)
                TEXTURE2D(_PreviewMap);
                TEXTURE2D(_PreviewDirection);
                TEXTURE2D(_PreviewShadowMask);
                SAMPLER(sampler_PreviewMap);
            #endif
            CBUFFER_START(UnityPerMaterial)
                float4 _PreviewST;
                half _PreviewDirectional;
                float4 _DitherTexture_ST;
                half _DitherEnabled, Dither, _Dither, _ZoneDitherEnabled;
                float _DitherPatternScale;
                half _DitherTextureEnabled, _DitherSoftness;
                half _AlphaBlend;
                half _RoofFade;
            CBUFFER_END
            #include "EnvironmentDither.hlsl"
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 maskUV : TEXCOORD1;
                half4 tint : COLOR;
                half fog : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                float2 lightUV : TEXCOORD4;
            };
            Varyings Vert(float3 p : POSITION, float2 uv : TEXCOORD0, float2 mask : TEXCOORD1,
                float2 lightUV : TEXCOORD2, half4 tint : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p);
                o.uv = uv;
                o.maskUV = TRANSFORM_TEX(mask, _DitherTexture);
                o.tint = tint;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.positionWS = TransformObjectToWorld(p);
                #if defined(_DECAL_PREVIEW_LM)
                    o.lightUV = lightUV * _PreviewST.xy + _PreviewST.zw;
                #else
                    o.lightUV = lightUV * unity_LightmapST.xy + unity_LightmapST.zw;
                #endif
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                ClipDither(i.positionCS, i.maskUV, saturate(max(MaterialDither(),
                    max(PlayerZoneDither(i.positionCS), CursorZoneDither(i.positionCS)))));
                float2 dx = ddx(i.uv) * 2048, dy = ddy(i.uv) * 2048;
                float mip = 0.5 * log2(max(1.0, max(dot(dx, dx), dot(dy, dy))));
                half4 tex = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv, min(mip, 3.0));
                half coverage = tex.a * i.tint.a * saturate(6.0 - mip);
                half3 color = tex.rgb * i.tint.rgb;
                if (_AlphaBlend > 0.5h)
                {
                    float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                    if (dot(n, GetWorldSpaceViewDir(i.positionWS)) < 0) n = -n;
                    #if defined(LIGHTMAP_ON) || defined(_DECAL_PREVIEW_LM)
                        #if defined(_DECAL_PREVIEW_LM)
                            half3 gi = _PreviewDirectional > .5h
                                ? SampleDirectionalLightmap(TEXTURE2D_ARGS(_PreviewMap,sampler_PreviewMap),
                                    TEXTURE2D_ARGS(_PreviewDirection,sampler_PreviewMap),
                                    i.lightUV,half4(1,1,0,0),n,true)
                                : SampleSingleLightmap(TEXTURE2D_ARGS(_PreviewMap,sampler_PreviewMap),
                                    i.lightUV,half4(1,1,0,0),true);
                            half4 shadowMask = SAMPLE_TEXTURE2D(_PreviewShadowMask,sampler_PreviewMap,i.lightUV);
                        #else
                            half3 gi = SAMPLE_GI(i.lightUV,half3(0,0,0),n);
                            half4 shadowMask = SAMPLE_SHADOWMASK(i.lightUV);
                        #endif
                        #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                            float4 coord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                        #else
                            float4 coord = TransformWorldToShadowCoord(i.positionWS);
                        #endif
                        Light main = GetMainLight(coord,i.positionWS,shadowMask);
                        MixRealtimeAndBakedGI(main,n,gi);
                        half3 light = gi + main.color * (main.distanceAttenuation * main.shadowAttenuation *
                            saturate(dot(n,main.direction)));
                    #else
                        Light main = GetMainLight();
                        half3 light = max(0.12h, SampleSH(n) + main.color * saturate(dot(n, main.direction)));
                    #endif
                    return half4(MixFog(color * light, i.fog), coverage);
                }
                half3 rgb = lerp(1.0h, color, coverage);
                return half4(MixFogColor(rgb, half3(1,1,1), i.fog), 1);
            }
            ENDHLSL
        }
    }
}
