Shader "Hidden/Loading/ValleyMotion"
{
    Properties
    {
        _Speed ("Общая скорость", Range(0,3)) = 1
        _Drift ("Скорость долины", Range(-.1,.1)) = .018
        _PineDrift ("Скорость сосен", Range(-.4,.4)) = .054
        _RailSpeed ("Скорость моста", Range(-2,2)) = .47
        _RailTop ("Стык с мостом", Range(.55,.90)) = .744
        _FilterWidth ("Сглаживание", Range(0,2)) = 1
        _Exposure ("Яркость всей сцены", Range(0,2)) = 1
        _Tint ("Оттенок сцены", Color) = (1,1,1,1)

        _SmokeDensity ("Плотность", Range(0,2)) = 1
        _SmokeSpeed ("Скорость", Range(0,4)) = 1
        _Wind ("Ветер", Range(-3,3)) = 1
        _Rise ("Высота подъёма", Range(5,140)) = 50
        _Bend ("Изгиб струи", Range(.2,6)) = 2.7
        _Radius ("Радиус у трубы", Range(.5,12)) = 3
        _Spread ("Расширение", Range(0,38)) = 14
        _Curl ("Завихрения", Range(0,3)) = 1.35
        _SmokeDetail ("Мелкие клубы", Range(0,1)) = .38
        _SmokeScale ("Частота клубов", Range(2,35)) = 12
        _FadeStart ("Начало рассеивания", Range(0,.95)) = .35
        _SmokeSoft ("Мягкость края", Range(.5,2)) = 1.32
        _SmokeDark ("В тени", Color) = (0.4100209,0.2576678,0.2265829,1)
        _SmokeLight ("На свету", Color) = (0.9776916,0.672633,0.4168701,1)

        _StackAX ("Устье X", Range(0,1344)) = 799
        _StackAY ("Устье Y", Range(0,756)) = 301
        _StackAAlpha ("Непрозрачность", Range(0,1)) = 0.96
        _StackASize ("Масштаб", Range(.2,2)) = 1
        _StackASpeed ("Скорость", Range(0,3)) = 1
        _StackAOffset ("Сдвиг фазы", Range(0,60)) = 0

        _StackBX ("Устье X", Range(0,1344)) = 1185
        _StackBY ("Устье Y", Range(0,756)) = 331
        _StackBAlpha ("Непрозрачность", Range(0,1)) = 0.87
        _StackBSize ("Масштаб", Range(.2,2)) = 0.81967213
        _StackBSpeed ("Скорость", Range(0,3)) = 0.83
        _StackBOffset ("Сдвиг фазы", Range(0,60)) = 5

        _SunX ("Смещение по X", Range(-.3,.3)) = 0
        _SunY ("Смещение по Y", Range(-.15,.2)) = 0
        _SunZoom ("Масштаб неба", Range(.8,2)) = 1
        _Horizon ("Сдвиг у горизонта", Range(0,.48)) = .287
        _WideSky ("Ультраширокий экран", Range(0,1)) = .45
        _SkyTint ("Оттенок неба", Color) = (1,1,1,1)
        _SkyLight ("Яркость неба", Range(0,2)) = 1
        _SunGlow ("Подсветка облаков", Color) = (0.6012434,0.3734267,0.1828127,1)
        _GlowIntensity ("Сила подсветки", Range(0,3)) = 1
        _GlowRadius ("Радиус подсветки", Range(70,800)) = 360
        _GlowCore ("Центр подсветки", Range(0,200)) = 65

        _NearSpeed ("Скорость", Range(-100,100)) = 22
        _NearAlpha ("Непрозрачность", Range(0,1)) = 0.94
        _NearY ("Высота от верха", Range(-100,400)) = 123
        _NearJitter ("Разброс высоты", Range(0,150)) = 43
        _NearSpacing ("Интервал", Range(120,1300)) = 665
        _NearOffset ("Начальный сдвиг", Range(-800,800)) = 198
        _NearWidth ("Ширина", Range(40,900)) = 365
        _NearVariation ("Разброс ширины", Range(0,300)) = 100
        _NearTint ("Оттенок", Color) = (1,1,1,1)

        _FarSpeed ("Скорость", Range(-100,100)) = 12
        _FarAlpha ("Непрозрачность", Range(0,1)) = 0.69
        _FarY ("Высота от верха", Range(-100,400)) = 177
        _FarJitter ("Разброс высоты", Range(0,150)) = 44
        _FarSpacing ("Интервал", Range(120,1300)) = 485
        _FarOffset ("Начальный сдвиг", Range(-800,800)) = 163
        _FarWidth ("Ширина", Range(40,900)) = 260
        _FarVariation ("Разброс ширины", Range(0,300)) = 105
        _FarTint ("Оттенок", Color) = (1,1,1,1)

        _ValleyOffset ("Начальный сдвиг", Range(0,1)) = .025
        _ValleyY ("Нижняя граница", Range(400,756)) = 660
        _ValleyHeight ("Масштаб по Y", Range(500,1400)) = 935
        _ValleyBlend ("Ширина стыка", Range(1,140)) = 64
        _WideValley ("Ультраширокий экран", Range(0,2000)) = 1000
        _ValleyTint ("Оттенок долины", Color) = (1,1,1,1)
        _ValleyLight ("Яркость долины", Range(0,2)) = 1

        _PineOffset ("Начальный сдвиг", Range(0,1)) = .08
        _PineWidth ("Частота повторов", Range(.3,2)) = .81
        _PineHeight ("Масштаб сосен", Range(.1,1.5)) = .77
        _PineBlend ("Ширина стыка", Range(.01,.25)) = .06
        _PineAlpha ("Непрозрачность", Range(0,1)) = 1
        _PineTint ("Оттенок сосен", Color) = (1,1,1,1)
        _PineLight ("Яркость сосен", Range(0,3)) = 1

        _RailOffset ("Начальный сдвиг", Range(0,2)) = 0
        _RailWidth ("Частота повторов", Range(.3,3)) = 1
        _RailY ("Верхний край текстуры", Range(0,250)) = 136
        _RailHeight ("Масштаб по Y", Range(300,1600)) = 1040
        _RailHighlights ("Снижение бликов", Range(0,1)) = .87
        _RailShade ("Тень под интерфейсом", Range(0,1)) = .66
        _ShadeTop ("Начало затемнения", Range(0,380)) = 175
        _ShadeBottom ("Конец затемнения", Range(10,405)) = 354
        _RailTint ("Оттенок моста", Color) = (1,1,1,1)
        _RailLight ("Яркость моста", Range(0,3)) = 1

        _CloudKey ("Зелёный фон облаков", Range(0,.5)) = .025
        _CloudSoft ("Край облаков", Range(.1,1)) = .78
        _Despill ("Подавление зелени", Range(0,1)) = .67
        _PineKey ("Зелёный фон сосен", Range(0,.5)) = .08
        _PineSoft ("Край сосен", Range(.1,1)) = .97
        _SkyStart ("Верх маски гор", Range(0,400)) = 255
        _SkyEnd ("Низ маски гор", Range(255,600)) = 394
        _SkyFeather ("Растушёвка", Range(1,150)) = 19
        _KeyRed ("Красный порог", Range(0,1)) = .60
        _KeyGreen ("Зелёный порог", Range(0,1)) = .37
        _KeyRedSoft ("Красный переход", Range(.01,.6)) = .26
        _KeyGreenSoft ("Зелёный переход", Range(.01,.6)) = .21

        [NoScaleOffset] _MainTex ("Долина", 2D) = "white" {}
        [NoScaleOffset] _Sunset ("Закат", 2D) = "white" {}
        [NoScaleOffset] _Clouds ("Облака 2 × 2", 2D) = "white" {}
        [NoScaleOffset] _Pines ("Сосны", 2D) = "white" {}
        [NoScaleOffset] _Rail ("Мост", 2D) = "white" {}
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
            float _Speed, _Drift, _RailSpeed, _RailTop, _FilterWidth;
            float _Exposure;
            half4 _Tint;
            float _SmokeDensity, _SmokeSpeed, _Wind, _Rise, _Bend;
            float _Radius, _Spread, _Curl, _SmokeDetail, _SmokeScale;
            float _FadeStart, _SmokeSoft;
            half4 _SmokeDark, _SmokeLight;
            float _StackAX, _StackAY, _StackAAlpha, _StackASize, _StackASpeed;
            float _StackAOffset;
            float _StackBX, _StackBY, _StackBAlpha, _StackBSize, _StackBSpeed;
            float _StackBOffset;
            float _SunX, _SunY, _SunZoom, _Horizon, _WideSky;
            float _SkyLight, _GlowIntensity, _GlowRadius, _GlowCore;
            half4 _SkyTint, _SunGlow;
            float _NearSpeed, _NearAlpha, _NearY, _NearJitter, _NearSpacing;
            float _NearOffset, _NearWidth, _NearVariation;
            half4 _NearTint;
            float _FarSpeed, _FarAlpha, _FarY, _FarJitter, _FarSpacing;
            float _FarOffset, _FarWidth, _FarVariation;
            half4 _FarTint;
            float _ValleyOffset, _ValleyY, _ValleyHeight, _ValleyBlend, _WideValley;
            float _ValleyLight;
            half4 _ValleyTint;
            float4 _Pines_TexelSize;
            float _PineDrift, _PineOffset, _PineWidth, _PineHeight, _PineBlend;
            float _PineAlpha, _PineLight;
            half4 _PineTint;
            float _RailOffset, _RailWidth, _RailY, _RailHeight, _RailHighlights;
            float _RailShade, _ShadeTop, _ShadeBottom, _RailLight;
            half4 _RailTint;
            float _CloudKey, _CloudSoft, _Despill, _PineKey, _PineSoft;
            float _SkyStart, _SkyEnd, _SkyFeather, _KeyRed, _KeyGreen;
            float _KeyRedSoft, _KeyGreenSoft;
            // Seconds, valley travel in widths, rail travel in heights, rail horizon.
            float4 _Travel;
            float _TopCrop, _Lod;
            // Logical animation coordinates, measured from its top left.
            static const float2 size = float2(1344, 756);

            // The standalone BC7 sheets have no mip chain. Integrate a pixel
            // footprint when minifying, especially on the moving rail and needles.
            half3 filtered(sampler2D sheet, float2 uv, float lod)
            {
                half3 result;
                if (lod < .2) result = tex2Dlod(sheet,float4(uv,0,0)).rgb;
                else
                {
                    float2 d = exp2(lod) * .25 * _FilterWidth / float2(4096,2304);
                    result = .25 * (tex2Dlod(sheet,float4(uv+d,0,0)).rgb
                    + tex2Dlod(sheet,float4(uv-d,0,0)).rgb
                    + tex2Dlod(sheet,float4(uv+float2(d.x,-d.y),0,0)).rgb
                    + tex2Dlod(sheet,float4(uv+float2(-d.x,d.y),0,0)).rgb);
                }
                return result;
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
                if (p.y > 0 || strength <= 0 || _SmokeDensity <= 0) return color;
                t *= _SmokeSpeed;
                float wind = max(.05,abs(_Wind));
                float vertical = 1 - smoothstep(0,.15,abs(_Wind));
                p.x *= _Wind < 0 ? -1 : 1;
                float margin = 4 + vertical * 3 * (_Radius + _Spread);
                if (p.x < -margin || p.x > 170 * wind + margin || p.y < -_Rise - 3 * (_Radius + _Spread)) return color;
                // Hot exhaust rises steeply at the chimney, then bends with the wind.
                float age = saturate((p.x / wind - p.y * (22.5 / _Rise)) / 170);
                age = lerp(age,saturate(-p.y / _Rise),vertical);
                float rise = _Rise * (1 - exp(-age * _Bend));
                float radius = _Radius + _Spread * age;
                float2 flow = float2(age * _SmokeScale - t * 2.4, lerp(p.y + rise,p.x,vertical) / radius);
                float curl = noise(flow + float2(0, t * .5)) - .5;
                curl += _SmokeDetail * (noise(flow * 3.3) - .5);
                float d = flow.y + curl * _Curl;
                float density = 1 - smoothstep(.45, _SmokeSoft, abs(d));
                density *= (1 - smoothstep(_FadeStart, 1, age)) * lerp(smoothstep(-4, 1, p.x),1,vertical);
                float light = saturate(.35 - .46 * d + .35 * curl);
                half3 smoke = lerp(_SmokeDark.rgb, _SmokeLight.rgb, light);
                return lerp(color, smoke, saturate(density * strength * _SmokeDensity * (.5 + .5 * noise(flow * 2.1))));
            }

            // The cloud sheet has two columns and two rows, with wisps at the bottom.
            half3 clouds(half3 sky, float2 pixel, bool distant)
            {
                float spacing = distant ? _FarSpacing : _NearSpacing;
                float cell = (pixel.x + (distant ? _Travel.x * _FarSpeed + _FarOffset : _Travel.x * _NearSpeed + _NearOffset)) / spacing;
                float seed = floor(cell);
                float variation = hash(float2(seed, 2));
                float width = min(spacing, distant ? _FarWidth + _FarVariation * variation
                                                    : _NearWidth + _NearVariation * variation);
                float baseline = distant ? _FarY + variation * _FarJitter : _NearY + variation * _NearJitter;
                float u = (frac(cell) - .5) * spacing / width + .5;
                float v = (pixel.y - baseline) / width + (distant ? .80 : .41);
                if (u < 0 || u > 1 || v < (distant ? .5 : 0) || v > (distant ? 1 : .5))
                    return sky;
                float lod = _Lod + log2(.5 * size.x / width);
                half3 c = filtered(_Clouds,float2(.5 * u + frac(seed * .5),1-v),lod);
                half edge = max(c.r,c.b);
                half alpha = 1 - smoothstep(_CloudKey,max(_CloudSoft,_CloudKey+.001),c.g - edge);
                c.g = min(c.g, lerp(c.b, edge, _Despill));
                float2 center = float2(895,175) + size * float2(_SunX,_SunY + .287 - _Horizon);
                float glow = 1 - smoothstep(_GlowCore,max(_GlowCore+1,_GlowRadius),length(pixel-center));
                c *= distant ? _FarTint.rgb : _NearTint.rgb;
                c += _SunGlow.rgb * glow * _GlowIntensity;
                return lerp(sky,c,alpha * (distant ? _FarAlpha : _NearAlpha));
            }

            half3 valley(float2 p, half3 sky)
            {
                if (p.y < _SkyStart) return sky;
                half3 c = paint(p);
                // Key only the pale apricot sky above the ridgeline.
                float openSky = smoothstep(_KeyRed,_KeyRed+_KeyRedSoft,c.r) * smoothstep(_KeyGreen,_KeyGreen+_KeyGreenSoft,c.g);
                return lerp(c * _ValleyTint.rgb * _ValleyLight, sky, openSky * (1 - smoothstep(_SkyEnd-_SkyFeather,_SkyEnd,p.y)));
            }

            half3 pines(half3 color, float2 uv, half opacity)
            {
                half3 c = filtered(_Pines,uv,_Lod - log2(_PineHeight));
                half edge = max(c.r,c.b);
                half alpha = 1 - smoothstep(_PineKey,max(_PineSoft,_PineKey+.001),sqrt(c.g) - sqrt(edge));
                c.g = min(c.g,edge);
                return lerp(color,c * _PineTint.rgb * _PineLight,alpha * opacity * _PineAlpha);
            }

            half4 frag(v2f_img input) : SV_Target
            {
                float2 uv = float2(input.uv.x,1 - input.uv.y);
                float height = _Travel.w - uv.y;
                if (height <= 0)
                {
                    float x = 1 - abs(frac((uv.x * _RailWidth + _Travel.z * .5625 + _RailOffset) * .5) * 2 - 1);
                    float y = _RailY - height * _RailHeight;
                    half3 rail = filtered(_Rail,float2(x,1-y/405),_Lod);
                    rail *= 1 - _RailHighlights * smoothstep(149,154,y) * smoothstep(.27,.82,rail.r);
                    rail *= 1 - _RailShade * smoothstep(_ShadeTop,max(_ShadeTop+1,_ShadeBottom),y);
                    return half4(rail * _RailTint.rgb * _RailLight * _Tint.rgb * _Exposure,1);
                }

                float period = size.x - _ValleyBlend;
                float2 p = float2(frac(uv.x + _Travel.y + _ValleyOffset) * period,
                                  _ValleyY - height * (_ValleyHeight + _WideValley * _TopCrop));
                half3 sky = 0;
                if (p.y < max(_SkyStart,_SkyEnd))
                {
                    // Keep the sun above the ridge on ultrawide screens.
                    float2 skyUV = uv - float2(0,_WideSky * _TopCrop);
                    float2 sun = skyUV - float2(_SunX,_SunY);
                    sun.y += _Horizon * smoothstep(-.09,.086,sun.y);
                    float2 pivot = float2(.660,.509);
                    sun = (sun - pivot) / _SunZoom + pivot;
                    sky = tex2Dlod(_Sunset,float4(sun.x,1-sun.y,0,0)).rgb * _SkyTint.rgb * _SkyLight;
                    sky = clouds(sky,skyUV * size,true);
                    sky = clouds(sky,skyUV * size,false);
                }
                half3 color = valley(p,sky);
                if (p.x < _ValleyBlend)
                    color = lerp(valley(p + float2(period,0),sky),color,smoothstep(0,_ValleyBlend,p.x));
                // Wrap smoke together with its source, including when wind blows right.
                float2 dx = float2(_StackAX,_StackBX) - p.x;
                dx -= round(dx / period) * period;
                color = plume(color,float2(dx.x,p.y-_StackAY) / _StackASize,
                              _Travel.x * _StackASpeed + _StackAOffset,_StackAAlpha);
                color = plume(color,float2(dx.y,p.y-_StackBY) / _StackBSize,
                              _Travel.x * _StackBSpeed + _StackBOffset,_StackBAlpha);

                // Scale both axes uniformly in the 16:9 render target. The atlas
                // has a clear middle strip between the left and right outcrops.
                float treeWidth = _PineHeight * (_Pines_TexelSize.z / _Pines_TexelSize.w) * (size.y / size.x);
                float span = 1 - _PineBlend;
                float repeatWidth = max(1 / _PineWidth, treeWidth * span);
                float phase = (uv.x + _Travel.x * _PineDrift) / repeatWidth + _PineOffset;
                float x = frac(phase) * repeatWidth / treeWidth;
                // Extend only the empty gap. Never stretch the painted branches or pole.
                x -= clamp(x - .5, 0, max(0, repeatWidth / treeWidth - span));
                float2 trees = float2(x, height / _PineHeight);
                if (trees.y > 1) return half4(color * _Tint.rgb * _Exposure,1);
                // Composite both tree silhouettes independently so the sky
                // cannot bleed through trunks in the overlapping strip.
                if (trees.x < _PineBlend)
                    color = pines(color,trees + float2(span,0),1 - smoothstep(_PineBlend*5/6,_PineBlend,trees.x));
                color = pines(color,trees,smoothstep(0,_PineBlend*.2,trees.x));
                return half4(color * _Tint.rgb * _Exposure,1);
            }
            ENDCG
        }
    }
    CustomEditor "Editor.ValleyMotionShaderGUI"
}
