// O olho da criatura (2026-12-25): esclera suja com veias, íris em profundidade por trás da córnea (refração), a pupila com o chuvisco da
// ordem lá no fundo. A malha é uma esfera de raio 1 com +Z para a frente e a córnea saltada. Quem manda é o StalkerEye (pálpebras, pupila, força).
Shader "TheDelivery/RitualEye"
{
    Properties { _Iris("Raio da íris (rad)", Float) = 0.50 _Pupil("Pupila 0..1", Range(0,1)) = 0.4 _Power("Força", Float) = 0 _LidHigh("Pálpebra de cima (rad)", Float) = 0.6 _LidLow("Pálpebra de baixo (rad)", Float) = -0.4 [HDR] _Glow("Brasa", Color) = (1, 0.105, 0.05, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _Glow; float4 _HeadX, _HeadU, _HeadN; float _Iris, _Pupil, _Power, _LidHigh, _LidLow; CBUFFER_END
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include_with_pragmas "RitualKeywords.hlsl"
            #include "RitualRoom.hlsl"
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 o : TEXCOORD1; float3 n : TEXCOORD2; };
            V vert(float3 p : POSITION, float3 n : NORMAL) { V o; o.w = TransformObjectToWorld(p); o.pos = TransformWorldToHClip(o.w); o.o = p; o.n = TransformObjectToWorldNormal(n); return o; }
            float3 d_w(float3 w) { return normalize(w - GetObjectToWorldMatrix()._m03_m13_m23); }
            float Ridge(float3 p, float w) { return 1 - smoothstep(0, w, abs(RN3(p) - 0.5)); }
            half4 f(V i) : SV_Target
            {
                float3 d = normalize(i.o), vw = GetWorldSpaceNormalizeViewDir(i.w), n = normalize(i.n); float3x3 toO = (float3x3)UNITY_MATRIX_I_M; float3 v = normalize(mul(toO, vw)), no = normalize(mul(n, (float3x3)UNITY_MATRIX_M)); float th = acos(clamp(d.z, -1, 1)), t = _Time.y; float px = length(fwidth(d));   // quanto do olho cabe num pixel
                // ---- esclera: marfim sujo, mais vermelha para os cantos, veias grossas e finas que nascem atrás
                float3 q = d * 3.1; q += (float3(RN3(d * 7 + 3), RN3(d * 7 + 11), RN3(d * 7 + 29)) - 0.5) * 0.9; float back = smoothstep(_Iris * 1.02, 1.35, th), rich = 1 + 0.8 * saturate(_Power);
                float big = Ridge(q * 1.15, 0.030 + px * 1.2) * smoothstep(0.10, 0.75, back), mid = Ridge(q * 2.7 + 5, 0.045 + px * 2.5) * smoothstep(0.0, 0.5, back), fine = Ridge(q * 6.5 + 9, 0.07 + px * 6) * (0.35 + 0.65 * back) * saturate(1 - px * 9);
                half3 scl = lerp(half3(0.60, 0.53, 0.42), half3(0.50, 0.20, 0.13), smoothstep(0.15, 1.0, back) * 0.75); scl *= 0.80 + 0.28 * RN3(d * 14); scl = lerp(scl, half3(0.40, 0.030, 0.020), saturate((big * 0.95 + mid * 0.65 + fine * 0.35) * 0.85 * rich));
                // ---- íris: o raio entra pela córnea, dobra e bate num disco fundo
                float zi = cos(_Iris) * 0.93, ri = sin(_Iris); float3 r = refract(-v, no, 1 / 1.376); float k = (zi - d.z * length(i.o)) / min(r.z, -0.05); float2 h = (i.o + r * k).xy / ri; float rho = length(h), ph = _Pupil * 0.62 + 0.14; float2 dir = h / max(rho, 1e-3);
                float wob = 1 + 0.05 * (RN3(float3(dir * 5, 1)) - 0.5) * 2; float pr = ph * wob, in_ = saturate((rho - pr) / max(1 - pr, 0.05)); float f1 = RN3(float3(dir * 17, in_ * 1.3)), f2 = RN3(float3(dir * 47, in_ * 2.2 + 7)), crypt = smoothstep(0.52, 0.80, RN3(float3(dir * 9, in_ * 3.4 + 3)));
                float fib = lerp(0.5, saturate(f1 * 0.62 + f2 * 0.50 - 0.05), saturate(1.25 - px * 14)); float ruff = exp(-pow((in_ - 0.24 - 0.07 * f1) / 0.10, 2)); half3 iris = lerp(half3(0.55, 0.115, 0.022), half3(0.115, 0.010, 0.006), smoothstep(0.05, 0.95, in_)); iris *= 0.30 + 1.45 * fib * fib + 0.75 * ruff; iris *= 1 - 0.65 * crypt * smoothstep(0.1, 0.4, in_); iris *= 1 - 0.92 * smoothstep(0.74, 0.99, rho);
                float hole = 1 - smoothstep(pr - 0.02 - px * 2, pr + 0.03 + px * 2, rho); iris = lerp(iris, 0.0015, hole); float inIris = 1 - smoothstep(_Iris * 0.93, _Iris * 1.06 + px, th); half3 col = lerp(scl * (1 - 0.55 * exp(-pow((th - _Iris) / 0.07, 2))), iris, inIris);
                // ---- a força: a brasa corre pelas fibras, e no fundo da pupila há um tubo ligado, sem canal
                float pul = 0.75 + 0.25 * RN1(t * 9) + 0.12 * sin(t * 31); half3 emi = _Glow.rgb * inIris * (1 - hole) * saturate(1.15 - rho) * (fib * fib * 2.6 + ruff * 1.3) * (0.05 + 0.62 * _Power) * pul;
                float2 g = floor(h / max(pr, 0.05) * 15 + 40); float row = floor(h.y / max(pr, 0.05) * 15 + 40), fr = floor(t * 24); float sn = pow(RH(g + float2(fr * 7.3, fr * 3.1)), 2.2) * 0.75 + 0.35 * pow(RH(float2(row, fr)), 4); emi += half3(0.86, 0.94, 1) * sn * hole * smoothstep(1.0, 0.35, rho / max(pr, 0.05)) * inIris * (0.03 + 0.85 * _Power);
                emi += half3(0.9, 0.05, 0.03) * (big + 0.6 * mid) * (1 - inIris) * _Power * 0.16 * pul;
                // ---- a sombra das pálpebras e a lágrima na beira
                float3 hd = float3(dot(d_w(i.w), _HeadX.xyz), dot(d_w(i.w), _HeadU.xyz), dot(d_w(i.w), _HeadN.xyz)); float g0 = pow(saturate(1 - pow(hd.x * 1.355, 2)), 0.62), a = atan2(hd.y, hd.z), mid_ = -0.119 + 0.143 * pow(hd.x * 1.355, 2); float up = mid_ + _LidHigh * g0 - a, lo = a - (mid_ + _LidLow * g0);
                float sh = smoothstep(-0.02, 0.34, up) * smoothstep(-0.02, 0.14, lo) * lerp(0.35, 1, smoothstep(0.02, 0.35, g0)); float ao = lerp(0.10, 1, sh); col *= lerp(half3(0.55, 0.22, 0.18), 1, sh) * ao; emi *= lerp(0.35, 1, sh);
                float tear = exp(-pow((lo - 0.030) / 0.022, 2)); n = normalize(n + _HeadU.xyz * tear * 0.55 + (float3(RN3(d * 40), RN3(d * 40 + 7), RN3(d * 40 + 19)) - 0.5) * 0.030 * (1 - inIris));
                SurfaceData s = (SurfaceData)0; s.alpha = 1; s.albedo = col; s.smoothness = lerp(0.90, 0.965, inIris); s.occlusion = ao * lerp(0.75, 0.22, inIris); s.emission = emi; half4 o = RoomLit(s, i.w, n, vw, i.pos); o.rgb = max(0, o.rgb); return o;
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
