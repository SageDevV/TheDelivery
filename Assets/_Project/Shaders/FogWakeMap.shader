// MAPA DO RASTRO NA NÉVOA (2026-12-18, branch neblina-volumetrica). Textura vista de cima que acompanha a câmera; o
// FogWakeField a atualiza a cada quadro com Graphics.Blit (ping-pong):
//  - rola junto com a câmera (_Scroll, em uv) — o rastro fica preso ao chão, não à câmera;
//  - ESPALHA um pouco (média dos 4 vizinhos): o corredor aberto alarga e amolece as bordas enquanto a névoa volta;
//  - FECHA linearmente: R perde dt/vida por quadro (fica aberto alguns segundos e então fecha, sem sumir de repente);
//  - PINTA cada fonte como um segmento (posição do quadro anterior → atual), sem buracos mesmo correndo.
// Canais: R = quanto abrir (0..1); G,B = deslocamento do ruído em metros (arrasto no sentido do passo); A = anel logo
// fora do corredor, onde a névoa empurrada se amontoa.
Shader "Hidden/TheDelivery/FogWakeMap"
{
    Properties { _MainTex ("Anterior", 2D) = "black" {} }
    SubShader
    {
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define SPLAT_MAX 8
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Scroll;          // xy: deslocamento (uv) da origem desde o quadro anterior
            float4 _Map;             // xy: origem xz (m), z: tamanho (m), w: dt
            float4 _Fade;            // x: perda de R por quadro, y: fator do deslocamento, z: espalhamento (0..1), w: tempo (s)
            float4 _Swirl;           // x: velocidade do giro (m/s), y: escala do giro (1/m), z: aspereza da borda (0..1)
            float4 _SplatSeg[SPLAT_MAX];   // xy → zw: segmento (m, no plano xz)
            float4 _SplatPar[SPLAT_MAX];   // x: raio, y: força, zw: arrasto (m)
            float _SplatCount;

            // ruído de valor (mundo) e seu "curl": um campo de giro sem divergência — a névoa entra de volta no corredor
            // em redemoinhos, sem encolher nem inchar
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }
            float2 Curl(float2 p)
            {
                const float e = 0.15;
                float a = VNoise(p + float2(0, e)) - VNoise(p - float2(0, e));
                float b = VNoise(p + float2(e, 0)) - VNoise(p - float2(e, 0));
                return float2(a, -b) / (2 * e);
            }

            float4 Prev(float2 uv)
            {
                if (uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1) return 0;
                return tex2D(_MainTex, uv);
            }

            float4 frag (v2f_img i) : SV_Target
            {
                float2 w = _Map.xy + i.uv * _Map.z;       // posição no mundo (xz) deste texel
                // lê o quadro anterior rolado com a câmera e carregado pelo campo de giro
                float2 swirl = Curl(w * _Swirl.y + float2(_Fade.w * 0.11, -_Fade.w * 0.07)) * (_Swirl.x * _Map.w);
                float2 uv = i.uv + _Scroll.xy - swirl / _Map.z;
                float2 t = _MainTex_TexelSize.xy;
                float4 c = Prev(uv);
                float4 n = (Prev(uv + float2(t.x, 0)) + Prev(uv - float2(t.x, 0)) + Prev(uv + float2(0, t.y)) + Prev(uv - float2(0, t.y))) * 0.25;
                c = lerp(c, n, _Fade.z);
                c.r = max(c.r - _Fade.x, 0);
                c.a = max(c.a - _Fade.x * 1.3, 0);
                c.gb *= _Fade.y;

                float edge = 1 + _Swirl.z * (VNoise(w * 2.3 + _Fade.w * 0.25) - 0.5) * 2;   // borda irregular
                int count = (int)min(_SplatCount, SPLAT_MAX);
                for (int k = 0; k < count; k++)
                {
                    float2 a = _SplatSeg[k].xy, b = _SplatSeg[k].zw;
                    float2 ab = b - a;
                    float h = saturate(dot(w - a, ab) / max(dot(ab, ab), 1e-5));
                    float d = length(w - (a + ab * h)) * edge;
                    float r = _SplatPar[k].x;
                    float f = 1 - smoothstep(r * 0.5, r, d);
                    c.r = max(c.r, _SplatPar[k].y * f);
                    float ring = (d - r * 1.2) / (r * 0.35);
                    c.a = max(c.a, _SplatPar[k].y * exp(-ring * ring) * (1 - f));
                    c.gb = lerp(c.gb, _SplatPar[k].zw, f * 0.5);
                }
                return c;
            }
            ENDCG
        }
    }
}
