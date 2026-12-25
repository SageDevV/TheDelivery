// A entidade das sombras (refeita em 2026-12-24): um buraco preto em forma de gente. Não recebe luz nenhuma e não tem
// rosto: só o contorno humano contra a luz do corredor, com a borda soltando fumaça.
// Cor de vértice: R = onde ela é mais fumaça (pés), G = cabeça (contorno liso), B = onde o rastro puxa, A = quanta fumaça a borda solta (dedos: quase nada). _Fade 1 inteira, 0 desfeita. Opaca com recorte.
Shader "TheDelivery/ShadeEntity"
{
    Properties
    {
        _Boil("Contorno que não para quieto (m)", Float) = 0.010 _Fade("Inteira", Range(0,1)) = 1 _Rim("Borda em fumaça", Range(0,1)) = 0.45 _Smear("Rastro (m, mundo)", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) float _Boil, _Fade, _Rim; float4 _Smear; CBUFFER_END
        struct A { float3 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
        struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; half4 k : TEXCOORD2; };
        float H(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float N(float3 x) { float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(lerp(H(i), H(i + float3(1,0,0)), f.x), lerp(H(i + float3(0,1,0)), H(i + float3(1,1,0)), f.x), f.y), lerp(lerp(H(i + float3(0,0,1)), H(i + float3(1,0,1)), f.x), lerp(H(i + float3(0,1,1)), H(i + 1), f.x), f.y), f.z); }
        float Smoke(float3 w) { float3 q = w * 7 - float3(0, _Time.y * 1.1, 0); q += (N(w * 3 + _Time.y * 0.4) - 0.5) * 2.2; return N(q) * 0.55 + N(q * 2.6) * 0.3 + N(q * 6.1) * 0.15; }
        V vert(A a)
        {
            V o; o.w = TransformObjectToWorld(a.p); o.n = TransformObjectToWorldNormal(a.n); o.k = a.c; float t = _Time.y;
            float b = N(o.w * 6.5 + float3(0, -t * 2.1, t * 1.3)) - 0.42 + (N(o.w * 15 + float3(t * 2.6, 0, 0)) - 0.5) * 0.5; o.w += o.n * b * _Boil;
            float s = N(o.w * 6 - float3(0, t * 1.4, 0)) - 0.35, loose = saturate(a.c.r * 0.7 + (1 - _Fade)); o.w += (o.n * s * 0.07 + float3(0, s * 0.10, 0)) * loose;
            float sl = length(_Smear.xyz); if (sl > 0.01) { float back = saturate(dot(o.n, _Smear.xyz / sl) * 1.4 - 0.2), st = N(o.w * float3(23, 23, 23)); o.w += _Smear.xyz * back * st * st * 0.8 * a.c.b; }   // fiapos puxados para trás
            o.pos = TransformWorldToHClip(o.w); return o;
        }
        void Cut(V i, float3 n)
        {
            float sm = Smoke(i.w), dith = InterleavedGradientNoise(i.pos.xy, 0), dist = distance(_WorldSpaceCameraPos, i.w);
            float edge = abs(dot(n, normalize(_WorldSpaceCameraPos - i.w))), rim = smoothstep(0.02, 0.34, edge + (sm - 0.5) * 0.5 * _Rim);
            clip(lerp(1, rim, _Rim * (1 - i.k.g)) - 0.05 - dith * 0.85);
            float body = 1 - i.k.r * 0.85; clip(body * 1.25 - 0.12 - sm * (0.5 + 0.5 * i.k.r) - (dith - 0.5) * 0.25 + 0.35 * step(i.k.r, 0.02));
            clip(_Fade * 1.3 - 0.16 - sm - (dith - 0.5) * 0.2 + step(0.999, _Fade)); clip(dist - 0.12 - 0.10 * dith);
        }
        // a borda em fumaça: três cascas que incham do corpo, quase nada na linha de fora e cheias junto dele; sobem e se rasgam. Só depois da névoa.
        V shell(A a, float h)
        {
            V o; o.w = TransformObjectToWorld(a.p); o.n = TransformObjectToWorldNormal(a.n); o.k = a.c; float t = _Time.y;
            float s = N(o.w * 9 - float3(0, t * 2.3, t * 0.7)), q = N(o.w * 23 - float3(t, t * 3.1, 0)); h *= lerp(1, 0.35, a.c.g) * a.c.a * clamp(distance(_WorldSpaceCameraPos, o.w) * 1.2, 0.3, 1);
            o.w += (o.n + float3(0, 0.55 * s, 0)) * h * (0.25 + 1.1 * s + 0.4 * q); float sl = length(_Smear.xyz); if (sl > 0.01) o.w += _Smear.xyz * saturate(dot(o.n, _Smear.xyz / sl)) * s * 0.7 * a.c.a;
            o.pos = TransformWorldToHClip(o.w); return o;
        }
        half4 wisp(V i, float full)
        {
            float3 v = _WorldSpaceCameraPos - i.w; float dist = length(v), face = abs(dot(normalize(i.n), v / dist)), sm = Smoke(i.w * 1.3);
            return half4(0, 0, 0, smoothstep(0.04, 0.62, face) * smoothstep(0.26, 0.60, sm + face * 0.22) * full * saturate((dist - 0.10) * 7) * _Fade);
        }
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f(V i) : SV_Target { Cut(i, normalize(i.n)); return half4(0, 0, 0, 1); }
            ENDHLSL }
        Pass { Name "Over" Tags { "LightMode" = "ShadeOver" } ZWrite Off ZTest LEqual Offset -1, -1 HLSLPROGRAM   // de novo, depois da névoa (ShadeOverFog)
            #pragma vertex vert
            #pragma fragment f
            half4 f(V i) : SV_Target { Cut(i, normalize(i.n)); return half4(0, 0, 0, 1); }
            ENDHLSL }
        Pass { Name "Halo1" Tags { "LightMode" = "ShadeOver" } ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha HLSLPROGRAM
            #pragma vertex vh
            #pragma fragment fh
            V vh(A a) { return shell(a, .058); }
            half4 fh(V i) : SV_Target { return wisp(i, .30); }
            ENDHLSL }
        Pass { Name "Halo2" Tags { "LightMode" = "ShadeOver" } ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha HLSLPROGRAM
            #pragma vertex vh
            #pragma fragment fh
            V vh(A a) { return shell(a, .030); }
            half4 fh(V i) : SV_Target { return wisp(i, .48); }
            ENDHLSL }
        Pass { Name "Halo3" Tags { "LightMode" = "ShadeOver" } ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha HLSLPROGRAM
            #pragma vertex vh
            #pragma fragment fh
            V vh(A a) { return shell(a, .012); }
            half4 fh(V i) : SV_Target { return wisp(i, .85); }
            ENDHLSL }
        Pass { Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half f(V i) : SV_Target { Cut(i, normalize(i.n)); return i.pos.z; }
            ENDHLSL }
        Pass { Name "DepthNormals" Tags { "LightMode" = "DepthNormals" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f(V i) : SV_Target { Cut(i, normalize(i.n)); return half4(normalize(i.n), 0); }
            ENDHLSL }
        Pass { Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f(V i) : SV_Target { clip(_Fade - 0.5); return 0; }
            ENDHLSL }
    }
}
