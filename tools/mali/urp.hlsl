#define half min16float
#define half2 min16float2
#define half3 min16float3
#define half4 min16float4
#define real half
#define UNITY_BRANCH [branch]
#define TEXTURE2D(n) Texture2D n
#define TEXTURE2D_ARRAY(n) Texture2DArray n
#define TEXTURE2D_SHADOW(n) Texture2D n
#define TEXTURECUBE(n) TextureCube n
#define SAMPLER(n) SamplerState n
#define SAMPLE_TEXTURE2D(t,s,u) t.Sample(s,u)
#define SAMPLE_TEXTURE2D_LOD(t,s,u,l) t.SampleLevel(s,u,l)
#define SAMPLE_TEXTURECUBE_LOD(t,s,d,l) t.SampleLevel(s,d,l)
#define SAMPLE_TEXTURE2D_BIAS(t,s,u,l) t.SampleBias(s,u,l)
#define SAMPLE_TEXTURE2D_ARRAY(t,s,u,i) t.Sample(s,float3(u,i))
#define SAMPLE_TEXTURE2D_ARRAY_LOD(t,s,u,i,l) t.SampleLevel(s,float3(u,i),l)
#define SAMPLE_TEXTURE2D_ARRAY_GRAD(t,s,u,i,dx,dy) t.SampleGrad(s,float3(u,i),dx,dy)
#define SAMPLE_TEXTURE2D_SHADOW(t,s,c) t.SampleCmpLevelZero(s,(c).xy,(c).z)
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define UNITY_VERTEX_INPUT_INSTANCE_ID uint iid : SV_InstanceID;
#define UNITY_SETUP_INSTANCE_ID(v)
#define UNITY_TRANSFER_INSTANCE_ID(a,b)
#define UNITY_LIGHTMODEL_AMBIENT half4(0,0,0,0)
cbuffer Frame { float4x4 _M; float4x4 _VP; float4x4 _S; float4 _Time; float3 _WorldSpaceCameraPos; float4 unity_OrthoParams; float4 _MainLightPosition; half4 _MainLightColor; float4 _MainLightShadowParams; float4 _MainLightShadowmapSize; float4 _ScreenParams; float4x4 UNITY_MATRIX_P; float4x4 UNITY_MATRIX_V; float4x4 _V; };
Texture2D _MainLightShadowmapTexture; SamplerComparisonState sampler_LinearClampCompare;
float3 TransformObjectToWorld(float3 p) { return mul(_M, float4(p,1)).xyz; }
float3 TransformObjectToWorldNormal(float3 n) { return normalize(mul((float3x3)_M, n)); }
float3 TransformObjectToWorldDir(float3 d) { return normalize(mul((float3x3)_M, d)); }
float3 TransformObjectToWorldDir(float3 d, bool n) { return mul((float3x3)_M, d); }
float4 TransformWorldToHClip(float3 p) { return mul(_VP, float4(p,1)); }
float4 TransformObjectToHClip(float3 p) { return TransformWorldToHClip(TransformObjectToWorld(p)); }
float4 TransformWorldToShadowCoord(float3 p) { return float4(mul(_S, float4(p,1)).xyz, 0); }
struct Light { half3 direction; half3 color; };
Light GetMainLight() { Light l; l.direction = half3(_MainLightPosition.xyz); l.color = _MainLightColor.rgb; return l; }
half4 GetMainLightShadowParams() { return half4(_MainLightShadowParams); }
struct ShadowSamplingData { float4 shadowmapSize; };
ShadowSamplingData GetMainLightShadowSamplingData() { ShadowSamplingData d; d.shadowmapSize = _MainLightShadowmapSize; return d; }
half GetMainLightShadowFade(float3 w) { float3 v = w - _WorldSpaceCameraPos; float d = dot(v,v); return half(saturate(d * _MainLightShadowParams.z + _MainLightShadowParams.w)); }
half Tap(float2 u, float z) { return half(_MainLightShadowmapTexture.SampleCmpLevelZero(sampler_LinearClampCompare, u, z)); }
half MainLightRealtimeShadow(float4 c)
{
#ifdef _SHADOWS_SOFT
    // Unity's nine reads (tent 5x5)
    float4 sz = _MainLightShadowmapSize; float2 t = c.xy * sz.zw, b = floor(t + 0.5) - 0.5, f = t - b;
    float2 w0 = (4 - 3*f), w1 = 7.xx, w2 = 1 + 3*f, u0 = (3 - 2*f)/w0 - 2, u1 = (3 + f)/w1, u2 = f/w2 + 2; b *= sz.xy; half s = 0;
    s += half(w0.x*w0.y)*Tap(b+float2(u0.x,u0.y)*sz.xy,c.z); s += half(w1.x*w0.y)*Tap(b+float2(u1.x,u0.y)*sz.xy,c.z); s += half(w2.x*w0.y)*Tap(b+float2(u2.x,u0.y)*sz.xy,c.z);
    s += half(w0.x*w1.y)*Tap(b+float2(u0.x,u1.y)*sz.xy,c.z); s += half(w1.x*w1.y)*Tap(b+float2(u1.x,u1.y)*sz.xy,c.z); s += half(w2.x*w1.y)*Tap(b+float2(u2.x,u1.y)*sz.xy,c.z);
    s += half(w0.x*w2.y)*Tap(b+float2(u0.x,u2.y)*sz.xy,c.z); s += half(w1.x*w2.y)*Tap(b+float2(u1.x,u2.y)*sz.xy,c.z); s += half(w2.x*w2.y)*Tap(b+float2(u2.x,u2.y)*sz.xy,c.z);
    s *= 1.0/144.0;
#else
    half s = Tap(c.xy, c.z);
#endif
    half4 p = GetMainLightShadowParams(); s = lerp(1.0h, s, p.x); return (c.z <= 0.0 || c.z >= 1.0) ? 1.0h : s;
}
