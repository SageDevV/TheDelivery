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
    /// 2026-12-18: auditoria SÓ DE LEITURA das malhas da cena do Ato 7 (Finale) para mapear o que ainda não é Meshy.
    /// Para cada malha: origem (pasta Meshy, pack do kit, outro FBX, procedural/gerada, primitiva), nº de instâncias,
    /// triângulos e as áreas da hierarquia onde aparece. Personagens (SkinnedMeshRenderer) à parte.
    /// Marcador Temp/Act7MeshAudit.pending → Temp/Act7MeshAudit.txt. Não altera nem salva a cena.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7MeshAudit
    {
        private const string Marker = "Temp/Act7MeshAudit.pending";
        private const string ScenePath = "Assets/Scenes/Finale.unity";

        static Act7MeshAudit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7MeshAudit.txt", log.ToString());
        }

        private class Entry { public string mesh, src, kind; public int count, tris; public HashSet<string> areas = new HashSet<string>(); }

        private static string Area(Transform t)
        {
            var names = new List<string>();
            for (var p = t.parent; p != null; p = p.parent) names.Insert(0, p.name);
            return string.Join("/", names.Take(3));
        }

        private static void Run(StringBuilder log)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (scene.isDirty) { log.AppendLine($"cena ativa {scene.path} com alterações — não abro a Finale"); return; }
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            var map = new Dictionary<string, Entry>();
            var chars = new Dictionary<string, int>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    string k = smr.sharedMesh != null ? smr.sharedMesh.name : "(sem malha)";
                    chars[k] = chars.TryGetValue(k, out var c) ? c + 1 : 1;
                }
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh; if (m == null) continue;
                    string p = AssetDatabase.GetAssetPath(m);
                    string kind;
                    if (p.Contains("/Meshy/")) kind = "MESHY";
                    else if (string.IsNullOrEmpty(p)) kind = "GERADA_NA_CENA";
                    else if (p.StartsWith("Library/") || p.Contains("unity default resources")) kind = "PRIMITIVA";
                    else if (p.EndsWith(".asset")) kind = "GERADA_ASSET";
                    else kind = "FBX";
                    string key = kind + "|" + p + "|" + m.name;
                    if (!map.TryGetValue(key, out var e)) map[key] = e = new Entry { mesh = m.name, src = p, kind = kind, tris = m.triangles.Length / 3 };
                    e.count++;
                    e.areas.Add(Area(mf.transform));
                }
            }
            log.AppendLine($"cena {scene.path}");
            foreach (var g in map.Values.GroupBy(e => e.kind).OrderBy(g => g.Key))
                log.AppendLine($"== {g.Key}: {g.Count()} malhas, {g.Sum(e => e.count)} instâncias");
            foreach (var g in map.Values.Where(e => e.kind == "FBX").GroupBy(e => e.src).OrderByDescending(g => g.Sum(e => e.count)))
            {
                log.AppendLine($"\n## {g.Key}  ({g.Count()} malhas, {g.Sum(e => e.count)} inst.)");
                foreach (var e in g.OrderByDescending(e => e.tris))
                    log.AppendLine($"  {e.mesh} | {e.count}x | {e.tris} tri | {string.Join(" ; ", e.areas.Take(4))}{(e.areas.Count > 4 ? $" (+{e.areas.Count - 4})" : "")}");
            }
            foreach (var kind in new[] { "GERADA_ASSET", "GERADA_NA_CENA", "PRIMITIVA" })
            {
                var list = map.Values.Where(e => e.kind == kind).ToList();
                if (list.Count == 0) continue;
                log.AppendLine($"\n## {kind} (top 60 por instâncias)");
                foreach (var e in list.OrderByDescending(e => e.count).Take(60))
                    log.AppendLine($"  {e.mesh} | {e.count}x | {e.tris} tri | {e.src} | {string.Join(" ; ", e.areas.Take(3))}");
            }
            log.AppendLine("\n## MESHY");
            foreach (var e in map.Values.Where(e => e.kind == "MESHY").OrderBy(e => e.mesh))
                log.AppendLine($"  {e.mesh} | {e.count}x");
            log.AppendLine("\n## PERSONAGENS (SkinnedMeshRenderer)");
            foreach (var kv in chars.OrderBy(k => k.Key)) log.AppendLine($"  {kv.Key} | {kv.Value}x");
        }
    }
}
