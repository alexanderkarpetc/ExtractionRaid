Shader "LastRun/Menu/Camp"
{
    Properties
    {
        [PerRendererData] _MainTex ("Camp", 2D) = "white" {}
        _Moon ("Moon", 2D) = "white" {}
        _Layers ("Clouds and fog", 2D) = "black" {}
        _Clock ("Unscaled seconds", Float) = 0
    }
    SubShader
    {
        // Draw after the skybox, like the station sprite. ZWrite is off.
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Moon, _Layers;
            float _Clock;
            static const float2 size = float2(1376,768);

            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            float3 layer(float2 uv, float2 tile)
            {
                return tex2Dlod(_Layers,float4((clamp(uv,.001,.999)+tile)*.5,0,0)).rgb;
            }
            float cloudDensity(float3 rgb)
            {
                // The atlas has black margins and no alpha. Include violet shadows.
                return smoothstep(.008,.34,max(rgb.r,max(rgb.g,rgb.b)));
            }

            float4 cloudSample(float2 uv)
            {
                float3 rgb = layer(uv,float2(0,1));
                float a = cloudDensity(rgb);
                return float4(rgb*a,a);
            }

            // Image space in source pixels, origin at the top left, independent of camera crop.
            float3 sky(float3 col, float2 p, float t)
            {
                // Positive Y points down. Reset only after the disc has set behind the ridge.
                float passTime = frac((t+30)/360)*360;
                float2 center = lerp(float2(1038,107),float2(1250,270),passTime/360);
                float moonFade = smoothstep(0,16,passTime)*(1-smoothstep(344,360,passTime));
                float2 d = (p-center)/102;
                float r = length(d);
                // Trace the skyline below the lunar orbit. Keep the lit peaks in front.
                float ridge = min(182+.34*abs(p.x-968), min(164+.46*abs(p.x-1097),
                              min(150+.44*abs(p.x-1153),149+.32*abs(p.x-1182))));
                ridge = min(ridge,163+.32*abs(p.x-1288));
                float visible = 1-smoothstep(ridge-5,ridge,p.y);
                float2 uv = .5+float2(.49,-.49)*d;
                float3 moon = tex2Dlod(_Moon,float4(uv,0,0)).rgb;
                float3 skyColor = col;
                col += moonFade*visible*float3(.13,.046,.016)*exp(-3*r*r);
                col = lerp(col,moon,moonFade*visible*(1-smoothstep(.991,1,r))*.94);

                float2 cloudUV = float2(frac((p.x-3*t)/540),1-(p.y-56)/106);
                float3 cloud = layer(cloudUV,float2(0,1));
                float core = cloudDensity(cloud);
                float2 edge = float2(1.7/540,1.4/106);
                float4 sides = cloudSample(cloudUV+edge)+cloudSample(cloudUV-edge)
                             + cloudSample(cloudUV+float2(edge.x,-edge.y))
                             + cloudSample(cloudUV-float2(edge.x,-edge.y));
                float coverage = (.4*core+.15*sides.a)*smoothstep(.07,.29,cloudUV.y);
                // Extend the interior colour over black-matted edges without blurring the core.
                float3 rim = max(skyColor,sides.rgb/max(sides.a,.001));
                float interior = smoothstep(2.5,4,sides.a)*core;
                float3 pigment = lerp(max(cloud,rim),cloud,interior);
                float3 cloudColor = lerp(skyColor,pigment,.58);
                // Transmit soft backlight through the fringe, never through the opaque core.
                cloudColor += .42*(1-interior)*max(col-skyColor,0);
                return lerp(col,cloudColor,coverage*visible*smoothstep(650,850,p.x));
            }

            float tuft(float2 p, float2 tip, float2 radius)
            {
                float2 d = (p-tip)/radius;
                return 1-smoothstep(.06,1,dot(d,d));
            }

            float2 hairWind(float2 p, float t, float gust)
            {
                // Only the loose ends flex. Keep the roots, ear and collar fixed.
                float front = tuft(p,float2(1023,331),float2(11,8));
                float crown = tuft(p,float2(1044,330),float2(14,6));
                float back = tuft(p,float2(1065,342),float2(7,6))
                           + tuft(p,float2(1069,351),float2(7,7))
                           + tuft(p,float2(1070,359),float2(8,7));
                float ripple = sin(3.8*t-.19*(p.x-1023)-.25*(p.y-331));
                float lift = .48+.34*gust+.23*ripple;
                return float2(-.46,-1)*lift*(front+1.25*crown+1.5*back);
            }

            float flick(float time, float peak, float endTime)
            {
                return smoothstep(0,peak,time)*(1-smoothstep(peak,endTime,time));
            }

            // Inverse rotation about the ear base, fading out before the whiskers.
            float2 earMotion(float2 p, float2 pivot, float angle)
            {
                float2 d = p-pivot;
                float weight = tuft(d,float2(0,-10),float2(10,13))*smoothstep(0,8,-d.y);
                float s,c;
                sincos(angle*weight,s,c);
                return float2((c-1)*d.x+s*d.y, s*d.x+(1-c)*d.y);
            }

            float2 earTwitch(float2 p, float t)
            {
                float left = frac((t+6.2)/7.6)*7.6;
                float right = frac((t+5.4)/10.7)*10.7;
                float twitch = flick(left,.09,.32)+.52*flick(left-.36,.07,.24);
                return earMotion(p,float2(866,479),-.24*twitch)
                     + earMotion(p,float2(886,479),.26*flick(right,.11,.39));
            }

            float2 tailMotion(float2 p, float t)
            {
                // The tail wraps around the paws. Lift the tip a little after the bend.
                float bend = tuft(p,float2(860,552),float2(10,10));
                float tip = tuft(p,float2(863,546),float2(7,9));
                float phase = frac((t+10.1)/13.2)*13.2-.12*tip;
                float swish = flick(phase,.38,1.14)+.48*flick(phase-1.22,.25,.81)
                            + .78*flick(phase-7.1,.51,1.4);
                return float2(1.65*bend+.45*tip,-.95*bend-2.55*tip)*swish;
            }

            // Distances from the sloping entrance, stitched seam and hem in source pixels.
            // The free edge lifts first, followed by a smaller wave through the canvas.
            float3 tentWind(float2 p, float t)
            {
                float seam = 1268 + .17*(p.y-302);
                float opening = 1273 - .218*(p.y-340);
                float hem = 536 + .004*(p.x-1270)*(p.x-1270);
                float flap = smoothstep(4,14,p.x-opening)*(1-smoothstep(-13,0,p.x-seam))
                           * smoothstep(342,424,p.y)*(1-smoothstep(1,7,p.y-hem));
                // Pin the corner behind the red tie and keep the log still.
                flap *= 1-smoothstep(1280,1290,p.x)*smoothstep(490,515,p.y);
                flap *= 1-smoothstep(541,546,p.y);
                float wall = smoothstep(0,28,p.x-seam)*smoothstep(310,360,p.y)
                           * (1-smoothstep(457,485,p.y));
                float phase = frac((t+15.6)/17)*17 - .006*(p.x-1230) - .003*(540-p.y);
                float gust = flick(phase,.72,3.7) + .65*flick(phase-7.6,.53,2.94);
                float wave = 5.4*phase + .028*(p.y-500);
                float lift = flap*gust*(1.45+.88*sin(wave)+.36*sin(1.83*wave));
                float bow = wall*gust*(.77+.29*sin(wave));
                return float3(.55*lift-bow, -lift-.52*bow, .065*gust*(flap+.5*wall)*cos(wave));
            }

            float2 grassWind(float2 p, float t, float gust)
            {
                // Follow the exposed blades above each rock. Fall off before the roots.
                float tips = 0;
                if (p.x < 600)
                {
                    tips = tuft(p,float2(109,634),float2(53,39))
                         * (1-smoothstep(681,704,p.y+.4*(p.x-109)));
                    float left = tuft(p,float2(460,637),float2(41,51))
                               * smoothstep(429,442,p.x-.19*(p.y-632))
                               * (1-smoothstep(660,684,p.y));
                    float front = tuft(p,float2(537,704),float2(62,41))
                                * (1-smoothstep(710,724,p.y+.26*(p.x-535)));
                    tips = max(tips,max(left,front));
                }
                else
                {
                    float tall = tuft(p,float2(1039,630),float2(53,54));
                    float edge = tuft(p,float2(1097,609),float2(39,29));
                    float ledge = lerp(678,626,smoothstep(1047,1098,p.x));
                    tips = max(tall,edge)*smoothstep(594,609,p.y)
                         * (1-smoothstep(ledge-11,ledge,p.y));
                    tips = max(tips,tuft(p,float2(994,650),float2(34,29))*.67);
                    tips = max(tips,tuft(p,float2(1346,658),float2(52,54)));
                }
                float flutter = sin(3.5*t-.097*p.x+.028*p.y);
                float sway = tips*(1.55*gust+.57*flutter);
                return float2(sway,-.18*abs(sway));
            }

            // A shorter inhale, a longer release and a brief rest between breaths.
            float breath(float cycles)
            {
                return flick(frac(cycles),.38,.94);
            }

            float2 shoulderMotion(float2 p, float t)
            {
                float inhale = breath(t/4.8 + .036*sin(.73*t));
                // Taper the jacket motion towards the elbow, neck and rifle sling.
                float rifle = 1090-.37*(p.y-390);
                float jacket = tuft(p,float2(1005,413),float2(79,53))
                             * smoothstep(373,401,p.y)
                             * (1-smoothstep(rifle-26,rifle-7,p.x));
                float farShoulder = tuft(p,float2(1116,407),float2(13,9));
                return float2(.38*jacket,-1.85*jacket-.8*farShoulder)*inhale;
            }

            float2 catBreathing(float2 p, float t)
            {
                float inhale = breath(t/2.85 + .31 + .045*sin(.92*t));
                // Expand the rib cage beneath the collar, above the haunches.
                float ribs = tuft(p,float2(887,515),float2(35,19))*smoothstep(501,509,p.y);
                return float2(-.044*(p.x-883),-.65)*ribs*inhale;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float t = _Clock;
                float2 p = float2(i.uv.x,1-i.uv.y)*size;
                float2 uv = i.uv;
                // Anchor the trunk and let only the overhanging tips flex.
                float wind = smoothstep(275,530,p.x)*(1-smoothstep(720-1.1*p.y,780-1.1*p.y,p.x))
                           *(1-smoothstep(315,391,p.y));
                float gust = sin(t*1.45+p.x*.013)+.48*sin(t*2.39+p.y*.057);
                wind *= 1-smoothstep(385,465,p.x)*smoothstep(180,234,p.y)*(1-smoothstep(264,338,p.y));
                uv += float2(.68,1.38)*gust*wind/size;
                if (p.x>1010 && p.x<1080 && p.y>322 && p.y<367)
                    uv += hairWind(p,t,gust)/size;
                if (p.x>925 && p.x<1130 && p.y>372 && p.y<467)
                    uv += shoulderMotion(p,t)/size;
                if (p.x>851 && p.x<923 && p.y>495 && p.y<535)
                    uv += catBreathing(p,t)/size;
                if (p.x>855 && p.x<897 && p.y>455 && p.y<480)
                    uv += earTwitch(p,t)/size;
                if (p.x>849 && p.x<871 && p.y>536 && p.y<563)
                    uv += tailMotion(p,t)/size;
                if (p.y>575 && (p.x<600 || p.x>955))
                    uv += grassWind(p,t,gust)/size;
                float3 cloth = 0;
                if (p.x>1220 && p.y>309 && p.y<555)
                    cloth = tentWind(p,t);
                float3 col = tex2D(_MainTex,uv+cloth.xy/size).rgb*(1+cloth.z);
                if (p.y<230 && p.x>460)
                    col = lerp(col,sky(col,p,t),smoothstep(460,770,p.x)*(1-smoothstep(183,230,p.y)));

                // Two banks of mist in the low ground, kept behind the silhouettes.
                if (p.y>302 && p.y<578 && p.x>390 && p.x<1210)
                {
                    float farBank = smoothstep(302,332,p.y)*(1-smoothstep(340,388,p.y))
                                  *smoothstep(610,804,p.x)*(1-smoothstep(970,1010,p.x));
                    float nearBank = smoothstep(384,453,p.y)*(1-smoothstep(493,578,p.y))
                                   *smoothstep(490,635,p.x)*(1-smoothstep(840,927,p.x+.55*max(p.y-406,0)));
                    float mist = layer(float2(frac((p.x-t*7)/347),1-(p.y-393)/127),float2(1,1)).b;
                    float haze = layer(float2(frac((p.x+t*3)/280),1-(p.y-291)/74),float2(1,1)).b;
                    col = lerp(col,float3(.58,.49,.78),.49*(nearBank*mist+farBank*haze)*smoothstep(.075,.29,col.b));
                }
                return float4(col,1);
            }
            ENDCG
        }
    }
}
