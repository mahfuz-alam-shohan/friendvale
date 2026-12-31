// A whole car in one draw, its windows in a second one. Wheels and steering wheel turn in the vertex stage (Car.cs sets the
// angles). Paint, chrome, lamps and seats all come from one sheet per car: two texture reads and one sun shadow a pixel, a third
// read only where something mirrors (chrome, windows, lacquer) or is dusty. The kind of paint is data (kinds.json, "finishes"):
// matt has a wide soft sheen and mirrors nothing, so it is also the cheapest.
// What a pixel costs on the test phone's chip: tools/mali (cycles: matt and clean 8.9, dusty 9.8, chrome 10.3, satin 10.8; app 0.1.100 had 13.9 to 17,
// and only half as many dots in work at once). _GLASS: the windows, and the soft shade on the ground that is drawn with them.
// _HURT is on only for cars that crashed: scraped paint and bare metal, cracked glass, flat tyres, soot (tools/cars/hurt/see.py).
// Light, haze and grading are the world's own (Art/Shaders/FriendvaleLook.hlsl). tools/cars/ready/show.py draws with the same sums.
Shader "Friendvale/Car"
{
    Properties
    {
        [NoScaleOffset] _Sheet ("Colour (rgb), paint and glass (a)", 2D) = "grey" {}
        [NoScaleOffset] _Surface ("Bump (rg), metal or glow (b), smooth (a)", 2D) = "grey" {}
        [NoScaleOffset] _Mirror ("What paint, chrome and windows mirror (tools/cars/mirror.py)", Cube) = "black" {}
        [NoScaleOffset] _Dust ("Dust: how it lies (r), cracks in a windscreen (g)", 2D) = "grey" {}
        _Paint ("Paint", Color) = (0.05, 0.15, 0.36, 1)
        _Finish ("Paint: smooth, flakes, flakes over plain paint", Vector) = (0.36, 0, 0, 0)
        _Film ("Dust low and high, water low and high", Vector) = (0, 0, 0, 0)
        _Axles ("Half track, axle height, front z, rear z", Vector) = (0.8, 0.345, 1.49, -1.49)
        _Turn ("Steer, front roll, rear roll, steering wheel (radians)", Vector) = (0, 0, 0, 0)
        _Drop ("How far each wheel hangs below its usual place", Vector) = (0, 0, 0, 0)
        _Column ("Steering wheel: middle, lean", Vector) = (-0.37, 0.8, 0.27, 0.38)
        _Doors ("Left and right door (radians), hinge x and z", Vector) = (0, 0, 0.87, 0.93)
        _Under ("Strength of the soft shade on the ground", Float) = 0.8
        _Lamps ("Front, tail, indicators, main beam", Vector) = (0.4, 0.35, 0, 0)
        _Flat ("Flat tyres: front left, front right, rear left, rear right", Vector) = (0, 0, 0, 0)
        _Burnt ("Burnt out", Range(0, 1)) = 0
        [HideInInspector] _Cull ("", Float) = 2
        [HideInInspector] _Src ("", Float) = 1
        [HideInInspector] _Dst ("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Assets/_Friendvale/Art/Shaders/FriendvaleLook.hlsl"
        TEXTURE2D(_Sheet); SAMPLER(sampler_Sheet);
        TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
        TEXTURECUBE(_Mirror); SAMPLER(sampler_Mirror);
        TEXTURE2D(_Dust); SAMPLER(sampler_Dust);
        CBUFFER_START(UnityPerMaterial)
            half4 _Paint, _Finish, _Film;
            float4 _Axles, _Turn, _Drop, _Column, _Doors, _Flat;
            half4 _Lamps;
            half _Src, _Dst, _Under, _Burnt, _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float4 normalOS : NORMAL;      // w, on a crashed car: how bare the metal is; below 0 the engine's own metal; on glass 1: cracked
            float4 tangentOS : TANGENT;
            half4 marks : COLOR;           // part (and 16 for windows), front lamps, tail lamps, indicators
            float2 uv : TEXCOORD0;
        };

        float2 Spin(float2 p, float a) { float s, c; sincos(a, s, c); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }

        // Turns the wheels and the steering wheel. Parts: 0 body, 1 to 4 wheels (left before right, front before rear), 5 steering wheel, 6 and 7 the front doors,
        // 8 the soft shade on the ground (drawn with the windows).
        void Pose(half mark, inout float3 p, inout float3 n, inout float3 t)
        {
            float part = floor(mark * 255.0 + 0.5);
            part -= part > 15.5 ? 16.0 : 0.0;
            if (part > 0.5 && part < 4.5)
            {
                bool front = part < 2.5;
                bool left = part < 1.5 || (part > 2.5 && part < 3.5);
                float3 hub = float3(left ? -_Axles.x : _Axles.x, _Axles.y, front ? _Axles.z : _Axles.w);
                float roll = front ? _Turn.y : _Turn.z, steer = front ? -_Turn.x : 0.0;
                p -= hub;
                p.yz = Spin(p.yz, roll); n.yz = Spin(n.yz, roll); t.yz = Spin(t.yz, roll);
                p.xz = Spin(p.xz, steer); n.xz = Spin(n.xz, steer); t.xz = Spin(t.xz, steer);
                p += hub;
            #if defined(_HURT)
                // A flat tyre: what would lie under the road is pressed up and bulges out beside the rim.
                float low = 0.075 * (part < 1.5 ? _Flat.x : part < 2.5 ? _Flat.y : part < 3.5 ? _Flat.z : _Flat.w), under = max(0.0, low - p.y);
                p.y += under;
                p.x += under * 0.55 * (abs(p.x) > _Axles.x ? 1.0 : -1.0) * sign(p.x);
            #endif
                p.y -= part < 1.5 ? _Drop.x : part < 2.5 ? _Drop.y : part < 3.5 ? _Drop.z : _Drop.w;
            }
            else if (part > 5.5 && part < 7.5)
            {
                bool left = part < 6.5;
                float2 hinge = float2(left ? -_Doors.z : _Doors.z, _Doors.w);
                float open = left ? -_Doors.x : _Doors.y;
                // A shut door stays exactly where the body is: the smallest rounding would let bright dots through its gap.
                if (abs(open) > 0.0005) { p.xz = Spin(p.xz - hinge, open) + hinge; n.xz = Spin(n.xz, open); t.xz = Spin(t.xz, open); }
            }
            else if (part > 4.5 && part < 5.5)
            {
                // Lean the column flat, turn, lean back.
                p -= _Column.xyz;
                p.yz = Spin(p.yz, _Column.w); n.yz = Spin(n.yz, _Column.w); t.yz = Spin(t.yz, _Column.w);
                p.xy = Spin(p.xy, -_Turn.w); n.xy = Spin(n.xy, -_Turn.w); t.xy = Spin(t.xy, -_Turn.w);
                p.yz = Spin(p.yz, -_Column.w); n.yz = Spin(n.yz, -_Column.w); t.yz = Spin(t.yz, -_Column.w);
                p += _Column.xyz;
            }
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_local _ _HURT
            #pragma multi_compile_local_fragment _ _FLAKES
            #pragma multi_compile_local_fragment _ _GLASS

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;         // u, v, window (1) or shade (2)
                float4 view : TEXCOORD1;       // to the viewer, not shortened; fog
                half3 normal : TEXCOORD2;
                half3 tangent : TEXCOORD3;
                half3 across : TEXCOORD8;      // the bumps' second direction
                half4 lamps : TEXCOORD4;       // light of the strips, of the red glass all over, of the main beam; how much lamp this is (on the shade: its strength)
                float4 shadow : TEXCOORD5;     // place in the shadow map; how far the sun's shadows have faded
                float4 onCar : TEXCOORD6;      // where dust is looked up, height over the ground; lamplight from above
            #if defined(_HURT)
                half3 hurt : TEXCOORD7;        // how bare; place in the cracks
            #endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz, n = v.normalOS.xyz, t = v.tangentOS.xyz;
                Pose(v.marks.x, p, n, t);
                float3 w = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(w);
                // The shade is lifted a little towards the eye, so it never fights with the street.
                if (v.marks.x * 255.0 > 23.5) o.positionCS = TransformWorldToHClip(w + normalize(_WorldSpaceCameraPos - w) * ((0.02 + 0.004 * distance(w, _WorldSpaceCameraPos)) * (1.0 - unity_OrthoParams.w)));
                o.uv = float3(v.uv, v.marks.x * 255.0 > 23.5 ? 2.0 : v.marks.x * 255.0 > 15.5 ? 1.0 : 0.0);
                o.view = float4(_WorldSpaceCameraPos - w, FvFogAmount(w));
                float3 g = TransformObjectToWorldNormal(n), side = TransformObjectToWorldDir(t);
                o.normal = g; o.tangent = side; o.across = cross(g, side) * v.tangentOS.w;
                o.lamps = half4(dot(v.marks.yzw, _Lamps.xyz), v.marks.z * _Lamps.y * 0.9h, v.marks.y * _Lamps.w, saturate(v.marks.y + v.marks.z + v.marks.w));
                o.shadow = float4(FvShadowCoord(w).xyz, FvShadowFade(w));
                // Looked up along a line that points out, up and away from the middle of the car at every corner. No outside panel lies
                // along such a line; with plain x and z one shoulder did, and its rust and scratches ran into long streaks.
                // The bits of plain x and z keep the four corners from being each other's mirror picture.
                float2 away = abs(v.positionOS.xz);
                o.onCar = float4(float2(away.y - away.x + 0.3 * (v.positionOS.x + v.positionOS.z), v.positionOS.y - 0.6 * away.x - 0.1 * away.y) * 0.8, v.positionOS.y, FvLampNear(w, g.y));
            #if defined(_HURT)
                o.hurt = half3(v.normalOS.w, v.tangentOS.xy);
            #endif
                return o;
            }

            // What the surface mirrors: sky, brighter low down; one row of trees and houses; the road. All worked out ahead, one picture for every time of day.
            half3 Mirror(float3 r, half smooth_)
            {
                // Long numbers on purpose: the world's colours are then taken as they come, instead of being kept in a second, short form all the while.
                float4 all = SAMPLE_TEXTURECUBE_LOD(_Mirror, sampler_Mirror, r, 3.6 - 3.6 * smooth_);
                float up = all.a * 2.008 - 1.008;
                return (half3)(_FvHorizon.rgb * (all.rgb * 2.3) + _FvSky.rgb * (float3(0.85, 1.0, 1.25) * max(up, 0.0)) + _FvGround.rgb * (0.42 * max(-up, 0.0)));
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
            #if defined(_GLASS)
                if (i.uv.z > 1.5) return half4(0, 0, 0, i.lamps.w * i.lamps.w * (3.0h - 2.0h * i.lamps.w) * _Under * (1.0h - i.view.w));
            #endif
                // Few numbers at a time, in halves, the shadow first: then the phone's chip works on twice as many dots at once (tools/mali/cycles.py says
                // so: "half"). What the sun, the viewer and the half way between them mean to the surface are three single numbers, not three arrows.
                half shadow = FvShadowFaded(i.shadow.xyz, i.shadow.w);
                half4 s = SAMPLE_TEXTURE2D(_Surface, sampler_Surface, i.uv.xy);
                // What lights itself: the strips, and behind the red glass a little of it everywhere, since seen from far the strips alone are thinner
                // than a pixel.
                half glow = 0.0h;
                UNITY_BRANCH if (i.lamps.w > 0.0h) glow = smoothstep(0.55h, 0.90h, s.b) * i.lamps.x + i.lamps.y + smoothstep(0.3h, 0.45h, s.b) * i.lamps.z;
            #if defined(_HURT)
                i.normal *= front ? 1.0h : -1.0h;     // folded metal shows its back as well
            #endif
                half3 n = normalize(i.normal + i.tangent * (s.r * 2.0h - 1.0h) + i.across * (s.g * 2.0h - 1.0h));
                // Where the surface turns within one pixel (grille bars, spokes), its gleam is spread out, or it sparkles as you walk.
                half3 turn = fwidth(n);
                half fine = saturate(dot(turn, turn) * 1.5h);
                s.a *= 1.0h - 0.8h * fine;
                half4 c = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, i.uv.xy);
                half pm = saturate(c.a * 2.0h - 1.0h);      // a window has a little of it too, where its picture reaches into the frame
            #if defined(_GLASS)
                half open = (1.0h - saturate(c.a * 2.0h)) * i.uv.z;
            #endif
                half lamp = i.lamps.w;
                half metal = s.b * (1.0h - lamp);
                half painted = pm * (0.88h - 0.16h * _Finish.y);
                half clean = saturate(pm * 1.3h + step(c.a, 0.55h));
                half gleam = s.a - max(s.a - _Finish.x, 0.0h) * pm;
            #if defined(_HURT)
                half cracks = 0.0h;
                half3 base = c.rgb + _Paint.rgb * painted;
                UNITY_BRANCH if (i.uv.z < 0.5)
                {
                    half bad = saturate(i.hurt.x), was = step(0.02h, pm);
                    half g1 = SAMPLE_TEXTURE2D(_Dust, sampler_Dust, i.onCar.xy * 1.9).r, g2 = SAMPLE_TEXTURE2D(_Dust, sampler_Dust, i.onCar.yx * 0.83 + 0.37).r;
                    half mark = (g1 + g2) * 0.5h + bad * bad * 0.24h, any = step(0.03h, bad);
                    half primer = pm * smoothstep(0.61h, 0.67h, mark) * any, steel = pm * smoothstep(0.67h, 0.73h, mark) * any;
                    base = lerp(lerp(base, half3(0.16h, 0.155h, 0.147h), primer * 0.9h), half3(0.34h, 0.34h, 0.345h), steel * 0.8h);
                    metal = max(metal, steel * 0.6h);
                    gleam = lerp(gleam, lerp(0.12h, 0.5h, steel), max(primer, steel));
                    painted *= 1.0h - primer;
                    // Lamps, trims and plastic that were hit are dull.
                    half other = 1.0h - was;
                    base *= 1.0h - 0.55h * bad * other;
                    metal *= 1.0h - 0.6h * bad * other;
                    if (i.hurt.x < -0.01h) { base = (-0.42h * i.hurt.x * (0.6h + 0.8h * g1)).xxx; metal = 0.35h; gleam = 0.42h; clean = 1.0h; painted = 0.0h; }
                    UNITY_BRANCH if (_Burnt > 0.01h)
                    {
                        half burns = saturate(_Burnt * 1.6h - 0.5h + g2 * 0.6h), old = g1 * 0.35h + g2 * 0.65h;
                        half3 ash = lerp(half3(0.030h, 0.028h, 0.027h), lerp(half3(0.085h, 0.080h, 0.076h), half3(0.090h, 0.052h, 0.034h), smoothstep(0.40h, 0.75h, g1)), pm);
                        base = lerp(base, lerp(half3(0.016h, 0.015h, 0.0145h), ash, smoothstep(0.36h, 0.78h, old)), burns);
                        metal *= 1.0h - burns; gleam *= 1.0h - 0.8h * burns; painted *= 1.0h - burns; lamp *= 1.0h - burns;
                    }
                }
                else
                {
                    UNITY_BRANCH if (i.hurt.x > 0.5h) cracks = SAMPLE_TEXTURE2D(_Dust, sampler_Dust, saturate(i.hurt.yz * 0.5 + 0.5)).g;
                    // Soot on the glass: brown and dull, it mirrors next to nothing.
                    base = lerp(base, half3(0.034h, 0.030h, 0.026h), _Burnt); gleam *= 1.0h - 0.85h * _Burnt;
                #if defined(_GLASS)
                    open *= 1.0h - 0.75h * _Burnt;
                #endif
                    clean = 1.0h;
                }
                c.rgb = base;
            #endif
                // Dust and water, each with an amount for wheels and doors and one for hood, glass and roof.
                half above = saturate((half)i.onCar.z * 2.2h - 0.9h);
                half dusty = _Film.x + (_Film.y - _Film.x) * above, wet = _Film.z + (_Film.w - _Film.z) * above;
                half dust = 0.0h;
                UNITY_BRANCH if (dusty > 0.01h)
                {
                    // Dust: thick low down, where the wheels throw it, thin on top, patchy.
                    half lies = SAMPLE_TEXTURE2D(_Dust, sampler_Dust, i.onCar.xy).r;
                    half low = saturate(1.0h - (half)i.onCar.z * 1.35h);
                    dust = dusty * (1.0h - lamp * 0.7h) * saturate((low * low * 0.55h + saturate(n.y) * 0.13h + 0.05h) * (0.3h + 1.4h * lies));
                }
                half rest = 1.0h - dust;
                metal *= rest;
                gleam *= 1.0h - 0.85h * dust;
            #if defined(_GLASS)
                open *= 1.0h - 0.55h * dust;
            #endif
                // Water: whatever is under it looks deeper, and the film itself is smooth.
            #if defined(_GLASS)
                half deep = (1.0h - 0.28h * wet * (1.0h - open)) * (1.0h - metal);
            #else
                half deep = (1.0h - 0.28h * wet) * (1.0h - metal);
            #endif
                gleam = max(gleam, 0.80h * wet * (1.0h - 0.3h * fine));
                // Everything is the sheet's colour times something, and something: `flat` is what light all round makes of paint and dust.
                half3 flat = c.rgb * rest + half3(0.27h, 0.235h, 0.185h) * dust, coat = _Paint.rgb * (painted * rest);
            #if !defined(_HURT)
                flat += coat;
            #endif
                flat *= deep;

                half3 to = _MainLightPosition.xyz, v = i.view.xyz * rsqrt(dot(i.view.xyz, i.view.xyz));
                half side = dot(n, v), nv = saturate(side), up = n.y, direct = saturate(dot(n, to)) * shadow;
                half3 r = n * (2.0h * side) - v;        // where it mirrors to
                half shiny = gleam + metal, clear = smoothstep(0.42h, 0.62h, shiny);
                half power = exp2(1.0h + gleam * 9.0h);
                half f1 = 1.0h - nv, edge = f1 * f1;
            #if defined(_GLASS)
                // As seen on the arrow half way between sun and viewer: low over the glass a gleam grows long and narrow, not round and wide.
                float sum = dot(n, to) + side;
                half spot = exp2((half)(sum * sum / (2.0 + 2.0 * dot(v, to)) - 1.0) * 0.7213h * power);
            #else
                // The same without the arrow, which would cost the second row of dots: low over the paint as much smaller as it would be narrower.
                half spot = exp2((dot(r, to) - 1.0h) * (0.3607h + 1.7h * edge) * power);
            #endif
                spot *= direct * (power * (0.04h + 0.08h * pm) + 0.3h + 0.7h * pm);
                // How much of what it mirrors the surface sends back: without colour, and in its own colour (metal).
                edge *= edge * f1;
                half shows = smoothstep(0.1h, 0.6h, shiny), plain = (0.04h + 0.03h * _Finish.y) * (1.0h - metal);
                half much = shows * (plain + (gleam - plain) * edge), own = shows * metal * (1.0h - edge);
                half3 back3 = c.rgb * own + much;
                half3 seen = back3 * (clean * (1.0h - clear)), colour = _MainLightColor.rgb * spot * back3;
            #if defined(_FLAKES)
                // Metal flakes under the lacquer: they shine in the paint's colour, widely round where it mirrors to.
                half n4 = saturate(dot(r, to) * 0.5h + 0.5h);
                n4 *= n4;
                coat *= _Finish.z;
                colour += _MainLightColor.rgb * (direct * n4 * n4 * n4 * 1.4h) * coat;
                seen += coat * (nv * 0.62h);
            #endif
                colour += FvAmbientUp(r.y) * seen + (_MainLightColor.rgb * direct + FvAmbientUp(up) + _FvLampLight.rgb * i.onCar.w) * flat;
                // Last, when little else has to be kept in mind.
                UNITY_BRANCH if (clear > 0.0h) colour += Mirror(r, gleam) * back3 * (clear * clean);
            #if !defined(_GLASS)
                half alpha = 1.0h;
            #elif defined(_HURT)
                half alpha = 1.0h - open * (1.0h - saturate(0.42h + saturate(much + own * c.g + cracks * 0.7h) * 1.2h));
            #else
                half alpha = 1.0h - open * (1.0h - saturate(0.42h + (much + own * c.g) * 1.2h));
            #endif

            #if defined(_HURT)
                // Cracks scatter the light: white lines that nothing is seen through.
                colour = lerp(colour, (FvAmbientUp(up) + _MainLightColor.rgb * direct * 0.35h) * 0.62h, cracks * 0.8h);
                glow *= 1.0h - _Burnt;
            #endif
                return half4(lerp(FvTone(colour) + c.rgb * glow, _FvFogColor.rgb, i.view.w), alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_vertex _ _HURT
            #include "Assets/_Friendvale/Art/Shaders/FriendvaleShadow.hlsl"
            float4 vert(Attributes v) : SV_POSITION
            {
                float3 p = v.positionOS.xyz, n = v.normalOS.xyz, t = v.tangentOS.xyz;
                Pose(v.marks.x, p, n, t);
                return FvShadowClip(TransformObjectToWorld(p), TransformObjectToWorldNormal(n));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
