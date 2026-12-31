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
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 worldFog : TEXCOORD1;
                float3 view : TEXCOORD2;       // to the viewer, not shortened
                half4 sky : TEXCOORD3;         // light of the sky; the sun against the ground
                float4 shadow : TEXCOORD4;     // place in the shadow map; the widest pattern
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                o.worldFog = float4(w, FvFogAmount(w));
                o.view = _WorldSpaceCameraPos - w;
                // The widest pattern, seventy metres and more, changes so slowly that the corners of the mesh are enough.
                half wider = SAMPLE_TEXTURE2D_ARRAY_LOD(_Grounds, sampler_fv_linear_repeat, w.xz * 0.003425, 1, 4).g;
                // The ground turns so gently from corner to corner that its light can be worked out there too.
                half3 n = TransformObjectToWorldNormal(v.normalOS);
                o.sky = half4(FvAmbient(n) * _FvGreen.rgb, dot(n, GetMainLight().direction));
                o.shadow = float4(FvShadowCoord(w).xyz, wider);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv);
                half4 w = half4(m.r, saturate(1.0h - m.r - m.g - m.b), m.g, m.b);   // lawn, meadow, forest, stone
                float2 p = i.worldFog.xz * 0.25;
                // The strongest ground, and how far it leads.
                half2 one = w.x >= w.y ? half2(w.x, 0.0h) : half2(w.y, 1.0h), two = w.z >= w.w ? half2(w.z, 2.0h) : half2(w.w, 3.0h);
                bool left = one.x >= two.x;
                half2 first = left ? one : two, other = left ? two : one;
                half beaten = left ? min(w.x, w.y) : min(w.z, w.w);
                float2 dx = ddx(p), dy = ddy(p);
                half3 c = SAMPLE_TEXTURE2D_ARRAY(_Grounds, sampler_Grounds, p, first.y).rgb;
                // The second ground is read only where two really meet. Blend by brightness too, so blades and
                // leaves poke through instead of melting together. The steeper the lead grows, the narrower the strip with two reads.
                half lead = (first.x - max(beaten, other.x)) * 2.2h + 0.5h;
                UNITY_BRANCH if (lead < 1.25h)
                {
                    half second = other.x >= beaten ? other.y : (left ? 1.0h : 5.0h) - first.y;
                    half3 cb = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Grounds, sampler_Grounds, p, second, dx, dy).rgb;
                    c = lerp(cb, c, saturate(lead + (c.g - cb.g) * 0.8h));
                }
                half wide = SAMPLE_TEXTURE2D_ARRAY(_Grounds, sampler_fv_linear_repeat, p * 0.071 + 0.37, 1).g;
                half vary = (wide + i.shadow.w) * 3.3h;      // about 1 on average
                half wild = 1.0h - m.r * 0.55h;      // lawns are kept, but never one even green
                float far2 = dot(i.view, i.view);
                // Past the grass the ground itself keeps the light and dark of tufts, or it would lie there like a carpet.
                half far = saturate(sqrt(far2) * 0.04 - 0.3);
                half tone = (1.0h + wild * (0.55h * vary - 0.55h)) * (1.0h + wild * far * (3.2h * wide - 0.48h));
                half dry = saturate(saturate(m.a * 2.0h - 1.0h) * (0.4h + 0.6h * vary));
                // Yellower and browner here, deeper green there, in patches of ten to seventy metres.
                half deep = saturate(vary * 1.6h - 1.1h);
                c *= (tone + (tone * dry) * half3(0.17h, 0.09h, -0.10h)) * (1.0h + wild * (half3(0.09h, 0.03h, -0.10h) - deep * half3(0.25h, 0.08h, 0.0h)));
                half shadow = FvShadowAt(i.shadow.xyz, far2);
                half dim = saturate(1.0h - m.a * 2.0h);         // crowns above take sky and sun away, also past the real shadows
                half3 light = (_MainLightColor.rgb * _FvGreen.rgb) * (saturate(i.sky.w) * min(shadow, 1.0h - dim * 0.8h)) + i.sky.rgb * (1.0h - dim * 0.7h);
                return half4(FvFinish(c * light, i.worldFog.w), 1);
            }
            ENDHLSL
        }
    }
}
