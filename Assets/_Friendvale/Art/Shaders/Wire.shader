// Power lines. A wire is thinner than a pixel from a few metres on, and thin things flash as one walks. So each wire is a strip
// that turns to the viewer and never gets narrower than a pixel and a half: past that it only fades. One draw for a cell's wires.
Shader "Friendvale/Wire"
{
    Properties { _Color ("Colour", Color) = (0.035, 0.035, 0.04, 1) _Thick ("Half its thickness, metres", Float) = 0.012 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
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
                float _Thick;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };   // normal: the way the wire runs; uv.x: which edge
            struct Varyings { float4 positionCS : SV_POSITION; half2 uv : TEXCOORD0; half4 colour : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz), to = _WorldSpaceCameraPos - w;
                float far = length(to), pixel = 2.0 * far / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y), wide = max(_Thick, pixel * 0.75);
                w += normalize(cross(v.normalOS, to) + float3(0, 1e-5, 0)) * (v.uv.x * wide);
                o.positionCS = TransformWorldToHClip(w);
                half fog = FvFogAmount(w);
                o.uv = half2(v.uv.x, _Thick / wide);
                half3 c = _Color.rgb * (FvAmbient(half3(0, 0.3h, 0)) + GetMainLight().color * 0.35h);
                o.colour = half4(FvFinish(c, fog), (1.0h - fog) * saturate((180.0 - far) * 0.02));      // gone at 180 metres
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Soft at both edges as soon as it is thin, so it glides over the pixels instead of jumping.
                half soft = lerp(1.0h, 1.5h * (1.0h - i.uv.x * i.uv.x), saturate((1.0h - i.uv.y) * 4.0h));
                return half4(i.colour.rgb, saturate(soft * i.uv.y) * i.colour.a);
            }
            ENDHLSL
        }
    }
}
