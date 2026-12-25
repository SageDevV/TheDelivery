// Telas de TV de tubo com chuvisco (final do pesadelo). As TVs vão em malhas combinadas (NightmareTvWall): UV 0-1 no vidro e a cor do
// vértice traz o que é de cada uma (r semente, g distância do centro, b tom, a 0 = queimada). _On 1 ligada, 0 apagada (o ponto que encolhe).
// O grão é fino e contínuo em qualquer distância; de perto aparecem as linhas e o fósforo; por cima, o vidro abaulado reflete a sala.
Shader "TheDelivery/TvStatic"
{
    Properties { _On("Ligada", Range(0,1)) = 1 _Gain("Brilho", Float) = 1.5 _Stagger("Ligam em onda", Range(0,1)) = 1 _Rage("Fúria", Range(0,1)) = 0 _Pull("Imagem puxada", Range(0,1)) = 0 _PulseO("Centro do pulso", Vector) = (0,0,0,0) _PulseR("Raio do pulso", Float) = -10 _PulseK("Força do pulso", Float) = 0 _Tint("Tom", Color) = (0.80, 0.90, 1, 1) [NoScaleOffset] _Sigil("O Receptor", 2D) = "black" {} _Glass("Reflexo no vidro", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) float _On, _Gain, _Stagger, _Rage, _Pull, _PulseR, _PulseK, _Glass; float4 _PulseO; half4 _Tint; CBUFFER_END
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include_with_pragmas "RitualKeywords.hlsl"
            #include "RitualRoom.hlsl"
            TEXTURE2D(_Sigil); SAMPLER(sampler_Sigil);
            struct A { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 w : TEXCOORD2; nointerpolation float4 c : TEXCOORD3; };
            V vert(A a) { V o; o.w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(o.w); o.uv = a.uv; o.n = TransformObjectToWorldNormal(a.n); o.c = a.c; return o; }
            // uma oitava do chuvisco: na vertical, linha por linha; na horizontal, a corrente sobe e desce (sem quadradinho)
            float Oct(float2 uv, float2 grid, float2 z) { float2 p = uv * grid; float r = floor(p.y), x = floor(p.x), u = frac(p.x); u = u * u * (3 - 2 * u); return lerp(RH(float2(x, r) + z), RH(float2(x + 1, r) + z), u); }
            half4 f(V i) : SV_Target
            {
                float seed = i.c.r * 61, t = _Time.y + seed, fr = floor(t * 30), on = TvOn(i.c, _On, _Stagger, _Rage, _Pull); float2 dq = max(fwidth(i.uv), 1e-5);
                float2 uv = i.uv; float open = saturate(on * 1.02); uv = (uv - 0.5) / max(float2(saturate(open * 3), saturate(open * open * 1.4)), 0.012) + 0.5; float inside = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1);
                float wild = max(_Pull, _Rage); uv.x += _Pull * (0.22 * sin(uv.y * 5 + t * 9) + 0.30 * (uv.y - 0.5)) + _Rage * 0.10 * (RN1(uv.y * 14 + fr) - 0.5);
                float roll = frac(uv.y + t * (0.09 + 1.3 * wild * frac(i.c.r * 3.3))), tear = smoothstep(0.965 - 0.25 * wild, 1, RN1(uv.y * 5 + t * 3.1)) * (0.05 + 0.35 * wild) + (RN1(uv.y * 90 + fr) - 0.5) * (0.010 + 0.05 * wild);
                float2 grid = lerp(float2(360, 330), float2(230, 210), _Rage), pp = 1 / (dq * grid); float lod = log2(max(1, max(1.9 / pp.x, 1.30 / pp.y))), l0 = floor(lod), lf = lod - l0; float2 su0 = float2(uv.x + tear, uv.y), z = float2(fr * 17.3, fr * 9.1) + seed;
                float n = lerp(Oct(su0, grid * exp2(-l0), z), Oct(su0, grid * exp2(-l0 - 1), z + 31), lf); n = (n - 0.5) / sqrt((1 - lf) * (1 - lf) + lf * lf) * 1.12 + 0.5;   // duas oitavas vizinhas, contraste constante: o grão não pula nem vira mosaico
                float n2 = Oct(su0, grid * exp2(-l0) * float2(0.16, 1), z + 57), s = pow(saturate(lerp(n, n2, 0.26)), lerp(2.7, 2.0, _Rage)) * 1.62; s = lerp(s, 0.37, saturate((lod - 3.0) / 1.6) * 0.8);
                s *= 0.62 + 0.55 * RN1(uv.y * 3 - t * 1.7) + 0.35 * smoothstep(0.80, 0.98, roll) - 0.40 * smoothstep(0.02, 0.10, roll) * smoothstep(0.22, 0.10, roll); s *= lerp(TvLevel(i.c), 1, _Rage * 0.6);
                // o Receptor no chuvisco: na calma, um lampejo raro numa TV qualquer (dois ou três quadros); no ritual, aparece por onde o pulso passa
                float wave = _PulseK * exp(-pow((distance(i.w, _PulseO.xyz) - _PulseR) / 1.9, 2)), slot = floor(t * 7), show = max(step(0.9955, RH(float2(slot, i.c.r * 77))), step(1.05 - 0.62 * _Rage, RH(float2(floor(t * 3.1), i.c.r * 53))) * _Rage) + saturate(wave * 1.3 - 0.25) * step(0.30, frac(i.c.r * 23.1)); show = saturate(show) * (0.75 + 0.25 * RH(float2(fr, seed)));
                float2 su = float2(lerp(i.uv.x, uv.x, 0.12) + (RN1(uv.y * 90 + fr) - 0.5) * 0.013 + (tear > 0.16 ? (tear - 0.16) * 0.5 : 0) + (RH(float2(slot, seed)) - 0.5) * 0.04 - 0.5, i.uv.y - 0.5); su = float2(su.x * 1.30, su.y) / 0.92 + 0.5; float sg = SAMPLE_TEXTURE2D_LOD(_Sigil, sampler_Sigil, su, log2(max(dq.x * 1.30, dq.y) * 1024 / 0.92) - 0.35).r; s = lerp(s, s * 0.07 + smoothstep(0.12, 0.62, sg) * (0.62 + 0.42 * n), show);
                // de perto: as linhas da varredura e os três fósforos
                float near = saturate(pp.y / 2.4 - 0.55); s *= lerp(1, 0.70 + 0.30 * sin(uv.y * grid.y * 6.2832), near); float2 c = abs(i.uv - 0.5) * 2; float vig = saturate((1 - pow(c.x, 9)) * (1 - pow(c.y, 9))) * (1 - 0.26 * dot(c, c) * 0.5);
                float px = 1 / (dq.x * 480), dots = saturate(px / 3.2 - 0.75); half3 phos = lerp(1, saturate(0.5 + 0.9 * cos(6.2832 * (i.uv.x * 480 + float3(0, 0.3333, 0.6667)))) * 1.75, dots * 0.8);
                float hum = 0.90 + 0.10 * RN1(t * 13), flash = _Rage * step(0.80 - 0.18 * _Rage, RH(float2(floor(t * 14), i.c.r * 91))) * 1.6, pulse = _PulseK * exp(-pow((distance(i.w, _PulseO.xyz) - _PulseR) / 1.5, 2));
                flash *= 1 - 0.92 * show; pulse *= 1 - 0.94 * show;   // o clarão não pode lavar a marca
                half3 col = TvTone(i.c, _Tint.rgb) * phos * (s * (1 + 1.5 * _Rage) + flash * (0.4 + 0.6 * s) + pulse * (0.35 + 0.65 * s)) * vig * hum * _Gain * inside * saturate(on * 6) * lerp(3, 1, open);
                // o vidro: cinza do fósforo, pó nos cantos, dedos marcados, a sala refletida na curva
                half3 v = GetWorldSpaceNormalizeViewDir(i.w), g = normalize(i.n); half nv = saturate(dot(g, v)), fres = 0.045 + 0.955 * pow(1 - nv, 5); float2 gu = i.uv * float2(1.3, 1) + i.c.r * 37; half smear = smoothstep(0.52, 0.80, RF(float2(gu.x * 7 + gu.y * 2.5, gu.y * 2.2 - gu.x))), dust = saturate(0.16 + 0.60 * pow(max(c.x, c.y), 5) + 0.20 * smear + 0.10 * (RN(gu * 230) - 0.4));
                half3 env = GlossyEnvironmentReflection(reflect(-v, g), i.w, 0.07 + 0.42 * smear + 0.18 * dust, 1.0h, GetNormalizedScreenSpaceUV(i.pos)); half3 amb = RoomAmbient(i.w, g);
                col = col * (1 - fres) * (1 - 0.30 * dust) + env * fres * (1.5 - 0.6 * dust) * _Glass + amb * (half3(0.030, 0.034, 0.033) + 0.075 * dust); return half4(col, 1);
            }
            ENDHLSL }
        Pass { Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #include "RitualPasses.hlsl"
            ENDHLSL }
        Pass { Name "DepthNormals" Tags { "LightMode" = "DepthNormals" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragNormal
            #include "RitualPasses.hlsl"
            ENDHLSL }
    }
}
