// Land, roads and little house shapes far away: coloured by one small picture of the whole world.
Shader "Friendvale/FarLand"
{
    Properties { [NoScaleOffset] _BaseMap ("World from above", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "FriendvaleLook.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_TexelSize;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                half3 n = TransformObjectToWorldNormal(v.normalOS);
                Light sun = GetMainLight();
                o.light = half4((sun.color * saturate(dot(n, sun.direction)) + FvAmbient(n)) * v.color.rgb * v.color.rgb, FvFogAmount(w));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                return half4(FvFinish(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.light.rgb, i.light.a), 1);
            }
            ENDHLSL
        }
    }
}
