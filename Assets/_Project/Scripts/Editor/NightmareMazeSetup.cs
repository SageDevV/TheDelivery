using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Interaction; using TheDelivery.Narrative;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering;
using Object = UnityEngine.Object;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Prólogo, o labirinto (2026-12-23): troca o corredor reto por uma planta com bifurcações, portas, becos e coisas que
    /// despencam. A planta está em <see cref="Halls"/>/<see cref="Path"/> (u = lado, d = metros desde o elevador). A beira do
    /// abismo e os últimos ~80 m não mudam de lugar; o elevador é que se aproxima. Reaproveita as peças dos instaladores
    /// anteriores (as que sobram ficam desligadas, não apagadas). Idempotente. ÚLTIMO da fila:
    /// Finish → VolumetricFog → Realism → Abyss → Elevator → este. Marcador Temp/NightmareMazeSetup.pending.
    /// </summary>
    [InitializeOnLoad]
    public static partial class NightmareMazeSetup
    {
        const string Name = "NightmareMazeSetup", ScenePath = "Assets/Scenes/Nightmare.unity", Meshes = "Assets/_Project/Models/Nightmare/Generated/", Sfx = "Assets/_Project/SoundEffects/";
        const float HW = 1.635f, Len = 341f, Late = 98f, KeepZ = 2.2f, GrowlD = 126f, CreatureD = 111f, DoorSX = 1.3f, DoorSY = 1.35f;
        static StringBuilder log; static double next;
        static NightmareMazeSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 0.5;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/" + Name + ".pending")) return;
            File.Delete("Temp/" + Name + ".pending"); Menu(); File.WriteAllText("Temp/" + Name + ".txt", log.ToString());
        };
        [MenuItem("Tools/The Delivery/Nightmare - Labirinto")]
        static void Menu() { log = new StringBuilder(); try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); } log.AppendLine("FIM"); Debug.Log(log); }

        // ------------------------------------------------------------------ a planta
        /// <summary>O caminho certo.</summary>
        internal static readonly Vector2[] Path = { V(0, 0), V(0, 24), V(14, 24), V(14, 50), V(0, 50), V(0, 142), V(-14, 142), V(-14, 172), V(8, 172), V(8, 200), V(0, 200), V(0, Len) };
        /// <summary>Os becos: da bifurcação ao fundo.</summary>
        internal static readonly (Vector2 a, Vector2 b)[] Dead = { (V(0, 24), V(-10, 24)), (V(0, 142), V(11, 142)), (V(-14, 172), V(-14, 184)), (V(8, 200), V(19, 200)) };
        /// <summary>Trechos (índice do ponto de partida) cuja 1ª lâmpada indica o lado certo.</summary>
        static readonly int[] HintLegs = { 1, 5, 7, 9 };
        static Vector2 V(float u, float d) => new Vector2(u, d);
        /// <summary>O final (2026-12-24): a fuga acaba na porta D6 (d = Fim); daí em diante, o corredor das que choram, a sala do pentagrama e a D7, já na beira. Ver NightmareMazeSetup.Wake.cs.</summary>
        internal const float Fim = 262f, Sala = 311f, SalaFim = 337f, CryW = 2.7f, SalaW = 12.5f, SalaH = 8.6f;

        /// <summary>Rodapé alto com boleado e meia-cana com frisos (saliência, altura).</summary>
        static readonly Vector2[] Skirt = Prof((0.017f, 0f), (0.017f, 0.062f), (0.0145f, 0.066f), (0.0145f, 0.072f), (0.0165f, 0.0755f), (0.0168f, 0.081f), (0.0145f, 0.0875f), (0.0095f, 0.0935f), (0.006f, 0.1f), (0f, 0.1f)),
            Rail = Prof((0f, -0.03f), (0.008f, -0.03f), (0.0095f, -0.024f), (0.0145f, -0.0205f), (0.0145f, -0.0165f), (0.0195f, -0.0125f), (0.0225f, -0.006f), (0.0232f, 0.001f), (0.0222f, 0.008f), (0.0185f, 0.014f), (0.0135f, 0.0165f), (0.0135f, 0.0205f), (0.010f, 0.026f), (0.0075f, 0.03f), (0f, 0.03f));
        static Vector2[] Prof(params (float x, float y)[] p) => p.Select(q => new Vector2(q.x, q.y)).ToArray();

        static float XC, FY, CY, H, ZA, ZE; static int layer; static Transform root, fin; static System.Random rng;
        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static Vector3 P(float u, float d, float y = 0f) => new Vector3(XC + u, FY + y, ZE - d);
        static Vector3 P(Vector2 q, float y = 0f) => P(q.x, q.y, y);

        sealed class Wall { public Vector3 o, t, n; public float len; public bool late; public readonly List<(float a, float b)> used = new List<(float, float)>(); public bool Free(float x, float h) => x - h > 0.1f && x + h < len - 0.1f && !used.Any(q => q.a < x + h && q.b > x - h); public void Take(float x, float h) => used.Add((x - h, x + h)); public Vector3 At(float x, float y, float gap = 0.004f) => o + t * x + Vector3.up * y + n * gap; }
        static readonly List<Wall> walls = new List<Wall>();

        sealed class MB { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> u = new List<Vector2>(); public readonly List<int> t = new List<int>(); public readonly List<Color> c = new List<Color>();
            /// <summary>a, b (sobe), c, d (desce): horário visto de quem olha a face.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud) { int o = v.Count; v.AddRange(new[] { a, b, c, d }); u.AddRange(new[] { ua, ub, uc, ud }); for (int i = 0; i < 4; i++) n.Add(nn); bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), nn) < 0f; t.AddRange(flip ? new[] { o, o + 2, o + 1, o, o + 3, o + 2 } : new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); }
            static List<float> Cuts(float a, float b, bool pinA, bool pinB) { var l = new List<float> { a }; if (pinA) l.Add(a + 0.04f); int k = Mathf.Max(1, Mathf.CeilToInt((b - a) / 0.5f)); for (int i = 1; i < k; i++) { float x = a + (b - a) * i / k; if (x - a > 0.08f && b - x > 0.08f) l.Add(x); } if (pinB) l.Add(b - 0.04f); l.Add(b); return l; }
            /// <summary>Superfície em grade para o LitTess: o + x*ax + y*ay. pin = borda que não pode afundar (quina viva, emenda).</summary>
            public void Grid(Vector3 o, Vector3 ax, float x0, float x1, Vector3 ay, float y0, float y1, Vector3 nn, System.Func<float, float, Vector2> uv, bool pinX0, bool pinX1, bool pinY0, bool pinY1)
            {
                var xs = Cuts(x0, x1, pinX0, pinX1); var ys = Cuts(y0, y1, pinY0, pinY1); int b0 = v.Count, nx = xs.Count; bool flip = Vector3.Dot(Vector3.Cross(ay, ax), nn) < 0f;
                for (int j = 0; j < ys.Count; j++) for (int i = 0; i < nx; i++) { v.Add(o + ax * xs[i] + ay * ys[j]); n.Add(nn); u.Add(uv(xs[i], ys[j])); bool z = pinX0 && i == 0 || pinX1 && i == nx - 1 || pinY0 && j == 0 || pinY1 && j == ys.Count - 1; c.Add(z ? Color.black : Color.white); }
                for (int j = 0; j < ys.Count - 1; j++) for (int i = 0; i < nx - 1; i++) { int a = b0 + j * nx + i, d = a + 1, e = a + nx, f = e + 1; t.AddRange(flip ? new[] { a, d, e, d, f, e } : new[] { a, e, d, d, e, f }); }
            }
            /// <summary>Perfil (x = saliência, y = altura) corrido de a até b, com topos fechados.</summary>
            public void Mould(Vector3 a, Vector3 b, Vector3 nn, Vector2[] p)
            {
                var d = (b - a).normalized; float L = (b - a).magnitude, s0 = Vector3.Dot(a, d); Vector3 At(Vector3 q, Vector2 k) => q + nn * k.x + Vector3.up * k.y; float w = 0;
                for (int i = 0; i < p.Length - 1; i++) { var e = p[i + 1] - p[i]; float h = e.magnitude; Vector3 N(int q) { Vector2 g = Vector2.zero; foreach (int z in new[] { q - 1, q }) if (z >= 0 && z < p.Length - 1) { var y = (p[z + 1] - p[z]).normalized; if (Vector2.Dot(y, e.normalized) > 0.55f) g += new Vector2(y.y, -y.x); } g.Normalize(); return nn * g.x + Vector3.up * g.y; } int o = v.Count; var n0 = N(i); var n1 = N(i + 1); Vector3 v0 = At(a, p[i]), v1 = At(a, p[i + 1]), v2 = At(b, p[i + 1]), v3 = At(b, p[i]); v.AddRange(new[] { v0, v1, v2, v3 }); n.AddRange(new[] { n0, n1, n1, n0 }); u.AddRange(new[] { new Vector2(s0, w), new Vector2(s0, w + h), new Vector2(s0 + L, w + h), new Vector2(s0 + L, w) }); bool flip = Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), n0 + n1) < 0f; t.AddRange(flip ? new[] { o, o + 2, o + 1, o, o + 3, o + 2 } : new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); w += h; }
                foreach (var (q, g) in new[] { (a, -d), (b, d) }) { int o = v.Count; foreach (var k in p) { v.Add(At(q, k)); n.Add(g); u.Add(new Vector2(k.y, k.x)); } for (int i = 1; i < p.Length - 1; i++) { bool flip = Vector3.Dot(Vector3.Cross(v[o + i] - v[o], v[o + i + 1] - v[o]), g) < 0f; t.AddRange(flip ? new[] { o, o + i + 1, o + i } : new[] { o, o + i, o + i + 1 }); } }
            }
            public void Box(Vector3 c, Vector3 s) {
 foreach (var ax in new[] { Vector3.right, Vector3.up, Vector3.forward }) foreach (float g in new[] { -1f, 1f }) { var nn = ax * g; var p = ax == Vector3.up ? Vector3.forward : Vector3.up; var q = Vector3.Cross(nn, p); var m = c + Vector3.Scale(nn, s) / 2f; var dp = Vector3.Scale(p, s) / 2f; var dq = Vector3.Scale(q, s) / 2f; float lp = dp.magnitude * 2f, lq = dq.magnitude * 2f; bool lay = lq < lp; Vector2 U(float x, float y) => lay ? new Vector2(y * lp, x * lq) : new Vector2(x * lq, y * lp); Quad(m - dp - dq, m + dp - dq, m + dp + dq, m - dp + dq, nn, U(0, 0), U(0, 1), U(1, 1), U(1, 0)); } } }
        static Mesh Save(MB b, string name)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(b.v); m.SetNormals(b.n); m.SetUVs(0, b.u); m.SetTriangles(b.t, 0); if (b.c.Count == b.v.Count) m.SetColors(b.c); m.RecalculateBounds(); m.RecalculateTangents();
            string p = Meshes + name + ".asset"; var ex = AssetDatabase.LoadAssetAtPath<Mesh>(p); if (ex) { ex.Clear(); EditorUtility.CopySerialized(m, ex); EditorUtility.SetDirty(ex); return ex; } AssetDatabase.CreateAsset(m, p); return m;
        }
        static Transform G(string n, Transform p = null) { var g = new GameObject(n) { layer = layer }; g.transform.SetParent(p ? p : root, false); return g.transform; }
        static GameObject Place(string n, MB b, Material m, Transform p, ShadowCastingMode sh = ShadowCastingMode.TwoSided) { var g = G(n, p).gameObject; g.AddComponent<MeshFilter>().sharedMesh = Save(b, "NZ_" + n); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = sh; return g; }
        static void Set(Object o, params (string f, object v)[] fs)
        {
            var so = new SerializedObject(o);
            foreach (var (f, v) in fs)
            {
                var p = so.FindProperty(f); if (p == null) { log.AppendLine($"ERRO campo {f} em {o.GetType().Name}"); continue; }
                if (v is float x) p.floatValue = x; else if (v is int i) { if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = i; else p.intValue = i; } else if (v is bool b) p.boolValue = b; else if (v is Vector3 q) p.vector3Value = q;
                else if (v is System.Collections.IEnumerable list && !(v is Object)) { var l = list.Cast<Object>().ToList(); p.arraySize = l.Count; for (int k = 0; k < l.Count; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = l[k]; }
                else p.objectReferenceValue = v as Object;
            }
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(o);
        }
        static AudioClip Clip(params string[] names) { foreach (var n in names) foreach (var e in new[] { ".wav", ".mp3" }) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + n + e); if (c) return c; } log.AppendLine("sem som " + names[0]); return null; }
        static AudioSource Src(Transform p, float min = 2.5f, float max = 32f) { var s = p.gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 1f; s.minDistance = min; s.maxDistance = max; s.rolloffMode = AudioRolloffMode.Logarithmic; s.dopplerLevel = 0f; return s; }

        // ------------------------------------------------------------------ peças prontas da cena
        static Dictionary<string, List<GameObject>> parts;
        static string Stem(string n) => new string(n.TakeWhile(c => !char.IsDigit(c)).ToArray());
        static GameObject Take(string stem, Vector3 p, Quaternion q, Transform par, int pick = 0)
        {
            if (!parts.TryGetValue(stem, out var l)) { log.AppendLine("ERRO sem peça " + stem); return null; }
            var g = Object.Instantiate(l[pick % l.Count], par); g.name = l[pick % l.Count].name; g.SetActive(true); g.transform.SetPositionAndRotation(p, q); foreach (var t in g.GetComponentsInChildren<Transform>(true)) { GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); t.gameObject.layer = layer; } return g;
        }
        static GameObject OnWall(string stem, Wall w, float x, float y, float half, Transform par, float roll = 0f, float gap = 0.004f, int pick = 0) { w.Take(x, half); return Take(stem, w.At(x, y, gap), Quaternion.LookRotation(w.n) * Quaternion.Euler(0, 0, roll), par, pick); }
        /// <summary>A parede que passa por (u,d) com a normal dada, e a posição ao longo dela.</summary>
        static (Wall w, float x) Near(float u, float d, Vector3 n) { var p = P(u, d); var w = walls.Where(k => Vector3.Dot(k.n, n) > 0.9f && Mathf.Abs(Vector3.Dot(p - k.o, k.n)) < 0.3f).FirstOrDefault(k => { float x = Vector3.Dot(p - k.o, k.t); return x >= 0f && x <= k.len; }); if (w == null) throw new System.Exception($"sem parede em u {u} d {d}"); return (w, Vector3.Dot(p - w.o, w.t)); }

        static void Run()
        {
            rng = new System.Random(2323); walls.Clear(); Directory.CreateDirectory(Meshes);
            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }
            foreach (var g in sc.GetRootGameObjects().Where(o => o.name == "NightmareMaze")) Object.DestroyImmediate(g);
            var roots = sc.GetRootGameObjects(); fin = roots.First(o => o.name == "NightmareFinish").transform; var elev = roots.First(o => o.name == "NightmareElevator").transform;
            foreach (var t in fin.Find("Lights").Cast<Transform>().Where(t => t.name.StartsWith("MazeClone")).ToList()) Object.DestroyImmediate(t.gameObject);
            var fl = fin.Find("Surfaces/Floor_Clean").GetComponent<Renderer>().bounds; var fd = fin.Find("Surfaces/Floor_Dirty").GetComponent<Renderer>().bounds; var ce = fin.Find("Surfaces/Ceiling").GetComponent<Renderer>().bounds;
            XC = (fl.min.x + fl.max.x) / 2f; FY = fl.max.y; CY = ce.min.y; H = CY - FY; ZA = fd.min.z; ZE = ZA + Len; float oldZE = fl.max.z; layer = fin.Find("Surfaces").GetChild(0).gameObject.layer;
            log.AppendLine($"piso {FY:F2}, teto {CY:F2}, beira z {ZA:F2}, elevador z {oldZE:F2} → {ZE:F2}");
            root = new GameObject("NightmareMaze") { layer = layer }.transform; var dir = roots.SelectMany(g => g.GetComponentsInChildren<NightmareDirector>(true)).First(); var ds = new SerializedObject(dir); Transform Ref(string f) { var o = ds.FindProperty(f).objectReferenceValue; return o is GameObject g ? g.transform : (o as Component)?.transform; }

            // ---------------- o que existia: guarda as peças, desliga o que não é dos últimos metros
            float keep = ZA + KeepZ; parts = new Dictionary<string, List<GameObject>>(); int nOff = 0, nKeep = 0;
            void Learn(Transform t) { string s = Stem(t.name); if (!parts.TryGetValue(s, out var l)) parts[s] = l = new List<GameObject>(); l.Add(t.gameObject); }
            foreach (Transform grp in fin)
            {
                if (grp.name == "Lights") continue;
                if (grp.name == "Surfaces") { foreach (var r in grp.GetComponentsInChildren<MeshRenderer>(true)) { r.enabled = false; EditorUtility.SetDirty(r); } continue; }
                foreach (var t in (grp.name == "Realism" ? grp.Cast<Transform>().SelectMany(g => g.Cast<Transform>()) : grp.Cast<Transform>()).ToList())
                {
                    if (t.parent.name == "Surfaces") { t.GetComponent<MeshRenderer>().enabled = false; continue; }
                    if (t.name.StartsWith("Lore_")) continue;
                    Learn(t); if (t.name == "ElevatorFront" || t.name == "BrokenEdge") continue;
                    bool on = t.position.z < keep; if (t.gameObject.activeSelf != on) { t.gameObject.SetActive(on); EditorUtility.SetDirty(t.gameObject); } if (on) nKeep++; else nOff++;
                }
            }
            foreach (var r in roots.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).Where(r => r.transform.parent && r.transform.parent.name == "Corridor")) { r.enabled = false; EditorUtility.SetDirty(r); PrefabUtility.RecordPrefabInstancePropertyModifications(r); foreach (var c in r.GetComponents<Collider>()) { c.enabled = false; EditorUtility.SetDirty(c); PrefabUtility.RecordPrefabInstancePropertyModifications(c); } }
            log.AppendLine($"peças antigas: {nKeep} ficam na reta final, {nOff} desligadas (modelos para as cópias)");

            // ---------------- a planta: retângulos → piso, teto e contorno
            var walk = Path.Zip(Path.Skip(1), (a, b) => (a, b)).ToList(); walk[walk.Count - 1] = (walk[walk.Count - 1].a, V(0, Fim - HW)); var legs = walk.Concat(Dead).ToList();
            var rects = legs.Select(l => (u0: Mathf.Min(l.a.x, l.b.x) - HW, u1: Mathf.Max(l.a.x, l.b.x) + HW, d0: Mathf.Min(l.a.y, l.b.y) - HW, d1: Mathf.Max(l.a.y, l.b.y) + HW)).Select(r => (r.u0, r.u1, d0: Mathf.Max(0f, r.d0), d1: Mathf.Min(Len, r.d1))).ToList(); rects.Add((-CryW, CryW, Fim, Sala)); rects.Add((-SalaW, SalaW, Sala, SalaFim)); rects.Add((-HW, HW, SalaFim, Len));
            var us = rects.SelectMany(r => new[] { r.u0, r.u1 }).Distinct().OrderBy(x => x).ToList(); var dd = rects.SelectMany(r => new[] { r.d0, r.d1 }).Append(Late).Distinct().OrderBy(x => x).ToList();
            List<float> Clean(List<float> l) { var o = new List<float>(); foreach (var x in l) if (o.Count == 0 || x - o[o.Count - 1] > 0.002f) o.Add(x); return o; } us = Clean(us); dd = Clean(dd);
            bool Open(int i, int j) { if (i < 0 || j < 0 || i >= us.Count - 1 || j >= dd.Count - 1) return false; float u = (us[i] + us[i + 1]) / 2f, d = (dd[j] + dd[j + 1]) / 2f; return rects.Any(r => u > r.u0 && u < r.u1 && d > r.d0 && d < r.d1); }
            var mats = new[] { "NmFloor", "NmFloorDirty", "NmPlaster", "NmPlasterPeel", "NmPetrol", "NmPetrolPeel", "NmWood", "NmBrick", "NmConcrete" }.ToDictionary(n => n, NightmareRealismSetup.Mat); foreach (var n in new[] { "NmFloor", "NmFloorDirty", "NmPlaster", "NmPlasterPeel", "NmPetrol", "NmPetrolPeel" }) mats[n + "Tess"] = NightmareRealismSetup.TessMat(n);
            MB flS = new MB(), ceS = new MB(), flA = new MB(), flB = new MB(), cei = new MB(), loA = new MB(), loB = new MB(), upA = new MB(), upB = new MB(), trim = new MB();
            for (int i = 0; i < us.Count - 1; i++) for (int j = 0; j < dd.Count - 1; j++) if (Open(i, j))
            {
                bool late = dd[j] >= Late - 0.01f; Vector3 a = P(us[i], dd[j]), b = P(us[i], dd[j + 1]), c = P(us[i + 1], dd[j + 1]), e = P(us[i + 1], dd[j]); Vector2 U(Vector3 q, float s) => new Vector2(q.x, q.z) / s; var up = Vector3.up * H;
                float w = us[i + 1] - us[i], l = dd[j + 1] - dd[j]; bool seam0 = Mathf.Abs(dd[j] - Late) < 0.01f || dd[j] < 0.01f, seam1 = Mathf.Abs(dd[j + 1] - Late) < 0.01f || dd[j + 1] > Len - 0.01f;
                void Slab(MB m, Vector3 o, Vector3 nn, float div, bool pins)
                {
                    m.Grid(o, Vector3.right, 0, w, Vector3.back, 0, l, nn, (x, y) => U(o + Vector3.right * x + Vector3.back * y, div), false, false, pins && seam0, pins && seam1 || dd[j + 1] > Len - 0.01f);
                    const float k = 0.03f; bool e0 = pins && seam0, e1 = pins && seam1;   // aba que entra 3 cm por baixo da parede: a parede também afunda
                    if (!Open(i - 1, j)) m.Grid(o, Vector3.right, -k, 0, Vector3.back, 0, l, nn, (x, y) => U(o + Vector3.right * x + Vector3.back * y, div), false, false, e0, e1); if (!Open(i + 1, j)) m.Grid(o, Vector3.right, w, w + k, Vector3.back, 0, l, nn, (x, y) => U(o + Vector3.right * x + Vector3.back * y, div), false, false, e0, e1);
                    if (!Open(i, j - 1) && dd[j] > 0.01f) m.Grid(o, Vector3.right, 0, w, Vector3.back, -k, 0, nn, (x, y) => U(o + Vector3.right * x + Vector3.back * y, div), false, false, false, false); if (!Open(i, j + 1) && dd[j + 1] < Len - 0.01f) m.Grid(o, Vector3.right, 0, w, Vector3.back, l, l + k, nn, (x, y) => U(o + Vector3.right * x + Vector3.back * y, div), false, false, false, false);
                }
                bool sala = dd[j] > Sala - 0.01f && dd[j + 1] < SalaFim + 0.01f; if (sala) up = Vector3.up * SalaH; Slab(sala ? flS : late ? flB : flA, a, Vector3.up, sala ? 2.4f : 1, !sala); Slab(sala ? ceS : cei, a + up, Vector3.down, 2, false);

            }
            // contorno: junta as arestas vizinhas da mesma linha
            void Edge(bool along, int line, float at, Vector3 n, System.Func<int, bool> has, List<float> cuts)
            {
                for (int k = 0; k < cuts.Count - 1; k++)
                {
                    if (!has(k)) continue; int k0 = k; bool late = along ? cuts[k] >= Late - 0.01f : at >= Late; while (k + 1 < cuts.Count - 1 && has(k + 1) && (!along || cuts[k + 1] >= Late - 0.01f == late)) k++;
                    Vector3 p0 = along ? P(at, cuts[k0]) : P(cuts[k0], at), p1 = along ? P(at, cuts[k + 1]) : P(cuts[k + 1], at); var t = Vector3.Cross(n, Vector3.up); if (Vector3.Dot(p1 - p0, t) < 0) (p0, p1) = (p1, p0);
                    walls.Add(new Wall { o = p0, t = t, n = n, len = (p1 - p0).magnitude, late = late });
                }
            }
            for (int i = 0; i < us.Count; i++) { int I = i; Edge(true, i, us[i], Vector3.right, k => Open(I, k) && !Open(I - 1, k), dd); Edge(true, i, us[i], Vector3.left, k => Open(I - 1, k) && !Open(I, k), dd); }
            for (int j = 1; j < dd.Count - 1; j++) { int J = j; if (Mathf.Abs(dd[j] - Fim) < 0.01f) { Edge(false, j, dd[j], Vector3.back, k => Open(k, J) && !Open(k, J - 1), us); continue; } Edge(false, j, dd[j], Vector3.back, k => Open(k, J) && !Open(k, J - 1), us); Edge(false, j, dd[j], Vector3.forward, k => Open(k, J - 1) && !Open(k, J), us); }
            var col = G("Colliders");
            void Box(Vector3 c, Vector3 s, Transform p) { var b = p.gameObject.AddComponent<BoxCollider>(); b.center = p.InverseTransformPoint(c); b.size = p.rotation == Quaternion.identity ? s : Abs(Quaternion.Inverse(p.rotation) * s); }
            foreach (var w in walls)
            {
                Vector3 a = w.o, b = w.o + w.t * w.len, y = Vector3.up; float s = Vector3.Dot(a, w.t);
                // ponta da parede: canto fechado entra 3 cm na vizinha; quina viva, emenda e beirada ficam presas ao plano
                bool In(Vector3 q) { float qu = q.x - XC, qd = ZE - q.z; return rects.Any(r => qu > r.u0 && qu < r.u1 && qd > r.d0 && qd < r.d1); } bool Shut(Vector3 p, float g) => !In(p + w.t * g * 0.05f + w.n * 0.05f) && ZE - p.z > 0.02f && ZE - p.z < Len - 0.02f; bool c0 = Shut(a, -1f), c1 = Shut(b, 1f); float x0 = c0 ? -0.03f : 0f, x1 = w.len + (c1 ? 0.03f : 0f);
                (w.late ? loB : loA).Grid(a, w.t, x0, x1, y, -0.03f, 1.21f, w.n, (p, q) => new Vector2((s + p) / 1.2f, q / 1.2f), !c0, !c1, false, false);

                (w.late ? upB : upA).Grid(a, w.t, x0, x1, y, 1.19f, (Tall(w) ? SalaH : H) + 0.03f, w.n, (p, q) => new Vector2((s + p) / 2f, (q - 1.2f) / 2f), !c0, !c1, false, false);
                { float wh = Tall(w) ? SalaH : H; Box((a + b) / 2f + y * wh / 2f - w.n * 0.15f, Abs(w.t) * (w.len + 0.3f) + Vector3.up * wh + Abs(w.n) * 0.3f, col); }
            }
            foreach (var r in rects) { Vector3 a = P(r.u0, r.d0), b = P(r.u1, r.d1), c = (a + b) / 2f, s = Abs(b - a); Box(c + Vector3.down * 0.203f, s + Vector3.up * 0.4f, col); Box(c + Vector3.up * (H + 0.15f), s + Vector3.up * 0.3f, col); }
            var su = G("Surfaces"); Place("FloorSala", flS, mats["NmConcrete"], su); Place("CeilingSala", ceS, mats["NmPlasterPeel"], su); Place("FloorClean", flA, mats["NmFloorTess"], su); Place("FloorDirty", flB, mats["NmFloorDirtyTess"], su); Place("Ceiling", cei, mats["NmPlasterPeelTess"], su); Place("LowClean", loA, mats["NmPetrolTess"], su); Place("LowPeel", loB, mats["NmPetrolPeelTess"], su); Place("UpClean", upA, mats["NmPlasterTess"], su); Place("UpPeel", upB, mats["NmPlasterPeelTess"], su);
            log.AppendLine($"{rects.Count} trechos, {walls.Count} paredes, {walls.Sum(w => w.len):F0} m de parede");

            // ---------------- o elevador e quem nasce nele
            elev.position = new Vector3(elev.position.x, elev.position.y, ZE); void Z(Transform t, float d) { if (!t) return; t.position = new Vector3(t.position.x, t.position.y, ZE - d); EditorUtility.SetDirty(t); PrefabUtility.RecordPrefabInstancePropertyModifications(t); }
            Z(Ref("spawnPoint"), 1.03f); Z(Ref("playerController"), 0.96f); Z(Ref("growlPoint"), GrowlD); Z(Ref("creatureSpawnPoint"), CreatureD);
            foreach (var (n, u, d, s) in new[] { ("Lore_Despertador", 0f, 10.44f, -1), ("Lore_Cartaz", 14f, 30.5f, 1) }) { var t = fin.GetComponentsInChildren<Transform>(true).FirstOrDefault(q => q.name == n); if (!t) { log.AppendLine("sem " + n); continue; } var (w, x) = Near(u + s * HW, d, Vector3.left * s); t.position = w.At(x, t.position.y - FY, 0.006f); w.Take(x, 0.3f); EditorUtility.SetDirty(t); }

            // ---------------- luzes: as calhas que já existem mudam de lugar; faltou, copia
            var lampRoot = fin.Find("Lights"); var all = lampRoot.Cast<Transform>().ToList(); Light Main(Transform t) => t.GetComponentsInChildren<Light>(true).FirstOrDefault(l => !l.name.StartsWith("Fill_"));
            float[] cum = new float[Path.Length]; for (int i = 1; i < Path.Length; i++) cum[i] = cum[i - 1] + (Path[i] - Path[i - 1]).magnitude; float S(int leg, float x) => cum[leg] + x;
            var want = new List<(Vector2 at, bool side, float s, bool hint, bool flick)>();
            for (int i = 0; i < Path.Length - 2; i++)
            {
                Vector2 a = Path[i], b = Path[i + 1], v = (b - a).normalized; float L = (b - a).magnitude; bool hint = HintLegs.Contains(i);
                var xs = i == 4 ? new[] { 4f, 14f, 6f + 24f, 18f + 24f, 6f + 48f, 18f + 48f, 78f, 87.5f }.Select((x, k) => k < 2 ? new[] { 6f, 18f }[k] : x).ToList() : new List<float>(); if (i == 3) xs.AddRange(new[] { 4.2f, 11.4f }); else if (i == 7) xs.AddRange(new[] { 4.2f, 11.7f, 19.4f }); else if (i != 4) for (float x = i == 0 ? 5f : 4.2f; x < L - 2f; x += 10.5f) xs.Add(x);
                for (int k = 0; k < xs.Count; k++) want.Add((a + v * xs[k], Mathf.Abs(v.x) > 0.5f, S(i, xs[k]), hint && k == 0, !hint && i > 4 && k % 3 == 2));
            }
            want.Add((V(0, 205f), false, S(10, 5f), false, false));
            var tail = all.Where(t => t.position.z < keep - 8f).ToList();
            log.AppendLine("reta final: " + string.Join(", ", tail.Select(t => $"{ZE - t.position.z:F0}{(Main(t) ? t.GetComponentInChildren<FlickeringLight>(true) ? "p" : "" : "x")}")));
            foreach (float d in new[] { 214f, 225f, 236f, 247f, 258f }) if (!tail.Any(t => Main(t) && Mathf.Abs(ZE - t.position.z - d) < 6f)) want.Add((V(0, d), false, S(10, d - 200f), false, false)); var pool = all.Except(tail).ToList(); var lit = pool.Where(t => Main(t) && !t.GetComponentInChildren<FlickeringLight>(true)).ToList(); var flick = pool.Where(t => Main(t) && t.GetComponentInChildren<FlickeringLight>(true)).ToList(); var deadFx = pool.Where(t => !Main(t)).ToList();
            var lamps = new List<(Light l, float s, bool hint)>(); int clones = 0;
            foreach (var q in want)
            {
                var src = q.flick && flick.Count > 0 ? flick : lit; Transform t; if (src.Count > 1 || src == flick && src.Count > 0) { t = src[0]; src.RemoveAt(0); } else { t = Object.Instantiate(lit[0].gameObject, lampRoot).transform; t.name = $"MazeClone_{clones++:00}"; }
                t.gameObject.SetActive(true); t.SetPositionAndRotation(new Vector3(XC + q.at.x, CY - 0.001f, ZE - q.at.y), Quaternion.Euler(0, q.side ? 0 : 90, 0)); if (Mathf.Abs(q.at.x) < 0.1f && q.at.y > Late && q.at.y < 121f) { float su0 = q.at.y < 110f ? 0.95f : -0.95f; t.SetPositionAndRotation(P(su0, q.at.y, 0.001f), Quaternion.Euler(0, 90, 180)); }   /* de cabeça para baixo: a calha brota do chão */
                var l = Main(t); l.enabled = true; t.GetComponent<FixtureGlow>().Configure(l, false); EditorUtility.SetDirty(t.GetComponent<FixtureGlow>()); lamps.Add((l, q.s, q.hint));
            }
            foreach (var t in lit.Concat(flick)) t.gameObject.SetActive(false);
            foreach (var t in tail) { t.gameObject.SetActive(true); var l = Main(t); if (l) lamps.Add((l, S(10, ZE - t.position.z - 200f), false)); }
            foreach (var (t, i) in deadFx.Select((t, i) => (t, i))) { bool on = i < Dead.Length; t.gameObject.SetActive(on); if (!on) continue; var (a, b) = Dead[i]; var at = b; t.SetPositionAndRotation(new Vector3(XC + at.x, CY - 0.001f, ZE - at.y), Quaternion.Euler(0, Mathf.Abs((b - a).x) > 0.5f ? 0 : 90, 0)); t.GetComponent<FixtureGlow>().Configure(null, true); }
            lamps = lamps.OrderBy(q => q.s).ToList(); log.AppendLine($"{lamps.Count} lâmpadas ({lamps.Count(q => q.hint)} guiam, {clones} cópias, {tail.Count} calhas da reta final)");
            var allL = lamps.Select(q => q.l).ToList(); Set(dir, ("corridorLights", allL)); foreach (var r in roots.SelectMany(g => g.GetComponentsInChildren<NightmareKillerRed>(true))) Set(r, ("lights", lamps.Where(q => !q.hint).Select(q => q.l))); foreach (var r in roots.SelectMany(g => g.GetComponentsInChildren<CreepingFogLightFollow>(true))) Set(r, ("lights", allL));

            // ---------------- portas de seção
            const string gp = "Assets/_Project/Materials/Nightmare/NmExitLamp.mat"; var glow = AssetDatabase.LoadAssetAtPath<Material>(gp); if (!glow) { glow = new Material(Shader.Find("Universal Render Pipeline/Unlit")); Directory.CreateDirectory(Path_(gp)); AssetDatabase.CreateAsset(glow, gp); } glow.SetColor("_BaseColor", new Color(1.6f, 1.3f, 0.95f)); EditorUtility.SetDirty(glow);
            var doorsT = G("Doors"); var doors = new List<NightmareMazeDoor>(); var dustSrc = elev.Find("Dust").gameObject; var sparkSrc = elev.Find("Sparks").gameObject;
            ParticleSystem Puff(GameObject src, Transform p, Vector3 at, Vector3 box, string n) { var g = Object.Instantiate(src, p); g.name = n; g.layer = layer; g.transform.position = at; var ps = g.GetComponent<ParticleSystem>(); var sh = ps.shape; sh.scale = box; return ps; }
            AudioClip open = Clip("Nightmare_DoorOpen", "ApartmentDoorOpen"), slam = Clip("Nightmare_DoorSlam", "ApartmentDoorClose"), locked = Clip("Nightmare_DoorRattle", "ApartmentDoorLocked"), burst = Clip("Nightmare_DoorBurst", "Act4KitchenCrash"), crash = Clip("Nightmare_FurnitureCrash", "Act4KitchenCrash"), creak = Clip("Nightmare_FurnitureCreak", "ReceptionProductsDoorCreak"), snap = Clip("Nightmare_LampSnap", "FlickerBuzz_02"), glass = Clip("Nightmare_LampCrash", "BrokenGlass_Placeholder"), ring = Clip("LandlineRingLoop"), knock = Clip("Nightmare_DoorKnock", "ApartmentKnocking");
            foreach (var (n, u, d, jam, slams, seals) in new[] { ("D1", 14f, 36f, 0f, true, false), ("D2", 0f, 74f, 0f, true, false), ("D3", 0f, 98f, 0f, true, true), ("D4", -14f, 163f, 0f, false, false), ("D5", 8f, 191f, 1.25f, false, false), ("D6", 0f, Fim - 0.1f, 0f, false, false), ("D7", 0f, SalaFim + 0.1f, 0f, false, false) })
            {
                bool late = d > Late - 1f; var lo = mats[late ? "NmPetrolPeel" : "NmPetrol"]; var hi = mats[late ? "NmPlasterPeel" : "NmPlaster"]; var loT = mats[late ? "NmPetrolPeelTess" : "NmPetrolTess"]; var hiT = mats[late ? "NmPlasterPeelTess" : "NmPlasterTess"]; var t = G(n, doorsT); t.SetPositionAndRotation(P(u, d), Quaternion.LookRotation(Vector3.back)); var way = G("Doorway", t); var intact = G("Intact", way); var wreck = G("Wreck", t); float g0 = 0.54f * DoorSX - 0.02f, gh = 2.17f * DoorSY - 0.02f;
                void Face(Transform par, string nm, float x0, float x1, float y0, float y1) // a mesma parede dos dois lados, espessura 0,2
                {
                    MB a = new MB(), b = new MB(); foreach (float z in new[] { -0.1f, 0.1f }) { var nn = Vector3.forward * Mathf.Sign(z); void Q(MB m, float ya, float yb, float div) { if (yb - ya < 0.01f) return; bool e0 = x0 < -HW + 0.01f, e1 = x1 > HW - 0.01f; m.Grid(new Vector3(0, 0, z), Vector3.right, x0 - (e0 ? 0.03f : 0f), x1 + (e1 ? 0.03f : 0f), Vector3.up, ya < 0.01f ? -0.03f : ya, yb > H - 0.01f ? H + 0.03f : yb, nn, (p, q) => new Vector2(p, q) / div, !e0, !e1, y0 > 0.01f && ya == y0, false); } Q(a, y0, Mathf.Min(y1, 1.21f), 1.2f); Q(b, Mathf.Max(y0, 1.19f), y1, 2f); }
                    if (a.v.Count > 0) Place($"{n}_{nm}_Lo", a, loT, par); if (b.v.Count > 0) Place($"{n}_{nm}_Up", b, hiT, par); var c = par.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0); c.size = new Vector3(x1 - x0, y1 - y0, 0.2f);
                }
                Face(way, "L", -HW, -g0, 0, H); Face(way, "R", g0, HW, 0, H); Face(intact, "Top", -g0, g0, gh, H);
                { var m = new MB(); foreach (float s in new[] { -1f, 1f }) m.Quad(new Vector3(s * g0, 0, -0.1f), new Vector3(s * g0, H, -0.1f), new Vector3(s * g0, H, 0.1f), new Vector3(s * g0, 0, 0.1f), Vector3.left * s, V(0, 0), V(0, H / 2), V(0.1f, H / 2), V(0.1f, 0)); Place(n + "_Core", m, hi, way); }
                { var m = new MB(); foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) foreach (var (y, pf) in new[] { (0f, Skirt), (1.2f, Rail) }) m.Mould(new Vector3(s * (g0 + 0.02f), y, z * 0.1f), new Vector3(s * HW, y, z * 0.1f), Vector3.forward * z, pf); Place(n + "_Trim", m, mats["NmWood"], way, ShadowCastingMode.Off); }
                var fr = Take("Door_", Vector3.zero, Quaternion.identity, intact, 1); foreach (Transform c in fr.transform.Cast<Transform>().ToList()) if (!c.name.StartsWith("Frame")) Object.DestroyImmediate(c.gameObject); fr.name = "Frame"; fr.transform.localPosition = Vector3.zero; fr.transform.localRotation = Quaternion.identity; fr.transform.localScale = new Vector3(DoorSX, DoorSY, 1f);
                var lf = G("Leaf", intact); lf.localPosition = new Vector3(-0.4525f * DoorSX, 0, 0); var lm = Take("Door_", Vector3.zero, Quaternion.identity, lf, 1); foreach (Transform c in lm.transform.Cast<Transform>().ToList()) if (c.name.StartsWith("Frame")) Object.DestroyImmediate(c.gameObject); lm.name = "Mesh"; lm.transform.localPosition = Vector3.zero; lm.transform.localRotation = Quaternion.identity; lm.transform.localScale = new Vector3(DoorSX, DoorSY, 1f); { var c = lm.transform.GetChild(0); c.localPosition = new Vector3(0, 0.012f + 1.03f, 0); c.localRotation = Quaternion.identity; }
                var lc = lf.gameObject.AddComponent<BoxCollider>(); lc.center = new Vector3(0.45f * DoorSX, 1.03f * DoorSY, 0); lc.size = new Vector3(0.94f * DoorSX, 2.08f * DoorSY, 0.12f);
                // mira generosa: correndo no escuro, olhar para o vão inteiro basta
                { var a = G("Alvo", intact); a.gameObject.layer = LayerMask.NameToLayer("Interactable"); var b = a.gameObject.AddComponent<BoxCollider>(); b.isTrigger = true; b.center = new Vector3(0, 1.5f, -0.45f); b.size = new Vector3(2.2f, 3f, 1.2f); /* o alcance do jogo é 1,3 m: assim ela alcança a 2,3 m */ }
                // a luzinha de emergência por cima da porta, do lado de quem chega
                { var m = new MB(); m.Box(new Vector3(0, gh + 0.36f, -0.135f), new Vector3(0.34f, 0.13f, 0.07f)); Place(n + "_Lampiao", m, glow, intact, ShadowCastingMode.Off); var l = G("Luz", intact).gameObject.AddComponent<Light>(); l.type = LightType.Spot; l.transform.localPosition = new Vector3(0, gh + 0.34f, -0.55f); l.transform.localRotation = Quaternion.Euler(78f, 0, 0); l.spotAngle = 125f; l.innerSpotAngle = 40f; l.range = 4.6f; l.intensity = 2.6f; l.color = new Color(1f, 0.86f, 0.66f); l.shadows = LightShadows.None; UnityEngine.Rendering.Universal.LightExtensions.GetUniversalAdditionalLightData(l).renderingLayers = 3u; }
                GameObject sealedW = null; if (seals) { var s = G("Sealed", t); Face(s, "Wall", -HW, HW, 0, H); sealedW = s.gameObject; }
                for (int k = 0; k < 20; k++) { bool brick = k < 15; var c = GameObject.CreatePrimitive(PrimitiveType.Cube); c.name = "Bit"; c.layer = layer; c.transform.SetParent(wreck, false); c.transform.localPosition = new Vector3(R(-0.7f, 0.7f), R(gh - 0.4f, H - 0.4f), R(-0.05f, 0.1f)); c.transform.localRotation = Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360)); c.transform.localScale = brick ? new Vector3(0.23f, 0.07f, 0.11f) * R(0.6f, 1.1f) : new Vector3(R(0.25f, 0.5f), R(0.2f, 0.4f), 0.08f); c.GetComponent<Renderer>().sharedMaterial = brick ? mats["NmBrick"] : hi; c.AddComponent<Rigidbody>().mass = brick ? 2f : 6f; }
                { var c = Object.Instantiate(lm, wreck); c.name = "LeafBit"; c.transform.localPosition = new Vector3(-0.58f, 0, 0.1f); var b = c.AddComponent<BoxCollider>(); b.center = new Vector3(0.45f, 1.03f, 0); b.size = new Vector3(0.9f, 2.0f, 0.08f); c.AddComponent<Rigidbody>().mass = 20f; }
                var cd = t.gameObject.AddComponent<NightmareMazeDoor>(); Set(cd, ("leaf", lf), ("leafCollider", lc), ("jam", jam), ("slamBehind", slams), ("hallHalf", HW), ("gapHalf", g0), ("doorway", way.gameObject), ("sealedWall", sealedW), ("intact", intact.gameObject), ("wreck", wreck.gameObject), ("dust", Puff(dustSrc, t, P(u, d, 1.6f), new Vector3(2.4f, 3f, 0.8f), "Dust")), ("source", Src(t)), ("openClip", open), ("slamClip", slam), ("lockedClip", locked), ("burstClip", burst)); doors.Add(cd);
                foreach (var s in new[] { -1f, 1f }) foreach (var nn in new[] { 1f }) { var (w, x) = Near(u + s * HW, d, Vector3.left * s); w.Take(x, 0.35f); }
            }

            // ---------------- o que despenca
            var fallT = G("Fallers"); var fallers = new List<NightmareFaller>();
            void Topple(string piece, float u, float d, Vector3 n, float yaw, float scale, float s, bool calm = false)
            {
                var (w, x) = Near(u, d, n); w.Take(x, 0.8f); var b = fbxBounds(piece); var pv = G("Topple_" + piece, fallT); float dep = b.max.z * scale, half = b.extents.x * scale; float back = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) * half + Mathf.Cos(yaw * Mathf.Deg2Rad) * dep + 0.03f; pv.SetPositionAndRotation(w.At(x, 0f, back), Quaternion.LookRotation(n) * Quaternion.Euler(0, yaw, 0));
                var m = Take(piece, Vector3.zero, Quaternion.identity, pv); m.transform.localScale = Vector3.one * scale; m.transform.localPosition = new Vector3(0, 0.004f, -dep); m.transform.localRotation = Quaternion.identity; var f = pv.gameObject.AddComponent<NightmareFaller>();
                var au = G("Som", fallT); au.position = pv.position; Set(f, ("kind", 0), ("triggerS", s), ("inCalm", calm), ("body", pv), ("angle", 89f), ("solid", m.GetComponent<Collider>()), ("burst", Puff(dustSrc, fallT, pv.position + pv.forward * 1.1f + Vector3.up * 0.3f, new Vector3(1.8f, 0.4f, 1.8f), "Poeira")), ("source", Src(au)), ("creakClip", creak), ("hitClip", crash)); fallers.Add(f);
            }
            void Drop(float nearS, float ahead, bool calm = false)
            {
                var q = lamps.Where(k => !k.hint).OrderBy(k => Mathf.Abs(k.s - nearS)).First(); var fx = q.l.transform.parent; var f = new GameObject("Drop") { layer = layer }.AddComponent<NightmareFaller>(); f.transform.SetParent(fallT, false); var foot = new Vector3(fx.position.x, FY, fx.position.z); f.transform.position = foot;
                Set(f, ("kind", 1), ("triggerS", q.s - ahead), ("inCalm", calm), ("body", fx), ("dropHeight", H - 2.16f), ("pieceLength", 2.16f), ("lamp", q.l), ("burst", Puff(sparkSrc, f.transform, foot + Vector3.up * 0.25f, new Vector3(1.1f, 0.1f, 0.4f), "Faiscas")), ("source", Src(f.transform)), ("creakClip", snap), ("hitClip", glass)); { var ps = f.GetComponentInChildren<ParticleSystem>(); var em = ps.emission; em.enabled = true; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) }); ps.transform.rotation = Quaternion.Euler(-90, 0, 0); } fallers.Add(f); foreach (var t in fx.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }
            Topple("Nm_painted_wooden_cabinet_", -14 - HW, 153f, Vector3.right, 38f, 0.8f, S(6, 11f) - 5.2f); Topple("Nm_painted_wooden_cabinet_", 8 + HW, 180f, Vector3.left, -38f, 0.8f, S(8, 8f) - 5.2f); Topple("Nm_painted_wooden_cabinet_", 0 + HW, 222f, Vector3.left, 38f, 0.8f, S(10, 22f) - 5.2f); Topple("Nm_painted_wooden_cabinet_", 0 - HW, 243f, Vector3.right, -38f, 0.8f, S(10, 43f) - 5.2f);
            Drop(S(7, 11.7f), 6.5f); Drop(S(8, 14.7f), 6.5f); Drop(S(10, 32f), 7f); Drop(S(10, 55f), 7f);

            // ---------------- S1 = S2 (o mesmo corredor de novo) e S3 (o mesmo, de cabeça para baixo)
            var decor = G("Decor"); AudioSource phone = null; var knockers = new List<AudioSource>(); Vector3 Lf = Vector3.right, Rt = Vector3.left;   // lado esquerdo do mapa (u−) e direito (u+)
            void Shy(GameObject g, bool slams)
            {
                var lf = g.transform.Cast<Transform>().First(c => !c.name.StartsWith("Frame")); foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                var b = new MB(); b.Quad(new Vector3(-0.5f, 0.004f, 0.006f), new Vector3(-0.5f, 2.1f, 0.006f), new Vector3(0.5f, 2.1f, 0.006f), new Vector3(0.5f, 0.004f, 0.006f), Vector3.forward, V(0, 0), V(0, 1), V(1, 1), V(1, 0)); const string dp = "Assets/_Project/Materials/Nightmare/NmVoid.mat"; var dm = AssetDatabase.LoadAssetAtPath<Material>(dp); if (!dm) { dm = new Material(Shader.Find("Universal Render Pipeline/Unlit")); dm.SetColor("_BaseColor", new Color(0.004f, 0.004f, 0.006f)); AssetDatabase.CreateAsset(dm, dp); }
                Place("Fresta" + (slams ? 2 : 1), b, dm, g.transform, ShadowCastingMode.Off); var au = G("Som", g.transform); au.localPosition = Vector3.up; var sd = g.AddComponent<NightmareShyDoor>(); Set(sd, ("leaf", lf), ("ajar", slams ? 48f : 26f), ("distance", slams ? 3.6f : 4.6f), ("time", slams ? 0.24f : 1.7f), ("slam", slams), ("source", Src(au)), ("creakClip", creak), ("shutClip", slam));
            }
            for (int k = 0; k < 3; k++)
            {
                float o = 50f + 24f * k; bool flip = k == 2; var s = G("Repete" + (k + 1), decor);
                GameObject W(string stem, int side, float rel, float y, float half, float roll = 0, int pick = 0) { var (w, x) = Near(side * HW, o + rel, side < 0 ? Lf : Rt); return OnWall(stem, w, x, y, half, s, roll, 0.004f, pick); }
                GameObject DoorAt(int side, float rel, int pick) { var g = W("Door_", side, rel, 0f, 0.62f, flip ? 180f : 0f, pick); if (flip) g.transform.position += Vector3.up * H; return g; }
                var shy = DoorAt(-1, 7f, 0); DoorAt(1, 11f, 1); if (!flip) Shy(shy, k == 1);
                if (flip) foreach (float ld in new[] { 6f, 18f }) { var cc = G("CalhaNoChao", s).gameObject.AddComponent<CapsuleCollider>(); cc.radius = 0.2f; cc.height = 2.1f; cc.transform.position = P(ld < 10f ? 0.95f : -0.95f, o + ld, 1.05f); } DoorAt(-1, 17.5f, 2); W("WallClock", 1, 8.4f, flip ? 3.4f : 2f, 0.25f, flip ? 180 : 0); W("PictureFrame_B", -1, 12.4f, flip ? 3.6f : 1.45f, 0.35f, flip ? 180 : 0); W("PictureFrame_A", 1, 19f, flip ? 3.4f : 1.45f, 0.3f, flip ? 173 : 0); W("MissingPoster", 1, 17.6f, flip ? 3.3f : 1.42f, 0.2f, flip ? 180 : 3f);
                foreach (var (n, side, rel, gap, yaw) in flip ? new[] { ("Nm_painted_wooden_bench", -1, 5.3f, 0.03f, 0f), ("Nm_painted_wooden_chair_", 1, 5.6f, 0.9f, 24f), ("Nm_painted_wooden_bench", 1, 16.6f, 0.03f, 0f), ("Nm_painted_wooden_chair_", -1, 18.4f, 1.1f, -30f) } : new[] { ("Nm_painted_wooden_bench", 1, 14.4f, 0.03f, 0f), ("Nm_painted_wooden_chair_", -1, 14.6f, 0.45f, 24f) }) { var (w, x) = Near(side * HW, o + rel, side < 0 ? Lf : Rt); w.Take(x, 0.65f); var g = Take(n, w.At(x, flip ? H - 0.004f : 0.004f, gap), Quaternion.LookRotation(w.n) * Quaternion.Euler(0, yaw, flip ? 180 : 0), s); if (flip) Object.DestroyImmediate(g.GetComponent<Collider>()); }
                if (k == 1) { var (w, x) = Near(HW, o + 11f, Rt); var a = G("Telefone", s); a.position = w.At(x, 1f, 0.05f); phone = Src(a, 1.6f, 26f); phone.clip = ring; phone.volume = 0.75f; var b = G("Batida", s); b.position = a.position; var c = Src(b, 1.6f, 20f); c.clip = knock; c.volume = 0.8f; knockers.Add(c); }
            }

            // ---------------- os fundos dos becos: algo para ver antes de voltar
            foreach (var (i, kind) in new[] { (0, 0), (1, 1), (2, 2), (3, 3) })
            {
                var (a, b) = Dead[i]; var v = (b - a).normalized; var n = new Vector3(-v.x, 0, v.y); var end = b + v * HW; var (w, x) = Near(end.x, end.y, n); var g = G("Beco" + (i + 1), decor);
                if (kind == 0) { OnWall("Door_", w, x, 0f, 0.7f, g, 0f, 0f, 2); var k = G("Batida", g); k.position = w.At(x, 1f, 0.1f); var c = Src(k, 1.6f, 20f); c.clip = knock; c.volume = 0.8f; knockers.Add(c); }
                if (kind == 1) { w.Take(x, 1.5f); for (int r = 0; r < 6; r++) for (int c = 0; c < 11; c++) if (R(0, 1) < 0.9f) Take("MissingPoster", w.At(x + (c - 5) * 0.27f + R(-0.02f, 0.02f), 0.55f + r * 0.36f, 0.004f + 0.0004f * (r * 11 + c)), Quaternion.LookRotation(w.n) * Quaternion.Euler(0, 0, R(-7, 7)), g); }
                if (kind == 2) { var g1 = OnWall("Door_", w, x, 0f, 0.7f, g, 0f, 0f, 1); g1.transform.localScale = new Vector3(1f, 2.2f, 1f); OnWall("ClawMarks", w, x + 0.1f, 1.7f, 0.1f, g, 8f, 0.09f); OnWall("ClawMarks", w, x - 0.2f, 2.6f, 0.1f, g, -12f, 0.09f); }
                if (kind == 3) { w.Take(x, 1.4f); Take("Nm_painted_wooden_chair_", w.At(x, 0.004f, 1.0f), Quaternion.LookRotation(-w.n) * Quaternion.Euler(0, 6f, 0), g); foreach (var (dx, y, r) in new[] { (-0.5f, 1.9f, 10f), (0.1f, 2.2f, -8f), (0.6f, 1.7f, 14f), (-0.1f, 1.4f, 4f) }) Take("ClawMarks", w.At(x + dx, y), Quaternion.LookRotation(w.n) * Quaternion.Euler(0, 0, r), g); }
            }
            var endL = new List<Light>(); foreach (var (a, b) in Dead) { var v = (b - a).normalized; var l = G("LuzDoFundo", decor).gameObject.AddComponent<Light>(); l.type = LightType.Spot; l.transform.position = P(b - v * 0.6f, H - 1.9f); l.transform.rotation = Quaternion.LookRotation(new Vector3(v.x, -0.55f, -v.y)); l.spotAngle = 110f; l.innerSpotAngle = 30f; l.range = 7f; l.intensity = 5f; l.color = new Color(0.78f, 0.88f, 1f); l.shadows = LightShadows.None; l.enabled = false; UnityEngine.Rendering.Universal.LightExtensions.GetUniversalAdditionalLightData(l).renderingLayers = 3u; endL.Add(l); }
            // ponto fixo da entrada: relógio e extintor de sempre
            { var (w, x) = Near(HW, 3f, Rt); OnWall("WallClock", w, x, 2f, 0.25f, decor); (w, x) = Near(-HW, 17f, Lf); OnWall("Extinguisher", w, x, 0.75f, 0.25f, decor); }

            // ---------------- relevo por trecho: vigas e pilares, canos, cabos
            var rel2 = G("Relief", decor); int nb = 0, nd = 0; float tailD = ZE - keep;
            var hall = Path.Zip(Path.Skip(1), (a, b) => (a, b)).ToList();
            foreach (var (a, b) in legs)
            {
                var v = (b - a).normalized; float L = (b - a).magnitude; bool side = Mathf.Abs(v.x) > 0.5f; Vector3 nA = side ? Vector3.back : Vector3.right, nB = -nA; Vector2 wA = side ? V(0, -HW) : V(-HW, 0), wB = -wA; bool rep = a == V(0, 50);
                for (float x0 = rep ? 3.2f : 7.8f; x0 < L - 1.9f; x0 += rep ? 12f : 9.5f)
                {
                    bool done = false; for (float o = 0f; o < (rep ? 0.05f : 2.4f) && !done; o += 0.3f) foreach (float x in new[] { x0 + o, x0 - o })
                    {
                        var at = a + v * x; if (at.y > tailD - 1f || x < 1.95f || x > L - 1.9f) continue; Wall w1, w2; float x1, x2; try { (w1, x1) = Near(at.x + wA.x, at.y + wA.y, nA); (w2, x2) = Near(at.x + wB.x, at.y + wB.y, nB); } catch { continue; } if (!w1.Free(x1, 0.3f) || !w2.Free(x2, 0.3f)) continue;
                        string t = at.y < Late ? "A" : "B"; Take("NmBeam" + t, new Vector3(XC + at.x, CY + 0.004f, ZE - at.y), Quaternion.Euler(0, side ? 90 : 0, 0), rel2); OnWall("NmPilaster" + t, w1, x1, 0f, 0.28f, rel2, 0, 0); OnWall("NmPilaster" + t, w2, x2, 0f, 0.28f, rel2, 0, 0); nb++; done = true; break;
                    }
                }
            }
            foreach (var w in walls.Where(w => w.len > 4f)) { var mid = w.At(w.len / 2, 0); if (mid.z < keep) continue; if (Vector3.Dot(w.n, Vector3.left) < 0.9f && Vector3.Dot(w.n, Vector3.back) < 0.9f) continue; float end = w.len; if (w.At(0, 0).z < keep || w.At(w.len, 0).z < keep) end = Mathf.Abs(Mathf.Max(w.At(0, 0).z, w.At(w.len, 0).z) - keep); int c = Mathf.Max(1, Mathf.RoundToInt(end / 10f)); float L = end / c; bool rev = w.At(0, 0).z < keep; for (int i = 0; i < c; i++) { var g = Take("NmPipes", w.At(rev ? w.len - L * (i + 0.5f) : L * (i + 0.5f), H - 0.62f, 0f), Quaternion.LookRotation(w.n), rel2); g.transform.localScale = new Vector3(L / 10f, 1, 1); } }

            // ---------------- portas de apartamento e o resto da parede, sorteados
            var doT = G("DoorsDecor", decor); var bits = G("Bits", decor);
            bool Mine(Wall w, float x) { var q = w.At(x, 0); float d = ZE - q.z; return q.z > keep + 1f && !(Mathf.Abs(q.x - XC) < HW + 0.1f && d > 51.7f && d < 121.5f); }   /* os três corredores iguais não recebem sorteio */ float DOf(Wall w, float x) => ZE - w.At(x, 0).z;
            foreach (var w in walls.Where(w => w.len > 3.2f))
            {
                for (float x = R(1.6f, 3.4f); x < w.len - 0.8f; x += R(5.6f, 8f)) { if (!Mine(w, x) || !w.Free(x, 0.66f)) continue; float d = DOf(w, x); var g = OnWall("Door_", w, x, 0f, 0.62f, doT, 0, 0, nd); if (d > Late) { float k = Mathf.InverseLerp(Late, 200f, d); g.transform.localScale = new Vector3(1, 1 + k * 1.1f, 1); g.transform.rotation *= Quaternion.Euler(0, 0, R(-1, 1) * Mathf.Lerp(1f, 6f, k)); } nd++; }
                var early = new[] { ("PictureFrame_A", 1.45f, 0.3f), ("PictureFrame_C", 1.45f, 0.3f), ("MissingPoster", 1.42f, 0.2f), ("StickyNotes", 1.3f, 0.25f), ("PictureFrame_B", 1.45f, 0.35f) }; var late = new[] { ("WallCrack", 2.6f, 0.4f), ("MissingPosterTorn", 1.45f, 0.2f), ("ClawMarks", 1.7f, 0.25f), ("WallCrack", 0.8f, 0.4f), ("PictureFrame_C", 1.5f, 0.3f), ("ClawMarks", 2.1f, 0.25f), ("MissingPoster", 1.42f, 0.2f) };
                int e = rng.Next(5); for (float x = R(0.8f, 2f); x < w.len - 0.5f; x += R(2.2f, 4.2f)) { if (!Mine(w, x)) continue; float d = DOf(w, x); var (n, y, h) = d < Late ? early[e % early.Length] : late[e % late.Length]; if (!w.Free(x, h)) continue; OnWall(n, w, x, y + R(-0.05f, d < Late ? 0.05f : 0.4f), h, bits, d < Late ? R(-1.5f, 1.5f) : R(-14f, 14f)); e++; }
                for (float x = R(1f, 3f); x < w.len - 1f; x += R(5f, 9f)) if (Mine(w, x) && DOf(w, x) > 20f) Take("Drip", w.At(x, H - R(0.05f, 0.9f), 0.0058f), Quaternion.LookRotation(w.n), bits, rng.Next(40)).transform.localScale = new Vector3(R(1.1f, 2.2f), R(1.6f, 3f), 1f);
                for (float x = R(2f, 5f); x < w.len - 1.5f; x += R(7f, 12f)) if (Mine(w, x) && DOf(w, x) > Late) Take("NmRubble" + "ABC"[rng.Next(3)], w.At(x, 0.004f, 0.02f), Quaternion.LookRotation(w.n), bits);
            }
            foreach (var (a, b) in legs) { var v = (b - a).normalized; float L = (b - a).magnitude; for (float x = R(4f, 8f); x < L - 1.5f; x += R(6f, 11f)) { var at = a + v * x; if (at.y > tailD - 2f || a == V(0, 50) && x < 71.5f) continue; Take("Puddle", P(at.x + R(-0.4f, 0.4f), at.y + R(-0.4f, 0.4f), 0.007f), Quaternion.identity, bits, rng.Next(30)); if (at.y > Late) { for (int k = 0; k < 2; k++) Take("Paper", P(at.x + R(-1.2f, 1.2f), at.y + R(-1.2f, 1.2f), 0.006f), Quaternion.Euler(0, R(0, 360), 0), bits, rng.Next(20)); if (R(0, 1) < 0.35f && Mathf.Abs(v.x) < 0.5f) Take("NmCables", new Vector3(XC + at.x, CY, ZE - at.y), Quaternion.Euler(0, R(-20, 20), 0), bits); } } }
            log.AppendLine($"{doors.Count} portas de seção, {fallers.Count} quedas, {nb} vigas, {nd} portas de apartamento");

            // ---------------- rodapé e meia-cana, abertos nas portas de apartamento
            foreach (var w in walls)
            {
                var cuts = doT.Cast<Transform>().Concat(decor.Cast<Transform>().SelectMany(g => g.Cast<Transform>()).Where(t => t.name.StartsWith("Door_"))).Where(t => Vector3.Dot(t.forward, w.n) > 0.9f && Mathf.Abs(Vector3.Dot(t.position - w.o, w.n)) < 0.1f && Mathf.Abs(t.position.y - w.At(0, 0).y) < 0.6f).Select(t => Vector3.Dot(t.position - w.o, w.t)).Where(x => x > 0 && x < w.len).ToList(); if (w.At(w.len / 2, 0).z < keep + 60f) foreach (var t in fin.Find("Doors").Cast<Transform>().Where(t => t.gameObject.activeSelf && t.name.StartsWith("Door_") && Vector3.Dot(t.forward, w.n) > 0.9f)) { float x = Vector3.Dot(t.position - w.o, w.t); if (x > 0 && x < w.len && Mathf.Abs(Vector3.Dot(t.position - w.o, w.n)) < 0.1f) cuts.Add(x); }
                float from = -0.016f; foreach (float c in cuts.OrderBy(x => x).Append(w.len + 0.616f)) { float to = c - 0.6f; if (to - from > 0.05f) foreach (var (y, pf) in new[] { (0f, Skirt), (1.2f, Rail) }) trim.Mould(w.At(from, y, 0f), w.At(to, y, 0f), w.n, pf); from = c + 0.6f; }
            }
            Place("Trim", trim, mats["NmWood"], su, ShadowCastingMode.Off);

            // ---------------- névoa rasteira: o terreno invisível cobre a planta toda
            var ter = roots.SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).FirstOrDefault(t => t.name == "RasteiraTerrainInvisivel"); if (ter) { float u0 = us.First() - 1.4f, u1 = us.Last() + 1.4f, z1 = ZE + 3.6f; var td = ter.terrainData; ter.transform.position = new Vector3(XC + u0, ter.transform.position.y, ter.transform.position.z); td.size = new Vector3(u1 - u0, td.size.y, z1 - ter.transform.position.z); EditorUtility.SetDirty(td); EditorUtility.SetDirty(ter.transform); log.AppendLine($"rasteira cobre {td.size.x:F0} x {td.size.z:F0} m"); } else log.AppendLine("ERRO terreno da rasteira");

            Wake(mats, decor, lit.Count > 0 ? lit[0] : lamps[0].l.transform.parent, rects);

            // ---------------- o cérebro
            var mz = root.gameObject.AddComponent<NightmareMaze>(); Set(mz, ("director", dir), ("player", Ref("playerController")), ("creature", Ref("creatureObject")), ("doors", doors), ("fallers", fallers), ("lampBuzz", Enumerable.Range(1, 4).Select(i => Clip($"FlickerBuzz_{i:00}"))), ("phone", phone), ("phoneFromS", S(4, 26f)), ("knockers", knockers), ("deadEndLights", endL));
            { var so = new SerializedObject(mz); var p = so.FindProperty("path"); p.arraySize = Path.Length; for (int i = 0; i < Path.Length; i++) p.GetArrayElementAtIndex(i).vector3Value = P(Path[i]); p = so.FindProperty("halls"); p.arraySize = rects.Count; for (int i = 0; i < rects.Count; i++) { var r = rects[i]; p.GetArrayElementAtIndex(i).rectValue = Rect.MinMaxRect(XC + r.u0, ZE - r.d1 - (r.d1 > Len - 0.1f ? 3f : 0f), XC + r.u1, ZE - r.d0); }
              p = so.FindProperty("lamps"); p.arraySize = lamps.Count; for (int i = 0; i < lamps.Count; i++) { var q = p.GetArrayElementAtIndex(i); q.FindPropertyRelative("light").objectReferenceValue = lamps[i].l; q.FindPropertyRelative("s").floatValue = lamps[i].s; q.FindPropertyRelative("hint").boolValue = lamps[i].hint; { var hl = lamps[i].l; hl.intensity = NightmareRealismSetup.LampPower * (lamps[i].hint ? 1.7f : 1f); EditorUtility.SetDirty(hl); } q.FindPropertyRelative("revealAt").floatValue = lamps[i].hint && lamps[i].s > S(9, 0) ? 8f : 15f; q.FindPropertyRelative("hesitate").floatValue = lamps[i].hint && lamps[i].s > S(9, 0) ? 0.7f : 0f; } so.ApplyModifiedPropertiesWithoutUndo(); }
            Set(dir, ("maze", mz)); Set(fin.GetComponent<NightmareCorridorAmbient>(), ("otherRoots", new Object[] { root })); { var s2 = new SerializedObject(dir); var fh = s2.FindProperty("fallHideObjects"); var l = new List<Object>(); for (int i = 0; i < fh.arraySize; i++) { var o = fh.GetArrayElementAtIndex(i).objectReferenceValue; if (o) l.Add(o); } l.Add(root.gameObject); Set(dir, ("fallHideObjects", l)); log.AppendLine($"fallHide {l.Count}: {string.Join(", ", l.Select(o => o.name))}"); }
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) r.gameObject.layer = layer; int inter = LayerMask.NameToLayer("Interactable"); foreach (var q in doors) q.transform.Find("Doorway/Intact/Leaf").gameObject.layer = inter;   /* a mira só enxerga Default e Interactable */
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); log.AppendLine($"caminho certo {cum.Last():F0} m (caminhada {S(4, GrowlD - 50f):F0} m, fuga {cum.Last() - S(4, GrowlD - 50f):F0} m); cena salva");
        }
        static string Path_(string p) => p.Substring(0, p.LastIndexOf('/'));
        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        static Bounds fbxBounds(string stem) => parts[stem][0].GetComponent<MeshFilter>().sharedMesh.bounds;
    }
}
