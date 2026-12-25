// Lente do ritual, tela inteira, depois da névoa e antes do pós: o ar que ondula do dedo até ela (anéis, feixe, casulo), a visão que vira
// chuvisco e a TV que desliga (linha, ponto, preto). Coordenadas de tela com o lado da altura = 1. Escrito pelo NightmareRitual.
Shader "Hidden/TheDelivery/RitualLens"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" } ZWrite Off ZTest Always Cull Off Blend Off
        Pass { Name "RitualLens" HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _Ring[6], _RingK[6], _BeamAB, _BeamK, _Field, _FieldK; float _Static, _Shut, _Black, _Seed2, _SigilK, _Burn; TEXTURE2D(_Sigil); SAMPLER(sampler_Sigil);
            float H(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float N2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
            float N1(float x) { return N2(float2(x, 3.7)); }
            half3 S(float2 u) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(u), 0).rgb; }
            half4 f(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord; float t = _Time.y, asp = _BlitTexture_TexelSize.z * _BlitTexture_TexelSize.y; float2 p = float2(uv.x * asp, uv.y), off = 0; float split = 0, dark = 0; float eye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                for (int k = 0; k < 6; k++) { float s = _Ring[k].w; if (s <= 0) continue; float2 d = p - _Ring[k].xy; float l = length(d) + 1e-4, x = (l - _Ring[k].z) / _RingK[k].x, e = exp(-x * x) * s * smoothstep(_RingK[k].y - 1.4, _RingK[k].y - 0.5, eye); off -= d / l * e * x * 1.6; split += e * 0.35; dark += e * 1.6; }
                if (_BeamK.x > 0) { float2 a = _BeamAB.xy, b = _BeamAB.zw - a; float L = length(b) + 1e-4, u = saturate(dot(p - a, b) / (L * L)); float2 q = p - a - b * u; float w = _BeamK.y * (0.6 + 0.8 * u), e = exp(-dot(q, q) / (w * w)) * _BeamK.x * smoothstep(lerp(_BeamK.z, _BeamK.w, u) - 1.2, lerp(_BeamK.z, _BeamK.w, u) - 0.3, eye); float r = sin(u * L * 60 - t * 34) * 0.6 + sin(u * L * 27 - t * 21 + 2) * 0.4; off += normalize(b) * r * e * 0.020 + float2(-b.y, b.x) / L * (N2(p * 13 + t * 5) - 0.5) * e * 0.030; split += e * 0.012; dark += e * 0.25; }
                if (_Field.w > 0) { float2 d = (p - _Field.xy) / float2(0.62, 1); float l = length(d) / _Field.z, e = exp(-l * l * 1.5) * _Field.w * smoothstep(_FieldK.x - 1.4, _FieldK.x - 0.6, eye); float2 n = float2(N2(p * 11 + float2(0, -t * 3.1)), N2(p * 11 + float2(7, t * 2.7))) - 0.5; off += n * e * 0.042 + d / (l * _Field.z + 0.02) * sin(l * 9 - t * 13) * e * 0.006; split += e * 0.006; dark += e * 0.30 * smoothstep(0.55, 0.95, l) * smoothstep(1.7, 0.95, l); }
                // a visão dela vira sinal ruim: linhas que escapam, blocos, rolagem
                float st = _Static, fr = floor(t * 24); float line_ = N1(uv.y * 34 + fr * 3.1), band = smoothstep(0.80 - 0.45 * st, 1, N1(uv.y * 4 - t * 2.3)); off.x += st * ((line_ - 0.5) * (0.010 + 0.10 * st * st) + band * 0.16 * st * (H(float2(fr, 1)) - 0.4)); off.y += smoothstep(0.55, 1, st) * 0.05 * (N1(t * 3) - 0.5); split += st * (0.004 + 0.016 * st);
                // desligar: a imagem fecha numa linha e a linha num ponto
                float sh = _Shut, vy = max(1 - smoothstep(0, 0.45, sh), 0.004), vx = 1 - smoothstep(0.42, 0.92, sh); float2 c = (uv - 0.5) / float2(max(vx, 0.002), vy); float inside = step(abs(c.x), 0.5) * step(abs(c.y), 0.5); uv = lerp(uv, c + 0.5, step(1e-4, sh));
                uv += float2(off.x / asp, off.y); float2 cd = (uv - 0.5) * split; half3 col = half3(S(uv + cd + float2(split * 0.5, 0)).r, S(uv).g, S(uv - cd - float2(split * 0.5, 0)).b); col *= saturate(1 - dark * 0.55);
                float px = lerp(300, 190, st); float2 g = floor(float2((uv.x + (line_ - 0.5) * 0.02) * px * asp, uv.y * px)); float n = H(g + float2(fr * 17.3, fr * 9.1)), nb = H(floor(g * float2(0.14, 1)) + fr * 5.7), s = pow(lerp(n, nb, 0.34), 1.5); s *= 0.70 + 0.65 * N1(uv.y * 3 - t * 3.7); s *= 0.84 + 0.16 * sin(uv.y * px * 6.2832);
                float cover = saturate(st * 1.25 - 0.25 + (st > 0 ? (band * 0.8 + step(1 - 0.55 * st, nb) * 0.35) * st : 0)) * step(1e-3, st); float flash = st * step(0.90, H(float2(floor(t * 13), 5))) * 0.35;
                col = lerp(col, half3(0.86, 0.94, 1) * (s * lerp(0.75, 1.55, st) + flash), cover); col += half3(0.9, 0.96, 1) * step(1e-4, sh) * lerp(0, 3.2, smoothstep(0.1, 0.5, sh)); 
                // o Receptor: dois quadros dentro do chuvisco dela e, no preto, queimado no fósforo do tubo depois que tudo se apaga
                if (_SigilK > 0) { float2 q = float2((i.texcoord.x - 0.5) * asp + (N1(i.texcoord.y * 210 + fr * 7.7) - 0.5) * 0.030 + (N1(i.texcoord.y * 9 + fr * 5.1) - 0.5) * 0.045 * step(0.62, N1(i.texcoord.y * 5 + fr * 2.3)), i.texcoord.y - 0.5) / 0.86 + 0.5; float sg = SAMPLE_TEXTURE2D_LOD(_Sigil, sampler_Sigil, q, 0).r; col = lerp(col, half3(0.86, 0.94, 1) * (s * 0.42 + sg * (0.35 + 1.15 * n) * (0.65 + 0.35 * step(0.35, nb))), _SigilK * 0.92); }
                col *= lerp(1, inside, step(1e-4, sh)) * (1 - _Black);
                if (_Burn > 0) { float2 q = float2((i.texcoord.x - 0.5) * asp, i.texcoord.y - 0.5) / 0.52 + 0.5; float sg = SAMPLE_TEXTURE2D_LOD(_Sigil, sampler_Sigil, q, 0).r * 0.75 + SAMPLE_TEXTURE2D_LOD(_Sigil, sampler_Sigil, q, 4).r * 0.35; col += half3(0.40, 0.72, 0.78) * sg * _Burn * (0.88 + 0.12 * sin(i.texcoord.y * 900)); }
                return half4(col, 1);
            }
            ENDHLSL }
    }
}
