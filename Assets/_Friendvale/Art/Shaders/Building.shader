// Houses, shops, streets, fences and street pieces: one material for the whole town.
// 20 surfaces live in one texture array; the vertex says which one, its paint colour and its baked shade.
Shader "Friendvale/Building"
{
    Properties
    {
        [NoScaleOffset] _Albedo ("Surfaces: colour", 2DArray) = "" {}
        [NoScaleOffset] _Surface ("Surfaces: bump (rg), shine (b)", 2DArray) = "" {}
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
        CBUFFER_START(UnityPerMaterial)
            half _Bump;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;       // paint (rgb, as seen), baked shade (a)
            float2 uv : TEXCOORD0;
            half4 kind : TEXCOORD1;    // surface / 255, spare / 4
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
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float layer = floor(i.uv.z + 0.5);
                half3 albedo = SAMPLE_TEXTURE2D_ARRAY(_Albedo, sampler_Albedo, i.uv.xy, layer).rgb * i.paint.rgb;
                half3 surf = SAMPLE_TEXTURE2D_ARRAY(_Surface, sampler_fv_linear_repeat, i.uv.xy, layer).rgb;
                half3 g = normalize(i.normal);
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
