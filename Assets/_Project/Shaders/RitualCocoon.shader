// O Casulo: fita magnética, conectores e membrana. O óxido da fita deixa passar luz vermelha: quem acende é o que está DENTRO, e dentro só há luz (nenhum corpo).
// UV0 = (través, metros ao longo), UV1 = (volta, altura) para o mapa de camadas, UV2 = (tipo + oclusão, camada), UV3 = (soltura, semente). Quem manda é o NightmareCocoon (_Beat, _CocoonIn).
Shader "TheDelivery/RitualCocoon"
{
    Properties
    {
        [NoScaleOffset] _Cover("Camadas (R) e altura (G)", 2D) = "black" {}
        [HDR] _Glow("Vermelho claro (pele fina)", Color) = (1, 0.085, 0.068, 1) [HDR] _Deep("Vermelho fundo (muita fita)", Color) = (0.42, 0.006, 0.003, 1)
        _Power("Força da luz", Float) = 7.5 _Layers("Quanto cada camada segura", Float) = 0.27 _Length("Altura do casulo", Float) = 3.1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _Glow, _Deep; float _Power, _Layers, _Length; CBUFFER_END
        TEXTURE2D(_Cover); SAMPLER(sampler_Cover);
        float4 _Beat;              // x força do pulso, y idade do pulso (s), z respiração 0..1, w brasa constante
        float4x4 _CocoonIn;   // do mundo para o casulo: origem no nó de cima, y para cima
        struct A { float3 p : POSITION; float3 n : NORMAL; float2 u0 : TEXCOORD0; float2 u1 : TEXCOORD1; float2 u2 : TEXCOORD2; float2 u3 : TEXCOORD3; };
        /// respira (só encolhe: os cabos ficam por fora) e as pontas soltas balançam
        void Move(inout A a)
        {
            float k = floor(a.u2.x); float3 n = a.n; float h = a.u1.y, wave = saturate(_Beat.z - 0.10 * sin(h * 7 + 1)); if (k < 2.5 && a.u3.x < 0.001) a.p -= n * 0.011 * (1 - wave) * smoothstep(0.04, 0.2, h);
            if (a.u3.x > 0.001) { float t = _Time.y, s = a.u3.y * 40, m = a.u3.x; a.p += float3(sin(t * 0.9 + s) + 0.4 * sin(t * 2.3 + s * 3), sin(t * 1.3 + s) * 0.15, cos(t * 0.75 + s * 2) + 0.4 * sin(t * 1.9 + s)) * m * (0.020 + 0.030 * _Beat.x * exp(-_Beat.y * 3)); }
        }
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include_with_pragmas "RitualKeywords.hlsl"
            #include "RitualRoom.hlsl"
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; float4 a : TEXCOORD2; float4 b : TEXCOORD3; };
            V vert(A a) { V o; Move(a); o.w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(a.n); o.a = float4(a.u0, a.u1); o.b = float4(a.u2, a.u3); return o; }

            /// um pulso que desce do nó de cima até a ponta
            float Pulse(float h) { float t = _Beat.y - h * 0.30; return t < 0 ? 0 : (1 - exp(-t * 16)) * (exp(-t * 2.5) + 0.45 * exp(-pow((t - 0.42) * 7, 2))); }

            half4 f(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 v = GetWorldSpaceNormalizeViewDir(i.w), n = normalize(i.n); float kind = floor(i.b.x), ao = saturate((frac(i.b.x) - 0.05) / 0.9), seed = i.b.w; if (dot(n, v) < 0) n = -n; half3 g = n;
                float3 q = mul(_CocoonIn, float4(i.w, 1)).xyz; SurfaceData s = (SurfaceData)0; s.alpha = 1; half3 col = 0.02, emi = 0; half sm = 0.5, me = 0; float2 u = i.a.xy; float h = saturate(-q.y / _Length);
                float dirt = RN3(q * 17) * 0.55 + RN3(q * 61) * 0.45, wet = smoothstep(0.56, 0.74, RN3(q * float3(5.5, 1.7, 5.5) + 3.3) + 0.16 * smoothstep(0.55, 1, h));   // o que escorreu de cima
                if (kind < 2.5 || abs(kind - 7) < 0.5)
                {
                    float fw = max(length(ddx(q)), length(ddy(q))); float2 cov = SAMPLE_TEXTURE2D_LOD(_Cover, sampler_Cover, float2(atan2(-q.z, -q.x) / 6.2832, h), log2(max(fw / 0.0015, 1))).rg; float n0 = cov.r * 16, over = saturate((cov.g - i.b.y) * 7);
                    if (kind < 0.5)
                    {   // a membrana: úmida, com veias
                        float3 m = q + (RN3(q * 9) - 0.5) * 0.10; float ve = abs(RN3(m * float3(11, 6, 11)) - 0.5) * 2, fine = abs(RN3(m * float3(34, 21, 34) + 9) - 0.5) * 2; float vein = 1 - smoothstep(0.02, 0.13, ve) * 0.75 - smoothstep(0.02, 0.16, fine) * 0.25;
                        col = lerp(half3(0.105, 0.030, 0.024), half3(0.035, 0.006, 0.008), vein) * (0.7 + 0.6 * dirt); sm = 0.80; n = normalize(n + (half3(RN3(q * 90), RN3(q * 90 + 7), RN3(q * 90 + 19)) - 0.5) * 0.45); ao = 0.45; over *= 0.6; emi = 1 - 0.72 * vein;
                    }
                    else
                    {   // a fita: riscos finíssimos ao longo, amassados, a borda gasta
                        float x = u.x, y = u.y, sc = RN(float2(x * 90 + seed * 311, y * 2.3)) * 0.6 + RN(float2(x * 260 + seed * 77, y * 5)) * 0.4, wr = RN(float2(x * 2 + seed * 40, y * 26)), cr = RN(float2(x * 5 + seed * 91, y * 95)); float edge = 1 - smoothstep(0.0, 0.07, min(x, 1 - x)); half3 ax = normalize(cross(n, ddy(i.w) * ddx(y) - ddx(i.w) * ddy(y)) + 1e-5), si = cross(n, ax);
                        float far = saturate(length(fwidth(i.w)) * 90); n = normalize(n + (si * ((sc - 0.5) * 0.30 + (x - 0.5) * 0.22) + ax * ((wr - 0.5) * 0.42 + (cr - 0.5) * 0.18)) * (1 - 0.75 * far)); bool ox = abs(kind - 1) < 0.5 || (kind > 6.5 && seed > 0.45); half3 c0 = ox ? half3(0.066, 0.031, 0.017) : half3(0.0125, 0.0115, 0.0110);
                        col = c0 * (0.70 + 0.55 * sc) * (0.8 + 0.4 * frac(seed * 17.3)); col = lerp(col, c0 * 2.6 + 0.012, edge * 0.55); sm = (ox ? 0.56 : 0.80) * (0.80 + 0.35 * sc) * (1 - 0.25 * edge); emi = (0.62 + 0.55 * sc) * (1 - 0.5 * edge) * (ox ? 1 : 0.55); if (kind > 6.5) emi = 0;
                    }
                    ao *= lerp(1, 0.22, over); float T = exp(-_Layers * max(0, n0 - (kind < 0.5 ? 0 : 0.4))) * (kind < 0.5 ? 1 : 0.78); if (kind > 6.5) T = 0;
                    // dentro: só luz, mais densa no meio e se movendo devagar, e o pulso descendo
                    float3 d = -mul((float3x3)_CocoonIn, v); d = normalize(d); float2 o2 = q.xz, dd = d.xz; float c2 = max(dot(dd, dd), 1e-4), tc = clamp(-dot(o2, dd) / c2, 0, 0.9); float core = 0.42 + 0.58 * exp(-dot(o2 + dd * tc, o2 + dd * tc) * 4), lit = 0.82 + 0.36 * (RN3((q + d * 0.35) * 2.4 + float3(0, _Time.y * 0.35, _Time.y * 0.12)) - 0.35), rim = 0.35 + 0.65 * saturate(dot(g, v) * 1.25);
                    float P = Pulse(h) * _Beat.x + _Beat.w * (0.75 + 0.25 * RN1(_Time.y * 2.1 + h * 3)), hiss = 0.88 + 0.24 * RN(float2(q.y * 210, floor(_Time.y * 30) * 3.7)) * saturate(_Beat.x); half3 tint = lerp(_Deep.rgb, _Glow.rgb, saturate(T * 1.15 * (0.55 + 0.6 * lit * core)));
                    emi = tint * (emi * T * P * _Power * (0.16 + 0.84 * core) * lit * rim * hiss * lerp(1, 0.35, over));
                    ao *= 1 - 0.6 * saturate(P); sm *= 1 - 0.30 * saturate(P);   // aceso por dentro, o reflexo de fora some
                    float dust = saturate(g.y * 1.3 - 0.15) * smoothstep(0.35, 0.8, dirt); col = lerp(col, half3(0.10, 0.093, 0.083), dust * 0.5); sm *= 1 - dust * 0.6; col = lerp(col, col * 0.35 + half3(0.030, 0.0015, 0.0015), wet * 0.8); sm = lerp(sm, 0.93, wet * 0.85);
                }
                else if (kind < 6.5)
                {
                    bool st = kind < 3.5, br = abs(kind - 4) < 0.5, po = abs(kind - 5) < 0.5; col = st ? half3(0.23, 0.225, 0.215) : br ? half3(0.46, 0.27, 0.095) : po ? half3(0.50, 0.47, 0.41) : half3(0.018, 0.017, 0.016); me = st || br ? 0.95 : 0; sm = st ? 0.52 : br ? 0.60 : po ? 0.88 : 0.40;
                    float ru = smoothstep(0.52, 0.72, dirt + (st ? 0.10 : 0)); half3 stain = st ? half3(0.080, 0.032, 0.013) : br ? half3(0.050, 0.060, 0.038) : half3(0.075, 0.055, 0.036); if (kind < 5.5) { col = lerp(col, stain, ru * (po ? 0.55 : 0.8)); me *= 1 - 0.85 * ru; sm *= 1 - 0.5 * ru; }
                    if (st) n = normalize(n + g.zxy * (sin((u.y / 0.0042 + u.x * 3) * 6.2832) * 0.30)); ao = 0.8; col = lerp(col, half3(0.035, 0.002, 0.002), wet * 0.6);
                }
                s.albedo = col; s.metallic = me; s.smoothness = saturate(sm); s.occlusion = saturate(ao); s.emission = emi; half4 o = RoomLit(s, i.w, n, v, i.pos); o.rgb = max(0, o.rgb); return o;
            }
            ENDHLSL }
        Pass { Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert(A a) : SV_POSITION
            {
                Move(a); float3 w = TransformObjectToWorld(a.p), n = TransformObjectToWorldNormal(a.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - w);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, n, l)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL }
        Pass { Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A a) : SV_POSITION { Move(a); return TransformObjectToHClip(a.p); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL }
        Pass { Name "DepthNormals" Tags { "LightMode" = "DepthNormals" } HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            struct D { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; };
            D vert(A a) { D o; Move(a); o.w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(a.n); return o; }
            half4 frag(D i) : SV_Target { float3 n = normalize(i.n); return half4(dot(n, GetWorldSpaceViewDir(i.w)) < 0 ? -n : n, 0); }
            ENDHLSL }
    }
}
