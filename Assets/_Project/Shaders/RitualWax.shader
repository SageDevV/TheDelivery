// Cera das velas do ritual: a chama atravessa a cera (forte e amarela em cima, vermelha e fraca para baixo), fuligem na borda, pó no pé.
// uv.y: 0 na borda perto da chama, 1 no chão. _EmissionColor vem do NightmareRitual, vela por vela.
Shader "TheDelivery/RitualWax"
{
    Properties { _BaseColor("Cera", Color) = (0.60,0.53,0.40,1) [HDR] _EmissionColor("Chama por dentro", Color) = (0,0,0,1) _Gloss("Lisura", Range(0,1)) = 0.62 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _BaseColor, _EmissionColor; float _Gloss; CBUFFER_END
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include_with_pragmas "RitualKeywords.hlsl"
            #include "RitualRoom.hlsl"
            struct A { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; };
            V vert(A a) { V o; o.w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(a.n); o.uv = a.uv; return o; }
            half4 f(V i) : SV_Target
            {
                half3 v = GetWorldSpaceNormalizeViewDir(i.w), n = normalize(i.n); float3 p = i.w * 55; float e = 0.12; float c0 = RN3(p) + 0.45 * RN3(p * 3.1), cx = RN3(p + float3(e, 0, 0)) + 0.45 * RN3((p + float3(e, 0, 0)) * 3.1), cy = RN3(p + float3(0, e, 0)) + 0.45 * RN3((p + float3(0, e, 0)) * 3.1), cz = RN3(p + float3(0, 0, e)) + 0.45 * RN3((p + float3(0, 0, e)) * 3.1);
                n = normalize(n - (float3(cx, cy, cz) - c0) / e * 0.045); half d = i.uv.y, cloud = RN3(i.w * 23) * 0.6 + RN3(i.w * 71) * 0.4, soot = smoothstep(0.10, 0.0, d) * smoothstep(0.35, 0.75, RN3(i.w * 38 + 9)) * 0.75, foot = smoothstep(0.72, 1.0, d) * (0.35 + 0.65 * cloud);
                half3 col = _BaseColor.rgb * (0.80 + 0.36 * cloud); col = lerp(col, half3(0.030, 0.024, 0.020), soot); col = lerp(col, half3(0.20, 0.165, 0.125), foot * 0.55);
                // a borda fina deixa passar mais luz que o miolo
                half thin = pow(1 - saturate(dot(n, v)), 2.2); half3 deep = _EmissionColor.rgb * (exp(-d * 8.5) * 1.05 + exp(-d * 2.6) * 0.17 * half3(1, 0.62, 0.42)) * (0.72 + 0.5 * cloud) * (0.85 + 0.55 * thin) * (1 - soot * 0.9);
                SurfaceData s = (SurfaceData)0; s.albedo = col; s.smoothness = _Gloss * (1 - 0.45 * foot) * (0.80 + 0.30 * cloud); s.occlusion = 1; s.emission = deep; s.alpha = 1; return RoomLit(s, i.w, n, v, i.pos);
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
