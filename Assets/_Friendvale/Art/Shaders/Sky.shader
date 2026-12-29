// The sky photo of one time of day, graded to Friendvale's look and melting into the haze at the horizon,
// so far hills and sky meet without an edge.
Shader "Friendvale/Sky"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sky photo (HDR, wrapped round the world)", 2D) = "grey" {}
        _Bright ("Brightness", Float) = 1
        _Colour ("Colour strength", Float) = 1
        _Tone ("Tone (rgb, plain numbers)", Vector) = (1, 1, 1, 1)
        _Lift ("Light added everywhere (plain numbers)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "FriendvaleLook.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tone, _Lift;
                float _Bright, _Colour;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(float4 v : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.xyz);
                o.dir = v.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float2 uv = float2(0.5 - atan2(d.z, d.x) * 0.15915494, 1.0 - acos(clamp(d.y, -1.0, 1.0)) * 0.31830989);
                float3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb * _Bright;
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = max(0, lerp(l.xxx, c, _Colour)) * _Tone.rgb + _Lift.rgb;
                c = 1.0 - exp(-c);
                float s = saturate(d.y * 5.0);
                c = lerp(_FvFogColor.rgb, c, s * s * (3.0 - 2.0 * s));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
