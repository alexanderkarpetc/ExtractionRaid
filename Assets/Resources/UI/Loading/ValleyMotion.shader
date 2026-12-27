Shader "Hidden/Loading/ValleyMotion"
{
    Properties
    {
        _MainTex ("Valley", 2D) = "white" {}
        _Sunset ("Sunset", 2D) = "white" {}
        _Pines ("Pines", 2D) = "black" {}
        _Rail ("Rail", 2D) = "black" {}
        _Clouds ("Clouds", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Clouds, _Sunset, _Pines, _Rail;
            // Seconds, valley travel in widths, rail travel in heights, rail horizon.
            float4 _Travel;
            float _TopCrop, _Lod;
            // Logical animation coordinates, measured from its top left.
            static const float2 size = float2(1344, 756);

            // The standalone BC7 sheets have no mip chain. Integrate a pixel
            // footprint when minifying, especially on the moving rail and needles.
            half3 filtered(sampler2D sheet, float2 uv, float lod)
            {
                if (lod < .2) return tex2Dlod(sheet,float4(uv,0,0)).rgb;
                float2 d = exp2(lod) * .25 / float2(4096,2304);
                return .25 * (tex2Dlod(sheet,float4(uv+d,0,0)).rgb
                    + tex2Dlod(sheet,float4(uv-d,0,0)).rgb
                    + tex2Dlod(sheet,float4(uv+float2(d.x,-d.y),0,0)).rgb
                    + tex2Dlod(sheet,float4(uv+float2(-d.x,d.y),0,0)).rgb);
            }

            half3 paint(float2 p)
            {
                return filtered(_MainTex,float2(p.x / size.x,1 - p.y / size.y),_Lod);
            }

            float hash(float2 p)
            {
                float3 v = frac(p.xyx * .1031);
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }

            float noise(float2 p)
            {
                float2 a = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(a), hash(a + float2(1,0)), f.x),
                            lerp(hash(a + float2(0,1)), hash(a + 1), f.x), f.y);
            }

            half3 plume(half3 color, float2 p, float t, float strength)
            {
                if (p.x < -4 || p.x > 155 || p.y > 0 || p.y < -72) return color;
                // Hot exhaust rises steeply at the chimney, then bends with the wind.
                float age = saturate((p.x - p.y * .45) / 170);
                float rise = 50 * (1 - exp(-age * 2.7));
                float radius = 3 + 14 * age;
                float2 flow = float2(age * 12 - t * 2.4, (p.y + rise) / radius);
                float curl = noise(flow + float2(0, t * .5)) - .5;
                curl += .38 * (noise(flow * 3.3) - .5);
                float d = flow.y + curl * 1.35;
                float density = 1 - smoothstep(.45, 1.32, abs(d));
                density *= (1 - smoothstep(.35, 1, age)) * smoothstep(-4, 1, p.x);
                float light = saturate(.35 - .46 * d + .35 * curl);
                half3 smoke = lerp(half3(.14,.054,.042), half3(.95,.41,.145), light);
                return lerp(color, smoke, density * strength * (.5 + .5 * noise(flow * 2.1)));
            }

            // The cloud sheet has two columns and two rows, with wisps at the bottom.
            half3 clouds(half3 sky, float2 pixel, bool distant)
            {
                float spacing = distant ? 485 : 665;
                float cell = (pixel.x + (distant ? _Travel.x * 12 + 163 : _Travel.x * 22 + 198)) / spacing;
                float seed = floor(cell);
                float variation = hash(float2(seed, 2));
                float width = distant ? 260 + 105 * variation : 365 + 100 * variation;
                float baseline = distant ? 177 + variation * 44 : 123 + variation * 43;
                float u = (frac(cell) - .5) * spacing / width + .5;
                float v = (pixel.y - baseline) / width + (distant ? .80 : .41);
                if (u < 0 || u > 1 || v < (distant ? .5 : 0) || v > (distant ? 1 : .5))
                    return sky;
                float lod = _Lod + log2(.5 * size.x / width);
                half3 c = filtered(_Clouds,float2(.5 * u + frac(seed * .5),1-v),lod);
                half edge = max(c.r,c.b);
                half alpha = 1 - smoothstep(.025,.78,c.g - edge);
                c.g = min(c.g, lerp(c.b, edge, .67));
                float glow = 1 - smoothstep(65,360,length(pixel - float2(895,175)));
                c += half3(.32,.115,.028) * glow;
                return lerp(sky,c,alpha * (distant ? .69 : .94));
            }

            half3 valley(float2 p, half3 sky)
            {
                if (p.y < 255) return sky;
                half3 c = paint(p);
                // Key only the pale apricot sky above the ridgeline.
                float openSky = smoothstep(.60,.86,c.r) * smoothstep(.37,.58,c.g);
                return lerp(c, sky, openSky * (1 - smoothstep(375,394,p.y)));
            }

            half3 pines(half3 color, float2 uv, half opacity)
            {
                half3 c = filtered(_Pines,uv,_Lod - .4);
                half edge = max(c.r,c.b);
                half alpha = 1 - smoothstep(.08,.97,sqrt(c.g) - sqrt(edge));
                c.g = min(c.g,edge);
                return lerp(color,c,alpha * opacity);
            }

            half4 frag(v2f_img input) : SV_Target
            {
                float2 uv = float2(input.uv.x,1 - input.uv.y);
                float height = _Travel.w - uv.y;
                if (height <= 0)
                {
                    float x = 1 - abs(frac((uv.x + _Travel.z * .5625) * .5) * 2 - 1);
                    float y = 136 - height * 1040;
                    half3 rail = filtered(_Rail,float2(x,1-y/405),_Lod);
                    rail *= 1 - .87 * smoothstep(149,154,y) * smoothstep(.27,.82,rail.r);
                    return half4(rail * (1 - .66 * smoothstep(175,354,y)),1);
                }

                float2 p = float2(frac(uv.x + _Travel.y + .025) * 1280,660 - height * (935 + 1000 * _TopCrop));
                half3 sky = 0;
                if (p.y < 394)
                {
                    // Keep the sun above the ridge on ultrawide screens.
                    float2 skyUV = uv - float2(0,.45 * _TopCrop);
                    float sy = skyUV.y + .287 * smoothstep(-.09,.086,skyUV.y);
                    sky = tex2Dlod(_Sunset,float4(uv.x,1-sy,0,0)).rgb;
                    sky = clouds(sky,skyUV * size,true);
                    sky = clouds(sky,skyUV * size,false);
                }
                half3 color = valley(p,sky);
                if (p.x < 64)
                    color = lerp(valley(p + float2(1280,0),sky),color,smoothstep(0,64,p.x));
                color = plume(color,float2(799-p.x,p.y-301),_Travel.x,.96);
                color = plume(color,float2(1185-p.x,p.y-331) * 1.22,_Travel.x * .83 + 5,.87);

                // Overlap the exposed rocks at the ends of the foreground strip.
                float2 trees = float2(frac((uv.x + _Travel.y * 3) * .81 + .08) * .94,height / .77);
                // Composite both tree silhouettes independently so the sky
                // cannot bleed through trunks in the overlapping strip.
                if (trees.x < .06)
                    color = pines(color,trees + float2(.94,0),1 - smoothstep(.05,.06,trees.x));
                color = pines(color,trees,smoothstep(0,.012,trees.x));
                return half4(color,1);
            }
            ENDCG
        }
    }
}
