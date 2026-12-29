// The soft dark patch under a person where the quality level has no sun shadows. Darkens what is there, writes no depth,
// and is lifted towards the eye so it never fights with the ground.
Shader "Friendvale/FootShade"
{
    Properties { _Strength ("Strength", Range(0, 1)) = 0.5 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero, Zero One
            ZWrite Off
            Offset -2, -8
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/_Friendvale/Art/Shaders/FriendvaleLook.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Strength;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; half3 uvFog : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uvFog = half3(uv * 2.0 - 1.0, 1.0 - FvFogAmount(w));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half r = saturate(1.0h - dot(i.uvFog.xy, i.uvFog.xy));
                return half4((1.0h - _Strength * r * r * i.uvFog.z).xxx, 1);
            }
            ENDHLSL
        }
    }
}
