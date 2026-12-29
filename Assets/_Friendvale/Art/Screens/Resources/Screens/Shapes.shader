// Letters, icons and plain areas of the screens. The sheet holds the distance to each shape's edge, so one read per pixel gives
// a sharp, soft-edged shape at any size. Vertex colours come as they are written (gamma) and are mixed by light.
Shader "Friendvale/Screen Shapes"
{
    Properties { [PerRendererData] _MainTex ("Sheet", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, Zero One
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Attributes { float4 vertex : POSITION; half4 color : COLOR; float4 spot : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; float3 spot : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = half4(GammaToLinearSpace(v.color.rgb), v.color.a);
                o.spot = v.spot.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float d = tex2D(_MainTex, i.spot.xy).r;
                float edge = max(fwidth(d), 0.0001);
                i.color.a *= saturate((d - 0.5 + i.spot.z) / edge + 0.5);
                return i.color;
            }
            ENDHLSL
        }
    }
}
