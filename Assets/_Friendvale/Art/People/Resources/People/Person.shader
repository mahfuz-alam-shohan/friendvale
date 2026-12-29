// A whole person in one draw: head, top, bottom and hair are layers of one texture array, the corner says which.
// The body is bent here, in the vertex stage, from 33 bone matrices (Person.cs sets them), so nothing is uploaded per frame but those.
// Light, haze and grading are the world's own (Art/Shaders/FriendvaleLook.hlsl). tools/people/stage.py draws with the same sums.
Shader "Friendvale/Person"
{
    Properties
    {
        [NoScaleOffset] _Sheets ("Colour: head, top, bottom, hair", 2DArray) = "" {}
        [NoScaleOffset] _Surfaces ("Bump (rg), shine (b): head, top, bottom", 2DArray) = "" {}
        _Detail ("Bumps and shine (0 for people far away)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Assets/_Friendvale/Art/Shaders/FriendvaleLook.hlsl"
        TEXTURE2D_ARRAY(_Sheets); SAMPLER(sampler_Sheets);
        TEXTURE2D_ARRAY(_Surfaces); SAMPLER(sampler_Surfaces);
        // Outside the material block on purpose: set anew every frame, and lists in that block are not safe on every phone.
        float4 _Bones[99];
        CBUFFER_START(UnityPerMaterial)
            half _Detail;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            half4 tint : TEXCOORD1;
            half4 kind : TEXCOORD2;      // layer / 3, skin, shade
            float4 weights : TEXCOORD3;
            float4 bones : TEXCOORD4;    // number / 255
        };

        // The three rows of this corner's matrix.
        void Bend(float4 weights, float4 bones, out float4 x, out float4 y, out float4 z)
        {
            int4 b = int4(bones * 255.0 + 0.5) * 3;
            x = _Bones[b.x] * weights.x + _Bones[b.y] * weights.y + _Bones[b.z] * weights.z + _Bones[b.w] * weights.w;
            y = _Bones[b.x + 1] * weights.x + _Bones[b.y + 1] * weights.y + _Bones[b.z + 1] * weights.z + _Bones[b.w + 1] * weights.w;
            z = _Bones[b.x + 2] * weights.x + _Bones[b.y + 2] * weights.y + _Bones[b.z + 2] * weights.z + _Bones[b.w + 2] * weights.w;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off            // hair cards and open jackets are seen from both sides
            AlphaToMask On      // soft hair edges from MSAA, no sorting and no shimmer
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;         // u, v, layer, skin
                float4 worldFog : TEXCOORD1;   // position, fog
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half4 paint : TEXCOORD4;       // tint, shade
                float4 shadow : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 x, y, z;
                Bend(v.weights, v.bones, x, y, z);
                float4 p = float4(v.positionOS.xyz, 1.0);
                float3 w = TransformObjectToWorld(float3(dot(x, p), dot(y, p), dot(z, p)));
                o.positionCS = TransformWorldToHClip(w);
                o.uv = float4(v.uv, round(v.kind.x * 3.0), v.kind.y);
                o.worldFog = float4(w, FvFogAmount(w));
                o.normal = TransformObjectToWorldNormal(float3(dot(x.xyz, v.normalOS), dot(y.xyz, v.normalOS), dot(z.xyz, v.normalOS)));
                o.tangent = half4(TransformObjectToWorldDir(float3(dot(x.xyz, v.tangentOS.xyz), dot(y.xyz, v.tangentOS.xyz), dot(z.xyz, v.tangentOS.xyz))), v.tangentOS.w);
                o.paint = half4(v.tint.rgb * 2.5h, v.kind.z);
                o.shadow = FvShadowCoord(w + (float3)o.normal * 0.01);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float layer = floor(i.uv.z + 0.5);
                half hair = layer > 2.5 ? 1.0h : 0.0h;
                half4 a = SAMPLE_TEXTURE2D_ARRAY(_Sheets, sampler_Sheets, i.uv.xy, layer);
                // The edge of a hair card stays one pixel wide at any distance.
                half cover = lerp(1.0h, saturate((a.a - 0.45h) / max(fwidth(a.a), 0.0001h) + 0.5h), hair);
                clip(cover - 0.02h);

                half skin = i.uv.w, shade = i.paint.a;
                half3 g = normalize(i.normal) * (front ? 1.0h : lerp(1.0h, -1.0h, hair));
                half3 n = g;
                half gloss = 0.10h;
                UNITY_BRANCH
                if (_Detail > 0.01h)
                {
                    half3 s = SAMPLE_TEXTURE2D_ARRAY(_Surfaces, sampler_Surfaces, i.uv.xy, min(layer, 2.0)).rgb;
                    s = lerp(s, half3(0.5h, 0.5h, 0.10h), hair);
                    half3 t = normalize(i.tangent.xyz);
                    half3 b = cross(g, t) * i.tangent.w;
                    half2 k = (s.rg * 2.0h - 1.0h) * _Detail;
                    n = normalize(t * k.x + b * k.y + g * sqrt(max(0.05h, 1.0h - dot(k, k))));
                    gloss = s.b * _Detail;
                }

                Light sun = GetMainLight();
                half shadow = FvShadow(i.shadow, i.worldFog.xyz);
                half3 v = normalize(_WorldSpaceCameraPos - i.worldFog.xyz);
                half nl = dot(n, sun.direction);
                half direct = saturate(nl);
                // Light creeps a little way round skin, red the furthest.
                half3 soft = saturate((nl.xxx + half3(0.38h, 0.16h, 0.10h)) / half3(1.38h, 1.16h, 1.10h));
                half3 lit = lerp(direct.xxx, soft * soft * 0.35h + soft * 0.65h, skin) * (min(1.0h, shade * 1.5h) * shadow);
                half3 c = a.rgb * i.paint.rgb * (sun.color * lit + FvAmbient(n) * shade);

                float3 h = normalize((float3)sun.direction + (float3)v);
                half spark = pow(saturate(dot((float3)n, h)), exp2(3.0 + gloss * 5.0)) * direct * shadow;
                half rim = 1.0h - saturate(dot(n, v));
                rim *= rim; rim *= rim;
                c += sun.color * (spark * lerp(0.03h + gloss * gloss * 0.6h, 0.044h + gloss * 0.30h, skin))   // cloth stays matt, buckles and shoes shine
                    + FvAmbient(reflect(-v, n)) * (rim * (0.05h + gloss * 0.22h) * shade);
                return half4(FvFinish(c, i.worldFog.w), cover);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/_Friendvale/Art/Shaders/FriendvaleShadow.hlsl"
            struct PlaceOnly
            {
                float4 positionOS : POSITION;
                float4 weights : TEXCOORD3;
                float4 bones : TEXCOORD4;
            };
            float4 vert(PlaceOnly v) : SV_POSITION
            {
                float4 x, y, z;
                Bend(v.weights, v.bones, x, y, z);
                float4 p = float4(v.positionOS.xyz, 1.0);
                float3 o = float3(dot(x, p), dot(y, p), dot(z, p));
                float3 w = TransformObjectToWorld(o);
                // The shadow map is too coarse for the folds of a sleeve: a person shading themself with it would crawl with
                // every step. So the caster slides away along the light, never as far as the ground: the shadow on the ground
                // keeps its shape, and the person only gets the shade baked into them and that of houses and trees.
                // Half a metre before the ground is left alone, or the shadow map takes legs and feet for the ground itself and
                // the shadow starts a step beside the shoes.
                w -= _LightDirection * min(0.45, max(0.0, max(0.0, o.y) / max(0.15, _LightDirection.y) - 0.5));
                return FvShadowClip(w, _LightDirection);
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
