// The soft dark patch where a person touches the ground: faint beside a sun shadow, strong where there is none. The height
// of the object says how strong, so all patches share one material. Darkens what is there, writes no depth,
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
                o.uvFog = half3(uv * 2.0 - 1.0, _Strength * length(TransformObjectToWorldDir(float3(0, 1, 0), false)) * (1.0 - FvFogAmount(w)));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half r = saturate(1.0h - dot(i.uvFog.xy, i.uvFog.xy));
                return half4((1.0h - r * r * i.uvFog.z).xxx, 1);
            }
            ENDHLSL
        }
    }
}
