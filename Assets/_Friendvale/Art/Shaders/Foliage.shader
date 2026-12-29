// Trees and bushes: leaf cards cut out by the sheet's alpha, smooth-edged through MSAA, moved by the wind.
Shader "Friendvale/Foliage"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Leaf sheet", 2D) = "white" {}
        _Cutoff ("Cut-out", Range(0, 1)) = 0.4
        _Wind ("Wind", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_instancing
        #include "FriendvaleLook.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half _Cutoff;
            half _Wind;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;       // shade, leaf (1) or wood (0), which way the leaf card faces (2)
            float2 uv : TEXCOORD0;
            half4 kind : TEXCOORD1;    // how much the wind moves it, its own rhythm
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        float3 Sway(float3 w, half amount, half phase)
        {
            float t = _Time.y, p = phase * 6.28 + w.x * 0.13 + w.z * 0.11;
            float a = sin(t * 0.9 + p) + 0.5 * sin(t * 2.3 + p * 2.1), b = sin(t * 3.7 + p * 5.0);
            return w + float3(a, b * 0.35, a * 0.6 + b * 0.3) * (amount * _Wind);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 light : TEXCOORD1;       // everything but the sun, fog
                half4 sunlight : TEXCOORD2;    // the sun's part, 0 where a leaf card is seen edge-on
                float3 positionWS : TEXCOORD3;
                float4 shadow : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 w = Sway(TransformObjectToWorld(v.positionOS.xyz), v.kind.x, v.kind.y);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                o.positionWS = w;
                half3 n = TransformObjectToWorldNormal(v.normalOS);
                Light sun = GetMainLight();
                half shade = v.color.r, leaf = v.color.g;
                half3 view = normalize(_WorldSpaceCameraPos - w);
                half wrap = lerp(saturate(dot(n, sun.direction)), saturate(dot(n, sun.direction) * 0.66h + 0.34h), leaf);
                half through = leaf * pow(saturate(dot(-sun.direction, view)), 3.0h) * 0.55h;   // sun shining through the leaves
                // Leaf cards seen from their edge look like paper, so they thin out and the others fill in.
                half2 k = v.color.ba * 2.0h - 1.0h;
                half3 card = normalize(TransformObjectToWorldDir(half3(k.x, 1.0h - abs(k.x) - abs(k.y), k.y), false));
                half edge = lerp(1.0h, saturate((abs(dot(card, view)) - 0.06h) * 6.0h), leaf);
                o.sunlight = half4(sun.color * ((wrap + through) * saturate(shade * 1.25h)), edge);
                o.light = half4(FvAmbient(n) * (0.25h + 0.75h * shade), FvFogAmount(w));
                o.shadow = FvShadowCoord(w + sun.direction * 0.35h);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, -0.8);   // slanted cards would blur otherwise
                t.a *= i.sunlight.a;
                half a = saturate((t.a - _Cutoff) / max(fwidth(t.a), 0.0001h) + 0.5h);
                clip(a - 0.15h);
                half shadow = FvShadow(i.shadow, i.positionWS);
                half3 c = t.rgb * (i.light.rgb + i.sunlight.rgb * lerp(0.25h, 1.0h, shadow));
                return half4(FvFinish(c, i.light.a), a);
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionCS = FvShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
