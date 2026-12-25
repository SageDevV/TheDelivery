// Limalha de ferro: sai do piso e se arruma nas linhas de campo em volta dela, com um polo virado para o dedo dele. É o magnetismo das fitas
// e dos tubos feito visível. Tudo no vértice: uv = (ponta 0/1, lado), uv2 = (fase, volta), uv3 = (casca, semente). Quem manda é o NightmareRitual.
Shader "TheDelivery/PsiFiling"
{
    Properties { _Body("Corpo", Vector) = (0,0,0,1) _Axis("Eixo do campo", Vector) = (0,0,1,0) _Rise("Arrumada", Range(0,1)) = 0 _Tight("Aperto", Float) = 0 _Fade("Aparece", Range(0,1)) = 0 _Blow("Golpe: direção e idade", Vector) = (0,0,1,-1) _Keep("Não cobrir", Vector) = (0,0,0,0) _Hot("Brasa", Color) = (1, 0.12, 0.05, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+15" "RenderType" = "Transparent" }
        Pass { Name "Forward" Tags { "LightMode" = "OverFog" } Blend One OneMinusSrcAlpha ZWrite Off Cull Off HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _Body, _Axis, _Blow, _Keep; half4 _Hot; float _Rise, _Tight, _Fade; CBUFFER_END
            #include "PsiKeep.hlsl"
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 c : TEXCOORD1; };
            float H(float n) { return frac(sin(n * 91.7) * 43758.5453); }
            /// onde está a agulha: th anda na linha (0..pi), az a volta, L o tamanho da casca
            float3 Field(float th, float az, float L, float3 a, float3 x, float3 y) { float r = L * sin(th) * sin(th); return _Body.xyz + a * cos(th) * r * 1.12 + (x * cos(az) + y * sin(az)) * sin(th) * r; }
            float3 Where(float4 k, float t, out float set)
            {
                float s = k.w, L = lerp(0.62, 1.75, k.z * k.z) * (1 - 0.24 * _Tight) * (1 + 0.05 * sin(t * 6 + s * 30)), th = frac(k.x + t * (0.05 + 0.09 * H(s * 77)) * (H(s * 31) > 0.5 ? 1 : -1)) * 2.72 + 0.21, az = k.y * 6.2832 + t * (0.35 + 0.5 * (1 - k.z)) + 0.15 * sin(t * 1.3 + s * 40);
                float3 a = normalize(_Axis.xyz), x = normalize(cross(a, float3(0.11, 1, 0.05))), y = cross(x, a), p = Field(th, az, L, a, x, y); p += (float3(H(s * 13), H(s * 17), H(s * 19)) - 0.5) * 0.035 + 0.02 * sin(float3(t * 11 + s * 90, t * 13 + s * 50, t * 9 + s * 70)); p.y = max(p.y, _Body.w + 0.012);
                float w = smoothstep(s * 0.62, s * 0.62 + 0.38, _Rise); set = w; float fa = H(s * 23) * 6.2832, fr = 0.25 + 2.3 * sqrt(H(s * 29)); float3 f0 = float3(_Body.x + cos(fa) * fr, _Body.w + 0.008, _Body.z + sin(fa) * fr); float b = w * (1 - w) * 4; p = lerp(f0, p, w * w * (3 - 2 * w)) + (x * sin(w * 7 + s * 9) + y * cos(w * 7 + s * 9)) * 0.22 * b;
                if (_Blow.w >= 0) { float g = _Blow.w, v = lerp(5, 17, H(s * 37)); p += (_Blow.xyz * v + (p - _Body.xyz) * 2.4) * (1 - exp(-2.6 * g)) / 2.6 + float3(0, -3.2 * g * g, 0); p.y = max(p.y, _Body.w + 0.01); } return Away(p);
            }
            V vert(float3 p : POSITION, float2 uv : TEXCOORD0, float2 k : TEXCOORD1, float2 k2 : TEXCOORD2)
            {
                V o; float4 q = float4(k, k2); float t = _Time.y, set, set2; float3 a = Where(q, t, set), b = Where(float4(q.x + 0.004, q.yzw), t + 0.004, set2), v = _WorldSpaceCameraPos - a; float dist = length(v); float3 tn = b - a; tn = dot(tn, tn) > 1e-9 ? normalize(tn) : float3(0, 1, 0); if (set < 0.02) tn = normalize(float3(H(q.w * 3) - 0.5, 0.05, H(q.w * 5) - 0.5));
                if (_Blow.w >= 0) tn = normalize(lerp(tn, normalize(_Blow.xyz + (tn - 0.5) * 0.25), saturate(_Blow.w * 7))); float wpx = dist * 2 / (UNITY_MATRIX_P._m11 * _ScreenParams.y), len = lerp(0.012, 0.038, H(q.w * 7)) * (1 + 0.5 * _Tight + (_Blow.w >= 0 ? 6.5 * exp(-_Blow.w * 2.2) * saturate(_Blow.w * 9) : 0)), wid = lerp(0.0009, 0.0024, H(q.w * 11)), w2 = max(wid, wpx * 1.05); float3 sd = normalize(cross(tn, v));
                a += tn * (uv.x - 0.5) * len + sd * uv.y * w2 * 0.5; o.pos = TransformWorldToHClip(a); o.uv = uv;
                // aço no escuro: acende só quando a linha pega a luz fria de lado; o sinal vermelho corre do polo do dedo para as costas dela
                float3 l1 = normalize(float3(0.75, 0.35, -0.55)), h1 = normalize(l1 + v / dist); float gl = pow(sqrt(saturate(1 - pow(dot(tn, h1), 2))), 26), run = pow(saturate(1 - abs(frac(q.x * 0.5 - t * 0.85 + q.z * 0.35 + 0.1 * q.y) - 0.5) * 7), 2);
                half3 c = half3(0.62, 0.74, 0.88) * (0.060 + 1.10 * gl) + _Hot.rgb * (run * (1.3 + 2.4 * _Tight) + 0.10 + 0.6 * _Tight * H(q.w * 41)); float al = _Fade * lerp(0.35, 1, set) * saturate(wid / w2 + 0.45) * smoothstep(0.35, 0.95, dist) * lerp(1, smoothstep(0.34, 0.62, length(a - _Body.xyz)), set); if (_Blow.w >= 0) al *= saturate(1 - _Blow.w / 0.9) * smoothstep(0.9, 1.9, dist) * (H(q.w * 53) < lerp(1, 0.38, saturate(_Blow.w * 5)) ? 0.75 : 0); o.c = half4(c, al); return o;
            }
            half4 f(V i) : SV_Target { float a = i.c.a * smoothstep(0, 0.25, i.uv.x) * smoothstep(1, 0.75, i.uv.x) * (1 - 0.5 * abs(i.uv.y)); return half4(i.c.rgb * a, a * 0.75); }
            ENDHLSL }
    }
}
