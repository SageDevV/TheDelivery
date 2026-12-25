// Abre um rombo no teto sem mexer na malha dele. Dois materiais no mesmo plano, em filas seguidas: o primeiro marca o estêncil onde o plano
// está à vista; o segundo pinta de preto e empurra a profundidade para longe, e o que está atrás (a borda partida, a laje) aparece por cima.
Shader "TheDelivery/CeilingHole"
{
    Properties { _Open("0 marca, 1 abre", Float) = 0 [Enum(UnityEngine.Rendering.CompareFunction)] _ZT("ZTest", Float) = 4 [Enum(UnityEngine.Rendering.CompareFunction)] _SC("Estêncil compara", Float) = 8 [Enum(UnityEngine.Rendering.StencilOp)] _SP("Estêncil passa", Float) = 2 _CM("Cores", Float) = 0 _ZW("Grava profundidade", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+10" "RenderType" = "Opaque" }
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off ZTest [_ZT] ZWrite [_ZW] ColorMask [_CM] Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp [_SC] Pass [_SP] } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Open, _ZT, _SC, _SP, _CM, _ZW; CBUFFER_END
            float4 vert(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 f(float4 p : SV_POSITION, out float z : SV_Depth) : SV_Target { z = _Open > 0.5 ? UNITY_RAW_FAR_CLIP_VALUE : p.z; return half4(0.0015, 0.0016, 0.0018, 1); }
            ENDHLSL }
    }
}
