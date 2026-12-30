// The insides of garage, car wash and shop, and the machines in them. Same sheet of surfaces as the town's houses. Every corner already knows how much
// lamplight and how much daylight reaches it (tools/art/places.py), so a lit room costs no light at all. _SUN: pieces that stand outside get
// the sun and its shadows as well.
Shader "Friendvale/Room"
{
    Properties
    {
        [NoScaleOffset] _Albedo ("Surfaces: colour", 2DArray) = "" {}
        [NoScaleOffset] _Surface ("Surfaces: bump (rg), shine (b)", 2DArray) = "" {}
        _Lamp ("Lamplight", Color) = (1.24, 1.16, 1.02, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Assets/_Friendvale/Art/Shaders/FriendvaleLook.hlsl"
        TEXTURE2D_ARRAY(_Albedo); SAMPLER(sampler_Albedo);
        TEXTURE2D_ARRAY(_Surface); SAMPLER(sampler_fv_linear_repeat);
        CBUFFER_START(UnityPerMaterial)
            half4 _Lamp;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;       // colour as seen, lamplight
            float2 uv : TEXCOORD0;
            half4 kind : TEXCOORD1;    // surface / 255, daylight
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _SUN
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
                float4 worldFog : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 paint : TEXCOORD3;
                half2 light : TEXCOORD4;       // lamps, daylight
            #if defined(_SUN)
                float4 shadow : TEXCOORD5;
            #endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = float3(v.uv, round(v.kind.x * 255.0));
                o.worldFog = float4(w, FvFogAmount(w));
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.paint = v.color.rgb * v.color.rgb;
                o.light = half2(v.color.a, v.kind.y);
            #if defined(_SUN)
                o.shadow = FvShadowCoord(w);
            #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float layer = floor(i.uv.z + 0.5);
                half3 albedo = SAMPLE_TEXTURE2D_ARRAY(_Albedo, sampler_Albedo, i.uv.xy, layer).rgb * i.paint;
                half3 surf = SAMPLE_TEXTURE2D_ARRAY(_Surface, sampler_fv_linear_repeat, i.uv.xy, layer).rgb;
                half3 n = normalize(i.normal), v = normalize(_WorldSpaceCameraPos - i.worldFog.xyz);
                half nv = saturate(dot(n, v)), relief = 1.0h + (surf.r + surf.g - 1.0h) * 0.55h;
                half3 day = FvAmbient(n) * i.light.y;
            #if defined(_SUN)
                Light sun = GetMainLight();
                half lit = saturate(dot(n, sun.direction));
                UNITY_BRANCH if (lit > 0.0h) lit *= FvShadow(i.shadow, i.worldFog.xyz);
                day += sun.color * lit;
                half3 lamps = _Lamp.rgb * saturate(i.light.x * 4.0h - 3.0h);        // outside only what shines by itself
            #else
                half3 lamps = _Lamp.rgb * i.light.x;
            #endif
                half3 light = (day + lamps) * relief;
                // A soft gleam where one looks along paint, metal and tiles.
                half gleam = surf.b * pow(1.0h - nv, 4.0h) * 0.7h;
                half3 c = albedo * light + light * gleam;
                return half4(FvFinish(c, i.worldFog.w), 1.0h);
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
            #include "Assets/_Friendvale/Art/Shaders/FriendvaleShadow.hlsl"
            float4 vert(Attributes v) : SV_POSITION { return FvShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
