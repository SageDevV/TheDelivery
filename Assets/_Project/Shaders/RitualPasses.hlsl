// Passes de apoio (sombra, profundidade, normais) das superfícies opacas da sala do ritual. Pede: struct A com p e n.
#ifdef RITUAL_SHADOW
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection, _LightPosition;
float4 vert(float3 p : POSITION, float3 nn : NORMAL) : SV_POSITION
{
    float3 w = TransformObjectToWorld(p), n = TransformObjectToWorldNormal(nn);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 l = normalize(_LightPosition - w);
    #else
    float3 l = _LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, n, l)));
}
half4 frag() : SV_Target { return 0; }
#else
struct DV { float4 pos : SV_POSITION; float3 n : TEXCOORD0; };
DV vert(float3 p : POSITION, float3 n : NORMAL) { DV o; o.pos = TransformObjectToHClip(p); o.n = TransformObjectToWorldNormal(n); return o; }
half4 fragNormal(DV i) : SV_Target { return half4(normalize(i.n), 0); }
half fragDepth(DV i) : SV_Target { return i.pos.z; }
#endif
