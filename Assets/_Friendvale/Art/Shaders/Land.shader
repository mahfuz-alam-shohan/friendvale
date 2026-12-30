// The ground of one 128 m cell. Four grounds (lawn, meadow, forest floor, stony) in one texture array; the
// cell's own small map says how much of each. Only the two strongest are read at any spot, and a second,
// larger pattern breaks up the repeats.
Shader "Friendvale/Land"
{
    Properties
    {
        [NoScaleOffset] _Grounds ("Grounds", 2DArray) = "" {}
        [NoScaleOffset] _Map ("What grows where: lawn, forest, stone, dry (over half) or shaded by trees (under half)", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+20" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "FriendvaleLook.hlsl"
            TEXTURE2D_ARRAY(_Grounds); SAMPLER(sampler_Grounds);
            TEXTURE2D(_Map); SAMPLER(sampler_Map); SAMPLER(sampler_fv_linear_repeat);
            CBUFFER_START(UnityPerMaterial)
                float4 _Map_TexelSize;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 worldFog : TEXCOORD1; half4 normalWide : TEXCOORD2; float4 shadow : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                o.worldFog = float4(w, FvFogAmount(w));
                // The widest pattern, seventy metres and more, changes so slowly that the corners of the mesh are enough.
                half wider = SAMPLE_TEXTURE2D_ARRAY_LOD(_Grounds, sampler_fv_linear_repeat, w.xz * 0.003425, 1, 4).g;
                o.normalWide = half4(TransformObjectToWorldNormal(v.normalOS), wider);
                o.shadow = FvShadowCoord(w);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv);
                half4 w = half4(m.r, saturate(1.0h - m.r - m.g - m.b), m.g, m.b);   // lawn, meadow, forest, stone
                float2 p = i.worldFog.xz * 0.25;
                // The two strongest grounds.
                half first = 0, second = 1, a = w.x, b = w.y;
                if (b > a) { first = 1; second = 0; a = w.y; b = w.x; }
                if (w.z > a) { second = first; b = a; first = 2; a = w.z; } else if (w.z > b) { second = 2; b = w.z; }
                if (w.w > a) { second = first; b = a; first = 3; a = w.w; } else if (w.w > b) { second = 3; b = w.w; }
                float2 dx = ddx(p), dy = ddy(p);
                half3 c = SAMPLE_TEXTURE2D_ARRAY(_Grounds, sampler_Grounds, p, first).rgb;
                // The second ground is read only where two really meet. Blend by brightness too, so blades and
                // leaves poke through instead of melting together. The steeper the lead grows, the narrower the strip with two reads.
                half lead = (a - b) * 2.2h + 0.5h;
                UNITY_BRANCH if (lead < 1.25h)
                {
                    half3 cb = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Grounds, sampler_Grounds, p, second, dx, dy).rgb;
                    c = lerp(cb, c, saturate(lead + (c.g - cb.g) * 0.8h));
                }
                half wide = SAMPLE_TEXTURE2D_ARRAY(_Grounds, sampler_fv_linear_repeat, p * 0.071 + 0.37, 1).g;
                half vary = (wide + i.normalWide.w) * 3.3h;      // about 1 on average
                half wild = 1.0h - m.r * 0.55h;      // lawns are kept, but never one even green
                c *= lerp(1.0h, 0.45h + 0.55h * vary, wild);
                // Past the grass the ground itself keeps the light and dark of tufts, or it would lie there like a carpet.
                half far = saturate(distance(i.worldFog.xyz, _WorldSpaceCameraPos) * 0.04 - 0.3);
                c *= lerp(1.0h, 0.40h + 4.0h * wide, wild * far * 0.8h);
                c *= lerp(half3(1, 1, 1), half3(1.17h, 1.09h, 0.90h), saturate(saturate(m.a * 2.0h - 1.0h) * (0.4h + 0.6h * vary)));
                // Yellower and browner here, deeper green there, in patches of ten to seventy metres.
                c *= lerp(half3(1.0h, 1.0h, 1.0h), lerp(half3(1.09h, 1.03h, 0.90h), half3(0.84h, 0.95h, 0.90h), saturate(vary * 1.6h - 1.1h)), wild);
                half3 n = normalize(i.normalWide.xyz);
                Light sun = GetMainLight();
                half shadow = FvShadow(i.shadow, i.worldFog.xyz);
                half dim = saturate(1.0h - m.a * 2.0h);         // crowns above take sky and sun away, also past the real shadows
                half3 light = sun.color * (saturate(dot(n, sun.direction)) * min(shadow, 1.0h - dim * 0.8h)) + FvAmbient(n) * (1.0h - dim * 0.7h);
                return half4(FvFinish(c * light, i.worldFog.w), 1);
            }
            ENDHLSL
        }
    }
}
