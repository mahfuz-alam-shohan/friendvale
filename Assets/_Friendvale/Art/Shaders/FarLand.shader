// Land, roads and little house shapes far away: coloured by one small picture of the whole world.
Shader "Friendvale/FarLand"
{
    Properties { [NoScaleOffset] _BaseMap ("World from above", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+25" }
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
            float _FvLoaded[16];   // one number per row of cells: a bit for each cell whose real land is there
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 cell : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                // Where the real cell is loaded, this simple piece folds away to nothing.
                float row = _FvLoaded[(int)(v.cell.y + 0.5)];
                if (fmod(floor(row / exp2(floor(v.cell.x + 0.5)) + 0.001), 2.0) >= 1.0) o.positionCS = float4(2, 2, 2, 1);
                o.uv = v.uv;
                half3 n = TransformObjectToWorldNormal(v.normalOS);
                Light sun = GetMainLight();
                o.light = half4((sun.color * saturate(dot(n, sun.direction)) + FvAmbient(n)) * v.color.rgb * v.color.rgb * _FvGreen.rgb, FvFogAmount(w));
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
