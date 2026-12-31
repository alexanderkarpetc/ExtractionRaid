#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_MainTex);           SAMPLER(sampler_MainTex);
TEXTURE2D(_Texture2);          SAMPLER(sampler_Texture2);
TEXTURE2D(_Mask);              SAMPLER(sampler_Mask);
TEXTURE2D(_DistortionTexture); SAMPLER(sampler_DistortionTexture);
TEXTURE2D(_DissolveTex);       SAMPLER(sampler_DissolveTex);
#ifdef FX_GRADIENT
TEXTURE2D(_Gradient);          SAMPLER(sampler_Gradient);
#endif

CBUFFER_START(UnityPerMaterial)
    float4 _MainTex_ST, _Texture2_ST, _Mask_ST, _DistortionTexture_ST, _DissolveTex_ST;
    float4 _Color, _OffsetMainTex;
    float _Brightness, _ColorMult, _AddColor, _Premult;
    float _Distortion1, _Distortion2, _PowerVertex, _Dissolve, _DissolveTweak;
    float _VertexAnimation, _CustomData, _DissolveCustom;
#ifdef FX_GRADIENT
    float _UseGradient, _UseFrenselOpacity, _GradNum, _GradCount;
    float _FBias, _FScale, _FPower;
#endif
CBUFFER_END

struct Attributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    half4 color : COLOR;
    float2 uv : TEXCOORD0;
    float2 customOffset : TEXCOORD1;
    float3 customDissolve : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    half4 color : COLOR;
    float4 layerUV : TEXCOORD0;
    float4 noiseUV : TEXCOORD1;
    float3 maskAndDissolve : TEXCOORD2;
#ifdef _USEFRENSELOPACITY_ON
    float3 positionWS : TEXCOORD3;
    float3 normalWS : TEXCOORD4;
#endif
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings Vert(Attributes v)
{
    UNITY_SETUP_INSTANCE_ID(v);
    Varyings o = (Varyings)0;
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float t = _Time.y;
    // Both original layers add the base UV once more. Offset is scroll speed.
    o.layerUV.xy = v.uv * (1.0 + _MainTex_ST.xy) + t * _MainTex_ST.zw;
    o.layerUV.zw = v.uv * (1.0 + _Texture2_ST.xy) + t * _Texture2_ST.zw;
#ifdef _CUSTOMDATA_ON
    o.layerUV.xy += v.customOffset + _OffsetMainTex.xy;
#endif
    o.noiseUV.xy = (v.uv + t * _DistortionTexture_ST.zw) * _DistortionTexture_ST.xy;
    o.noiseUV.zw = v.uv * _DissolveTex_ST.xy + t * _DissolveTex_ST.zw;
    o.maskAndDissolve.xy = TRANSFORM_TEX(v.uv, _Mask);
#ifdef _DISSOLVECUSTOM_ON
    o.maskAndDissolve.z = v.customDissolve.z;
#else
    o.maskAndDissolve.z = _Dissolve;
#endif
#ifdef _VERTEXANIMATION_ON
    float noise = SAMPLE_TEXTURE2D_LOD(_DistortionTexture, sampler_DistortionTexture, o.noiseUV.xy, 0).r;
    float2 uv = lerp(o.layerUV.zw, noise.xx, _Distortion2);
    float height = SAMPLE_TEXTURE2D_LOD(_Texture2, sampler_Texture2, uv, 0).g;
    v.positionOS += v.normalOS * (height * _PowerVertex);
#endif
    o.positionCS = TransformObjectToHClip(v.positionOS);
#ifdef _USEFRENSELOPACITY_ON
    o.positionWS = TransformObjectToWorld(v.positionOS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
#endif
    o.color = v.color;
    return o;
}

half4 Frag(Varyings i) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float noise = SAMPLE_TEXTURE2D(_DistortionTexture, sampler_DistortionTexture, i.noiseUV.xy).r;
    float3 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, lerp(i.layerUV.xy, noise.xx, _Distortion1)).rgb;
    float3 b = SAMPLE_TEXTURE2D(_Texture2, sampler_Texture2, lerp(i.layerUV.zw, noise.xx, _Distortion2)).rgb;
    float mask = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.maskAndDissolve.xy).r;
    float dissolve = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, i.noiseUV.zw).r;
    float fade = saturate((i.maskAndDissolve.z + dissolve) * _DissolveTweak) * mask * i.color.a * _Color.a;
    float3 rgb = a * (b + _AddColor) * _Color.rgb * i.color.rgb * (_Brightness * _ColorMult * fade);
#ifdef _USEGRADIENT_ON
    float2 rampUV = float2(rgb.r, (_GradNum + 0.5) / max(_GradCount, 1.0));
    rgb = SAMPLE_TEXTURE2D(_Gradient, sampler_Gradient, rampUV).rgb * rgb.r;
#endif
#ifdef _USEFRENSELOPACITY_ON
    float ndv = dot(i.normalWS, GetWorldSpaceNormalizeViewDir(i.positionWS));
    float opacity = 1.0 - (_FBias + _FScale * pow(max(0.0, 1.0 - ndv), _FPower));
    rgb *= opacity;
    fade *= opacity;
#endif
    // Premult = 0 keeps the additive contribution while leaving destination RGB intact.
    return half4(saturate(rgb), saturate(a.r * b.r * fade * _Premult));
}
