// A whole car in one draw, its windows in a second one. Wheels and steering wheel turn in the vertex stage (Car.cs sets the
// angles). Paint, chrome, lamps and seats all come from one sheet per car: two texture reads and one sun shadow a pixel, a third
// read only where something mirrors (chrome, windows, lacquer) or is dusty. The kind of paint is data (kinds.json, "finishes"):
// matt has a wide soft sheen and mirrors nothing, so it is also the cheapest.
// What a pixel costs on the test phone's chip: tools/speed/ (cycles: matt and clean 10.6, dusty 12.2, chrome and windows 14.4; it was 13.9 for all).
// _HURT is on only for cars that crashed: scraped paint and bare metal, cracked glass, flat tyres, soot (tools/cars/hurt/see.py).
// Light, haze and grading are the world's own (Art/Shaders/FriendvaleLook.hlsl). tools/cars/ready/show.py draws with the same sums.
Shader "Friendvale/Car"
{
    Properties
    {
        [NoScaleOffset] _Sheet ("Colour (rgb), paint and glass (a)", 2D) = "grey" {}
        [NoScaleOffset] _Surface ("Bump (rg), metal or glow (b), smooth (a)", 2D) = "grey" {}
        [NoScaleOffset] _Street ("What paint mirrors at eye height", 2D) = "black" {}
        [NoScaleOffset] _Dust ("Dust: how it lies (r), cracks in a windscreen (g)", 2D) = "grey" {}
        _Paint ("Paint", Color) = (0.05, 0.15, 0.36, 1)
        _Finish ("Paint: smooth, flakes", Vector) = (0.36, 0, 0, 0)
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
        TEXTURE2D(_Street); SAMPLER(sampler_Street);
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;         // u, v, window (1) or shade (2)
                float4 worldFog : TEXCOORD1;   // position, fog
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half4 lamps : TEXCOORD4;       // light of the strips, of the red glass all over, of the main beam; how much lamp this is (on the shade: its strength)
                float4 shadow : TEXCOORD5;
                float4 onCar : TEXCOORD6;      // where dust is looked up, height over the ground, how far the sun's shadows have faded
            #if defined(_HURT)
                half3 hurt : TEXCOORD7;        // how bare; place in the cracks
            #endif
            };

            // A car is small beside the reach of the sun's shadows, so how far they have faded is worked out at its corners.
            half FvShadowFade(float3 w)
            {
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                return GetMainLightShadowFade(w);
            #else
                return 1.0h;
            #endif
            }

            half FvShadowFaded(float4 coord, half fade)
            {
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                UNITY_BRANCH if (fade > 0.996h) return 1.0h;
                return lerp(FvSunSeen(coord), 1.0h, fade);
            #else
                return 1.0h;
            #endif
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz, n = v.normalOS.xyz, t = v.tangentOS.xyz;
                Pose(v.marks.x, p, n, t);
                float3 w = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(w);
                // The shade is lifted a little towards the eye, so it never fights with the street.
                if (v.marks.x * 255.0 > 23.5) o.positionCS = TransformWorldToHClip(w + normalize(_WorldSpaceCameraPos - w) * (0.02 + 0.004 * distance(w, _WorldSpaceCameraPos)));
                o.uv = float3(v.uv, v.marks.x * 255.0 > 23.5 ? 2.0 : v.marks.x * 255.0 > 15.5 ? 1.0 : 0.0);
                o.worldFog = float4(w, FvFogAmount(w));
                o.normal = TransformObjectToWorldNormal(n);
                o.tangent = half4(TransformObjectToWorldDir(t), v.tangentOS.w);
                o.lamps = half4(dot(v.marks.yzw, _Lamps.xyz), v.marks.z * _Lamps.y * 0.9h, v.marks.y * _Lamps.w, saturate(v.marks.y + v.marks.z + v.marks.w));
                o.shadow = FvShadowCoord(w);
                o.onCar = float4(float2(v.positionOS.z + v.positionOS.x, v.positionOS.y + 0.5 * (v.positionOS.z - v.positionOS.x)) * 0.8, v.positionOS.y, FvShadowFade(w));
            #if defined(_HURT)
                o.hurt = half3(v.normalOS.w, v.tangentOS.xy);
            #endif
                return o;
            }

            // atan2 as a share of the full circle, to 0.1 degrees: a third of the work.
            half Round(half x, half z)
            {
                half ax = abs(x), az = abs(z), q = min(ax, az) / max(max(ax, az), 0.0001h), q2 = q * q;
                half a = ((-0.00739h * q2 + 0.02335h) * q2 - 0.05021h) * q2 * q + 0.159113h * q;
                a = ax > az ? 0.25h - a : a;
                a = z < 0.0h ? 0.5h - a : a;
                return x < 0.0h ? 0.5h - a : 0.5h + a;
            }

            // What the surface mirrors: sky, brighter low down; one row of trees and houses (a small picture); the road.
            half3 Mirror(half3 r, half smooth_)
            {
                half3 sky = lerp(_FvHorizon.rgb * 2.3h, _FvSky.rgb * half3(0.85h, 1.0h, 1.25h), smoothstep(0.0h, 0.6h, r.y));
                float2 uv = float2(Round(r.x, r.z), saturate(r.y * 1.6 + 0.5));
                half4 row = SAMPLE_TEXTURE2D_LOD(_Street, sampler_Street, uv, (1.0h - smooth_) * 6.0h);
                half3 low = lerp(row.rgb * _FvHorizon.rgb, _FvGround.rgb * 0.42h, smoothstep(0.02h, -0.26h + 0.2h * smooth_, r.y));
                return lerp(sky, low, r.y < -0.05h ? 1.0h : row.a);
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                if (i.uv.z > 1.5) return half4(0, 0, 0, i.lamps.w * i.lamps.w * (3.0h - 2.0h * i.lamps.w) * _Under * (1.0h - i.worldFog.w));
                Light sun = GetMainLight();
                half shadow = FvShadowFaded(i.shadow, i.onCar.w);
                half4 c = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, i.uv.xy);
                half4 s = SAMPLE_TEXTURE2D(_Surface, sampler_Surface, i.uv.xy);
                half3 v = normalize(_WorldSpaceCameraPos - i.worldFog.xyz);
            #if defined(_HURT)
                i.normal *= front ? 1.0h : -1.0h;     // folded metal shows its back as well
            #endif
                half3 g = normalize(i.normal), t = normalize(i.tangent.xyz), b = cross(g, t) * i.tangent.w;
                half3 n = normalize(g + t * (s.r * 2.0h - 1.0h) + b * (s.g * 2.0h - 1.0h));
                // Where the surface turns within one pixel (grille bars, spokes), its gleam is spread out, or it sparkles as you walk.
                half3 turn = fwidth(n);
                half fine = saturate(dot(turn, turn) * 1.5h);
                s.a *= 1.0h - 0.8h * fine;
                half pm = saturate(c.a * 2.0h - 1.0h), open = (1.0h - saturate(c.a * 2.0h)) * i.uv.z;
                half lamp = i.lamps.w;
                half metal = s.b * (1.0h - lamp);
                half flakes = pm * _Finish.y;
                half3 base = c.rgb + _Paint.rgb * (pm * (0.88h - 0.16h * _Finish.y));
                half clean = c.a < 0.55h ? 1.0h : saturate(pm * 1.3h);
                half gleam = lerp(s.a, min(s.a, _Finish.x), pm);
            #if defined(_HURT)
                half cracks = 0.0h;
                UNITY_BRANCH if (i.uv.z < 0.5)
                {
                    half bad = saturate(i.hurt.x), was = step(0.02h, pm);
                    half g1 = SAMPLE_TEXTURE2D(_Dust, sampler_Dust, i.onCar.xy * 1.9).r, g2 = SAMPLE_TEXTURE2D(_Dust, sampler_Dust, i.onCar.yx * 0.83 + 0.37).r;
                    half mark = (g1 + g2) * 0.5h + bad * bad * 0.24h, any = step(0.03h, bad);
                    half primer = pm * smoothstep(0.61h, 0.67h, mark) * any, steel = pm * smoothstep(0.67h, 0.73h, mark) * any;
                    base = lerp(lerp(base, half3(0.16h, 0.155h, 0.147h), primer * 0.9h), half3(0.34h, 0.34h, 0.345h), steel * 0.8h);
                    metal = max(metal, steel * 0.6h);
                    gleam = lerp(gleam, lerp(0.12h, 0.5h, steel), max(primer, steel));
                    flakes *= 1.0h - primer;
                    // Lamps, trims and plastic that were hit are dull.
                    half other = 1.0h - was;
                    base *= 1.0h - 0.55h * bad * other;
                    metal *= 1.0h - 0.6h * bad * other;
                    if (i.hurt.x < -0.01h) { base = (-0.42h * i.hurt.x * (0.6h + 0.8h * g1)).xxx; metal = 0.35h; gleam = 0.42h; clean = 1.0h; }
                    UNITY_BRANCH if (_Burnt > 0.01h)
                    {
                        half burns = saturate(_Burnt * 1.6h - 0.5h + g2 * 0.6h), old = g1 * 0.35h + g2 * 0.65h;
                        half3 ash = lerp(half3(0.030h, 0.028h, 0.027h), lerp(half3(0.085h, 0.080h, 0.076h), half3(0.090h, 0.052h, 0.034h), smoothstep(0.40h, 0.75h, g1)), pm);
                        base = lerp(base, lerp(half3(0.016h, 0.015h, 0.0145h), ash, smoothstep(0.36h, 0.78h, old)), burns);
                        metal *= 1.0h - burns; gleam *= 1.0h - 0.8h * burns; flakes *= 1.0h - burns; lamp *= 1.0h - burns;
                    }
                }
                else
                {
                    UNITY_BRANCH if (i.hurt.x > 0.5h) cracks = SAMPLE_TEXTURE2D(_Dust, sampler_Dust, saturate(i.hurt.yz * 0.5 + 0.5)).g;
                    base = lerp(base, (0.02h).xxx, _Burnt);
                    open *= 1.0h - 0.75h * _Burnt;
                    clean = 1.0h;
                }
            #endif
                // Dust and water, each with an amount for wheels and doors and one for hood, glass and roof.
                half above = saturate((half)i.onCar.z * 2.2h - 0.9h);
                half dusty = lerp(_Film.x, _Film.y, above), wet = lerp(_Film.z, _Film.w, above);
                UNITY_BRANCH if (dusty > 0.01h)
                {
                    // Dust: thick low down, where the wheels throw it, thin on top, patchy.
                    half lies = SAMPLE_TEXTURE2D(_Dust, sampler_Dust, i.onCar.xy).r;
                    half low = saturate(1.0h - (half)i.onCar.z * 1.35h);
                    half dust = dusty * (1.0h - lamp * 0.7h) * saturate((low * low * 0.55h + saturate(n.y) * 0.13h + 0.05h) * (0.3h + 1.4h * lies));
                    base = lerp(base, half3(0.27h, 0.235h, 0.185h), dust);
                    metal *= 1.0h - dust;
                    gleam *= 1.0h - 0.85h * dust;
                    flakes *= 1.0h - dust;
                    open *= 1.0h - 0.55h * dust;
                }
                // Water: whatever is under it looks deeper, and the film itself is smooth.
                base *= 1.0h - 0.28h * wet * (1.0h - open);
                gleam = max(gleam, 0.80h * wet * (1.0h - 0.3h * fine));

                half ns = dot(n, sun.direction);
                half direct = saturate(ns) * shadow;
                half nv = saturate(dot(n, v));
                // What lights itself: the strips, and behind the red glass a little of it everywhere, since seen from far the strips alone are thinner
                // than a pixel. Worked out here, in this order, so few numbers are kept at a time: the phone then draws twice as many pixels at once.
                half3 glow = c.rgb * (smoothstep(0.55h, 0.90h, s.b) * i.lamps.x + i.lamps.y + smoothstep(0.3h, 0.45h, s.b) * i.lamps.z);
                half3 f0 = lerp((0.04h + 0.03h * flakes).xxx, c.rgb, metal);
                half3 colour = base * (1.0h - metal) * (sun.color * direct + FvAmbient(n));

                half3 r = reflect(-v, n);
                half nh = saturate(dot(n, normalize(v + sun.direction)));
                // Metal flakes under the lacquer, where the paint has them.
                UNITY_BRANCH if (flakes > 0.01h)
                {
                    half n2 = nh * nh, n4 = n2 * n2;
                    colour += flakes * _Paint.rgb * (sun.color * (direct * n4 * n4 * n4 * 1.4h) + FvAmbient(half3(0.0h, (r.y + n.y * 0.5h) * rsqrt(1.25h + nv), 0.0h)) * (0.62h * nv));
                }
                half f1 = 1.0h - nv, f2 = f1 * f1, f5 = f2 * f2 * f1;
                half3 fres = (f0 + saturate(gleam - f0) * f5) * smoothstep(0.1h, 0.6h, gleam + metal);
                half power = exp2(1.0h + gleam * 9.0h);
                colour += sun.color * fres * (direct * pow(nh, power) * lerp(power * 0.04h + 0.3h, power * 0.12h + 1.0h, pm));
                // A matt surface sees only broad light and shade; what is smoother sees the street, the clearer the smoother.
                half clear = smoothstep(0.42h, 0.62h, gleam + metal);
                half alpha = fres.g;
            #if defined(_HURT)
                alpha = saturate(alpha + cracks * 0.7h);
            #endif
                alpha = lerp(1.0h, saturate(0.42h + alpha * 1.2h), open);
                fres *= clean;
                colour += FvAmbient(r) * fres * (1.0h - clear);
                UNITY_BRANCH if (clear > 0.0h) colour += Mirror(r, gleam) * fres * clear;

            #if defined(_HURT)
                // Cracks scatter the light: white lines that nothing is seen through.
                colour = lerp(colour, (FvAmbient(n) + sun.color * direct * 0.35h) * 0.62h, cracks * 0.8h);
                glow *= 1.0h - _Burnt;
            #endif
                return half4(lerp(FvTone(colour) + glow, _FvFogColor.rgb, i.worldFog.w), alpha);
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
