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
                float4 view : TEXCOORD1;       // to the viewer, not shortened; fog
                half3 normal : TEXCOORD2;
                half3 paint : TEXCOORD3;
                half2 light : TEXCOORD4;       // lamps, daylight
            #if defined(_SUN)
                float4 shadow : TEXCOORD5;     // place in the shadow map; how far the sun's shadows have faded
            #endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = float3(v.uv, round(v.kind.x * 255.0));
                o.view = float4(_WorldSpaceCameraPos - w, FvFogAmount(w));
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.paint = v.color.rgb * v.color.rgb;
                o.light = half2(v.color.a, v.kind.y);
            #if defined(_SUN)
                // By day only what shines by itself; at night these machines stand under the lamps of their yard.
                o.light.x = saturate(v.color.a * 4.0h - 3.0h) + _FvNight.x * 0.55h * v.color.a * (0.75h + 0.25h * o.normal.y);
                o.shadow = float4(FvShadowCoord(w).xyz, FvShadowFade(w));
            #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
            #if defined(_SUN)
                half shadow = FvShadowFaded(i.shadow.xyz, i.shadow.w);      // first, while nothing else has to be kept in mind
            #endif
                half3 n = i.normal * rsqrt(dot(i.normal, i.normal)), v = i.view.xyz * rsqrt(dot(i.view.xyz, i.view.xyz));
                half edge = 1.0h - saturate(dot(n, v));
                edge *= edge; edge *= edge;
                half3 light = FvAmbientUp(n.y) * i.light.y + _Lamp.rgb * i.light.x;
            #if defined(_SUN)
                light += _MainLightColor.rgb * (saturate(dot(n, (half3)_MainLightPosition.xyz)) * shadow);
            #endif
                float layer = floor(i.uv.z + 0.5);
                half3 surf = SAMPLE_TEXTURE2D_ARRAY(_Surface, sampler_fv_linear_repeat, i.uv.xy, layer).rgb;
                light *= 0.45h + (surf.r + surf.g) * 0.55h;
                // A soft gleam where one looks along paint, metal and tiles.
                half3 c = light * (SAMPLE_TEXTURE2D_ARRAY(_Albedo, sampler_Albedo, i.uv.xy, layer).rgb * i.paint + surf.b * edge * 0.7h);
                return half4(FvFinish(c, i.view.w), 1.0h);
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
