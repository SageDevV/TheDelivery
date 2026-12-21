using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-18: levantamento SÓ DE LEITURA do que está dentro do bar do cortiço (caixa x 43..57, z 214..225) na Finale:
    /// cada malha com a origem (MESHY / FBX / GERADA / PRIMITIVA), o objeto e quantas vezes aparece.
    /// Marcador Temp/Act7BarMeshProbe.pending → Temp/Act7BarMeshProbe.txt. Não altera nem salva a cena.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7BarMeshProbe
    {
        private const string Marker = "Temp/Act7BarMeshProbe.pending";
        private const string ScenePath = "Assets/Scenes/Finale.unity";
        private static readonly Bounds BarBox = new Bounds(new Vector3(50.0f, 2.1f, 219.5f), new Vector3(14.0f, 4.6f, 11.0f));
        // 2026-12-19: o marcador pode trazer outra região ("cx cy cz sx sy sz"), ex.: a delegacia; vazio = o bar
        private static Bounds Bar = BarBox;

        static Act7BarMeshProbe() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string arg = File.ReadAllText(Marker).Trim();
            File.Delete(Marker);
            var log = new StringBuilder();
            Bar = BarBox;
            var v = arg.Split(new[] { ' ', '\t', '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (v.Length >= 6)
            {
                var f = v.Take(6).Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Bar = new Bounds(new Vector3(f[0], f[1], f[2]), new Vector3(f[3], f[4], f[5]));
            }
            log.AppendLine($"região {Bar.min.ToString("F1")}..{Bar.max.ToString("F1")}");
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7BarMeshProbe.txt", log.ToString());
        }

        private static string Kind(string p)
        {
            if (p.Contains("/Meshy/")) return "MESHY";
            if (string.IsNullOrEmpty(p)) return "GERADA_NA_CENA";
            if (p.StartsWith("Library/") || p.Contains("unity default resources")) return "PRIMITIVA";
            if (p.EndsWith(".asset")) return "GERADA_ASSET";
            return "FBX";
        }

        private static void Run(StringBuilder log)
        {
            // abre a Finale ao lado (aditiva) sem tocar na cena ativa, e fecha no fim se foi aberta aqui
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
            try { Scan(scene, log); }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        private static void Scan(UnityEngine.SceneManagement.Scene scene, StringBuilder log)
        {
            var rows = new Dictionary<string, (string kind, string mesh, string src, int n, HashSet<string> gos, float size)>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh; var r = mf.GetComponent<MeshRenderer>();
                    if (m == null || r == null || !r.enabled || !mf.gameObject.activeInHierarchy) continue;
                    if (!Bar.Contains(r.bounds.center)) continue;
                    string p = AssetDatabase.GetAssetPath(m);
                    string k = Kind(p);
                    string key = k + "|" + p + "|" + m.name;
                    if (!rows.TryGetValue(key, out var e)) e = (k, m.name, p, 0, new HashSet<string>(), r.bounds.size.magnitude);
                    e.n++; e.gos.Add(mf.transform.parent != null ? mf.transform.parent.name + "/" + mf.name : mf.name);
                    rows[key] = e;
                }
                foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.sharedMesh != null && Bar.Contains(smr.bounds.center)) log.AppendLine($"PERSONAGEM {smr.sharedMesh.name} ({smr.name})");
            }
            foreach (var g in rows.Values.GroupBy(e => e.kind).OrderBy(g => g.Key))
            {
                log.AppendLine($"== {g.Key}: {g.Count()} malhas, {g.Sum(e => e.n)} instâncias");
                foreach (var e in g.OrderByDescending(e => e.size))
                    log.AppendLine($"  {e.mesh} ×{e.n} | {e.size:0.00} m | {e.src} | {string.Join(", ", e.gos.Take(10))}");
            }
            // 2026-12-19: medidas de peças escolhidas (caixa no espaço local do objeto, posição/giro/escala no mundo)
            var pick = new HashSet<string> { "Fridge", "ArcadeCabinet_01", "PlasticTable", "PlasticChair", "FallenChair", "BB_FanMotor", "BB_FanBlades",
                "BB_CrateGreenEmpty", "BS_ChoppTap", "BS_IceBucket", "BS_CigaretteRack", "BB_Counter", "BB_BackBarCabinet" };
            log.AppendLine("== MEDIDAS");
            // 2026-12-19: grades/portas das celas — colunas de vértices (x do mundo, 0,1 m) para achar o vão da porta
            foreach (var root in scene.GetRootGameObjects())
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !(mf.name.StartsWith("PI_Cell") || mf.name.StartsWith("Cela"))) continue;
                    if (!Bar.Contains(mf.transform.position + Vector3.up * 0.5f)) continue;
                    var M = mf.transform.localToWorldMatrix;
                    float fy = mf.transform.position.y; var xs = new SortedSet<float>(mf.sharedMesh.vertices.Select(q => M.MultiplyPoint3x4(q)).Where(w => w.y > fy + 0.4f && w.y < fy + 2.2f).Select(w => Mathf.Round(w.x * 10f) / 10f));
                    log.AppendLine($"  COLUNAS {mf.transform.parent?.name}/{mf.name} pos {mf.transform.position.ToString("F2")} giro {mf.transform.eulerAngles.y:0} escala {mf.transform.lossyScale.x:0.00}: {string.Join(" ", xs.Select(x => x.ToString("0.0")))}");
                }
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!pick.Contains(t.name) || !Bar.Contains(t.position + Vector3.up * 0.5f)) continue;
                    if (t.parent != null && pick.Contains(t.parent.name)) continue;
                    bool any = false; var lb = new Bounds();
                    foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null) continue;
                        var M = t.worldToLocalMatrix * mf.transform.localToWorldMatrix; var b = mf.sharedMesh.bounds;
                        for (int i = 0; i < 8; i++)
                        {
                            var c = M.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                            if (!any) { lb = new Bounds(c, Vector3.zero); any = true; } else lb.Encapsulate(c);
                        }
                    }
                    log.AppendLine($"  {t.name} pos {t.position.ToString("F3")} giro {t.eulerAngles.ToString("F1")} escala {t.lossyScale.ToString("F3")} caixa local {lb.min.ToString("F3")}..{lb.max.ToString("F3")} tamanho {lb.size.ToString("F3")}");
                }
        }
    }
}
