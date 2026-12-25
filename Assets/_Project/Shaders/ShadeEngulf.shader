// A sombra atravessa a Clear (2026-12-24): fumaça preta que engole a tela a partir do rosto da entidade e se abre pelas bordas.
// Desenhada numa RawImage em Overlay (a névoa volumétrica entra depois dos transparentes e a lavaria). _Cover 0..1; _Open 0..1.
Shader "TheDelivery/ShadeEngulf"
{
    Properties { [PerRendererData] _MainTex("", 2D) = "white" {} _Cover("Cobre", Range(0,1)) = 0 _Open("Abre", Range(0,1)) = 0 _T("Tempo", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Cover, _Open, _T;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 p : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = UnityObjectToClipPos(p); o.uv = uv; return o; }
            float H(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float N(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1,0)), f.x), lerp(H(i + float2(0,1)), H(i + 1), f.x), f.y); }
            float F(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 5; k++) { s += a * N(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p); a *= 0.5; } return s; }
            half4 frag(V i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * float2(1.777, 1); float r = length(p), rr = max(r, 0.02); float2 dir = p / rr;
                float2 q = p * 2.3 / (1 + _T * 0.9) + 4; float2 w = float2(F(q + _T * 0.35), F(q + 7.3 - _T * 0.3)); float2 w2 = float2(F(q * 1.3 + w * 2.6 + 3.1), F(q * 1.3 + w * 2.6 + 11.7)); float s = F(q * 1.4 + w2 * 2.4);
                float a = smoothstep(0.0, 0.30, _Cover * 1.8 - r * 0.95 - s * 0.62);                     // cresce do centro
                float open = smoothstep(0.0, 0.55, _Open * 2.1 - (1 - s) * 1.15 - (1.0 - r) * 0.25);    // dissolve em volutas
                a *= 1 - open; return half4((0.007 * smoothstep(0.35, 0.75, s) * saturate(open * 3)).xxx, a);
            }
            ENDHLSL
        }
    }
}
