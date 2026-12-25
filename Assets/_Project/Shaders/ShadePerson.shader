// Vulto do pesadelo (2026-12-24): corpo quase preto, sem luz, com a borda se desfazendo em fumaça. É OPACO com recorte
// (escreve profundidade), então a névoa volumétrica o cobre na distância certa, e faz sombra de verdade nas lâmpadas.
// _Fade 1 = inteiro, 0 = desfeito.
Shader "TheDelivery/ShadePerson"
{
    Properties { _Tint("Cor", Color) = (0.0035, 0.0035, 0.005, 1) _Fade("Inteiro", Range(0,1)) = 1 _Grow("Engorda (m)", Float) = 0.012 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Back
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _Tint; float _Fade, _Grow; CBUFFER_END
        struct A { float3 p : POSITION; float3 n : NORMAL; };
        struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
        float H(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float N(float3 x) { float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(lerp(H(i), H(i + float3(1,0,0)), f.x), lerp(H(i + float3(0,1,0)), H(i + float3(1,1,0)), f.x), f.y), lerp(lerp(H(i + float3(0,0,1)), H(i + float3(1,0,1)), f.x), lerp(H(i + float3(0,1,1)), H(i + 1), f.x), f.y), f.z); }
        V vert(A a)
        {
            V o; o.w = TransformObjectToWorld(a.p); o.n = TransformObjectToWorldNormal(a.n);
            float s = N(o.w * 7 - float3(0, _Time.y * 1.3, 0)); o.w += o.n * (_Grow + (s - 0.4) * 0.035 + (1 - _Fade) * s * 0.10) + float3(0, (1 - _Fade) * s * 0.18, 0);
            o.pos = TransformWorldToHClip(o.w); return o;
        }
        void Cut(V i)
        {
            float smoke = N(i.w * 9 - float3(0, _Time.y * 0.9, 0)) * 0.65 + N(i.w * 23 - float3(0, _Time.y * 1.7, 0)) * 0.35;
            float rim = saturate(dot(normalize(i.n), normalize(GetWorldSpaceViewDir(i.w)))), dith = InterleavedGradientNoise(i.pos.xy, 0);
            float solid = smoothstep(0.05, 0.42, rim + (smoke - 0.5) * 0.35); clip(solid - 0.04 - dith * 0.9);
            clip(_Fade * 1.35 - 0.18 - smoke - (dith - 0.5) * 0.12 * step(_Fade, 0.999) + step(0.999, _Fade));
        }
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f(V i) : SV_Target { Cut(i); return half4(_Tint.rgb, 1); }
            ENDHLSL }
        Pass { Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half f(V i) : SV_Target { Cut(i); return i.pos.z; }
            ENDHLSL }
        Pass { Name "DepthNormals" Tags { "LightMode" = "DepthNormals" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f(V i) : SV_Target { Cut(i); return half4(normalize(i.n), 0); }
            ENDHLSL }
        Pass { Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f(V i) : SV_Target { clip(_Fade - 0.5); return 0; }
            ENDHLSL }
    }
}
