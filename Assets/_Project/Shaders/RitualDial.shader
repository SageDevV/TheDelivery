// O que brilha nos aparelhos da ordem: _Kind 0 válvula, 1 osciloscópio, 2 ponteiro, 3 lâmpada-piloto. A semente sai da posição no rack.
// Globais do NightmareRitualTech: _RitualTech (ligado, fúria, puxão, sinal), _RitualHeat (as válvulas esquentam e esfriam devagar).
Shader "TheDelivery/RitualDial"
{
    Properties { _Kind("Tipo", Float) = 0 _Gain("Brilho", Float) = 1 [NoScaleOffset] _Sigil("O Receptor", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) float _Kind, _Gain; CBUFFER_END
        TEXTURE2D(_Sigil); SAMPLER(sampler_Sigil); float4 _RitualTech; float _RitualHeat;
        struct A { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 w : TEXCOORD2; float3 o : TEXCOORD3; };
        V vert(A a) { V o; o.w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(o.w); o.uv = a.uv; o.n = TransformObjectToWorldNormal(a.n); o.o = a.p; return o; }
        float H(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        float N(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(H(float2(i, 7.1)), H(float2(i + 1, 7.1)), f); }
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float Seg(float2 p, float2 a, float2 b, float w, float aa) { float2 q = p - a, r = b - a; return 1 - smoothstep(w - aa, w + aa, length(q - r * saturate(dot(q, r) / dot(r, r)))); }
            half4 f(V i) : SV_Target
            {
                float3 org = TransformObjectToWorld(float3(0, 0, 0)), v = normalize(_WorldSpaceCameraPos - i.w), n = normalize(i.n); float unit = frac(org.x * 0.713 + org.z * 0.371) * 40, on = _RitualTech.x, rage = _RitualTech.y, pull = _RitualTech.z, sig = _RitualTech.w, t = _Time.y, face = saturate(dot(n, v)); float2 uv = i.uv; half3 c = 0;
                if (_Kind < 0.5)
                {   // vidro escuro; dentro, a placa cinza com o filamento laranja nas frestas; em cima, o espelho do getter; na fúria, o gás fica azul
                    float s = unit + round(i.o.x / 0.08) * 3.1, h = uv.y, hot = _RitualHeat * (0.82 + 0.18 * N(t * 9 + s)) * (1 + 0.5 * rage * N(t * 21 + s)); float plate = smoothstep(0.10, 0.14, h) * smoothstep(0.76, 0.72, h), slot = pow(saturate(face), 3) * (0.35 + 0.65 * step(0.42, frac(h * 9 + 0.2)));
                    c = half3(1, 0.30, 0.055) * hot * (plate * (0.10 + 1.7 * slot * smoothstep(0.80, 0.98, face)) + 1.5 * exp(-pow((h - 0.10) / 0.05, 2)) * face + 0.55 * exp(-pow((h - 0.76) / 0.035, 2)) * face) + half3(1, 0.36, 0.10) * hot * 0.05;
                    c += half3(0.16, 0.30, 1) * max(rage, pull * 0.8) * on * (0.25 + 0.9 * N(t * 17 + s * 2)) * plate * (0.25 + 0.75 * pow(1 - face, 1.5)); float g = smoothstep(0.80, 0.90, h); c = lerp(c, half3(0.030, 0.032, 0.036) * (1 + 3 * pow(face, 6)), g * 0.8); c += pow(1 - face, 4) * half3(0.10, 0.12, 0.15) * 0.5 + 0.004;
                }
                else if (_Kind < 1.5)
                {   // o traço verde: quase liso, com um batimento; na fúria enlouquece; quando o sinal chega, desenha o Receptor
                    float2 p = uv * 2 - 1; float r = length(p), aa = max(fwidth(p.x), 0.004); float2 gr = abs(frac(uv * 8) - 0.5); float grid = (1 - smoothstep(0.46, 0.46 + fwidth(uv.x) * 8 + 0.02, 0.5 - min(gr.x, gr.y) + 0.44)) ; grid = smoothstep(0.47, 0.5, max(gr.x, gr.y)) * 0.05;
                    float sweep = frac(t * 0.55 + unit), beat = exp(-pow((frac(p.x * 0.5 + 0.5 - 0.28) - 0.25) / 0.028, 2)) * 0.55 - exp(-pow((frac(p.x * 0.5 + 0.5 - 0.28) - 0.31) / 0.030, 2)) * 0.30; float y = beat * (0.7 + 0.3 * N(t * 2 + unit)) + (H(float2(floor(p.x * 70), floor(t * 30) + unit)) - 0.5) * (0.05 + 0.10 * sig + 1.1 * rage) * (0.4 + 0.6 * N(p.x * 6 + t * 9));
                    float amp = pull * 0.6 * sin(p.x * 22 + t * 40) * (1 - p.x * p.x); y += amp; float w = 0.016 + aa, line_ = exp(-pow((p.y - y * 0.62) / w, 2)) + 0.22 * exp(-pow((p.y - y * 0.62) / (w * 5), 2)); float trail = 0.35 + 0.65 * pow(frac(p.x * 0.5 + 0.5 - sweep), 1.4) ; trail = 0.35 + 0.65 * (1 - frac(sweep - (p.x * 0.5 + 0.5)));
                    float show = saturate(max(step(0.93, H(float2(floor(t * 5), unit))) * step(0.15, sig), step(0.55, H(float2(floor(t * 7), unit + 3))) * rage)); float sg = SAMPLE_TEXTURE2D(_Sigil, sampler_Sigil, (uv + (H(float2(floor(uv.y * 40), floor(t * 30))) - 0.5) * 0.03 * (rage + 0.3) - 0.5) / 0.92 + 0.5).r;
                    float img = lerp(line_ * trail, sg * 1.3, show); c = (half3(0.10, 1, 0.42) * img * 1.25 + half3(0.35, 1, 0.65) * grid) * on + half3(0.006, 0.020, 0.012) * (0.4 + on); c *= smoothstep(1.0, 0.94, r) * (1 - 0.35 * r * r); c += pow(1 - face, 3) * 0.04;
                }
                else if (_Kind < 2.5)
                {   // mostrador de papel encardido, luz fraca por trás, ponteiro preto; na fúria o ponteiro bate no fim da escala
                    float s = unit + round(i.o.x / 0.15) * 5.3, k = lerp(0.16 + 0.22 * N(t * 0.7 + s) + 0.05 * N(t * 11 + s), 0.45 + 0.45 * N(t * 5 + s), pull); k = lerp(k, 1.02 - 0.10 * N(t * 19 + s) * step(0.4, N(t * 3 + s)), rage) * saturate(on * 1.2); float a = lerp(-0.86, 0.86, saturate(k)); float2 p = float2((uv.x - 0.5) * 1.333, uv.y) - float2(0, 0.10); float r = length(p), an = atan2(p.x, p.y), aa = max(fwidth(p.x), fwidth(p.y)) + 0.002;
                    float arc = (1 - smoothstep(0.004, 0.004 + aa, abs(r - 0.60))) * step(abs(an), 0.90), tk = frac((an + 0.86) / 0.172 + 0.5) - 0.5; float ticks = (1 - smoothstep(0.006, 0.006 + aa, abs(tk) * 0.172 * r)) * step(0.60, r) * step(r, 0.69) * step(abs(an), 0.88), red = (1 - smoothstep(0.016, 0.016 + aa, abs(r - 0.635))) * step(0.44, an) * step(an, 0.86);
                    half3 pap = half3(0.60, 0.50, 0.33) * (0.80 + 0.25 * N(uv.x * 9 + s) * N(uv.y * 7 + s)) * (1 - 0.35 * dot(uv - 0.5, uv - 0.5) * 2); pap = lerp(pap, half3(0.45, 0.03, 0.02), red); pap *= 1 - 0.9 * max(arc, ticks); float nd = Seg(p, float2(0, 0), float2(sin(a), cos(a)) * 0.66, 0.007, aa); pap *= 1 - 0.95 * max(nd, 1 - smoothstep(0.075, 0.075 + aa, r)); c = pap * (0.012 + 0.34 * on * (0.55 + 0.45 * uv.y) * (1 + 0.6 * rage * N(t * 23 + s)));
                }
                else { float s = floor(i.o.y * 7) + unit, b = lerp(0.75 + 0.25 * step(0.5, frac(t * 0.6 + s * 0.37)), step(0.4, H(float2(floor(t * 11), s))), rage); c = half3(1, 0.045, 0.02) * (0.03 + 1.5 * on * b * (0.35 + 0.65 * face)) + pow(1 - face, 3) * 0.05; }
                return half4(max(c, 0) * _Gain, 1);
            }
            ENDHLSL }
        Pass { Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half f(V i) : SV_Target { return i.pos.z; }
            ENDHLSL }
        Pass { Name "DepthNormals" Tags { "LightMode" = "DepthNormals" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL }
    }
}
