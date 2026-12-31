// A whole person in one draw: head, top, bottom and hair are layers of one texture array, the corner says which.
// The body is bent here, in the vertex stage, from 36 bone matrices (Person.cs sets them), so nothing is uploaded per frame but those.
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
        // Outside the material block on purpose: set anew every frame, and lists in that block are not safe on every phone. It has to come
        // from the renderer's own property block (Person.cs), or neighbours drawn in one go all get the pose of the first.
        float4 _Bones[108];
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
                float3 uv : TEXCOORD0;         // u, v, layer
                float4 view : TEXCOORD1;       // to the viewer, not shortened; fog
                half3 normal : TEXCOORD2;
                half3 tangent : TEXCOORD3;
                half3 across : TEXCOORD6;      // the bumps' second direction
                half4 paint : TEXCOORD4;       // tint, skin
                half2 shade : TEXCOORD7;       // baked; lamplight from above
                float4 shadow : TEXCOORD5;     // place in the shadow map; how far the sun's shadows have faded
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 x, y, z;
                Bend(v.weights, v.bones, x, y, z);
                float4 p = float4(v.positionOS.xyz, 1.0);
                float3 w = TransformObjectToWorld(float3(dot(x, p), dot(y, p), dot(z, p)));
                o.positionCS = TransformWorldToHClip(w);
                o.uv = float3(v.uv, round(v.kind.x * 3.0));
                o.view = float4(_WorldSpaceCameraPos - w, FvFogAmount(w));
                float3 g = normalize(TransformObjectToWorldNormal(float3(dot(x.xyz, v.normalOS), dot(y.xyz, v.normalOS), dot(z.xyz, v.normalOS))));
                float3 t = normalize(TransformObjectToWorldDir(float3(dot(x.xyz, v.tangentOS.xyz), dot(y.xyz, v.tangentOS.xyz), dot(z.xyz, v.tangentOS.xyz))));
                o.normal = g; o.tangent = t; o.across = cross(g, t) * v.tangentOS.w;
                o.paint = half4(v.tint.rgb * 2.5h, v.kind.y);
                o.shade = half2(v.kind.z, FvLampNear(w, g.y));
                o.shadow = float4(FvShadowCoord(w + g * 0.01).xyz, FvShadowFade(w));
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                // Few numbers at a time, in halves, the shadow first: then the phone's chip works on twice as many dots at once (tools/mali/cycles.py).
                half shadow = FvShadowFaded(i.shadow.xyz, i.shadow.w);
                float layer = floor(i.uv.z + 0.5);
                half4 a = SAMPLE_TEXTURE2D_ARRAY(_Sheets, sampler_Sheets, i.uv.xy, layer);
                half hair = layer > 2.5 ? 1.0h : 0.0h;
                // Hair ends in the sheet's own fine wisps; the four samples of a pixel show how thick they are. A cut at one height made them jagged.
                half cover = saturate(a.a * 1.3h - 0.05h) * hair + (1.0h - hair);
                clip(cover - 0.02h);

                half skin = i.paint.a;
                // The people's triangles run the other way round than Unity's, so what Unity calls the front is the inside of a lock of hair.
                // Taken the wrong way, every lock turned its back to the sun and stood there as a flat blue-black patch.
                half3 n = i.normal * (1.0h - 2.0h * hair * (front ? 1.0h : 0.0h));
                half gloss = 0.10h;
                UNITY_BRANCH
                if (_Detail > 0.01h)
                {
                    half3 s = SAMPLE_TEXTURE2D_ARRAY(_Surfaces, sampler_Surfaces, i.uv.xy, min(layer, 2.0)).rgb;
                    half2 k = (s.rg * 2.0h - 1.0h) * (_Detail * (1.0h - hair));
                    n = i.tangent * k.x + i.across * k.y + n * (1.0h - 0.5h * dot(k, k));
                    gloss = (s.b + (0.10h - s.b) * hair) * _Detail;
                }
                n *= rsqrt(dot(n, n));
                half3 to = _MainLightPosition.xyz, v = i.view.xyz * rsqrt(dot(i.view.xyz, i.view.xyz));
                half ns = dot(n, to), nv = dot(n, v), vs = dot(v, to), up = n.y, back = 2.0h * nv * up - v.y;
                half direct = saturate(ns) * shadow;

                // Cloth stays matt, buckles and shoes shine.
                half nh = saturate((ns + nv) * rsqrt(max(2.0h + 2.0h * vs, 0.01h)));
                half spark = exp2((nh - 1.0h) * 1.4427h * exp2(3.0h + gloss * 5.0h)) * direct;
                spark *= 0.03h + gloss * gloss * 0.6h + (0.014h + gloss * (0.30h - 0.6h * gloss)) * skin;
                half rim = 1.0h - saturate(nv);
                rim *= rim; rim *= rim * ((0.05h + gloss * 0.22h) * i.shade.x);

                // Light creeps a little way round skin, red the furthest; more than this and eyes look sore in light from the side.
                half3 soft = saturate(ns * half3(0.820h, 0.875h, 0.900h) + half3(0.180h, 0.125h, 0.100h));
                half round_ = min(1.0h, i.shade.x * 1.5h);
                half3 lit = soft * (soft * 0.35h + 0.65h) * (skin * round_ * shadow) + direct * (1.0h - skin) * round_;
                // In shade a dark face would be one flat shape on a phone's screen: like a photographer, give it more of the light from all round.
                half fill = i.shade.x * (1.0h + skin * 1.4h * saturate(1.0h - a.g * 4.0h));
                half3 c = (a.rgb * i.paint.rgb) * (_MainLightColor.rgb * lit + (FvAmbientUp(up) + _FvLampLight.rgb * i.shade.y) * fill);
                c += _MainLightColor.rgb * spark + FvAmbientUp(back) * rim;
                return half4(FvFinish(c, i.view.w), cover);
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
                // It stops 30 cm before the ground, more than the map's own error, or the shadow of legs and feet is lost and
                // the rest starts a step beside the shoes.
                w -= _LightDirection * min(0.45, max(0.0, max(0.0, o.y) / max(0.15, _LightDirection.y) - 0.3));
                return FvShadowClip(w, _LightDirection);
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
