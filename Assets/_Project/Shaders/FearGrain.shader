// Granulado do medo (2026-11-30): sobreposição de tela inteira (RawImage num Canvas overlay) com ruído monocromático.
// Uma passada, Blend One SrcAlpha: saída = soma + destino·mult. "mult" = 1 ± ruído (o grão sobre o que está aceso) e
// "soma" = pontinhos claros esparsos (o grão que aparece no PRETO — sem ele, o breu do navio ficaria liso). A força vem
// do alfa da cor do vértice (RawImage.color.a).
Shader "TheDelivery/UI/FearGrain"
{
    Properties
    {
        _MainTex ("Noise", 2D) = "grey" {}
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        ZWrite Off ZTest Always Cull Off
        Blend One SrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float a = saturate(i.color.a);
                float n = tex2D(_MainTex, i.uv).r;
                float n2 = tex2D(_MainTex, i.uv * 1.37 + 0.29).r;
                float mul = lerp(1.0, 2.0 * n, a);                 // grão de contraste
                float sp = saturate((n2 - 0.5) * 2.0);
                float add = sp * sp * a * 0.22;                    // pontinhos no escuro
                return float4(add, add, add, mul);
            }
            ENDCG
        }
    }
}
