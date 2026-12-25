// Sombra sem dono (2026-12-24): projeta numa parede a silhueta de alguém andando. É uma caixa que lê a profundidade da
// cena e ESCURECE (multiplica) o que está dentro dela, então a sombra dobra sobre portas, pilares e quadros como uma de
// verdade. Pés nítidos, cabeça desfocada (penumbra). _Cell = quadro da caminhada no atlas; _Fade 0..1; _Flip vira de lado.
Shader "TheDelivery/ShadeWall"
{
    Properties { _Atlas("Atlas", 2D) = "black" {} _Cell("Quadro", Float) = 0 _Fade("Força", Range(0,1)) = 1 _Flip("Espelha", Float) = 1 _Seed("Semente", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "RenderType" = "Transparent" }
        Pass
        {
            Name "Shade" Tags { "LightMode" = "UniversalForward" }
            Cull Front ZTest Always ZWrite Off Blend DstColor Zero, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #define COLS 8.0
            #define ROWS 4.0
            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
            CBUFFER_START(UnityPerMaterial) float _Cell, _Fade, _Flip, _Seed; CBUFFER_END
            float4 vert(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            float Sil(float2 uv, float lod)
            {
                uv = clamp(uv, 0.03, 0.97); float c = floor(_Cell + 0.5); float2 cell = float2(fmod(c, COLS), floor(c / COLS));
                return SAMPLE_TEXTURE2D_LOD(_Atlas, sampler_Atlas, (cell + uv) / float2(COLS, ROWS), lod).r;
            }
            half4 frag(float4 pos : SV_POSITION) : SV_Target
            {
                float2 suv = pos.xy / _ScaledScreenParams.xy; float d = SampleSceneDepth(suv);
                #if !UNITY_REVERSED_Z
                d = lerp(UNITY_NEAR_CLIP_VALUE, 1, d);
                #endif
                float3 l = TransformWorldToObject(ComputeWorldSpacePosition(suv, d, UNITY_MATRIX_I_VP)); clip(0.5 - abs(l));
                float2 uv = l.xy + 0.5; if (_Flip < 0) uv.x = 1 - uv.x;
                float h = uv.y; uv.x += sin(h * 9 + _Time.y * 2.1 + _Seed) * 0.008 * h; // a sombra ondula, a lâmpada é velha
                float lod = lerp(0.6, 3.2, h), r = lerp(0.002, 0.02, h * h), s = Sil(uv, lod) * 2;
                s += Sil(uv + float2(r, r * .6), lod) + Sil(uv + float2(-r, r * .6), lod) + Sil(uv + float2(r, -r * .6), lod) + Sil(uv - float2(r, r * .6), lod); s /= 6;
                float edge = saturate((0.5 - abs(l.z)) * 6), k = saturate(s * 1.15) * edge * _Fade * lerp(0.94, 0.8, h);
                return half4((1 - k).xxx, 1);
            }
            ENDHLSL
        }
    }
}
