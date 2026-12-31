Shader "ExtractionRaid/VFX/FxMainParticlePremultGradient"
{
    Properties
    {
        [Header(Layers)]
        _MainTex ("Main (Offset = Speed)", 2D) = "white" {}
        _Texture2 ("Secondary (Offset = Speed)", 2D) = "white" {}
        _Mask ("Mask (R)", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _ColorMult ("Color Multiplier", Float) = 1
        _Brightness ("Brightness", Float) = 1
        _AddColor ("Secondary Bias", Float) = -0.2
        _Premult ("Premult (0 = Additive)", Range(0,1)) = 0
        [Toggle(_CUSTOMDATA_ON)] _CustomData ("Use UV Offset (TEXCOORD1.xy)", Float) = 0
        _OffsetMainTex ("Extra UV Offset (XY)", Vector) = (0,0,0,0)

        [Header(Distortion)]
        _DistortionTexture ("Distortion (R, Offset = Speed)", 2D) = "white" {}
        _Distortion1 ("Main Distortion", Float) = 0
        _Distortion2 ("Secondary Distortion", Float) = 0
        [Toggle(_VERTEXANIMATION_ON)] _VertexAnimation ("Vertex Animation", Float) = 0
        _PowerVertex ("Displacement", Float) = 0

        [Header(Dissolve)]
        _DissolveTex ("Dissolve (R, Offset = Speed)", 2D) = "white" {}
        [Toggle(_DISSOLVECUSTOM_ON)] _DissolveCustom ("Use Dissolve (TEXCOORD2.z)", Float) = 0
        _Dissolve ("Dissolve", Float) = 0
        _DissolveTweak ("Dissolve Contrast", Float) = 1

        [Header(Gradient)]
        [Toggle(_USEGRADIENT_ON)] _UseGradient ("Use Gradient", Float) = 0
        [NoScaleOffset] _Gradient ("Gradient Atlas", 2D) = "white" {}
        _GradCount ("Row Count", Float) = 256
        _GradNum ("Row Index", Float) = 9

        [Header(Fresnel)]
        [Toggle(_USEFRENSELOPACITY_ON)] _UseFrenselOpacity ("Fresnel Opacity", Float) = 0
        _FBias ("Bias", Float) = -0.34
        _FScale ("Scale", Float) = 0.65
        _FPower ("Power", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "FX"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _CUSTOMDATA_ON
            #pragma multi_compile_local _ _VERTEXANIMATION_ON
            #pragma multi_compile_local _ _DISSOLVECUSTOM_ON
            #pragma multi_compile_local_fragment _ _USEGRADIENT_ON
            #pragma multi_compile_local _ _USEFRENSELOPACITY_ON
            #define FX_GRADIENT 1
            #include "FxPremult.hlsl"
            ENDHLSL
        }
    }
}
