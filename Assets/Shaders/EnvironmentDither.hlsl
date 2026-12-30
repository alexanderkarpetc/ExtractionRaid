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
    return max(_RoofFade, saturate(max(Dither, _Dither)) * saturate(_DitherEnabled));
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
