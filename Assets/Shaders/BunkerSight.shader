Shader "ExtractionRaid/BunkerSight"
{
    Properties
    {
        _InteriorShade ("Interior Shade", Range(0, 1)) = 0.28
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay+50" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _InteriorShade;
            float4 _Eye, _Limits;
            float4 _Walls[32];
            int _WallCount;

            float4 Vert(float3 position : POSITION) : SV_POSITION
            {
                return float4(position.xy * 2, 0, 1);
            }

            half4 Frag(float4 position : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(position);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float2 p = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP).xz;
                float2 edge = min(p - _Limits.xy, _Limits.zw - p);
                float shade = 1 - smoothstep(0, .42, min(edge.x, edge.y));
                float2 eye = _Eye.xz;
                float2 ray = p - eye;
                float2 inv = (step(0, ray) * 2 - 1) / max(abs(ray), 0.00001);
                [loop] for (int i = 0; i < _WallCount && shade < _InteriorShade; i++)
                {
                    float4 w = _Walls[i];
                    bool vertical = w.x == w.z;
                    float2 t = (w.xy - eye) * inv;
                    float hit = vertical ? t.x : t.y;
                    if (hit <= 0 || hit >= 1) continue;
                    float2 offset = eye + ray * hit;
                    float2 inside = min(offset - w.xy, w.zw - offset);
                    float side = vertical ? inside.y : inside.x;
                    float behind = vertical ? abs(p.x - w.x) : abs(p.y - w.y);
                    float feather = lerp(.14, .65, saturate(behind * .3));
                    float shadow = smoothstep(-feather, feather, side) * smoothstep(.20, 1.15, behind);
                    shade = max(shade, _InteriorShade * shadow);
                }
                return half4(.001, .002, .003, shade);
            }
            ENDHLSL
        }
    }
}
