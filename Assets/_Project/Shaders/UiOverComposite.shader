// UI POR CIMA DO QUADRO PRONTO (2026-12-20) — só do gravador de demos (DemoFrameRecorder).
// A UI em Overlay foi desenhada sozinha duas vezes: sobre preto (_UiB) e sobre branco (_UiW). Por canal, o que sobra do
// fundo é (W − B); então quadro = B + cena × (W − B). Exato para qualquer transparência (legenda, faixas, fade). Os alvos
// são sRGB: a amostragem já devolve linear e a escrita volta para sRGB — a mistura acontece em linear, como no jogo.
Shader "Hidden/TheDelivery/UiOverComposite"
{
    Properties { _MainTex ("Cena", 2D) = "black" {} }
    SubShader
    {
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _UiB, _UiW;
            float4 frag (v2f_img i) : SV_Target
            {
                float3 s = tex2D(_MainTex, i.uv).rgb;
                float3 b = tex2D(_UiB, i.uv).rgb;
                float3 w = tex2D(_UiW, i.uv).rgb;
                return float4(b + s * saturate(w - b), 1);
            }
            ENDCG
        }
    }
}
