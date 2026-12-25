// Chama de vela: um plano virado para a câmera, gota com miolo claro, base azul e ponta que dança. Pivô no pavio. _On cresce a chama.
Shader "TheDelivery/CandleFlame"
{
    Properties { _On("Acesa", Range(0,1.4)) = 1 _Seed("Semente", Float) = 0 _Gain("Brilho", Float) = 5 _Wind("Vento", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "RenderType" = "Transparent" }
        Pass { Name "Forward" Tags { "LightMode" = "OverFog" } Blend One One ZWrite Off Cull Off HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float _On, _Seed, _Gain; float4 _Wind; CBUFFER_END
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            float H(float n) { return frac(sin(n * 127.1) * 43758.5453); } float N(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(H(i), H(i + 1), f); }
            V vert(float3 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o; float3 c = TransformObjectToWorld(float3(0, 0, 0)), v = _WorldSpaceCameraPos - c; float down = saturate(normalize(v).y * 1.15 - 0.15); float3 up = normalize(lerp(float3(0, 1, 0), UNITY_MATRIX_V[1].xyz, down * down)), rt = normalize(cross(up, v)); float t = _Time.y + _Seed * 13.7; float h = uv.y * uv.y;
                float len = _On * (0.86 + 0.22 * N(t * 6.1) + 0.10 * N(t * 17)) * (1 - 0.55 * down); float2 sway = (float2(N(t * 2.3), N(t * 2.9 + 40)) - 0.5) * 0.030 + (N(t * 9) - 0.5) * 0.010; float3 w = c + rt * (uv.x - 0.5) * 0.085 * lerp(0.7, 1, saturate(_On)) + up * (uv.y * 0.125 - 0.012) * len; w.xz += (sway + _Wind.xz) * h * saturate(_On);
                o.pos = TransformWorldToHClip(w); o.uv = uv; return o;
            }
            half4 f(V i) : SV_Target
            {
                float t = _Time.y + _Seed * 13.7; float2 q = float2((i.uv.x - 0.5) * 2, i.uv.y); q.x += (N(q.y * 4 - t * 5) - 0.5) * 0.24 * q.y; float w = 0.42 * sqrt(saturate(q.y * 3.2)) * pow(saturate(1 - q.y), 0.72) + 1e-3, d = abs(q.x) / w; float body = saturate(1 - d); body = smoothstep(0, 0.55, body);
                float core = smoothstep(0.2, 0.95, 1 - abs(q.x) / (w * 0.75)) * smoothstep(0.08, 0.32, q.y) * smoothstep(0.92, 0.5, q.y), blue = body * smoothstep(0.26, 0.05, q.y), halo = exp(-dot(float2(q.x * 1.5, (q.y - 0.36) * 2.2), float2(q.x * 1.5, (q.y - 0.36) * 2.2)) * 3.4) * saturate(1 - abs(q.x)) * saturate(q.y * 6) * saturate((1 - q.y) * 5);
                half3 c = half3(1, 0.42, 0.10) * body * smoothstep(0.04, 0.30, q.y) * 0.75 + half3(1, 0.80, 0.44) * core * 1.5 + half3(0.10, 0.22, 0.95) * blue * 0.28 + half3(1, 0.40, 0.12) * halo * 0.075; return half4(c * _Gain * saturate(_On * 3), 1);
            }
            ENDHLSL }
    }
}
