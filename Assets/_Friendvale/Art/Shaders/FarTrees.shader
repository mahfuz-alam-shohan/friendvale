// Far trees: one flat picture each, always turned towards the camera, thousands in a few draws.
// Trees nearer than _FvTreeNear are drawn as real models by TreeField, so their pictures fold away here.
Shader "Friendvale/FarTrees"
{
    Properties { [NoScaleOffset] _BaseMap ("Tree pictures", 2D) = "white" {} _Cutoff ("Cut-out", Range(0, 1)) = 0.38 }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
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
            #include "FriendvaleLook.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Cutoff;
            CBUFFER_END
            float _FvTreeNear;
            struct Attributes
            {
                float4 positionOS : POSITION;  // the tree's foot
                half4 color : COLOR;           // small differences in colour
                float2 uv : TEXCOORD0;
                float2 corner : TEXCOORD1;     // metres to the side, metres up
            };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; half4 sunlight : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 foot = TransformObjectToWorld(v.positionOS.xyz);
                float2 d = _WorldSpaceCameraPos.xz - foot.xz;
                float dist = max(length(d), 0.001);
                d /= dist;
                float show = dist >= _FvTreeNear - 8.0 ? 1.0 : 0.0;
                float3 side = float3(-d.y, 0, d.x);
                float3 w = foot + (side * v.corner.x + float3(0, v.corner.y, 0)) * show;
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                // Light it like a round crown: brighter on the sun's side and on top.
                half3 n = normalize(half3(side * v.corner.x * 0.35 + float3(d.x, 0, d.y) * 0.7 + float3(0, 0.25 + v.corner.y * 0.06, 0)));
                Light sun = GetMainLight();
                half3 own = FvOwnGreen(foot.xz) * _FvGreen.rgb;
                o.sunlight.rgb = sun.color * saturate(dot(n, sun.direction) * 0.66h + 0.34h) * own;
                o.sunlight.a = saturate((dist - _FvTreeNear + 8.0) * 0.25);    // comes in softly before the model goes
                o.light = half4(FvAmbient(n) * own, FvFogAmount(w));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half a = saturate((t.a - _Cutoff) / max(fwidth(t.a), 0.0001h) + 0.5h);
                a *= i.sunlight.a * saturate((0.62h - i.light.a) * 5.0h);   // gone before the haze has swallowed the ground under it
                clip(a - 0.15h);
                return half4(FvFinish(t.rgb * (i.light.rgb + i.sunlight.rgb), i.light.a), a);
            }
            ENDHLSL
        }
    }
}
