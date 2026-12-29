// Trees and bushes. A crown is made of leaf tufts: four corners in one spot, spread out here so that the tuft faces
// the viewer (or the sun, for its shadow). So no tuft is ever seen from its edge, and two triangles read as a twig
// full of leaves. Edges are smoothed through MSAA, the wind moves the tufts.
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
            half4 color : COLOR;       // shade, kind (0 wood, 0.5 tuft pointing outward, 1 upright tuft), corner of the tuft (2)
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
        // Puts a corner in its place, facing `way` (0: the viewer); `n` bends outward from the tuft's middle so light rolls over it.
        float3 Spread(Attributes v, float3 way, out half3 n)
        {
            float3 w = TransformObjectToWorld(v.positionOS.xyz);
            n = TransformObjectToWorldNormal(v.normalOS);
            if (v.color.g > 0.25h)
            {
                float size = length(TransformObjectToWorldDir(float3(0, 1, 0), false));
                float2 o = (float2(v.color.ba) - 0.502) * (3.2 * size);
                float3 f = dot(way, way) > 0.5 ? way : normalize(_WorldSpaceCameraPos - w);
                float3 up = v.color.g > 0.75h ? float3(0, 1, 0) : float3(n.x, n.y * 0.3 - 0.25, n.z);
                float3 right = normalize(cross(up, f) + float3(1e-5, 0, 0));
                float3 off = right * o.x + cross(f, right) * o.y;
                w += off;
                n = normalize(n + half3(off * (0.75 / size)));
            }
            return Sway(w, v.kind.x, v.kind.y);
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
                half3 sunlight : TEXCOORD2;    // the sun's part
                float3 positionWS : TEXCOORD3;
                float4 shadow : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                half3 n;
                float3 w = Spread(v, 0, n);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                o.positionWS = w;
                Light sun = GetMainLight();
                half shade = v.color.r, leaf = v.color.g > 0.25h ? 1.0h : 0.0h;
                half3 view = normalize(_WorldSpaceCameraPos - w);
                half wrap = lerp(saturate(dot(n, sun.direction)), saturate(dot(n, sun.direction) * 0.72h + 0.28h), leaf);
                half through = leaf * pow(saturate(dot(-sun.direction, view)), 3.0h) * 0.55h;   // sun shining through the leaves
                o.sunlight = sun.color * ((wrap + through) * saturate(shade * 1.25h));
                o.light = half4(FvAmbient(n) * (0.25h + 0.75h * shade), FvFogAmount(w));
                o.shadow = FvShadowCoord(w + sun.direction * (0.05h + 0.5h * leaf));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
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
                half3 n;
                float3 w = Spread(v, _LightDirection, n);
                o.positionCS = FvShadowClip(w, n);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
