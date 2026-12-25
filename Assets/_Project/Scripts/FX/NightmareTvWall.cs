using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.FX
{
    /// <summary>
    /// As pilhas de TVs da sala do ritual. A cena guarda só a planta (posição, giro, modelo); as malhas são combinadas por setor ao ligar,
    /// senão seriam centenas de objetos ou centenas de MB de malha gravada. A cor do vértice leva a semente, a distância do centro (elas
    /// acendem em onda) e o tom; a mesma cor apaga a moldura junto com a tela. As soltas continuam objetos à parte: a telecinese as levanta.
    /// Montado pelo NightmareWakeSetup com os seis aparelhos do build_ritual_tvs.py.
    /// </summary>
    [ExecuteAlways]
    public sealed class NightmareTvWall : MonoBehaviour
    {
        /// <summary>lod: 0 inteira (ao alcance da mão), 1 de perto, 2 do fundo.</summary>
        [System.Serializable] public struct Tv { public Vector3 at; public Quaternion turn; public byte model, sector, lod; public bool dead; public float seed, order; }
        [SerializeField] private Tv[] stack = new Tv[0];
        [Tooltip("As que a telecinese levanta: um objeto por TV, na mesma ordem de looseTv.")] [SerializeField] private Transform[] loose = new Transform[0];
        [SerializeField] private Tv[] looseTv = new Tv[0];
        [Tooltip("Três malhas por modelo, na ordem do lod. Precisam de leitura ligada. Submalha 0 carcaça, 1 vidro.")] [SerializeField] private Mesh[] meshes = new Mesh[0];
        [Tooltip("Um material por atlas.")] [SerializeField] private Material[] bodies = new Material[0];
        [Tooltip("Atlas de cada modelo.")] [SerializeField] private int[] atlas = new int[0];
        [SerializeField] private Material screen;

        private static readonly int OnId = Shader.PropertyToID("_On"), GainId = Shader.PropertyToID("_Gain"), StaggerId = Shader.PropertyToID("_Stagger"), RageId = Shader.PropertyToID("_Rage"), PullId = Shader.PropertyToID("_Pull"), PulseOId = Shader.PropertyToID("_PulseO"), PulseRId = Shader.PropertyToID("_PulseR"), PulseKId = Shader.PropertyToID("_PulseK");
        private readonly List<GameObject> made = new List<GameObject>(); private readonly List<Mesh> madeMeshes = new List<Mesh>(); private Material[] live = new Material[0];   // as carcaças e, por último, a tela
        public int Count => stack.Length + loose.Length; public long Triangles { get; private set; }
        public Transform[] Loose => loose; public IReadOnlyList<Tv> Stack => stack; public IReadOnlyList<GameObject> Made => made;

        private void OnEnable() { Clear(); Triangles = 0; if (screen != null && meshes.Length > 0 && meshes[0] != null) Build(); }
        private void OnDisable() => Clear();
        private void Clear()
        {
            foreach (var g in made) Kill(g); foreach (var m in madeMeshes) Kill(m); foreach (var m in live) Kill(m); made.Clear(); madeMeshes.Clear(); live = new Material[0];
            for (int i = transform.childCount - 1; i >= 0; i--) if (transform.GetChild(i).name.StartsWith("~")) Kill(transform.GetChild(i).gameObject);
        }
        private static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        /// <summary>Ligadas (0..1), fúria do chuvisco e o quanto a criatura puxa a imagem.</summary>
        public void Set(float on, float stagger, float rage, float pull) { foreach (var m in live) { m.SetFloat(OnId, on); m.SetFloat(StaggerId, stagger); m.SetFloat(RageId, rage); m.SetFloat(PullId, pull); } }
        /// <summary>Um clarão que corre de TV em TV a partir de um ponto.</summary>
        public void Pulse(Vector3 from, float radius, float power) { if (live.Length == 0) return; var m = live[live.Length - 1]; m.SetVector(PulseOId, from); m.SetFloat(PulseRId, radius); m.SetFloat(PulseKId, power); }

        // vértice de 40 bytes: são mais de um milhão deles
        [StructLayout(LayoutKind.Sequential)] private struct Vert { public Vector3 p; public short nx, ny, nz, nw, tx, ty, tz, tw; public Color32 c; public ushort u, v; public Color32 g; }
        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4), new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),
        };
        private static short S(float x) => (short)(Mathf.Clamp(x, -1f, 1f) * 32767f);

        private sealed class Part { public Vector3[] v, n; public Vector4[] t; public Vector2[] uv, g; public int[] tri; }
        private static Part Cut(Mesh m, int sub)
        {
            var tri = m.GetTriangles(sub); var v = m.vertices; var n = m.normals; var t = m.tangents; var uv = m.uv; var g = m.uv2; var map = new int[v.Length]; var o = new List<int>(); for (int i = 0; i < tri.Length; i++) { int k = map[tri[i]]; if (k == 0) { o.Add(tri[i]); k = map[tri[i]] = o.Count; } tri[i] = k - 1; }
            var p = new Part { v = new Vector3[o.Count], n = new Vector3[o.Count], t = new Vector4[o.Count], uv = new Vector2[o.Count], g = new Vector2[o.Count], tri = tri }; for (int i = 0; i < o.Count; i++) { int k = o[i]; p.v[i] = v[k]; p.n[i] = n[k]; p.t[i] = t.Length > k ? t[k] : new Vector4(1, 0, 0, 1); p.uv[i] = uv[k]; p.g[i] = g.Length > k ? g[k] : Vector2.zero; } return p;
        }

        private void Build()
        {
            live = new Material[bodies.Length + 1]; for (int i = 0; i <= bodies.Length; i++) { live[i] = new Material(i < bodies.Length ? bodies[i] : screen) { hideFlags = HideFlags.DontSave }; if (Application.isPlaying) live[i].SetFloat(OnId, 0f); }
            var body = new Part[meshes.Length]; var glass = new Part[meshes.Length]; for (int i = 0; i < meshes.Length; i++) { body[i] = Cut(meshes[i], 0); glass[i] = Cut(meshes[i], 1); }
            var bySector = new SortedDictionary<int, List<Tv>>(); foreach (var t in stack) { if (!bySector.TryGetValue(t.sector, out var l)) bySector[t.sector] = l = new List<Tv>(); l.Add(t); }
            foreach (var s in bySector) { bool near = false; foreach (var t in s.Value) near |= t.lod < 2; Make("~TVs_" + s.Key, transform, s.Value, body, glass, false); if (near) Shade(transform, s.Value, body, glass, false); }
            for (int i = 0; i < loose.Length && i < looseTv.Length; i++) if (loose[i] != null) Make("~TV", loose[i], new List<Tv> { looseTv[i] }, body, glass, true); for (int i = 0; i < loose.Length && i < looseTv.Length; i++) if (loose[i] != null) Shade(loose[i], new List<Tv> { looseTv[i] }, body, glass, true);
        }

        /// <summary>A sombra sai da malha do fundo: mesma silhueta, um décimo dos triângulos.</summary>
        private void Shade(Transform parent, List<Tv> tvs, Part[] body, Part[] glass, bool alone)
        {
            var l = new List<Tv>(tvs.Count); foreach (var t in tvs) { var c = t; c.lod = 2; l.Add(c); } long n = Triangles; var r = Make("~Sombra", parent, l, body, glass, alone); Triangles = n; r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        private MeshRenderer Make(string name, Transform parent, List<Tv> tvs, Part[] body, Part[] glass, bool alone)
        {
            int subs = bodies.Length + 1, nv = 0; var ni = new int[subs]; foreach (var t in tvs) { int mi = t.model * 3 + t.lod; nv += body[mi].v.Length + glass[mi].v.Length; ni[atlas[t.model]] += body[mi].tri.Length; ni[subs - 1] += glass[mi].tri.Length; }
            var v = new Vert[nv]; int total = 0; var from = new int[subs]; for (int i = 0; i < subs; i++) { from[i] = total; total += ni[i]; } var idx = new int[total]; var put = (int[])from.Clone(); int at = 0;
            foreach (var t in tvs)
            {
                int mi = t.model * 3 + t.lod; Quaternion q = alone ? Quaternion.identity : t.turn; Vector3 p = alone ? Vector3.zero : t.at; var col = new Color32((byte)(t.seed * 255f), (byte)(Mathf.Clamp01(t.order) * 255f), (byte)(Mathf.Repeat(t.seed * 5.3f, 1f) * 255f), (byte)(t.dead ? 0 : 255));
                void Add(Part a, int sub)
                {
                    int b = at; for (int i = 0; i < a.v.Length; i++) { Vector3 n = q * a.n[i], tg = q * (Vector3)a.t[i]; v[at++] = new Vert { p = p + q * a.v[i], nx = S(n.x), ny = S(n.y), nz = S(n.z), tx = S(tg.x), ty = S(tg.y), tz = S(tg.z), tw = S(a.t[i].w), c = col, u = (ushort)(Mathf.Clamp01(a.uv[i].x) * 65535f), v = (ushort)(Mathf.Clamp01(a.uv[i].y) * 65535f), g = new Color32((byte)(Mathf.Clamp01(a.g[i].x) * 255f), 0, 0, 0) }; }
                    int k = put[sub]; foreach (int i in a.tri) idx[k++] = b + i; put[sub] = k;
                }
                Add(body[mi], atlas[t.model]); Add(glass[mi], subs - 1);
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave }; m.SetVertexBufferParams(nv, Layout); m.SetVertexBufferData(v, 0, 0, nv, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); m.SetIndexBufferParams(total, IndexFormat.UInt32); m.SetIndexBufferData(idx, 0, 0, total, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            var mats = new List<Material>(); int used = 0; foreach (int n in ni) if (n > 0) used++; m.subMeshCount = used; int sm = 0; for (int i = 0; i < subs; i++) if (ni[i] > 0) { m.SetSubMesh(sm++, new SubMeshDescriptor(from[i], ni[i]), MeshUpdateFlags.DontValidateIndices); mats.Add(live[i]); } m.RecalculateBounds(); m.RecalculateUVDistributionMetrics(); m.UploadMeshData(true); madeMeshes.Add(m); Triangles += total / 3;   // a métrica de UV é o que o streaming de texturas usa para não borrar
            var o = new GameObject(name) { layer = gameObject.layer, hideFlags = HideFlags.DontSave }; o.transform.SetParent(parent, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterials = mats.ToArray(); r.shadowCastingMode = ShadowCastingMode.Off; made.Add(o); return r;
        }
    }
}
