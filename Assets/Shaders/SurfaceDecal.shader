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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_DitherTexture);
            SAMPLER(sampler_DitherTexture);
            CBUFFER_START(UnityPerMaterial)
                float4 _DitherTexture_ST;
                half _DitherEnabled, Dither, _Dither, _ZoneDitherEnabled;
                float _DitherPatternScale;
                half _DitherTextureEnabled, _DitherSoftness;
                half _AlphaBlend;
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
            };
            Varyings Vert(float3 p : POSITION, float2 uv : TEXCOORD0, float2 mask : TEXCOORD1, half4 tint : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p);
                o.uv = uv;
                o.maskUV = TRANSFORM_TEX(mask, _DitherTexture);
                o.tint = tint;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.positionWS = TransformObjectToWorld(p);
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
                    Light main = GetMainLight();
                    half3 light = max(0.12h, SampleSH(n) + main.color * saturate(dot(n, main.direction)));
                    return half4(MixFog(color * light, i.fog), coverage);
                }
                half3 rgb = lerp(1.0h, color, coverage);
                return half4(MixFogColor(rgb, half3(1,1,1), i.fog), 1);
            }
            ENDHLSL
        }
    }
}
