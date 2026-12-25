// Os fios da telecinese: saem da ponta do dedo, enrolam-se no caminho e fecham em volta do corpo. Tudo no vértice: uv.x anda no fio,
// uv.y é o lado; uv2.x é o número do fio, uv2.y 0 = do dedo até ela, 1 = em volta dela. Pretos, com um fio de brasa no meio.
Shader "TheDelivery/PsiStrand"
{
    Properties { _From("Dedo", Vector) = (0,0,0,0) _To("Corpo", Vector) = (0,0,1,0) _Reach("Chegou até", Range(0,1)) = 1 _Hold("Volta do corpo", Range(0,1)) = 1 _Power("Força", Float) = 1 _Ember("Brasa", Color) = (1, 0.10, 0.045, 1) _Keep("Não cobrir", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "RenderType" = "Transparent" }
        Pass { Name "Forward" Tags { "LightMode" = "OverFog" } Blend One OneMinusSrcAlpha ZWrite Off Cull Off HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _From, _To, _Keep; float _Reach, _Hold, _Power; half4 _Ember; CBUFFER_END
            #include "PsiKeep.hlsl"
            struct V { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float a : TEXCOORD1; };
            float H(float n) { return frac(sin(n * 91.7) * 43758.5453); } float N(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(H(i), H(i + 1), f); }
            float3 At(float s, float id, float ring)
            {
                float t = _Time.y, h = H(id + 1);
                if (ring > 0.5) { float a = s * 5.2 + t * (2.6 + 2.4 * h) * (h > 0.5 ? 1 : -1) + id * 2.1, r = (0.34 + 0.20 * H(id + 7)) * (1 + 0.16 * sin(a * 2 + t * 5)) * lerp(1.9, 1, _Hold); float y = lerp(-0.72, 0.62, H(id + 3)) + 0.12 * sin(a + id) + 0.05 * sin(t * 7 + s * 9); return _To.xyz + float3(cos(a) * r, y, sin(a) * r); }
                float3 d = _To.xyz - _From.xyz; float l = max(length(d), 1e-3); d /= l; float3 x = normalize(cross(d, float3(0, 1, 0.01))), y = cross(x, d); float a = s * (7 + 5 * h) - t * (9 + 5 * h) + id * 1.7, r = sin(3.14159 * min(s * 1.05, 1)) * (0.05 + 0.15 * h) * (0.8 + 0.5 * N(t * 3 + id)) + s * s * 0.16; return _From.xyz + d * l * s + (x * cos(a) + y * sin(a)) * r + float3(0, (N(s * 5 - t * 4 + id * 9) - 0.5) * 0.10 * sin(3.14159 * s), 0);
            }
            V vert(float3 p : POSITION, float2 uv : TEXCOORD0, float2 k : TEXCOORD1)
            {
                V o; float3 a = Away(At(uv.x, k.x, k.y)), b = Away(At(uv.x + 0.01, k.x, k.y)), v = _WorldSpaceCameraPos - a; float3 sd = normalize(cross(b - a, v)); float w = (0.014 + 0.020 * H(k.x + 5)) * (0.55 + 0.45 * sin(uv.x * 11 - _Time.y * 14 + k.x)) * (0.7 + 0.5 * _Power); a += sd * uv.y * w; o.pos = TransformWorldToHClip(a); o.uv = float4(uv, k);
                float tip = k.y > 0.5 ? sin(3.14159 * uv.x) * _Hold : smoothstep(_Reach + 0.02, _Reach - 0.10, uv.x) * smoothstep(0, 0.006, uv.x); o.a = tip * saturate(_Power * 1.5) * smoothstep(0.30, 1.0, length(v)); return o;
            }
            half4 f(V i) : SV_Target
            {
                float t = _Time.y, e = 1 - abs(i.uv.y), n = N(i.uv.x * 38 - t * 22 + i.uv.z * 17); float smoke = smoothstep(0, 0.75, e) * (0.45 + 0.55 * n) * i.a, hot = pow(saturate(e), 9) * smoothstep(0.35, 0.9, N(i.uv.x * 9 - t * 11 + i.uv.z * 5)) * i.a * _Power; return half4(_Ember.rgb * hot * 2.6, saturate(smoke * 0.92));
            }
            ENDHLSL }
    }
}
