// Houses, shops, streets, fences and street pieces: one material for the whole town.
// 24 surfaces live in one texture array; the vertex says which one, its paint colour and its baked shade.
Shader "Friendvale/Building"
{
    Properties
    {
        [NoScaleOffset] _Albedo ("Surfaces: colour", 2DArray) = "" {}
        [NoScaleOffset] _Surface ("Surfaces: bump (rg), shine (b)", 2DArray) = "" {}
        [NoScaleOffset] _Wear ("Wear: blotches, rain marks, cracks, leaves", 2D) = "grey" {}
        _Bump ("Bump strength", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "FriendvaleLook.hlsl"
        TEXTURE2D_ARRAY(_Albedo); SAMPLER(sampler_Albedo);
        TEXTURE2D_ARRAY(_Surface); SAMPLER(sampler_fv_linear_repeat);
        TEXTURE2D(_Wear); SAMPLER(sampler_Wear);
        CBUFFER_START(UnityPerMaterial)
            half _Bump;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;       // paint (rgb, as seen), baked shade (a)
            float2 uv : TEXCOORD0;
            half4 kind : TEXCOORD1;    // surface / 255, spare / 4, height over the ground / 8 m
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            // The phone's graphics chip (Mali-G52) has far more dots to work out than corners, and arithmetic is what it runs out of
            // (tools/mali). So whatever is even over a face is worked out at its corners: how sun, sky and eye stand to the face and to
            // the two directions of its bumps, and which marks the years leave on this kind of surface.
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;         // u, v, surface
                float4 view : TEXCOORD1;       // to the viewer, not shortened; fog
                float4 shadow : TEXCOORD2;     // place in the shadow map; how near the ground a wall is here (1 at its foot)
                float2 wear : TEXCOORD3;       // where on the wear sheet
                half2 lies : TEXCOORD11;       // fallen leaves (on glass, which has none: how far below the viewer it is); bare earth
                half4 paint : TEXCOORD4;       // linear paint, shade
                half4 sky : TEXCOORD5;         // light of the sky on the face, in its shade; how it changes over a bump
                half4 sun : TEXCOORD6;         // sun against the face and its two bump directions; leaves' strength
                half4 eye : TEXCOORD7;         // the way to the viewer against the same three, and against the sun
                half4 stain : TEXCOORD8;       // the stain: how it grows with the blotches (x, y); light and dark; cracks and rain marks
                half4 tint : TEXCOORD9;        // the stain's colour; what it adds
                half4 lit : TEXCOORD10;        // window that is lit at night, lamp, glass (a lamp: a trace, so that one test finds both), rain or cracks
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                half s = round(v.kind.x * 255.0), spare = v.kind.y * 4.0, shade = v.color.a;
                float3 to = _WorldSpaceCameraPos - w, g = TransformObjectToWorldNormal(v.normalOS);
                o.uv = float3(v.uv, s);
                o.view = float4(to, FvFogAmount(w));
                o.paint = half4(v.color.rgb * v.color.rgb, shade);

                // The bump's directions follow from the face alone, the same way the builder lays its texture.
                bool lies = abs(g.y) > 0.99;
                float3 t = lies ? float3(1, 0, 0) : normalize(cross(g, float3(0, 1, 0)) + float3(1e-5, 0, 0));
                float3 b = lies ? float3(0, 0, 1) : cross(t, g);
                Light sun = GetMainLight();
                float3 d = sun.direction;
                o.eye = half4(dot(g, to), dot(t, to) * _Bump, dot(b, to) * _Bump, dot(d, to));
                half3 sky = FvAmbient(g);
                // Only b goes up or down, so the sky's light on a bump is a straight line in the second number of the bump sheet.
                half3 rise = g.y > 0.1 ? _FvSky.rgb - _FvHorizon.rgb : g.y < -0.1 ? _FvHorizon.rgb - _FvGround.rgb : (_FvSky.rgb - _FvGround.rgb) * 0.5h;
                o.sky = half4(sky * shade, dot(rise, half3(0.3h, 0.6h, 0.1h)) / max(dot(sky, half3(0.3h, 0.6h, 0.1h)), 0.001h) * b.y * _Bump);

                // Wear is laid over the world, not over the model, so no two houses carry the same marks.
                #define IS(k) (abs(s - k) < 0.5h)
                bool level = g.y > 0.6, wall = abs(g.y) < 0.6, stones = level && IS(10.0h), road = level && (IS(11.0h) || IS(20.0h)), grass = level && IS(16.0h);
                bool even = IS(0.0h) || IS(2.0h) || IS(7.0h) || IS(8.0h) || IS(17.0h) || IS(22.0h);
                bool roof = IS(3.0h) || IS(4.0h) || IS(5.0h), paved = stones || road || (level && IS(12.0h)), line1 = level && IS(8.0h);
                wall = wall && (even || IS(1.0h) || IS(6.0h) || IS(14.0h) || IS(21.0h));
                float3 along = normalize(cross(g, float3(0, 1, 0)) + float3(1e-5, 0, 0));
                // Leaves gather along the kerb, where the road is shaded a little; wheels keep its middle clear.
                o.wear = (abs(g.y) > 0.6 ? w.xz : float2(dot(w, along), w.y)) * 0.125;
                o.lies = half2(IS(9.0h) ? to.y : road ? saturate((1.0h - shade) * 3.4h) : stones ? 1.0h : grass ? 0.8h : 0.0h, grass ? (0.80h - shade) * 3.4h - 0.1h + 0.5h * _FvGreen.g : -9.0h);
                // Verges and hedges in the same light as the lawns beside them; the half above keeps a verge's bare earth where it is by day.
                if (s > 14.5h && s < 16.5h) o.paint.rgb *= _FvGreen.rgb;
                // Pale paving by moonlight was nearly as bright as under a lamp. Dusky at night, so that each lamp has a pool of its own (LampLight.shader).
                o.paint.rgb *= 1.0h - _FvNight.x * (stones || (level && IS(12.0h)) ? 0.5h : road || line1 ? 0.22h : 0.0h);
                o.sun = half4(dot(g, d), dot(t, d) * _Bump, dot(b, d) * _Bump, stones ? 0.58h : IS(9.0h) ? 0.0h : 1.0h);
                o.shadow = float4(FvShadowCoord(w).xyz, wall ? 1.0 - 9.2 * v.kind.z : 1.0);
                o.stain = half4(0, 0, 0.20h + (paved ? 0.22h : 0.0h) + (roof ? 0.30h : 0.0h), stones ? 0.35h : 0.0h);
                o.tint = half4(0, 0, 0, 0);
                if (wall) { o.stain.xy = half2(0.9h, 0.35h); o.tint.rgb = half3(0.34h, 0.40h, 0.52h); }                 // damp, dusty wall feet
                else if (roof) { o.stain.xy = half2(4.0h, -2.48h); o.tint.rgb = half3(0.17h, 0.13h, 0.29h); }           // moss
                else if (stones) { o.stain.xy = half2(3.2h, -1.92h); o.tint.rgb = half3(0.285h, 0.17h, 0.437h); }       // green between the stones
                else if (grass) { o.stain.xy = half2(2.6h, -1.35h); o.tint.rgb = half3(-0.04h, 0.08h, 0.12h); }         // lawn a little dry here and there
                else if (line1) { o.stain.xy = half2(4.5h, -1.83h); o.tint = half4(0.62h, 0.62h, 0.62h, 0.045h); }      // road paint worn through
                // Rain marks under eaves and sills, thin cracks in what is paved.
                half rain = wall ? (0.15h + (even ? 0.13h : 0.0h)) * saturate(1.35h - 0.55h * shade) * 0.92h : 0.0h;
                bool glass = IS(9.0h);
                o.lit = half4(_FvNight.x * (glass && frac(spare * 7.31h) > 0.26h ? 1.0h : 0.0h), _FvNight.x * (spare > 1.5h ? 1.0h : 0.0h), glass ? 0.55h + 0.45h * shade : spare > 1.5h ? 0.01h : 0.0h, wall ? rain : paved || line1 ? -0.42h : 0.0h);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // The sun's shadow comes first, while there is little else to keep in mind: with few numbers kept at once the chip works on
                // twice as many dots (tools/mali/cycles.py says so: "half").
                float far2 = dot(i.view.xyz, i.view.xyz);
                half seen = FvShadowAt(i.shadow.xyz, far2);

                half3 albedo = SAMPLE_TEXTURE2D_ARRAY(_Albedo, sampler_Albedo, i.uv.xy, i.uv.z).rgb * i.paint.rgb;
                // Years of rain, sun and feet. One read of one small sheet, the same up close and far away.
                half4 w = SAMPLE_TEXTURE2D(_Wear, sampler_Wear, i.wear);
                half foot = saturate(i.shadow.w);
                half stain = saturate(w.r * i.stain.x + i.stain.y) * (foot * foot);
                half marks = 1.0h + (w.r - 0.49h) * i.stain.z - (w.g * max(i.lit.w, 0.0h) + w.b * max(-i.lit.w, 0.0h));
                albedo = albedo * (marks - stain * i.tint.rgb) + stain * i.tint.a;
                // Where hardly any light reaches a verge, round a trunk or a lamp, the grass gives way to bare earth, blade by blade.
                half bare = saturate(i.lies.y - albedo.g * 4.0h);
                albedo += (half3(0.105h, 0.080h, 0.036h) * (0.6h + albedo.g * 4.0h) - albedo) * bare;
                half leaf = saturate((w.a + i.lies.x - 1.0h) * 3.0h) * i.sun.w;      // on pale stones they stay soft, or each one flashes as you walk
                albedo += ((half3(0.316h, 0.17h, 0.066h) + half3(0.0h, 0.12h, 0.0h) * w.a) * (0.45h + 0.65h * w.a + i.stain.w) - albedo) * leaf;

                half3 surf = SAMPLE_TEXTURE2D_ARRAY(_Surface, sampler_fv_linear_repeat, i.uv.xy, i.uv.z).rgb;
                half2 k = surf.rg * 2.0h - 1.0h;
                half flat = 1.0h - 0.5h * dot(k, k) * (1.0h - 0.35h * dot(k, k));
                half facing = (i.sun.x + dot(k, i.sun.yz)) * flat;
                half near = rsqrt(far2);
                half3 eye = i.eye.xyw * near;
                half toEye = (eye.x + k.x * eye.y + k.y * (i.eye.z * near)) * flat;
                // A soft gleam on tiles, paint and wet-looking stone.
                half gleam = saturate((facing + toEye) * rsqrt(2.0h + 2.0h * eye.z));
                half shine = surf.b;
                half sunny = saturate(facing) * saturate(i.paint.a * 1.6h) * seen;
                half gloss = exp2((gleam - 1.0h) * 1.4427h * exp2(3.0h + shine * 6.0h)) * shine * 0.45h * sunny;
                half open = 1.0h + k.y * flat * i.sky.a;
                half3 c = albedo * (i.sky.rgb * open + _MainLightColor.rgb * sunny) + _MainLightColor.rgb * gloss;
                half3 glow = 0.0h;
                UNITY_BRANCH if (i.lit.z > 0.0h)
                {
                    // Glass mirrors the sky; in the evening some windows and every lamp light up.
                    half still = i.lit.z > 0.1h ? 1.0h : 0.0h;
                    half m = 1.0h - saturate(eye.x);
                    half fres = (0.06h + 0.60h * m * m * m * m) * still;
                    half down = i.lies.x * near, up = (0.25h - down) * rsqrt(1.0625h - 0.5h * down);     // which way a pane sends the look on, a little upwards
                    c = lerp(c, FvAmbient(half3(0, up, 0)) * i.lit.z, fres);
                    glow = i.lit.x * (half3(1.0h, 0.56h, 0.20h) * (0.30h + albedo * 1.5h)) + i.lit.y * half3(1.0h, 0.80h, 0.50h);
                }
                // The light of a window is added after the grading, or the blue of the night would wash the warmth out.
                return half4(lerp(FvTone(c) + glow, _FvFogColor.rgb, i.view.w), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "FriendvaleShadow.hlsl"
            float4 vert(Attributes v) : SV_POSITION
            {
                return FvShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
