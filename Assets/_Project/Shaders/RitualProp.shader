// Carcaças das TVs, racks e miudezas da sala do ritual: atlas PBR assado, pó assentado por cima e, nas TVs, a moldura acesa pela própria tela
// (uv2.x = quanto a tela alcança; a cor do vértice é a da TvStatic, para apagarem juntas).
Shader "TheDelivery/RitualProp"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Cor", 2D) = "white" {} [NoScaleOffset] [Normal] _BumpMap("Normal", 2D) = "bump" {} [NoScaleOffset] _Mask("R metal, G oclusão, A lisura", 2D) = "gray" {} _BaseColor("Tom", Color) = (1,1,1,1) _Dust("Pó", Range(0,1)) = 0.5 _Gloss("Lisura", Float) = 1 _Vary("Cada TV com o seu tom", Range(0,1)) = 0
        [HideInInspector] _On("Ligada", Range(0,1)) = 1 [HideInInspector] _Stagger("Onda", Range(0,1)) = 1 [HideInInspector] _Rage("Fúria", Range(0,1)) = 0 [HideInInspector] _Pull("Puxão", Range(0,1)) = 0 _Glow("Clarão da tela na moldura", Float) = 1.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial) half4 _BaseColor; float _Dust, _Gloss, _On, _Stagger, _Rage, _Pull, _Glow, _Vary; CBUFFER_END
        ENDHLSL
        Pass { Name "Forward" Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #include_with_pragmas "RitualKeywords.hlsl"
            #include "RitualRoom.hlsl"
            TEXTURE2D(_BaseMap); TEXTURE2D(_BumpMap); TEXTURE2D(_Mask); SAMPLER(sampler_BaseMap);
            struct A { float3 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 g : TEXCOORD1; float4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half4 t : TEXCOORD2; float2 uv : TEXCOORD3; half4 glow : TEXCOORD4; };
            V vert(A a)
            {
                V o; o.w = TransformObjectToWorld(a.p); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(a.n); o.t = half4(TransformObjectToWorldDir(a.t.xyz), a.t.w * GetOddNegativeScale()); o.uv = a.uv; o.glow = half4(0, 0, 0, lerp(1, lerp(0.50, 1.08, frac(a.c.r * 17.3)), _Vary));
                if (a.g.x > 0.004) { float t = _Time.y + a.c.r * 61; o.glow.rgb = a.g.x * TvOn(a.c, _On, _Stagger, _Rage, _Pull) * TvLevel(a.c) * TvTone(a.c, half3(0.8, 0.9, 1)) * (0.75 + 0.25 * RN1(t * 13)) * (1 + 1.8 * _Rage * RN1(t * 17 + 5)) * _Glow; }
                return o;
            }
            half4 f(V i) : SV_Target
            {
                half3 v = GetWorldSpaceNormalizeViewDir(i.w), g = normalize(i.n), tx = normalize(i.t.xyz), ty = cross(g, tx) * i.t.w; half3 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * i.glow.w; half4 m = SAMPLE_TEXTURE2D(_Mask, sampler_BaseMap, i.uv); half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv)), n = normalize(tx * nt.x + ty * nt.y + g * nt.z);
                half d = saturate(g.y * 1.5 - 0.45) * _Dust * saturate(0.35 + 1.0 * RF(i.w.xz * 9 + i.w.y)) * lerp(0.75, 1, RN(i.w.xz * 170)); b = lerp(b, half3(0.105, 0.098, 0.086), d * 0.78);
                SurfaceData s = (SurfaceData)0; s.albedo = b; s.metallic = m.r * (1 - d); s.smoothness = saturate(m.a * _Gloss) * (1 - d * 0.75) * (0.86 + 0.28 * RF(i.w.xy * 5 + i.w.z * 5)); s.occlusion = m.g; s.alpha = 1; s.emission = i.glow.rgb * (b * 1.0 + 0.012) * m.g; return RoomLit(s, i.w, n, v, i.pos);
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
