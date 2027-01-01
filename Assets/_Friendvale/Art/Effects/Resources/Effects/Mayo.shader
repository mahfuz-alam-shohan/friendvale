// The mayonnaise that comes where another game shows blood (Code/Runtime/Effects/Mayo.cs): thick, pale yellow, softly shining. Splats on the
// ground, stains that move with clothes and flying drops are one mesh and one draw. Two reads a dot: the shape itself, and the shape a
// little further towards the light, which is the shade the thick edge throws. tools/art/mayo.py makes the sheet; mayo_look.py draws with the same sums.
Shader "Friendvale/Mayo"
{
    Properties { [NoScaleOffset] _Sheet ("Leaning (rg), thickness (b), cover (a)", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Assets/_Friendvale/Art/Shaders/FriendvaleLook.hlsl"
            TEXTURE2D(_Sheet); SAMPLER(sampler_Sheet);

            // state: how much is left (1 fresh, 0 gone), wetness, how strong the edge's own shade is, which of the four shapes (/ 3).
            struct Attributes { float3 positionOS : POSITION; half4 normal : NORMAL; half4 tangent : TANGENT; half4 state : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;          // here, and a little towards the light
                half4 sun : TEXCOORD1;          // the light's way, in the splat's own directions; haze
                half4 half_ : TEXCOORD2;        // between light and viewer, the same way; the light from all round
                half3 state : TEXCOORD3;        // how far it has dried, wetness, the strength of the edge's own shade
                float4 shadow : TEXCOORD4;
                half4 cell : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = v.positionOS;
                o.positionCS = TransformWorldToHClip(w);
                half3 n = normalize(v.normal.xyz), t = normalize(v.tangent.xyz), b = cross(n, t);
                half3 to = _MainLightPosition.xyz, eye = normalize(_WorldSpaceCameraPos - w), h = normalize(to + eye);
                o.sun = half4(dot(to, t), dot(to, b), dot(to, n), FvFogAmount(w));
                float4 uv = float4(v.uv, v.uv + o.sun.xy * ((0.016 + 0.020 * v.state.z) / max(0.45, o.sun.z)));
                o.half_ = half4(dot(h, t), dot(h, b), dot(h, n), 0.75h + 0.25h * n.y);
                o.state = half3(v.state.x * 6.0h - 4.7h, v.state.y, v.state.z * v.state.x * 0.5h * (1.0h - o.sun.w));
                half c = round(v.state.w * 3.0h), row = floor(c * 0.5h);
                half2 shape = half2(c - row * 2.0h, 1.0h - row) * 0.5h;
                o.cell = half4(shape + 0.004h, shape + 0.496h);        // from here to there on the sheet
                o.uv = uv * 0.5 + shape.xyxy;
                o.shadow = float4(FvShadowCoord(w + n * 0.02).xyz, FvShadowFade(w));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half shadow = FvShadowFaded(i.shadow.xyz, i.shadow.w);
                // A stain's corners reach past its shape: the empty edge goes on there, not the next shape on the sheet.
                float4 at = clamp(i.uv, i.cell.xyxy, i.cell.zwzw);
                half4 s = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, at.xy);
                half thrown = SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, at.zw).a;
                half2 k = s.rg * 2.0h - 1.0h;
                half up = sqrt(saturate(1.0h - dot(k, k)));
                // It dries from the thin edge inwards, so it draws together instead of turning see-through.
                half cover = s.a * saturate(s.b * 5.0h + i.state.x);
                half to = dot(half3(k, up), i.sun.xyz), shine = saturate(dot(half3(k, up), i.half_.xyz));
                // Light goes a little way in and comes out yellower, so on the side away from the sun it stays cream under a blue sky.
                half3 soft = saturate(to * half3(0.60h, 0.64h, 0.74h) + half3(0.40h, 0.36h, 0.26h)) * shadow;
                half3 c = half3(0.95h, 0.79h, 0.42h) * (_MainLightColor.rgb * soft * 0.82h + (_FvHorizon.rgb * half3(1.42h, 1.03h, 0.82h) + (_FvUp.rgb * half3(1.42h, 1.03h, 0.82h)) * up) * (i.half_.w * (0.48h + 0.52h * s.b)));
                shine *= shine; shine *= shine; shine *= shine; half wide = shine; shine *= shine; shine *= shine;
                c += _MainLightColor.rgb * ((0.05h * wide + 0.28h * shine) * i.state.y * shadow);
                half3 shown = FvFinish(c, i.sun.w) * cover;
                return half4(shown, cover + thrown * i.state.z * (1.0h - cover));
            }
            ENDHLSL
        }
    }
}
