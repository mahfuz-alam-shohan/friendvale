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
            half4 color : COLOR;       // shade, kind (0 wood, 0.5 tuft pointing outward, 1 upright tuft), corner of the tuft or tint of the wood (2)
            float2 uv : TEXCOORD0;
            half4 kind : TEXCOORD1;    // how much the wind moves it, its own rhythm
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        float3 Sway(float3 w, half amount, half phase)
        {
            float t = FvWindTime(), p = phase * 6.28 + w.x * 0.13 + w.z * 0.11;
            float a = sin(t * 0.9 + p) + 0.5 * sin(t * 2.3 + p * 2.1), b = sin(t * 3.7 + p * 5.0);
            return w + float3(a, b * 0.35, a * 0.6 + b * 0.3) * (amount * _Wind);
        }
        // Light and full models swap over a few metres: leaves of one grow while those of the other shrink away, and the
        // wood changes at once while leaves hide it. x, y: where this model starts to grow and how fast; z, w: to shrink.
        float4 _FvSwap;
        float3 Swap(float3 w, bool leaf, inout float size)
        {
            float3 foot = TransformObjectToWorld(float3(0, 0, 0));
            float d = distance(foot.xz, _WorldSpaceCameraPos.xz);
            float grow = _FvSwap.y > 0 ? saturate((d - _FvSwap.x) * _FvSwap.y) : 1, shrink = _FvSwap.w != 0 ? saturate((d - _FvSwap.z) * abs(_FvSwap.w)) : 0;
            if (_FvSwap.w < 0) return lerp(w, foot, shrink);        // bushes: nothing takes over, they sink away whole
            size *= min(grow, 1 - shrink);
            return leaf || (grow > 0.99 && shrink < 0.5) ? w : foot;
        }
        // What stands between the view and the player thins out as it comes near that line, and fills in again as it goes: 1 whole, 0 gone.
        // A tuft goes by its middle and how far it reaches, all of it alike; a trunk by its distance over the ground, so that all of its height does the same.
        // xyz: the player, w: 1 while somebody walks.
        float4 _FvWatch;
        half Thin(float4 tuft, bool leaf)
        {
            float3 q = tuft.xyz - _WorldSpaceCameraPos, to = _FvWatch.xyz - _WorldSpaceCameraPos;
            if (!leaf) q.y = to.y = 0;
            float reach = max(length(to), 0.1), along = dot(q, to) / reach;
            float off = length(q - to * (along / reach));
            float over = _FvWatch.w * saturate((1.3 + tuft.w - off) * 1.25) * saturate((reach - along - 0.4) * 2.0) * saturate(along + 1.0);
            return 1.0 - over * lerp(1.0, 0.72, saturate(along - 0.6));
        }
        // Puts a corner in its place, facing `way` (0: the viewer); `n` bends outward from the tuft's middle so light rolls over it.
        float3 Spread(Attributes v, float3 way, out half3 n, out float4 tuft)
        {
            float3 w = TransformObjectToWorld(v.positionOS.xyz);
            n = TransformObjectToWorldNormal(v.normalOS);
            bool leaf = v.color.g > 0.25h;
            float size = length(TransformObjectToWorldDir(float3(0, 1, 0), false)), full = size;
            w = Swap(w, leaf, size);
            tuft = float4(w, 0);
            if (leaf)
            {
                // Leaves close to the camera would cover the picture, large and blurry: they close up within two metres. Counted straight ahead, not
                // as the distance: a tuft stands square to the view, so one beside the camera is as large in the picture as one right before it. Not for the shadow (way).
                if (dot(way, way) < 0.5) size *= saturate((dot(_WorldSpaceCameraPos - w, UNITY_MATRIX_V[2].xyz) - 0.8) * 0.8);
                float2 o = (float2(v.color.ba) - 0.502) * (3.2 * size);
                float3 f = dot(way, way) > 0.5 ? way : UNITY_MATRIX_V[2].xyz;   // as the view is turned, not to the camera's place: leaves keep still when one walks past
                float3 up = v.color.g > 0.75h ? float3(0, 1, 0) : float3(n.x, n.y * 0.3 - 0.25, n.z);
                float3 right = normalize(cross(up, f) + float3(1e-5, 0, 0));
                float3 off = right * o.x + cross(f, right) * o.y;
                w += off;
                tuft.w = length(off) * 0.6;
                n = normalize(n + half3(off * (0.75 / full)));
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
                half4 sunlight : TEXCOORD2;    // the sun's part, how much is left where it hides the player
                float4 shadow : TEXCOORD3;     // place in the shadow map; past the shadows' reach (1)
            };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                half3 n;
                float4 tuft;
                float3 w = Spread(v, 0, n, tuft);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                Light sun = GetMainLight();
                half shade = v.color.r, leaf = v.color.g > 0.25h ? 1.0h : 0.0h;
                // Its own green for the tree, and a little of its own for every tuft.
                half3 own = FvOwnGreen(TransformObjectToWorld(float3(0, 0, 0)).xz) * half3(0.90h + 0.20h * v.kind.y, 0.96h + 0.08h * v.kind.y, 0.94h + 0.06h * v.kind.y);
                // Wood has no corners to spread, so its two numbers tint it instead: earth and moss at a trunk's foot.
                own = lerp(half3(v.color.b, 0.502h, v.color.a) * 1.992h, own * _FvGreen.rgb, leaf);
                // Roses and lavender (third row of the leaf sheet, its first two): pale blossoms would glow in the moonlight.
                if (leaf > 0.5h && v.uv.x < 0.5 && v.uv.y < 0.5) own *= 1.0h - _FvNight.x * half3(0.34h, 0.24h, 0.46h);
                half3 view = normalize(_WorldSpaceCameraPos - w);
                half wrap = lerp(saturate(dot(n, sun.direction)), saturate(dot(n, sun.direction) * 0.80h + 0.20h), leaf);
                half through = leaf * pow(saturate(dot(-sun.direction, view)), 3.0h) * 0.55h;   // sun shining through the leaves
                o.sunlight = half4(sun.color * own * ((wrap + through) * saturate(shade * 1.25h)), Thin(tuft, leaf > 0.5h));
                o.light = half4(FvAmbient(n) * own * (0.36h + 0.74h * shade), FvFogAmount(w));
                // Leaves are small: how far the shadows still reach is the same all over one.
                o.shadow = float4(FvShadowCoord(w + sun.direction * (0.05h + 0.5h * leaf)).xyz, FvShadowFade(w));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half a = saturate((t.a - _Cutoff) / max(fwidth(t.a), 0.0001h) + 0.5h);
                a *= i.sunlight.a;
                clip(a - 0.15h);
                half shadow = FvShadowFaded(i.shadow.xyz, i.shadow.w);
                half3 c = t.rgb * (i.light.rgb + i.sunlight.rgb * (0.25h + 0.75h * shadow));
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
                float4 tuft;
                float3 w = Spread(v, _LightDirection, n, tuft);
                o.positionCS = FvShadowClip(w, n);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
