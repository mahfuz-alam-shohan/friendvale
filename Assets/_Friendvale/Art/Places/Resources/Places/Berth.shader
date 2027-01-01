// The light on the ground where a car stops: corners of a bay and arrows that run the way to drive, yellow until the car is near enough, then green, and a
// field that grows while something goes on. Paint that shines by itself, so it is seen in the sun and at night. Places/Berth.cs lays it.
Shader "Friendvale/Berth"
{
    Properties
    {
        _Colour ("Colour", Color) = (1, 0.7, 0.1, 1)
        _Half ("Half across, half along, which way the arrows run, how much of them", Vector) = (1.25, 2.5, 1, 1)
        _State ("Car is in, how far it has come, seen, lamp on", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-5" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/_Friendvale/Art/Shaders/FriendvaleLook.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                float4 _Half;
                half4 _State;
            CBUFFER_END
            // uv: metres from the middle on the ground (-1 to 1 on a lamp); z: 0 the ground, 1 the red lamp, 2 the green one, 3 the shine that
            // stands up from the edges (y: -1 at its foot, 1 at its top).
            struct Attributes { float4 positionOS : POSITION; float3 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 uv : TEXCOORD0; half4 colour : TEXCOORD1; float run : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.uv = half4(v.uv.xy, v.uv.z < 0.5 ? 0.0 : v.uv.z < 2.5 ? 1.0 : 2.0, _Half.y + v.uv.y * _Half.z);
                bool ground = v.uv.z < 0.5 || v.uv.z > 2.5;
                half lit = ground ? _State.z : abs((half)v.uv.z - 1.0h - _State.w) < 0.5h ? 1.0h : 0.0h;
                o.colour = half4(ground ? _Colour.rgb : v.uv.z < 1.5 ? half3(1.0h, 0.10h, 0.04h) : half3(0.12h, 1.0h, 0.28h), lit);
                // The arrows' own measure: one every 1.1 m, slanting back to both sides, moving on with time.
                o.run = v.uv.y * _Half.z * 0.9 - frac(_Time.y * 0.9);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half2 side = abs(i.uv.xy), edge = (half2)_Half.xy - side;           // metres to the nearest edges
                half rim = min(edge.x, edge.y);
                half line_ = saturate(1.0h - abs(rim - 0.09h) * 14.0h + 0.35h);
                half corner = saturate((1.05h - max(edge.x, edge.y)) * 8.0h + 0.30h);
                half field = saturate(1.0h - rim * 1.6h) * 0.22h + 0.10h + _State.x * 0.12h;
                half share = saturate((_State.y * 2.0h * (half)_Half.y - i.uv.w) * 4.0h) * 0.34h;
                half v = abs(frac(i.run + side.x * 0.75) - 0.5h);
                half arrow = saturate((0.15h - v) * 12.0h) * saturate((0.62h - side.x) * 10.0h) * saturate(edge.y * 1.4h - 0.3h) * (half)_Half.w;
                half ground = saturate(max(line_ * corner, arrow * 0.75h) + field + share) * saturate(rim * 30.0h);
                half up = 0.5h - i.uv.y * 0.5h;
                half r = saturate(1.0h - dot(i.uv.xy, i.uv.xy));
                half a = i.uv.z > 1.5h ? up * up * 0.38h : i.uv.z > 0.5h ? r * (r * 0.7h + saturate(r * 9.0h - 7.2h)) : ground;
                // The middle of a lamp is nearly white.
                half white = i.uv.z > 0.5h ? saturate(r * 6.0h - 5.0h) * 0.5h : line_ * corner * 0.25h;
                return half4(lerp(i.colour.rgb, half3(1.0h, 1.0h, 1.0h), white), a * i.colour.a);
            }
            ENDHLSL
        }
    }
}
