// For the speed test only: the town as app 0.1.100 drew it, so that one test shows what the change is worth. Goes when that is known.
// 20 surfaces live in one texture array; the vertex says which one, its paint colour and its baked shade.
Shader "Hidden/Friendvale/TownOf0100"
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
        #include "../../../../Art/Shaders/FriendvaleLook.hlsl"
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;         // u, v, surface, spare
                float4 worldFog : TEXCOORD1;   // position, fog
                half3 normal : TEXCOORD2;
                half4 paint : TEXCOORD3;       // linear paint, shade
                float4 shadow : TEXCOORD4;
                float4 wear : TEXCOORD5;       // where on the wear sheet; height over the ground; fallen leaves (0..1)
                half4 what : TEXCOORD6;        // paved, painted line, wall, roof
                half3 more : TEXCOORD7;        // smooth wall, lawn, paving stones
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = float4(v.uv, round(v.kind.x * 255.0), v.kind.y * 4.0);
                o.worldFog = float4(w, FvFogAmount(w));
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.paint = half4(v.color.rgb * v.color.rgb, v.color.a);
                o.shadow = FvShadowCoord(w);

                // Wear is laid over the world, not over the model, so no two houses carry the same marks.
                half s = o.uv.z;
                #define IS(k) (abs(s - k) < 0.5h)
                bool level = o.normal.y > 0.6h, stones = IS(10.0h), road = IS(11.0h), even = IS(0.0h) || IS(2.0h) || IS(7.0h) || IS(8.0h) || IS(17.0h);
                float3 along = normalize(cross(o.normal, float3(0, 1, 0)) + float3(1e-5, 0, 0));
                o.wear.xy = (abs(o.normal.y) > 0.6 ? w.xz : float2(dot(w, along), w.y)) * 0.125;
                o.wear.z = v.kind.z * 8.0;
                o.what = half4(level && (stones || road || IS(12.0h)), level && IS(8.0h), abs(o.normal.y) < 0.6h && (even || IS(1.0h) || IS(6.0h) || IS(14.0h)), IS(3.0h) || IS(4.0h) || IS(5.0h));
                o.more = half3(even, level && IS(16.0h), level && stones);
                // Leaves gather along the kerb, where the road is shaded a little; wheels keep its middle clear.
                o.wear.w = road ? saturate((1.0h - v.color.a) * 3.4h) : (o.more.y * 0.8h + o.more.z) * level;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float layer = floor(i.uv.z + 0.5);
                half3 albedo = SAMPLE_TEXTURE2D_ARRAY(_Albedo, sampler_Albedo, i.uv.xy, layer).rgb * i.paint.rgb;
                half3 surf = SAMPLE_TEXTURE2D_ARRAY(_Surface, sampler_fv_linear_repeat, i.uv.xy, layer).rgb;
                half3 g = normalize(i.normal);

                // Years of rain, sun and feet. One read of one small sheet, the same up close and far away.
                half4 w = SAMPLE_TEXTURE2D(_Wear, sampler_Wear, i.wear.xy);
                half3 worn = 1.0h + (w.r - 0.49h) * (0.20h + 0.22h * i.what.x + 0.30h * i.what.w);
                half foot = saturate(exp2(-3.8h * i.wear.z) * (0.35h + 0.9h * w.r)) * i.what.z;                       // damp, dusty wall feet
                half rain = w.g * i.what.z * (0.15h + 0.13h * i.more.x) * saturate(1.35h - 0.55h * i.paint.a);       // marks under eaves and sills
                worn *= (1.0h - foot * half3(0.34h, 0.40h, 0.52h)) * (1.0h - rain * half3(0.80h, 0.92h, 1.05h));
                half moss = saturate(w.r * 4.0h - 2.48h) * 0.45h * i.what.w;
                worn = lerp(worn, half3(0.62h, 0.72h, 0.36h), moss);
                worn *= 1.0h - w.b * 0.42h * i.what.x;                                                               // thin cracks
                worn *= 1.0h - saturate(w.r * 3.2h - 1.92h) * 0.38h * i.more.z * half3(0.75h, 0.45h, 1.15h);         // green between the stones
                worn *= 1.0h - saturate(w.r * 2.6h - 1.35h) * i.more.y * half3(-0.04h, 0.08h, 0.12h);                // lawn a little dry here and there
                albedo *= worn;
                // Where hardly any light reaches a verge, round a trunk or a lamp, the grass gives way to bare earth, blade by blade.
                half bare = saturate((0.80h - i.paint.a) * 3.4h + 0.4h - albedo.g * 4.0h) * i.more.y;
                albedo = lerp(albedo, half3(0.105h, 0.080h, 0.036h) * (0.6h + albedo.g * 4.0h), bare);
                albedo = lerp(albedo, half3(0.072h, 0.073h, 0.077h), saturate(w.r * 4.5h - 1.98h + w.b) * 0.62h * i.what.y);   // road paint worn through
                half leaf = saturate((w.a + i.wear.w - 1.0h) * 3.0h) * step(0.01h, i.wear.w) * (1.0h - 0.42h * i.more.z);      // on pale stones they stay soft, or each one flashes as you walk
                albedo = lerp(albedo, half3(0.30h + 0.02h * w.a, 0.17h + 0.12h * w.a, 0.05h + 0.02h * w.a) * (0.45h + 0.65h * w.a + 0.35h * i.more.z), leaf);
                // The bump's directions follow from the face alone, the same way the builder lays its texture.
                half3 t = abs(g.y) > 0.99h ? half3(1, 0, 0) : normalize(cross(g, half3(0, 1, 0)));
                half3 b = abs(g.y) > 0.99h ? half3(0, 0, 1) : cross(t, g);
                half2 k = (surf.rg * 2.0h - 1.0h) * _Bump;
                half3 n = normalize(g + t * k.x + b * k.y);

                Light sun = GetMainLight();
                half shadow = FvShadow(i.shadow, i.worldFog.xyz);
                half3 v = normalize(_WorldSpaceCameraPos - i.worldFog.xyz);
                half shade = i.paint.a;
                half direct = saturate(dot(n, sun.direction)) * shadow * saturate(shade * 1.6h);
                half3 light = sun.color * direct + FvAmbient(n) * shade;
                half3 c = albedo * light;

                // A soft gleam on tiles, paint and wet-looking stone; glass mirrors the sky.
                half3 h = normalize(sun.direction + v);
                half shine = surf.b;
                half power = exp2(3.0h + shine * 6.0h);
                c += sun.color * (pow(saturate(dot(n, h)), power) * shine * 0.45h * direct);
                half glass = layer == 9.0 ? 1.0h : 0.0h;
                UNITY_BRANCH if (glass > 0.5h)
                {
                    half fres = 0.06h + 0.60h * pow(1.0h - saturate(dot(g, v)), 4.0h);
                    half3 r = reflect(-v, g);
                    c = lerp(c, FvAmbient(normalize(r + half3(0, 0.25h, 0))) * (0.55h + 0.45h * shade), fres);
                }

                // Evening: some windows and every lamp light up.
                half on = step(0.26h, frac(i.uv.w * 7.31h)) * glass;
                half lamp = step(1.5h, i.uv.w);
                // Added after the grading, or the blue of the night would wash the warmth out.
                half3 glow = _FvNight.x * (on * half3(1.0h, 0.56h, 0.20h) * (0.30h + albedo * 1.5h) + lamp * half3(1.0h, 0.80h, 0.50h));
                return half4(lerp(FvTone(c) + glow, _FvFogColor.rgb, i.worldFog.w), 1);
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
            #include "../../../../Art/Shaders/FriendvaleShadow.hlsl"
            float4 vert(Attributes v) : SV_POSITION
            {
                return FvShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
