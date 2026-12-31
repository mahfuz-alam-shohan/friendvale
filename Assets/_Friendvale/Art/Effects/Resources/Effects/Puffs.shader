// Smoke, fire, water, foam and glass crumbs (Code/Runtime/Effects/Puffs.cs). One texture read a pixel; light and haze are worked out at the
// corners. The sheet holds ready-mixed colours: smoke covers what is behind it, fire only adds to it.
Shader "Friendvale/Puffs"
{
    Properties { [NoScaleOffset] _Sheet ("Light (rgb), cover (a)", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/_Friendvale/Art/Shaders/FriendvaleLook.hlsl"
            TEXTURE2D(_Sheet); SAMPLER(sampler_Sheet);

            struct Attributes { float4 positionOS : POSITION; half4 colour : COLOR; float3 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; half4 lit : TEXCOORD1; half4 haze : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = v.positionOS.xyz;
                o.positionCS = TransformWorldToHClip(w);
                o.uv = v.uv;
                half3 day = (GetMainLight().color * 0.42h + FvAmbient(half3(0, 1, 0)) * 0.8h);
                half own = (half)v.uv.z;
                o.lit = half4(v.colour.rgb * lerp(day, (3.2h).xxx, own), v.colour.a);
                half fog = FvFogAmount(w);
                o.haze = half4(_FvFogColor.rgb, fog * (1.0h - own));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, i.uv.xy);
                half cover = t.a * i.lit.a;
                // Fire has light without cover: it is only added. Everything else is a colour that covers.
                half3 c = t.rgb / max(t.a, 0.02h);
                half3 shown = i.uv.z > 0.5 ? FvTone(t.rgb * t.rgb * i.lit.rgb) * i.lit.a : FvTone(c * c * i.lit.rgb) * cover;
                return half4(lerp(shown, i.haze.rgb * cover, i.haze.a), cover);
            }
            ENDHLSL
        }
    }
}
