using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.FX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Confere se alguma TV da sala do ritual está no ar. Para cada uma mede a distância até o que há embaixo (outra TV ou o chão),
    /// anda pela sala como a jogadora e lista de onde mais se veem as que estão sem apoio.
    /// Temp/NightmareTvAudit.pending → Temp/NightmareTvAudit.txt; os pontos de vista vão para Temp/TvViews.txt (prep "tvtour").
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareTvAudit
    {
        const string Name = "NightmareTvAudit", ScenePath = "Assets/Scenes/Nightmare.unity", Views = "Temp/TvViews.txt";
        const float Touch = .03f, Eye = 1.6f, Step = .25f;

        static NightmareTvAudit() => EditorApplication.update += () =>
        {
            if (!File.Exists("Temp/" + Name + ".pending") || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            bool keep = File.ReadAllText("Temp/" + Name + ".pending").Contains("mantem"); File.Delete("Temp/" + Name + ".pending");
            string r; try { r = Run(keep); } catch (System.Exception e) { r = "ERRO " + e; } File.WriteAllText("Temp/" + Name + ".txt", r);
        };

        /// <summary>Caixa da TV já girada: centro no plano, eixos, meia largura, base e topo.</summary>
        struct Box { public Vector2 c, ax, az, h; public float y0, y1; public int model; }

        static bool Over(in Box b, Vector2 p, float grow = 0f) { var d = p - b.c; return Mathf.Abs(Vector2.Dot(d, b.ax)) <= b.h.x + grow && Mathf.Abs(Vector2.Dot(d, b.az)) <= b.h.y + grow; }

        static List<Box> Read(NightmareTvWall wall)
        {
            var so = new SerializedObject(wall); var st = so.FindProperty("stack"); var ms = so.FindProperty("meshes"); var verts = new Dictionary<int, Vector3[]>(); var list = new List<Box>(st.arraySize);
            for (int i = 0; i < st.arraySize; i++)
            {
                var e = st.GetArrayElementAtIndex(i); int model = e.FindPropertyRelative("model").intValue; var q = e.FindPropertyRelative("turn").quaternionValue; var at = wall.transform.TransformPoint(e.FindPropertyRelative("at").vector3Value);
                if (!verts.TryGetValue(model, out var v)) verts[model] = v = ((Mesh)ms.GetArrayElementAtIndex(model * 3 + 2).objectReferenceValue).vertices;
                var f = q * Vector3.forward; f.y = 0; f.Normalize(); var az = new Vector2(f.x, f.z); var ax = new Vector2(f.z, -f.x); Vector2 lo = Vector2.one * 9f, hi = -lo; float y0 = 9f, y1 = -9f;
                foreach (var p in v) { var w = q * p; float a = Vector2.Dot(new Vector2(w.x, w.z), ax), b = Vector2.Dot(new Vector2(w.x, w.z), az); lo = Vector2.Min(lo, new Vector2(a, b)); hi = Vector2.Max(hi, new Vector2(a, b)); y0 = Mathf.Min(y0, w.y); y1 = Mathf.Max(y1, w.y); }
                var m = (lo + hi) * .5f; list.Add(new Box { c = new Vector2(at.x, at.z) + ax * m.x + az * m.y, ax = ax, az = az, h = (hi - lo) * .5f, y0 = at.y + y0, y1 = at.y + y1, model = model });
            }
            return list;
        }

        /// <summary>Vão até o apoio e se o meio da TV está sobre ele.</summary>
        static (float gap, bool centred) Support(List<Box> all, int i, float floor)
        {
            var b = all[i]; float best = 99f; bool centred = false;
            for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++)
            {
                var p = b.c + b.ax * (b.h.x * .45f * x) + b.az * (b.h.y * .45f * z); float top = floor; for (int j = 0; j < all.Count; j++) if (j != i && all[j].y1 < b.y0 + .05f && all[j].y1 > top && Over(all[j], p)) top = all[j].y1;
                float g = b.y0 - top; best = Mathf.Min(best, g); if (Mathf.Abs(x) + Mathf.Abs(z) <= 1 && g < Touch) centred = true;
            }
            return (best, centred);
        }

        /// <summary>Para o montador: diz se sobrou alguma TV sem nada embaixo.</summary>
        public static string Floating(NightmareTvWall wall, float floor) { var all = Read(wall); int n = 0; float worst = 0f; for (int i = 0; i < all.Count; i++) { float g = Support(all, i, floor).gap; if (g > Touch) { n++; worst = Mathf.Max(worst, g); } } return n == 0 ? "todas apoiadas" : $"ERRO {n} no ar, vão de até {worst:F2} m"; }

        static List<Box> known; static NightmareTvWall knownOf;
        /// <summary>Se um ponto (o olho da jogadora) está dentro de alguma TV.</summary>
        public static bool Inside(NightmareTvWall wall, Vector3 p) { if (knownOf != wall) { known = Read(wall); knownOf = wall; } foreach (var b in known) if (p.y > b.y0 && p.y < b.y1 && Over(b, new Vector2(p.x, p.z), .02f)) return true; return false; }

        static bool Blocked(List<Box> all, Vector3 a, Vector3 b, int skip)
        {
            var d = b - a; for (int i = 0; i < all.Count; i++)
            {
                if (i == skip) continue; var q = all[i]; var o = new Vector2(a.x, a.z) - q.c; var e = new Vector2(d.x, d.z); float t0 = 0f, t1 = .995f;
                bool Slab(float s, float v, float lo, float hi) { if (Mathf.Abs(v) < 1e-6f) return s >= lo && s <= hi; float u0 = (lo - s) / v, u1 = (hi - s) / v; if (u0 > u1) (u0, u1) = (u1, u0); t0 = Mathf.Max(t0, u0); t1 = Mathf.Min(t1, u1); return t0 <= t1; }
                if (Slab(Vector2.Dot(o, q.ax), Vector2.Dot(e, q.ax), -q.h.x, q.h.x) && Slab(Vector2.Dot(o, q.az), Vector2.Dot(e, q.az), -q.h.y, q.h.y) && Slab(a.y, d.y, q.y0, q.y1)) return true;
            }
            return false;
        }

        static string Run(bool keepViews)
        {
            var log = new StringBuilder(); var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) return "ERRO cena aberta com mudanças: " + sc.path; sc = EditorSceneManager.OpenScene(ScenePath); }
            var roots = sc.GetRootGameObjects(); var wall = roots.SelectMany(g => g.GetComponentsInChildren<NightmareTvWall>(true)).First(); var cen = roots.First(g => g.name == "NightmareWake").transform.Find("Centro").position; float floor = cen.y;
            var all = Read(wall); var air = new List<int>(); int tippy = 0; float worst = 0f, sunk = 0f; var hist = new SortedDictionary<string, int>();
            for (int i = 0; i < all.Count; i++) { var (gap, centred) = Support(all, i, floor); if (gap > Touch) { air.Add(i); worst = Mathf.Max(worst, gap); string k = $"{Mathf.Floor(gap * 2f) / 2f:F1} m"; hist[k] = hist.TryGetValue(k, out int n) ? n + 1 : 1; } else if (!centred) tippy++; sunk = Mathf.Min(sunk, all[i].y0 - floor); }
            log.AppendLine($"TVs {all.Count}; no ar {air.Count} (maior vão {worst:F2} m; {string.Join(", ", hist.Select(h => h.Key + ": " + h.Value))}); apoiadas só pela beirada {tippy}; mais funda no chão {sunk * 100f:F1} cm");

            // por onde a jogadora anda na sala, a partir do centro
            var cc = roots.SelectMany(g => g.GetComponentsInChildren<CharacterController>(true)).First(); Physics.SyncTransforms(); float r = cc.radius * cc.transform.lossyScale.x; var seen = new HashSet<Vector2Int>(); var open = new Queue<Vector2Int>(); open.Enqueue(Vector2Int.zero); seen.Add(Vector2Int.zero);
            Vector3 At(Vector2Int c) => cen + new Vector3(c.x * Step, 0, c.y * Step); bool Free(Vector2Int c) { var p = At(c); return !Physics.CheckCapsule(p + Vector3.up * (r + .12f), p + Vector3.up * 1.5f, r, ~0, QueryTriggerInteraction.Ignore); }
            while (open.Count > 0) { var c = open.Dequeue(); foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) { var n = c + d; if (Mathf.Abs(n.x) > 60 || Mathf.Abs(n.y) > 70 || seen.Contains(n) || !Free(n)) continue; seen.Add(n); open.Enqueue(n); } }
            log.AppendLine($"jogadora (raio {r:F2} m) alcança {seen.Count * Step * Step:F0} m²; mais longe do centro {seen.Max(c => c.magnitude) * Step:F1} m");

            // um passeio por trás das fileiras: o canto mais fundo de cada quadrante, com folga dos lados (prep "tvwalk")
            {
                var roomy = new HashSet<Vector2Int>(seen.Where(c => { var p = At(c); return !Physics.CheckCapsule(p + Vector3.up * (r + .25f), p + Vector3.up * 1.4f, r + .13f, -1, QueryTriggerInteraction.Ignore); })); var route = new List<string>(); var inv0 = System.Globalization.CultureInfo.InvariantCulture; var me = roomy.OrderBy(c => c.sqrMagnitude).First(); int reached = 0;
                foreach (var q in new[] { new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 1) })
                {
                    var from = new Dictionary<Vector2Int, Vector2Int> { [me] = me }; var line = new Queue<Vector2Int>(); line.Enqueue(me); while (line.Count > 0) { var c = line.Dequeue(); for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) { var n = c + new Vector2Int(x, y); if (from.ContainsKey(n) || !roomy.Contains(n) || !roomy.Contains(c + new Vector2Int(x, 0)) || !roomy.Contains(c + new Vector2Int(0, y))) continue; from[n] = c; line.Enqueue(n); } }
                    var ends = from.Keys.Where(c => c.x * q.x > 0 && c.y * q.y > 0 && Mathf.Abs(c.x) * Step < 12.4f && Mathf.Abs(c.y) * Step < 11f).ToList(); if (ends.Count == 0) continue; var end = ends.OrderByDescending(c => Mathf.Min(Mathf.Abs(c.x), Mathf.Abs(c.y) * 1.2f) + .3f * c.magnitude).First(); reached++;
                    var back = new List<Vector2Int>(); for (var c = end; c != me; c = from[c]) back.Add(c); back.Reverse(); foreach (var c in back) { var w = At(c); route.Add(string.Format(inv0, "{0:F3} {1:F3}", w.x, w.z)); } me = end;
                }
                File.WriteAllLines("Temp/TvWalk.txt", route); log.AppendLine($"passeio: {reached} cantos, {route.Count} passos");
            }

            // de cada ponto, quantas das que estão no ar aparecem (o pé delas)
            var score = new Dictionary<Vector2Int, List<int>>(); foreach (var c in seen.Where(c => (c.x & 1) == 0 && (c.y & 1) == 0)) { var e = At(c) + Vector3.up * Eye; var l = air.Where(i => (all[i].c - new Vector2(e.x, e.z)).magnitude < 14f && !Blocked(all, e, new Vector3(all[i].c.x, all[i].y0 + .03f, all[i].c.y), i)).ToList(); if (l.Count > 0) score[c] = l; }
            log.AppendLine($"no ar e à vista de algum ponto: {score.Values.SelectMany(l => l).Distinct().Count()} de {air.Count}");
            if (keepViews && File.Exists(Views)) return log + "pontos de vista mantidos\n";
            var got = new HashSet<int>(); var lines = new List<string>(); var inv = System.Globalization.CultureInfo.InvariantCulture;
            for (int k = 0; k < 9 && score.Count > 0; k++)
            {   // o ponto e a direção (75°) que mostram mais TVs no ar ainda não mostradas, com peso para as próximas
                float best = 0f, yaw = 0f, pitch = 0f; Vector2Int at = default; List<int> pick = null;
                foreach (var s in score) { var e = At(s.Key); var rest = s.Value.Where(i => !got.Contains(i)).ToList(); foreach (int a in rest) { var d0 = all[a].c - new Vector2(e.x, e.z); var inside = rest.Where(i => Vector2.Angle(d0, all[i].c - new Vector2(e.x, e.z)) < 33f).ToList(); float v = inside.Sum(i => 1f / (2f + (all[i].c - new Vector2(e.x, e.z)).magnitude)); if (v <= best) continue; best = v; at = s.Key; pick = inside; yaw = Mathf.Atan2(d0.x, d0.y) * Mathf.Rad2Deg; float yy = inside.Average(i => all[i].y0); pitch = -Mathf.Atan2(yy - floor - Eye, d0.magnitude) * Mathf.Rad2Deg; } }
                if (pick == null) break; foreach (int i in pick) got.Add(i); var w = At(at); lines.Add(string.Format(inv, "{0:F3} {1:F3} {2:F1} {3:F1}", w.x, w.z, yaw, pitch)); log.AppendLine($"vista {k + 1}: centro {at.x * Step:F1},{at.y * Step:F1} giro {yaw:F0} altura {pitch:F0} mostra {pick.Count} (a mais perto a {pick.Min(i => (all[i].c - new Vector2(w.x, w.z)).magnitude):F1} m)");
            }
            File.WriteAllLines(Views, lines); return log.ToString();
        }
    }
}
