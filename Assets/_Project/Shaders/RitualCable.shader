// Cabos da sala do ritual (NightmareWires): borracha, pano trançado, cobre, corda de amarrar e fita magnética numa malha só.
// Cor do vértice = cor do material, a = pano (trama). uv: x volta do cabo, y metros até a ponta. uv2: x lisura, y metal, z conduz o sinal, w semente.
// A estática corre pelos cabos em direção ao símbolo. Globais do NightmareRitualTech: _RitualTech (ligado, fúria, puxão, sinal).
Shader "TheDelivery/RitualCable"
{
    Properties { _Signal("Cor do sinal", Color) = (0.62, 0.80, 1, 1) _Power("Força do sinal", Float) = 3.2 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _Signal; float _Power; CBUFFER_END
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include_with_pragmas "RitualKeywords.hlsl"
            #include "RitualRoom.hlsl"
            struct A { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 k : TEXCOORD1; half4 c : COLOR; float4 t : TANGENT; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 k : TEXCOORD3; half4 c : COLOR; half4 t : TEXCOORD4; };
            V vert(A a) { V o; o.w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(a.n); o.t = half4(TransformObjectToWorldDir(a.t.xyz), a.t.w); o.uv = a.uv; o.k = a.k; o.c = a.c; return o; }
            half4 f(V i) : SV_Target
            {
                half3 nw = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.w), ax = normalize(i.t.xyz), side = cross(nw, ax); float seed = i.k.w, r = max(i.t.w, 0.0015), cloth = i.c.a;
                // trama do pano: fios em duas diagonais, do tamanho certo para a grossura do cabo; some à distância em vez de cintilar
                float thr = max(6, round(r * 6.2832 / 0.0024)); float2 w = float2(i.uv.x * thr, i.uv.y / 0.0048); float2 a = float2(w.x + w.y, w.x - w.y); float fade = 1 - saturate(max(fwidth(a.x), fwidth(a.y)) * 1.5 - 0.35); float2 b = float2(sin(a.x * 6.2832), sin(a.y * 6.2832)); float over = step(0, sin(w.x * 6.2832) * sin(w.y * 6.2832)), weave = lerp(0.5, lerp(abs(b.x), abs(b.y), over), fade * cloth);
                half3 bump = (side * b.y + ax * b.x) * 0.38 * fade * cloth;
                // borracha: riscos ao longo, marcas de aperto, a costura do molde
                float sc = RN(float2(i.uv.x * 26 + seed * 91, i.uv.y * 7)) * 0.6 + RN(float2(i.uv.x * 60, i.uv.y * 130) + seed * 17) * 0.4; bump += (side * (RN(float2(i.uv.x * 40 + seed * 91, i.uv.y * 9)) - 0.5) + ax * (RN(float2(i.uv.x * 5, i.uv.y * 160 + seed * 40)) - 0.5)) * 0.10 * (1 - cloth); half3 g = nw; nw = normalize(nw + bump);
                float dirt = RN(i.w.xz * 9 + i.w.y * 7 + seed * 5) * 0.5 + RN(i.w.xz * 31 + i.w.y * 23) * 0.3 + RN(i.w.xz * 140 + i.w.y * 90) * 0.2, dust = saturate(g.y * 1.35 - 0.20) * smoothstep(0.30, 0.78, dirt);
                half3 col = i.c.rgb * lerp(0.82 + 0.36 * sc, 0.45 + 1.0 * weave, cloth) * (0.74 + 0.52 * dirt); col = lerp(col, half3(0.095, 0.088, 0.078) * (0.8 + 0.4 * sc), dust * 0.62);
                SurfaceData s = (SurfaceData)0; s.albedo = col; s.metallic = i.k.y * (1 - dust * 0.8); s.smoothness = i.k.x * (1 - dust * 0.65) * (0.70 + 0.55 * sc); s.occlusion = lerp(1, 0.55 + 0.45 * weave, cloth * fade) * saturate(0.62 + 0.38 * (g.y + 1)); s.alpha = 1;
                // o sinal: a luz corre por dentro do isolamento, com cabeça viva e cauda que some; sem fúria, um pulso raro e fraco
                float on = _RitualTech.x, rage = _RitualTech.y, sig = _RitualTech.w, t = _Time.y, run = i.uv.y + t * lerp(1.6, 7.0, sig) * (0.8 + 0.4 * seed), gap = lerp(9.0, 1.5, sig), x = frac(run / gap + seed * 7.3) * gap, len = lerp(0.42, 0.85, sig), pk = exp(-x / len * 3.4) * smoothstep(0, 0.05, x);
                float crackle = 0.55 + 0.45 * RN(float2(i.uv.y * 34 + t * 23, seed * 91 + floor(t * 24))), live = step(1 - lerp(0.45, 0.92, sig), frac(seed * 13.7)), e = i.k.z * live * (pk * crackle * 0.95 + rage * 0.05 * crackle) * sig * on;
                half core = 0.45 + 0.55 * pow(saturate(dot(nw, v)), 1.5); s.emission = _Signal.rgb * e * _Power * core * lerp(1, 0.55 + 0.9 * (1 - weave), cloth * fade); return RoomLit(s, i.w, nw, v, i.pos);
            }
            ENDHLSL }
        Pass { Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 HLSLPROGRAM
            #define RITUAL_SHADOW 1
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "RitualPasses.hlsl"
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
