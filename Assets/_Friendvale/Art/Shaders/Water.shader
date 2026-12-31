// A fountain's water (Code/Editor/Town/Fountains.cs): thin sheets that fall from bowl to bowl, and the rippled water in the bowls. One mesh, one draw.
// One picture read twice. A drop's way down is worked out in the mesh: the picture's height is the time of the fall, so it speeds up as water does.
Shader "Friendvale/Water"
{
    Properties { [NoScaleOffset] _Water ("Lean (rg), thin threads (b), broad ones (a)", 2D) = "grey" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "FriendvaleLook.hlsl"
            TEXTURE2D(_Water); SAMPLER(sampler_Water);

            // uv: round it, and seconds of falling (still water: metres from the middle). kind.x: 1 still water, 0 falling. kind.y: how much of it is there; still: foam.
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 kind : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                half4 body : TEXCOORD1;      // the water's own colour, a: how much there is
                half4 shine : TEXCOORD2;     // what it mirrors, a: 1 still
                half4 haze : TEXCOORD3;
                half near : TEXCOORD4;       // gone at 150 m, where it stops being drawn (Fountains.cs)
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                float t = FvWindTime();
                half still = (half)v.kind.x;
                // Falling: both reads go down with the drops, one a little slower. Still: rings run outwards, crossed by a slow drift.
                float4 fall = float4(v.uv.x * 4.0, v.uv.y * 0.75 - frac(t * 0.75), v.uv.x * 5.0 + 0.37, v.uv.y * 0.55 - frac(t * 0.55));
                float4 lies = float4(v.uv.x * 3.0, v.uv.y * 0.9 - frac(t * 0.45), v.positionOS.xz * 0.55 + frac(t * float2(0.031, 0.043)));
                o.uv = v.kind.x > 0.5 ? lies : fall;
                Light sun = GetMainLight();
                half3 day = sun.color * 0.36h + FvAmbient(half3(0, 1, 0)) * 0.75h;
                float3 to = _WorldSpaceCameraPos - w;
                half3 look = normalize(to);
                o.near = saturate((150.0 - length(to)) / 40.0);
                half flat1 = 1.0h - saturate(look.y);
                half mirror = 0.10h + 0.75h * flat1 * flat1 * flat1;
                o.body = half4(day * lerp(half3(0.80h, 0.90h, 0.94h), half3(0.045h, 0.115h, 0.125h) * (1.0h - mirror), still), (half)v.kind.y);
                // The sun glints where a ripple leans half way between it and the eye.
                o.shine = half4(lerp(_FvSky.rgb, _FvHorizon.rgb, flat1) * mirror + sun.color * 0.02h, still);
                o.haze = half4(_FvFogColor.rgb, FvFogAmount(w));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 a = SAMPLE_TEXTURE2D(_Water, sampler_Water, i.uv.xy), b = SAMPLE_TEXTURE2D(_Water, sampler_Water, i.uv.zw);
                half still = i.shine.a;
                // Falling: threads where both reads have some; it is never quite open nor quite closed.
                half falls = saturate((a.b + b.a) * 1.35h - 1.45h + i.body.a) * i.body.a;
                // Still: the lean of the ripples shifts what is mirrored; foam where the falling water lands.
                half lean = (a.r + b.g - 1.0h) * 0.95h + 1.0h;
                half foam = saturate((a.b + b.a) * 0.7h - 1.0h + i.body.a * 0.95h) * i.body.a;
                half cover = lerp(falls * 0.72h, 0.93h, still) * i.near;
                half3 c = i.body.rgb * (1.0h + still * foam * half3(15.0h, 6.5h, 6.2h)) + i.shine.rgb * max(lean, 0.0h) * still;
                return half4(lerp(FvTone(c), i.haze.rgb, i.haze.a) * cover, cover);
            }
            ENDHLSL
        }
    }
}
