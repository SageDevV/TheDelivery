// A força nunca cobre o olho dele: tudo o que passaria entre a câmera e _Keep.xyz é empurrado para fora de um cone de raio _Keep.w.
float3 Away(float3 p)
{
    if (_Keep.w <= 0) return p; float3 o = _WorldSpaceCameraPos, l = _Keep.xyz - o; float s = dot(p - o, l) / max(dot(l, l), 1e-4); if (s < 0.03 || s > 1.06) return p;
    float3 q = p - (o + l * s); float m = max(length(q), 1e-4), r = _Keep.w * s; return p + q / m * (sqrt(m * m + r * r) - m) * smoothstep(1.06, 0.96, s);
}
