// Descargas de estática: do vidro das TVs para o que flutua, o campo em volta dela e o batente. Pontas em _ArcA/_ArcB (w = força / semente).
// uv = (ao longo, lado), uv2 = (número do arco, galho). A forma troca 24 vezes por segundo, como o chuvisco.
Shader "TheDelivery/PsiArc"
{
    Properties { _Core("Miolo", Color) = (0.88, 0.95, 1, 1) _Halo("Halo", Color) = (0.30, 0.50, 1, 1) _Keep("Não cobrir", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+25" "RenderType" = "Transparent" }
        Pass { Name "Forward" Tags { "LightMode" = "OverFog" } Blend One One ZWrite Off Cull Off HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Core, _Halo; float4 _Keep; CBUFFER_END
            float4 _ArcA[16], _ArcB[16];
            #include "PsiKeep.hlsl"
            struct V { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; };
            float H(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); } float N(float x, float y) { float i = floor(x), f = frac(x); return lerp(H(float2(i, y)), H(float2(i + 1, y)), f) - 0.5; }   // reta entre os pontos: quina de faísca, não onda
            float3 At(float s, int n, float branch)
            {
                float3 a = _ArcA[n].xyz, b = _ArcB[n].xyz, d = b - a; float l = max(length(d), 1e-3); d /= l; float3 x = normalize(cross(d, float3(0.13, 1, 0.07))), y = cross(x, d); float sd = _ArcB[n].w * 91 + floor(_Time.y * 24) * 3.7; float e = sin(3.14159 * s), u = s;
                if (branch > 0.5) { float s0 = 0.18 + 0.55 * H(float2(sd, branch)); u = s0 + s * 0.34; e = sin(3.14159 * u); }   // o galho larga o tronco e morre no ar
                float2 o = float2(N(u * 5, sd), N(u * 5, sd + 9)) * 0.30 + float2(N(u * 13, sd + 3), N(u * 13, sd + 5)) * 0.15 + float2(N(u * 34, sd + 7), N(u * 34, sd + 11)) * 0.07; o *= l * 0.62 * sqrt(e); if (branch > 0.5) { float2 k = normalize(float2(H(float2(sd, branch + 2)), H(float2(sd, branch + 4))) - 0.5 + 1e-3); o += k * s * l * 0.24 + float2(N(s * 9, sd + branch * 13), N(s * 9, sd + branch * 17)) * 0.08 * l * s; }
                return Away(a + d * l * u + x * o.x + y * o.y + float3(0, l * 0.10 * e, 0));
            }
            V vert(float3 p : POSITION, float2 uv : TEXCOORD0, float2 k : TEXCOORD1)
            {
                V o; int n = (int)(k.x + 0.5); float pw = _ArcA[n].w; if (pw <= 0.001) { o.pos = float4(0, 0, -10, 1); o.uv = 0; return o; } float3 a = At(uv.x, n, k.y), b = At(uv.x + 0.012, n, k.y), v = _WorldSpaceCameraPos - a; float dist = length(v), wpx = dist * 2 / (UNITY_MATRIX_P._m11 * _ScreenParams.y); float3 sd = normalize(cross(b - a, v) + 1e-6);
                float w = max(k.y > 0.5 ? 0.015 : 0.026, wpx * 6) * (0.6 + 0.4 * pw); a += sd * uv.y * w; o.pos = TransformWorldToHClip(a); float end = k.y > 0.5 ? 1 - uv.x : smoothstep(0, 0.02, uv.x) * smoothstep(1, 0.98, uv.x) * (1 + 0.8 * exp(-uv.x * 14)); o.uv = float3(uv, pw * end * (k.y > 0.5 ? 0.55 : 1) * smoothstep(0.25, 0.8, dist)); return o;
            }
            half4 f(V i) : SV_Target { float e = abs(i.uv.y); float c = smoothstep(0.20, 0.05, e), h = pow(saturate(1 - e), 3); return half4((_Core.rgb * c * 5.5 + _Halo.rgb * h * 0.75) * i.uv.z, 0); }
            ENDHLSL }
    }
}
