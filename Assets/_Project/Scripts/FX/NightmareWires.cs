using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.FX
{
    /// <summary>
    /// Os cabos da sala do ritual (e as antenas em cima das TVs). A cena guarda só o traçado; as malhas nascem ao ligar, em grupos: chão, alto e
    /// antenas. Montado pelo NightmareWakeSetup (Tech). O brilho que corre por eles está no RitualCable.shader.
    /// </summary>
    [ExecuteAlways]
    public sealed class NightmareWires : MonoBehaviour
    {
        /// <summary>Um cabo: trecho da lista de pontos, do aparelho até o símbolo (o sinal corre nesse sentido).</summary>
        [System.Serializable] public struct Wire { public int from, count; public float r, flat, seed; public byte kind, group; }
        [System.Serializable] public struct Prop { public byte mesh; public Vector3 at; public Quaternion turn; public float scale; }
        [SerializeField] private Vector3[] points = new Vector3[0];
        [SerializeField] private Wire[] wires = new Wire[0];
        [SerializeField] private Material cable, prop;
        [Tooltip("Antenas: em V e espinha de peixe. Precisam de leitura ligada.")] [SerializeField] private Mesh[] propMeshes = new Mesh[0];
        [SerializeField] private Prop[] props = new Prop[0];

        // cor (linear), a = pano; lisura, metal, conduz
        private static readonly (Color c, float smooth, float metal, float signal)[] Kinds =
        {
            (new Color(0.014f, 0.014f, 0.015f, 0f), 0.46f, 0f, 1f), (new Color(0.085f, 0.085f, 0.080f, 0f), 0.38f, 0f, 1f), (new Color(0.110f, 0.024f, 0.014f, 1f), 0.16f, 0f, 1f), (new Color(0.190f, 0.110f, 0.034f, 1f), 0.16f, 0f, 1f), (new Color(0.560f, 0.215f, 0.095f, 0f), 0.62f, 1f, 1f),
            (new Color(0.260f, 0.260f, 0.250f, 0f), 0.55f, 1f, 0f), (new Color(0.060f, 0.028f, 0.014f, 0f), 0.34f, 0f, 0f), (new Color(0.040f, 0.019f, 0.011f, 0f), 0.78f, 0f, 0f), (new Color(0.300f, 0.255f, 0.170f, 1f), 0.12f, 0f, 0f), (new Color(0.022f, 0.021f, 0.020f, 1f), 0.20f, 0f, 1f),
        };
        private readonly List<GameObject> made = new List<GameObject>(); private readonly List<Mesh> meshes = new List<Mesh>();
        public int Count => wires.Length; public int Triangles { get; private set; }

        private void OnEnable() { Clear(); Triangles = 0; if (cable != null && wires.Length > 0) Build(); }
        private void OnDisable() => Clear();
        private void Clear() { foreach (var g in made) Kill(g); foreach (var m in meshes) Kill(m); made.Clear(); meshes.Clear(); for (int i = transform.childCount - 1; i >= 0; i--) if (transform.GetChild(i).name.StartsWith("~")) Kill(transform.GetChild(i).gameObject); }
        private static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        private void Build()
        {
            int groups = 0; foreach (var w in wires) groups = Mathf.Max(groups, w.group + 1);
            for (int g = 0; g < groups; g++)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var tg = new List<Vector4>(); var uv = new List<Vector2>(); var k = new List<Vector4>(); var c = new List<Color>(); var t = new List<int>(); foreach (var w in wires) if (w.group == g && w.count > 1) Tube(w, v, n, tg, uv, k, c, t); if (t.Count == 0) continue;
                var m = new Mesh { name = "~Cabos_" + g, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave }; m.SetVertices(v); m.SetNormals(n); m.SetTangents(tg); m.SetUVs(0, uv); m.SetUVs(1, k); m.SetColors(c); m.SetTriangles(t, 0); Make(m, cable, g == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off);
            }
            if (props.Length == 0 || prop == null) return; var ci = new CombineInstance[props.Length]; for (int i = 0; i < props.Length; i++) ci[i] = new CombineInstance { mesh = propMeshes[props[i].mesh], transform = Matrix4x4.TRS(props[i].at, props[i].turn, Vector3.one * props[i].scale) };
            var pm = new Mesh { name = "~Antenas", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave }; pm.CombineMeshes(ci, true, true); Make(pm, prop, ShadowCastingMode.Off);
        }

        private void Make(Mesh m, Material mat, ShadowCastingMode sh) { m.RecalculateBounds(); Triangles += (int)(m.GetIndexCount(0) / 3); m.UploadMeshData(true); meshes.Add(m); var o = new GameObject(m.name) { layer = gameObject.layer, hideFlags = HideFlags.DontSave }; o.transform.SetParent(transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = sh; made.Add(o); }

        /// <summary>Tira os cotovelos: alisa o traçado e põe mais pontos só onde ele vira.</summary>
        private List<Vector3> Path(Wire w, bool fine)
        {
            var p = new Vector3[w.count]; for (int i = 0; i < w.count; i++) p[i] = points[w.from + i]; var o = new List<Vector3>(w.count * 2);
            for (int k = 0; k < 2 && w.count > 3; k++) { var s = (Vector3[])p.Clone(); for (int i = 1; i < p.Length - 1; i++) s[i] = p[i] * 0.5f + (p[i - 1] + p[i + 1]) * 0.25f; p = s; }
            float per = fine ? 7f : 12f; Vector3 D(int i) => p[Mathf.Min(i + 1, p.Length - 1)] - p[Mathf.Max(i, 0)];
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Mathf.Min(i + 2, p.Length - 1)]; float turn = (i > 0 ? Vector3.Angle(D(i - 1), D(i)) : 0f) + (i < p.Length - 2 ? Vector3.Angle(D(i), D(i + 1)) : 0f); int n = Mathf.Clamp(Mathf.CeilToInt(turn * 0.5f / per), 1, fine ? 5 : 3); if ((c - b).sqrMagnitude < w.r * w.r * 0.5f) n = 1;
                for (int k = 0; k < n; k++) { float t = k / (float)n; o.Add(k == 0 ? b : 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t)); }
            }
            o.Add(p[p.Length - 1]); return o;
        }

        private void Tube(Wire w, List<Vector3> v, List<Vector3> n, List<Vector4> tg, List<Vector2> uv, List<Vector4> k, List<Color> c, List<int> t)
        {
            bool fine = w.group == 0; var P = Path(w, fine); int sides = w.flat < 0.9f ? 8 : w.r < 0.0065f ? (fine ? 8 : 6) : w.r < 0.0125f ? (fine ? 12 : 8) : (fine ? 18 : 12), b = v.Count, count = P.Count; var kd = Kinds[w.kind % Kinds.Length]; var dat = new Vector4(kd.smooth, kd.metal, kd.signal, w.seed); float len = 0f; for (int i = 1; i < count; i++) len += Vector3.Distance(P[i], P[i - 1]);
            Vector3 up = Vector3.up, last = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = P[i], f = (P[Mathf.Min(i + 1, count - 1)] - P[Mathf.Max(i - 1, 0)]).normalized; if (i == 0) { up = Mathf.Abs(f.y) > 0.9f ? Vector3.right : Vector3.up; } else { up = Quaternion.FromToRotation(last, f) * up; len -= Vector3.Distance(p, P[i - 1]); } last = f; up = Vector3.ProjectOnPlane(up, f).normalized; Vector3 x = Vector3.Cross(up, f); var ta = new Vector4(f.x, f.y, f.z, w.r);
                for (int s = 0; s <= sides; s++) { float a = s * Mathf.PI * 2f / sides; Vector3 d = x * Mathf.Cos(a) + up * (Mathf.Sin(a) * w.flat); v.Add(p + d * w.r); n.Add((x * Mathf.Cos(a) * w.flat + up * Mathf.Sin(a)).normalized); tg.Add(ta); uv.Add(new Vector2(s / (float)sides, len)); k.Add(dat); c.Add(kd.c); }
                if (i == 0) continue; int q = b + i * (sides + 1); for (int s = 0; s < sides; s++) { int e = q + s, d = e - sides - 1; t.Add(d); t.Add(d + 1); t.Add(e); t.Add(d + 1); t.Add(e + 1); t.Add(e); }
            }
        }
    }
}
