#ifndef ATOMIC_SURFACES
#define ATOMIC_SURFACES

// All distances are logical pixels, colours are authored in display space.
// The editor baker writes straight-alpha, sRGB textures for UI Toolkit.
float4 _Size;
float _Radius, _State, _Padding, _Hover, _Press;
float4 _Rarity;

float boxDistance(float2 p, float2 halfSize, float radius)
{
    float2 q = abs(p) - halfSize + radius;
    return length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
}
float noiseAt(float2 p)
{
    return frac(52.982 * frac(dot(floor(p), float2(.06711,.005837)))) - .5;
}
float lobe(float2 q) { return exp(-dot(q,q)); }

float4 atomicSurface(float2 uv, float light, float relief, float grain)
{
    float2 p = (uv-.5)*_Size.xy;
    float2 size = _Size.xy*.5 - _Padding;
    float d = boxDistance(p,size,_Radius);
    float inside = saturate(.5-d);
    float edge = saturate(1.65+d);
    float2 normal = normalize(max(abs(p)-size+_Radius,0)*sign(p)+.00001);
    float top = max(0, normal.y);
    float bottom = max(0, -normal.y);
    float key = saturate(.45 + dot(normal,float2(-.32,.52)));
    float depth = max(0,-d);
    float3 col, rim;
    float alpha = inside;
    float y = uv.y;
    float n = noiseAt(uv*_Size.xy)*grain;

#if defined(ATOMIC_PANEL)
    if (_State > 0.5)
    {
        float shadow = boxDistance(p+float2(0,10),size,_Radius);
        return float4(.015,.023,.021,.78*exp(-max(0,shadow)/17));
    }
    float3 mid = float3(17,27,27)/255;
    col = lerp(mid,float3(27,41,40)/255,smoothstep(.48,1,y));
    col = lerp(col,float3(25,33,32)/255,1-smoothstep(0,.56,y));
    col += float3(.025,.065,.06)*lobe((uv-float2(.22,1.03))/float2(.42,.09))*light;
    col += float3(.048,.035,.012)*lobe((uv-float2(.99,.04))/float2(.23,.18));
    col *= 1-.36*relief*exp(-depth/13);
    col += float3(.085,.10,.064)*exp(-depth/4)*(.3+key);
    col += n*.023;
    rim = float3(.74,.72,.57)*(.36+.36*key+.17*bottom+.19*sin(uv.x*13+y*4));
    col = lerp(col,rim,edge*light);
#elif defined(ATOMIC_SLOT)
    float filled = saturate(_State);
    float selected = saturate(_State-1);
    float3 gold = _Rarity.rgb;
    col = lerp(float3(.106,.138,.133),float3(.093,.125,.119),y);
    col += lobe((uv-float2(.48,.61))/float2(.56,.46))*lerp(float3(.008,.01,.009),float3(.078,.083,.064),filled);
    col += bottom*.04*exp(-depth/5);
    col *= 1-relief*(.49-.24*selected)*exp(-depth/6);
    col += gold*selected*(.055+.24*exp(-depth/8));
    col += top*exp(-depth/2)*(.042+.075*filled);
    col += .025*n;
    rim = lerp(float3(.68,.69,.60),gold,selected);
    float strength = lerp(.21,.39,filled)+selected*.54;
    col = lerp(col,rim,saturate(strength*(.6+key*.63+bottom*.26)*edge*light));
    col += selected*gold*.45*(lobe((uv-float2(.06,.94))/.115)+lobe((uv-float2(.94,.06))/.115));
    if (_Padding > 0 && d > 0) return float4(gold,.26*selected*exp(-d/3.6)*(1-smoothstep(2,_Padding,d)));
#elif defined(ATOMIC_BUTTON)
    float active = saturate(_State);
    float3 mint = float3(.38,1,.88);
    col = lerp(float3(.078,.106,.101),float3(.17,.198,.176),y*y);
    col = lerp(col,lerp(float3(16,61,57),float3(40,126,115),y)/255,active);
    col *= 1 - .31*pow(abs(uv.x*2-1),3);
    col *= 1 - .23*relief*exp(-depth/5);
    col += active*mint*(.20*exp(-depth/5)+.075*exp(-depth/13));
    col += (top*.18+bottom*.065)*exp(-depth/2)*light;
    col += n*.022+mint*_Hover*.105;
    col *= 1-_Press*.26;
    rim = lerp(float3(.36,.39,.32),float3(.56,.97,.86),active);
    col = lerp(col,rim,edge*(.25+.57*active)*(.42+.57*key+.52*bottom));
    if (_Padding > 0 && d > 0) return float4(mint,.17*active*exp(-d/4.8)*(1-smoothstep(2,_Padding,d)));
#endif
    return float4(saturate(col),alpha);
}
#endif
