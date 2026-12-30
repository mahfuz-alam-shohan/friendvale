// The soft shade under somebody who stands indoors, where no sun throws a shadow: a flat disc that darkens the floor. Places/SoftShade.cs lays it.
Shader "Friendvale/SoftShade"
{
    Properties { _Much ("How dark", Range(0, 1)) = 0.6 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }
        Blend Zero SrcColor
        ZWrite Off
        Offset -1, -1
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/_Friendvale/Art/Shaders/FriendvaleLook.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Much;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; half2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.uv = v.positionOS.xz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half f = saturate(1.0h - dot(i.uv, i.uv));
                return half4((1.0h - _Much * f * f).xxx, 1.0h);
            }
            ENDHLSL
        }
    }
}
