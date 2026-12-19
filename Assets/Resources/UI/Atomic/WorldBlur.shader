Shader "Hidden/Atomic/WorldBlur"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZTest Always ZWrite Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        half3 SampleWorld(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;
        }

        half3 Filter(float2 uv, float2 stepUV)
        {
            half3 c = SampleWorld(uv)*.227027;
            c += (SampleWorld(uv-stepUV*1.384615)+SampleWorld(uv+stepUV*1.384615))*.316216;
            c += (SampleWorld(uv-stepUV*3.230769)+SampleWorld(uv+stepUV*3.230769))*.070270;
            return c;
        }

        half4 Reduce(Varyings i) : SV_Target
        {
            float2 stepUV = rcp(_ScreenParams.xy);
            float2 a = stepUV;
            float2 b = float2(stepUV.x, -stepUV.y);
            float2 uv = i.texcoord;
            return half4((SampleWorld(uv+a)+SampleWorld(uv-a)+SampleWorld(uv+b)+SampleWorld(uv-b))*.25,1);
        }

        half4 Horizontal(Varyings i) : SV_Target
        {
            return half4(Filter(i.texcoord, float2(4.0/_ScreenParams.x,0)),1);
        }

        half4 Vertical(Varyings i) : SV_Target
        {
            float2 uv = i.texcoord;
            half3 c = Filter(uv,float2(0,4.0/_ScreenParams.y));
            float2 v = uv*2-1;
            half vignette = 1-.19*smoothstep(.18,1.8,dot(v,v));
            c = lerp(c,dot(c,half3(.2126,.7152,.0722)).xxx,.30);
            #if defined(UNITY_COLORSPACE_GAMMA)
                c *= .56*vignette;
            #else
                c *= .285*vignette*vignette;
            #endif
            return half4(c,1);
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Reduce
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Horizontal
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Vertical
            ENDHLSL
        }
    }
}
