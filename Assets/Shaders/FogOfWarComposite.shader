Shader "FogOfWar/Composite"
{
    Properties
    {
        _MainTex ("Scene Color", 2D) = "white" {}
        // _FoWBlurred is set globally via cmd.SetGlobalTexture — NOT per-material.
        // Keeping it out of Properties ensures the global value is always used.
        _FogColor ("Fog Color", Color) = (0.02, 0.02, 0.05, 1)
        _FogIntensity ("Fog Intensity", Range(0, 1)) = 0.85
        _DesaturationAmount ("Desaturation", Range(0, 1)) = 0.7
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_MainTex);
    SAMPLER(sampler_MainTex);

    TEXTURE2D(_FoWBlurred);
    SAMPLER(sampler_FoWBlurred);

    float4 _FogColor;
    float _FogIntensity;
    float _DesaturationAmount;

    // Sniper scope — a crisp, screen-space reveal circle centered on the cursor. Drawn here in
    // the composite (procedural SDF) rather than in the blurred visibility mask, so it reads as
    // a sharp scope ring, not a soft floodlight. All set globally each frame by FogOfWarController;
    // default 0 → no effect when unset.
    float _FoWScopeBlackout; // 0..1 "scoped in" amount (eases with ADS)
    float4 _ScopeCenter;     // screen UV center (.xy)
    float _ScopeRadius;      // circle radius as a fraction of screen height
    float _ScopeRing;        // ring thickness (UV)
    float _ScopeDark;        // how dark outside the circle gets (0..1)
    float _ScopeRingBright;  // ring edge highlight strength
    float _ScreenAspect;     // width/height, to keep the circle round

    struct Attributes
    {
        float4 positionOS : POSITION;
        float2 uv : TEXCOORD0;
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    Varyings Vert(Attributes input)
    {
        Varyings output;
        output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
        output.uv = input.uv;
        return output;
    }

    float4 Frag(Varyings input) : SV_Target
    {
        float3 scene = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
        float visibility = SAMPLE_TEXTURE2D(_FoWBlurred, sampler_FoWBlurred, input.uv).r;

        // Base fog coverage from the FoW visibility mask.
        float fogFactor = (1.0 - visibility) * _FogIntensity;

        // --- Sniper scope: crisp screen-space reveal circle around the cursor ---
        float scoped = saturate(_FoWScopeBlackout);
        float ringAdd = 0.0;
        if (scoped > 0.0001)
        {
            float2 d = input.uv - _ScopeCenter.xy;
            d.x *= _ScreenAspect;                 // keep the circle round, not oval
            float dist = length(d);
            float feather = max(_ScopeRadius * 0.04, 0.001); // mostly crisp, tiny AA edge
            float outside = smoothstep(_ScopeRadius - feather, _ScopeRadius, dist); // 0 inside → 1 outside

            // A thin bright ring right at the circle boundary (the scope rim).
            float innerR = _ScopeRadius - _ScopeRing;
            float ring = smoothstep(innerR - feather, innerR, dist)
                       * (1.0 - smoothstep(_ScopeRadius, _ScopeRadius + feather, dist));

            // Sniper crosshair: thin vertical + horizontal lines through the centre with a gap.
            // No centre dot here — the crosshair presenter owns the one constant centre dot.
            float lineHalf = 0.0013;
            float gap = _ScopeRadius * 0.12;
            float reach = _ScopeRadius * 0.92;
            float vert  = (1.0 - smoothstep(lineHalf, lineHalf + feather, abs(d.x)))
                        * step(gap, abs(d.y)) * (1.0 - step(reach, abs(d.y)));
            float horiz = (1.0 - smoothstep(lineHalf, lineHalf + feather, abs(d.y)))
                        * step(gap, abs(d.x)) * (1.0 - step(reach, abs(d.x)));
            float reticle = max(vert, horiz);

            ringAdd = max(ring, reticle) * _ScopeRingBright * scoped;

            // Scoped fog = darken everything outside the circle; inside stays clear.
            float scopeFog = outside * _ScopeDark;
            fogFactor = lerp(fogFactor, scopeFog, scoped);
        }

        // Desaturate + darken toward fog color, proportional to fog coverage.
        float luminance = dot(scene, float3(0.299, 0.587, 0.114));
        float3 gray = float3(luminance, luminance, luminance);
        float3 desaturated = lerp(scene, gray, _DesaturationAmount * fogFactor);
        float3 fogged = lerp(desaturated, _FogColor.rgb, fogFactor);

        // Add the scope rim highlight on top.
        fogged += ringAdd;

        return float4(fogged, 1.0);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "FoWComposite"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Name "MapFogZone"
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ZoneVert
            #pragma fragment ZoneFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _ZonePoints[128];
            int _ZoneCount;
            float4 _ZoneBounds, _ZoneColor;
            float _ZoneSoftness, _ZoneHeight;

            float4 ZoneVert(uint id : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id);
            }

            float4 ZoneFrag(float4 position : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(position);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                // Empty terrain beyond the map still needs a stable footprint.
                if (abs(depth - UNITY_RAW_FAR_CLIP_VALUE) < 0.000001)
                {
                    float3 origin = ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                    float3 ray = world - origin;
                    if (abs(ray.y) < 0.0001) discard;
                    float t = (_ZoneHeight - origin.y) / ray.y;
                    if (t < 0) discard;
                    world = origin + t * ray;
                }
                float2 p = world.xz;
                if (any(p < _ZoneBounds.xy) || any(p > _ZoneBounds.zw)) discard;

                bool inside = false;
                float distanceSq = 1e20;
                float2 a = _ZonePoints[_ZoneCount - 1].xy;
                [loop] for (int i = 0; i < _ZoneCount; ++i)
                {
                    float2 b = _ZonePoints[i].xy;
                    float2 edge = b - a;
                    float2 offset = p - a;
                    float2 nearest = offset - edge * saturate(dot(offset, edge) / max(dot(edge, edge), 1e-10));
                    distanceSq = min(distanceSq, dot(nearest, nearest));
                    if ((a.y > p.y) != (b.y > p.y))
                        if (offset.x < edge.x * offset.y / edge.y) inside = !inside;
                    a = b;
                }
                if (!inside) discard;
                float alpha = _ZoneSoftness > 0 ? smoothstep(0, _ZoneSoftness, sqrt(distanceSq)) : 1;
                return float4(_ZoneColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
