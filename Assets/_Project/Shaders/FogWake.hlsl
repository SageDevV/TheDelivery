#ifndef THEDELIVERY_FOG_WAKE_INCLUDED
#define THEDELIVERY_FOG_WAKE_INCLUDED

// RASTRO NA NÉVOA (2026-12-18, branch neblina-volumetrica). Quem anda pela névoa (FogWakeSource: a Clear, a criatura)
// é pintado pelo FogWakeField num MAPA visto de cima (_FogWakeMap, ver FogWakeMap.shader) que acompanha a câmera:
// R = quanto abrir, GB = arrasto do ruído (m). Os dois plugins leem o mapa com UMA amostra por passo do raio:
//  - rastejante (Pure, patch "TheDelivery" no PureVolumetricFogCommon.hlsl): abre o corredor, amontoa névoa na borda
//    (onde o mapa está pela metade — também enquanto fecha: a névoa voltando fica mais grossa) e arrasta o ruído;
//  - iluminada (URP Volumetric Fog, patch no VolumetricFog.hlsl): só abre, na altura das pernas.
// Sem mapa (_FogWakeMapRect.w = 0, o padrão em todas as cenas) nada muda.

TEXTURE2D(_FogWakeMap);
SAMPLER(sampler_FogWakeMap);
float4 _FogWakeMapRect;   // xy: origem xz (m), z: 1/tamanho (1/m), w: 1 = ligado
float _FogWakeFloorY;     // y dos pés de quem está sendo seguido (para a altura)
// compatibilidade com o patch do Pure (o limite de altura usa este nome)
#define _FogWakeCount (_FogWakeMapRect.w)

float4 FogWakeRead(float3 positionWS)
{
    if (_FogWakeMapRect.w < 0.5) return 0.0;
    if (abs(positionWS.y - _FogWakeFloorY) > 3.0) return 0.0;        // outro andar
    float2 uv = (positionWS.xz - _FogWakeMapRect.xy) * _FogWakeMapRect.z;
    if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) return 0.0;
    return SAMPLE_TEXTURE2D_LOD(_FogWakeMap, sampler_FogWakeMap, uv, 0.0);
}

// rastejante: disp (xz) para LER o ruído; carve 0..1 quanto abrir; rim 0..1 quanto amontoar
void FogWakeSample(float3 positionWS, out float2 disp, out float carve, out float rim)
{
    float4 m = FogWakeRead(positionWS);
    disp = m.gb;
    // fica totalmente aberto até o mapa cair a ~45% e então fecha (o mapa perde R de forma linear)
    carve = smoothstep(0.0, 0.45, m.r);
    rim = saturate(m.a) * (1.0 - carve);
}

// iluminada: fator da densidade (1 = sem rastro), na altura das pernas
float FogWakeLitFactor(float3 positionWS)
{
    if (_FogWakeMapRect.w < 0.5) return 1.0;
    float h = positionWS.y - _FogWakeFloorY;
    if (h < -0.5 || h > 2.0) return 1.0;
    float carve = smoothstep(0.0, 0.45, FogWakeRead(positionWS).r);
    return 1.0 - 0.9 * carve * (1.0 - smoothstep(0.8, 2.0, h));
}

#endif
