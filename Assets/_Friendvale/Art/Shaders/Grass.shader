// Wild grass and flowers around the player (GrassField). Each tuft is one card that turns with the view; further out they thin away one by one.
// Walking never moves a tuft: it neither turns towards the player's place nor rises out of the ground (tools/art/walk.py measures it).
Shader "Friendvale/Grass"
{
    Properties { [NoScaleOffset] _BaseMap ("Grass sheet", 2D) = "white" {} _Cutoff ("Cut-out", Range(0, 1)) = 0.35 _Wind ("Wind", Range(0, 1)) = 0.12 }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+10" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "FriendvaleLook.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Cutoff;
                half _Wind;
            CBUFFER_END
            float _FvGrassRange;
            struct Attributes
            {
                float4 positionOS : POSITION;   // the root of the tuft, the same for its four corners
                half4 color : COLOR;            // tint; how far away it still stands (a, part of the range)
                float2 uv : TEXCOORD0;
                float2 corner : TEXCOORD1;      // metres to the side, metres up
            };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; half stands : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 root = TransformObjectToWorld(v.positionOS.xyz);
                float2 away = root.xz - _WorldSpaceCameraPos.xz;
                float dist = max(length(away), 0.01);
                // Turned as the view is, not to the camera's place: so it stands still when one walks past it.
                away = -UNITY_MATRIX_V[2].xz;
                away /= max(length(away), 0.01);
                // Each tuft thins away at its own distance, over some metres, standing where it is.
                float stands = 1.0 - saturate((dist - _FvGrassRange * v.color.a * 0.86) / (_FvGrassRange * 0.10));
                float up = v.corner.y;
                // Leaning back a little, so that from above one sees into the tuft.
                float3 w = root + float3(-away.y, 0, away.x) * v.corner.x + float3(away.x * 0.30, 0.95, away.y * 0.30) * up;
                float t = FvWindTime(), p = root.x * 0.35 + root.z * 0.27;
                float a = sin(t * 1.3 + p) + 0.4 * sin(t * 3.1 + p * 2.7 + v.color.a * 6.0);
                w.xz += float2(a, a * 0.6) * (up * _Wind);
                if (stands <= 0.1) w = root;    // nothing to draw
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv; o.stands = stands;
                Light sun = GetMainLight();
                half3 view = half3(-away.x, 0, -away.y);
                half through = pow(saturate(dot(-sun.direction, view)), 2.0h) * 0.35h * saturate(v.corner.y * 2.0h);   // sun shining through the blades
                // The whole tuft is in the sun or in the shade, so the shadow is read once a corner and not at every pixel.
                half shadow = FvShadow(FvShadowCoord(root + float3(0, 0.12, 0)), root);
                half3 sunlight = sun.color * ((saturate(sun.direction.y * 0.9h + 0.1h) + through) * shadow);
                o.light = half4((sunlight + FvAmbient(half3(0, 1, 0))) * (v.color.rgb * _FvGreen.rgb) * (0.86h + 0.20h * saturate(up * 3.0h)), FvFogAmount(w));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half a = min((t.a - _Cutoff) / max(fwidth(t.a), 0.0001h) + 0.5h, i.stands);    // a tuft that thins away covers no more than its share
                clip(a - 0.15h);
                return half4(FvFinish(t.rgb * i.light.rgb, i.light.a), a);
            }
            ENDHLSL
        }
    }
}
