// Poeira pesada (desabamento, baque, telecinese): folha 4×4 de uma nuvem marchada com três luzes assadas (R de cima, G da direita, B da
// esquerda). As lâmpadas chegam pelo DustLamps (bloco de propriedades). Correntes do Shuriken: posição, cor, uv, uv2, mistura de quadros.
Shader "TheDelivery/DustPuff"
{
    Properties { _MainTex("Folha", 2D) = "white" {} _Tint("Tom", Color) = (0.50, 0.455, 0.40, 1) _Ambient("Luz de base", Color) = (0.012, 0.013, 0.015, 1) _Soft("Suaviza no encontro (m)", Float) = 0.45 _Near("Some perto da lente (m)", Float) = 0.5 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass { Name "Forward" Tags { "LightMode" = "OverFog" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; half4 _Tint, _Ambient; float _Soft, _Near; CBUFFER_END
            float4 _LampP[8], _LampC[8]; float _LampN;
            struct A { float3 p : POSITION; half4 c : COLOR; float4 uv : TEXCOORD0; float b : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; half4 c : COLOR; float4 uv : TEXCOORD0; float3 k : TEXCOORD1; half3 top : TEXCOORD2; half3 rt : TEXCOORD3; half3 lf : TEXCOORD4; half3 flat_ : TEXCOORD5; };
            V vert(A a)
            {
                V o; float3 w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(w); o.c = a.c; o.uv = a.uv; o.k = float3(a.b, -TransformWorldToView(w).z, 0); o.top = o.rt = o.lf = 0; o.flat_ = _Ambient.rgb;
                float3 rx = UNITY_MATRIX_V[0].xyz, ry = UNITY_MATRIX_V[1].xyz;
                for (int i = 0; i < (int)_LampN; i++) { float3 d = _LampP[i].xyz - w; float q = dot(d, d), at = rcp(q + 0.35) * pow(saturate(1 - pow(q * _LampP[i].w, 2)), 2); d *= rsqrt(q + 1e-4); half3 c = _LampC[i].rgb * at; float x = dot(d, rx), y = dot(d, ry); o.top += c * saturate(y * 0.8 + 0.2); o.rt += c * saturate(x); o.lf += c * saturate(-x); o.flat_ += c * 0.16; }
                return o;
            }
            half4 f(V i) : SV_Target
            {
                half4 s = lerp(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy), SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.zw), i.k.x); float2 suv = i.pos.xy * (_ScreenParams.zw - 1); float eye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float a = s.a * i.c.a * _Tint.a * saturate((eye - i.k.y) / _Soft) * saturate((i.k.y - 0.12) / _Near); half3 l = i.top * s.r + i.rt * s.g + i.lf * s.b + i.flat_ * (0.55 + 0.45 * s.r); return half4(l * _Tint.rgb * i.c.rgb, a);
            }
            ENDHLSL }
    }
}
