// Wild grass and flowers around the player (GrassField). They sink into the ground towards the edge of their range.
Shader "Friendvale/Grass"
{
    Properties { [NoScaleOffset] _BaseMap ("Grass sheet", 2D) = "white" {} _Cutoff ("Cut-out", Range(0, 1)) = 0.35 _Wind ("Wind", Range(0, 1)) = 0.12 }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+10" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "FriendvaleLook.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Cutoff;
                half _Wind;
            CBUFFER_END
            float _FvGrassRange;
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;        // tint, height above its root (a, in 1/1 m)
                float2 uv : TEXCOORD0;
            };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; half4 light : TEXCOORD1; half3 sunlight : TEXCOORD2; float3 positionWS : TEXCOORD3; float4 shadow : TEXCOORD4; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                float dist = distance(w.xz, _WorldSpaceCameraPos.xz);
                float sink = saturate((dist - _FvGrassRange * 0.72) / (_FvGrassRange * 0.26));
                float up = v.color.a;
                float t = _Time.y, p = w.x * 0.35 + w.z * 0.27;
                float a = sin(t * 1.3 + p) + 0.4 * sin(t * 3.1 + p * 2.7);
                w.xz += float2(a, a * 0.6) * (up * up * _Wind);
                w.y -= up * sink + sink * 0.05;
                o.positionCS = TransformWorldToHClip(w);
                o.uv = float3(v.uv, up * 5.0);
                o.positionWS = w;
                Light sun = GetMainLight();
                half3 n = half3(0, 1, 0);
                half shade = 0.90h + 0.24h * saturate(up * 2.6h);
                half3 view = normalize(_WorldSpaceCameraPos - w);
                half through = pow(saturate(dot(-sun.direction, view)), 3.0h) * 0.5h * up;
                o.sunlight = sun.color * v.color.rgb * ((saturate(sun.direction.y * 0.8h + 0.2h) + through) * shade);
                o.light = half4(FvAmbient(n) * v.color.rgb * shade, FvFogAmount(w));
                o.shadow = FvShadowCoord(w);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                // Roots take the colour of the meadow they stand in, so no tuft shows a cut-off foot.
                t.rgb = lerp(half3(0.135h, 0.200h, 0.047h), t.rgb, saturate(i.uv.z));
                half a = saturate((t.a - _Cutoff) / max(fwidth(t.a), 0.0001h) + 0.5h);
                clip(a - 0.15h);
                half shadow = FvShadow(i.shadow, i.positionWS);
                return half4(FvFinish(t.rgb * (i.light.rgb + i.sunlight * shadow), i.light.a), a);
            }
            ENDHLSL
        }
    }
}
