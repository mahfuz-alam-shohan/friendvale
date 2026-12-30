// Pools of warm light under the street lamps at night: flat discs that brighten what is already drawn.
// No real lights are used, so a whole street of lamps costs next to nothing. By day the discs fold away.
Shader "Friendvale/LampLight"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend DstColor One
        ZWrite Off
        Cull Off
        Offset -1, -1
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "FriendvaleLook.hlsl"
            // uv.z: 0 a street lamp, warm and strong; 1 the lamps of the petrol station, garage and car wash, whiter and gentler.
            struct Attributes { float4 positionOS : POSITION; float3 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 uv : TEXCOORD0; half4 light : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = _FvNight.x > 0.02h ? TransformWorldToHClip(w) : float4(2, 2, 2, 1);
                o.uv = half3(v.uv.xy, _FvNight.x * (1.0h - FvFogAmount(w)) * lerp(8.0h, 1.8h, (half)v.uv.z));
                o.light = lerp(half4(1.0h, 0.342h, 0.073h, 60.0h), half4(1.0h, 0.604h, 0.214h, 1.0h), (half)v.uv.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half f = saturate(1.0h - dot(i.uv.xy, i.uv.xy));
                // Each layer can only double what lies under it; more than that would turn the light white. At most 1 (light.w) keeps its colour.
                return half4(i.light.rgb * min(f * f * i.uv.z, i.light.w), 0);
            }
            ENDHLSL
        }
    }
}
