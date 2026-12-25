// Tessellation para o Lit do URP: o relevo (_ParallaxMap, metros em _Parallax) vira polígono perto da câmera.
// A superfície só AFUNDA (o plano original é o ponto mais alto): cartazes, escorridos e rodapés continuam por cima.
// Cor do vértice (R) = quanto pode afundar: 0 nas quinas vivas e nas emendas entre materiais, para não abrir fresta.
#ifndef THEDELIVERY_LIT_TESSELLATION_INCLUDED
#define THEDELIVERY_LIT_TESSELLATION_INCLUDED

#define TESS_NEAR_SIZE 0.015    // menor aresta (m)
#define TESS_PER_METER 0.0125   // aresta por metro de distância
#define TESS_FADE_START 6.0
#define TESS_FADE_END 11.0
float _TessOff;                 // 1 = desliga (sonda de desempenho)

struct TessVertexIn
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 texcoord   : TEXCOORD0;
    float4 color      : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct TessControl
{
    float4 positionOS : INTERNALTESSPOS;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 texcoord   : TEXCOORD0;
    float4 color      : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct TessFactors { float edge[3] : SV_TessFactor; float inside : SV_InsideTessFactor; };

TessControl TessVertex(TessVertexIn i)
{
    TessControl o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
    o.positionOS = i.positionOS; o.normalOS = i.normalOS; o.tangentOS = i.tangentOS; o.texcoord = i.texcoord; o.color = i.color; return o;
}
float TessEdge(float3 a, float3 b)
{
    float d = distance(_WorldSpaceCameraPos, (a + b) * 0.5); float len = distance(a, b);
    return _TessOff > 0.5 || d - len * 0.5 > TESS_FADE_END ? 1.0 : clamp(len / max(TESS_NEAR_SIZE, d * TESS_PER_METER), 1.0, 64.0);
}
bool TessOutside(float3 a, float3 b, float3 c)
{
    float4 p[3] = { TransformWorldToHClip(a), TransformWorldToHClip(b), TransformWorldToHClip(c) }; const float m = 0.15;
    bool l = true, r = true, t = true, u = true, n = true;
    [unroll] for (int i = 0; i < 3; i++) { float w = p[i].w; l = l && p[i].x < -w - m; r = r && p[i].x > w + m; t = t && p[i].y < -w - m; u = u && p[i].y > w + m; n = n && w < -m; }
    return l || r || t || u || n;
}
TessFactors TessPatch(InputPatch<TessControl, 3> p)
{
    UNITY_SETUP_INSTANCE_ID(p[0]); TessFactors f;
    float3 a = TransformObjectToWorld(p[0].positionOS.xyz), b = TransformObjectToWorld(p[1].positionOS.xyz), c = TransformObjectToWorld(p[2].positionOS.xyz);
    if (TessOutside(a, b, c)) { f.edge[0] = f.edge[1] = f.edge[2] = f.inside = 0; return f; }
    f.edge[0] = TessEdge(b, c); f.edge[1] = TessEdge(c, a); f.edge[2] = TessEdge(a, b); f.inside = (f.edge[0] + f.edge[1] + f.edge[2]) / 3.0; return f;
}
[domain("tri")] [partitioning("fractional_odd")] [outputtopology("triangle_cw")] [patchconstantfunc("TessPatch")] [outputcontrolpoints(3)]
TessControl TessHull(InputPatch<TessControl, 3> p, uint id : SV_OutputControlPointID) { return p[id]; }

float3 TessSink(float3 positionOS, float3 normalOS, float2 uv, float mask)
{
    float d = distance(_WorldSpaceCameraPos, TransformObjectToWorld(positionOS)); float fade = 1.0 - smoothstep(TESS_FADE_START, TESS_FADE_END, d);
    float h = SAMPLE_TEXTURE2D_LOD(_ParallaxMap, sampler_ParallaxMap, TRANSFORM_TEX(uv, _BaseMap), clamp(log2(max(d, 1.0)), 0.0, 4.0) + 1.0).r;
    return positionOS - normalOS * ((1.0 - h) * _Parallax * mask * fade);
}
#define TESS_BARY(f) (p[0].f * w.x + p[1].f * w.y + p[2].f * w.z)

// NORMAL e POSITION têm nomes diferentes nos Attributes de cada passe
#ifndef TESS_POS
    #define TESS_POS positionOS
#endif
[domain("tri")]
Varyings TessDomain(TessFactors f, OutputPatch<TessControl, 3> p, float3 w : SV_DomainLocation)
{
    Attributes a = (Attributes)0; UNITY_TRANSFER_INSTANCE_ID(p[0], a);
    float3 n = normalize(TESS_BARY(normalOS)); float2 uv = TESS_BARY(texcoord); float mask = TESS_BARY(color.r);
    UNITY_SETUP_INSTANCE_ID(p[0]);
    a.TESS_POS = float4(TessSink(TESS_BARY(positionOS).xyz, n, uv, mask), 1.0); a.texcoord = uv;
    #ifdef TESS_NRM
        a.TESS_NRM = n; a.tangentOS = float4(normalize(TESS_BARY(tangentOS).xyz), p[0].tangentOS.w);
    #endif
    return TESS_VERT(a);
}
#endif
