// Concreto escaneado da sala do ritual: duas fotos (A inteira, B quebrada) misturadas pela altura, com pó, água e, no piso, o sangue do Receptor
// dentro da mesma superfície (entra nos poros, escurece o concreto em volta, seca onde é fino).
// Piso (_FLOOR): UV em metros do mundo e _Mask da sala (R quebrado, G pó, B água, A oclusão). Fora dele: UV da malha em metros e a cor do vértice no lugar da máscara.
Shader "TheDelivery/RitualStone"
{
    Properties
    {
        [NoScaleOffset] _A("A cor", 2D) = "gray" {} [NoScaleOffset] [Normal] _AN("A normal", 2D) = "bump" {} [NoScaleOffset] _AM("A: R aspereza, G oclusão, B altura", 2D) = "gray" {} _ATint("A tom", Color) = (1,1,1,1) _ASize("A metros", Float) = 4.5
        [NoScaleOffset] _B("B cor", 2D) = "gray" {} [NoScaleOffset] [Normal] _BN("B normal", 2D) = "bump" {} [NoScaleOffset] _BM("B: R aspereza, G oclusão, B altura", 2D) = "gray" {} _BTint("B tom", Color) = (1,1,1,1) _BSize("B metros", Float) = 2
        [NoScaleOffset] _Mask("Sala: R quebrado, G pó, B água, A oclusão", 2D) = "black" {} _Frame("Centro xz, lado da máscara", Vector) = (0,0,30,0) _Dust("Pó", Color) = (0.10,0.095,0.085,1) _Relief("Relevo", Float) = 1
        [NoScaleOffset] _Blood("Sangue: R espessura, G contorno macio, B mancha em volta, A velho", 2D) = "black" {} [NoScaleOffset] [Normal] _BloodN("Sangue normal", 2D) = "bump" {} _BloodSize("Sangue metros", Float) = 7.8
        [Toggle(_FLOOR)] _Floor("Piso", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _ATint, _BTint, _Dust; float4 _Frame; float _ASize, _BSize, _Relief, _BloodSize, _Floor; CBUFFER_END
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #pragma shader_feature_local _FLOOR
            #include_with_pragmas "RitualKeywords.hlsl"
            #include "RitualRoom.hlsl"
            TEXTURE2D(_A); TEXTURE2D(_AN); TEXTURE2D(_AM); TEXTURE2D(_B); TEXTURE2D(_BN); TEXTURE2D(_BM); TEXTURE2D(_Mask); TEXTURE2D(_Blood); TEXTURE2D(_BloodN); SAMPLER(sampler_A); SAMPLER(sampler_Mask);
            #define T(t, u) SAMPLE_TEXTURE2D(t, sampler_A, u)
            struct A { float3 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half4 t : TEXCOORD2; float2 uv : TEXCOORD3; half4 c : COLOR; };
            V vert(A a) { V o; o.w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(a.n); o.t = half4(TransformObjectToWorldDir(a.t.xyz), a.t.w * GetOddNegativeScale()); o.uv = a.uv; o.c = a.c; return o; }
            half4 f(V i) : SV_Target
            {
                half3 v = GetWorldSpaceNormalizeViewDir(i.w), up = normalize(i.n + half3(0, 1e-4, 0));
                #if _FLOOR
                float2 q = i.w.xz - _Frame.xy; half4 m = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, q / _Frame.z + 0.5); half3 tx = half3(1, 0, 0), ty = half3(0, 0, 1);
                #else
                float2 q = i.uv; half4 m = i.c; half3 tx = normalize(i.t.xyz + half3(1e-4, 0, 0)), ty = cross(up, tx) * i.t.w;
                #endif
                // A: no piso, a foto entra duas vezes (girada e em outra escala) e a repetição some
                float2 ua = q / _ASize; half3 ca = T(_A, ua).rgb, am = T(_AM, ua).rgb; half2 na = UnpackNormal(T(_AN, ua)).xy;
                #if _FLOOR
                float2 u2 = float2(q.x * 0.796 - q.y * 0.605, q.x * 0.605 + q.y * 0.796) / (_ASize * 0.81) + 0.37; half3 cc = T(_A, u2).rgb, cm = T(_AM, u2).rgb; half2 nc = UnpackNormal(T(_AN, u2)).xy; nc = half2(nc.x * 0.796 + nc.y * 0.605, -nc.x * 0.605 + nc.y * 0.796);
                half mx = smoothstep(0.40, 0.60, RF(q * 0.33 + 11) + (cm.b - am.b) * 0.35); ca = lerp(ca, cc, mx); am = lerp(am, cm, mx); na = lerp(na, nc, mx);
                #endif
                ca *= _ATint.rgb;
                float2 ub = q / _BSize; half3 bm = T(_BM, ub).rgb, cb = T(_B, ub).rgb * _BTint.rgb; half2 nb = UnpackNormal(T(_BN, ub)).xy;
                #if _FLOOR
                { half3 stain = SAMPLE_TEXTURE2D_BIAS(_A, sampler_A, ua, 5).rgb; cb *= lerp(1, saturate(dot(stain, half3(0.3, 0.6, 0.1)) * 18), 0.7); }   // a laje rachada herda as manchas da inteira
                #endif
                half k = saturate((m.r * 2.0 - 1.0 + (RF(q * 1.7) - 0.5) * 0.9 + (am.b - 0.5) * 0.4) * 5 + 0.5); half h = lerp(am.b, bm.b, k), rough = lerp(am.r, bm.r, k), ao = lerp(am.g, bm.g, k); half3 col = lerp(ca, cb, k); half2 n2 = lerp(na, nb, k) * _Relief;
                // pó e cinza: assenta no que é baixo e no que olha para cima
                half dust = saturate(m.g * (0.55 + 0.9 * RF(q * 3.1 + 5)) * (1.35 - 0.6 * h) * saturate(up.y * 1.4 + 0.25)); col = lerp(col, _Dust.rgb * (0.75 + 0.5 * h), dust * 0.82); rough = lerp(rough, 0.96, dust);
                // água: escurece antes de virar espelho
                half damp = saturate((m.b * 1.35 - h * 0.30 + (RF(q * 2.3 + 31) - 0.5) * 0.45) * 2.4), pool = saturate((m.b * 1.55 - 0.62 - h * 0.35 + (RF(q * 1.3 + 3) - 0.5) * 0.6) * 5) * saturate(up.y); col *= lerp(1, 0.44, damp); rough = lerp(rough, rough * 0.55, damp); rough = lerp(rough, 0.045, pool); n2 *= 1 - pool * 0.93; ao = lerp(ao, 1, pool);
                half3 nt = half3(n2, sqrt(saturate(1 - dot(n2, n2))));
                #if _FLOOR
                float2 bu = q / _BloodSize; bu = 0.5 - bu;   // a ponta de baixo da estrela aponta para quem chega
                if (all(abs(bu - 0.5) < 0.5))
                {
                    half4 bl = SAMPLE_TEXTURE2D(_Blood, sampler_Mask, bu); half fine = (h - 0.5) * 0.55 + (RN(q * 210) - 0.5) * 0.20 + (RN(q * 67) - 0.5) * 0.22;
                    half cov = saturate((bl.g - 0.38 - fine * 0.36) * 6.5 + 0.5) * saturate(bl.g * 6), thick = cov * saturate(bl.r * 1.15 - max(0, fine) * 0.45), soak = saturate(bl.b * 1.5 - 0.10 - fine * 0.5) * (1 - cov);
                    col *= lerp(1, half3(0.42, 0.20, 0.17), soak * 0.85); rough = lerp(rough, rough * 0.8, soak);
                    half wet = saturate(thick * 1.5 - bl.a * 0.55); half3 film = lerp(half3(0.046, 0.0062, 0.0044), half3(0.088, 0.0028, 0.0028), wet) * lerp(1, 0.52, smoothstep(0.62, 1.0, thick)) * (0.78 + 0.44 * RN(q * 95));
                    film = lerp(col * half3(1.25, 0.12, 0.10), film, saturate(thick * 3.2 + 0.18)); col = lerp(col, film, cov); rough = lerp(rough, lerp(0.62, 0.13, wet), cov * saturate(0.35 + thick * 1.6));
                    half2 bn = -UnpackNormal(SAMPLE_TEXTURE2D(_BloodN, sampler_Mask, bu)).xy; nt = normalize(lerp(nt, normalize(half3(nt.xy * 0.25 + bn * 1.5, 1)), cov * saturate(thick * 1.8))); dust *= 1 - cov;
                }
                #endif
                half3 nw = normalize(tx * nt.x + ty * nt.y + up * nt.z);
                SurfaceData s = (SurfaceData)0; s.albedo = col; s.smoothness = saturate(1 - rough); s.occlusion = ao * lerp(1, m.a, 0.92); s.alpha = 1; s.albedo *= lerp(1, m.a, 0.35); return RoomLit(s, i.w, nw, v, i.pos);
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
