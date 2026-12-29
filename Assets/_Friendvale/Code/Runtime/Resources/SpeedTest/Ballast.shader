// For the speed test only: work that changes nothing in the picture. With it the graphics chip has more to do than fits
// in a frame, so the phone runs it at full speed and what a part of the picture costs reads the same at every place.
Shader "Hidden/Friendvale/Ballast"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+500" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            int _BallastLoops;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 v : POSITION)
            {
                Varyings o;
                o.positionCS = float4(v.xy * 2.0, 0.5, 1.0);
                o.uv = v.xy;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float x = i.uv.x, y = i.uv.y;
                for (int k = 0; k < _BallastLoops; k++) { x = frac(x * 1.37 + y * y + 0.11); y = frac(y * 1.91 + x * x + 0.23); }
                return half4(0, 0, 0, (x + y) * 0.0001);
            }
            ENDHLSL
        }
    }
}
