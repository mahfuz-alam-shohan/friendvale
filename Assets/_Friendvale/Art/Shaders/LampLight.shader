// Pools of warm light under the street lamps at night: flat discs that brighten what is already drawn.
// No real lights are used, so a whole street of lamps costs next to nothing. By day the discs fold away.
Shader "Friendvale/LampLight"
{
    Properties { _Color ("Light", Color) = (1, 0.62, 0.30, 1) _Strength ("Strength", Range(0, 20)) = 8 _Most ("Brightest", Float) = 60 }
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
                half _Most;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = _FvNight.x > 0.02h ? TransformWorldToHClip(w) : float4(2, 2, 2, 1);
                o.uv = half3(v.uv, _FvNight.x * (1.0h - FvFogAmount(w)));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half f = saturate(1.0h - dot(i.uv.xy, i.uv.xy));
                // Each layer can only double what lies under it; more than that would turn the light white. _Most = 1 keeps its colour.
                return half4(_Color.rgb * min(_Strength * f * f * i.uv.z, _Most), 0);
            }
            ENDHLSL
        }
    }
}
