// O que as superfícies da sala do ritual têm em comum (piso, colunas, escombro, TVs, racks, cera, cabos, vidro).
#ifndef RITUAL_ROOM_INCLUDED
#define RITUAL_ROOM_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
float4 _RitualTech;   // NightmareRitualTech: ligado, fúria, puxão, sinal
float RH(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float RH3(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
float RN1(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(RH(float2(i, 7.1)), RH(float2(i + 1, 7.1)), f); }
float RN(float2 p) { float2 i = floor(p), u = frac(p); u = u * u * (3 - 2 * u); return lerp(lerp(RH(i), RH(i + float2(1, 0)), u.x), lerp(RH(i + float2(0, 1)), RH(i + 1), u.x), u.y); }
float RN3(float3 p) { float3 i = floor(p), u = frac(p); u = u * u * (3 - 2 * u); return lerp(lerp(lerp(RH3(i), RH3(i + float3(1, 0, 0)), u.x), lerp(RH3(i + float3(0, 1, 0)), RH3(i + float3(1, 1, 0)), u.x), u.y), lerp(lerp(RH3(i + float3(0, 0, 1)), RH3(i + float3(1, 0, 1)), u.x), lerp(RH3(i + float3(0, 1, 1)), RH3(i + 1), u.x), u.y), u.z); }
float RF(float2 p) { return RN(p) * 0.55 + RN(p * 2.13 + 7.7) * 0.28 + RN(p * 4.41 + 3.1) * 0.17; }
// luz do ambiente: a da cena mais o clarão de centenas de telas em volta
half3 RoomAmbient(float3 w, half3 n) { return SampleSH(n) * 0.6 + half3(0.150, 0.185, 0.225) * _RitualTech.x * (0.65 + 0.35 * n.y) * (0.8 + 0.2 * sin(_Time.y * 13 + w.x)) * (1 + 0.8 * _RitualTech.y); }
half4 RoomLit(SurfaceData s, float3 w, half3 n, half3 v, float4 pos)
{
    InputData d = (InputData)0; d.positionWS = w; d.positionCS = pos; d.normalWS = n; d.viewDirectionWS = v; d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(pos); d.shadowMask = half4(1, 1, 1, 1); d.bakedGI = RoomAmbient(w, n);
    return half4(UniversalFragmentPBR(d, s).rgb, 1);
}
half3 RNorm(half4 packed, half k) { return UnpackNormalScale(packed, k); }

// ---- as TVs: o que é de cada uma vem na cor do vértice (r semente, g distância do centro, b tom, a 0 = queimada)
float TvOn(float4 c, float on, float stagger, float rage, float pull)
{
    float t = _Time.y + c.r * 61, late = (c.g * 0.65 + frac(c.r * 7.7) * 0.35) * stagger, o = saturate((on * (1 + 1.6 * stagger) - late * 1.6) * lerp(1, 3, stagger)) * step(0.5, c.a);
    return o * (1 - step(0.93 - 0.10 * pull, RN1(t * 1.7 + 3)) * 0.85 * (1 - rage));   // falham de vez em quando
}
half3 TvTone(float4 c, half3 tint) { return lerp(tint, c.b < 0.34 ? half3(0.72, 0.86, 1) : c.b < 0.67 ? half3(0.92, 0.95, 0.94) : half3(0.80, 1, 0.90), 0.6); }
float TvLevel(float4 c) { return lerp(0.55, 1.22, frac(c.r * 13.7)); }   // nenhum tubo tem a idade do outro
#endif
