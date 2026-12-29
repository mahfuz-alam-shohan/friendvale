// Pictures on the screens: the map, the starting picture and the clothes. One read per pixel; round corners are in the mesh.
Shader "Friendvale/Screen Picture"
{
    Properties { [PerRendererData] _MainTex ("Picture", 2D) = "white" {} }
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
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; float2 spot : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = half4(GammaToLinearSpace(v.color.rgb), v.color.a);
                o.spot = v.spot.xy;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return tex2D(_MainTex, i.spot) * i.color; }
            ENDHLSL
        }
    }
}
