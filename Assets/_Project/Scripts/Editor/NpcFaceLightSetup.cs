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
    /// 2026-12-20, "rostos ofuscados": põe o <see cref="NpcFaceLightCap"/> nos NPCs que ficam colados numa lâmpada
    /// (achados com NpcFaceLightAudit, prep npcfacelight). Idempotente.
    /// Marcador Temp/NpcFaceLightSetup.pending (vazio = tabela abaixo; ou linhas "Material limite" para ajustar) →
    /// Temp/NpcFaceLightSetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcFaceLightSetup
    {
        private const string Marker = "Temp/NpcFaceLightSetup.pending";

        // cena, material do personagem, limite (intensidade × luminância ÷ distância² de UMA luz no rosto)
        private static readonly List<(string scene, string mat, float cap)> Targets = new List<(string, string, float)>
        {
            ("Cafeteria", "OldLadyAttendant", 1.2f),   // luz do balcão 67 cm acima da cabeça
            ("Cafeteria", "StudentPlaying", 0.7f),     // brilho do fliperama a 70 cm (pele já clara: limite menor)
            ("Apartment", "Neighbor", 1.2f),           // luz do corredor a 34 cm
        };

        static NpcFaceLightSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string arg = File.ReadAllText(Marker);
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(arg, log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/NpcFaceLightSetup.txt", log.ToString());
        }

        private static void Run(string arg, StringBuilder log)
        {
            var over = new Dictionary<string, float>();
            foreach (var line in arg.Split('\n'))
            {
                var p = line.Trim().Split(' ');
                if (p.Length == 2 && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) over[p[0]] = v;
            }
            foreach (var group in Targets.GroupBy(t => t.scene))
            {
                string path = $"Assets/Scenes/{group.Key}.unity";
                var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                bool wasLoaded = existing.isLoaded;
                var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                if (wasLoaded && scene.isDirty) { log.AppendLine($"PULEI {group.Key}: aberta com mudanças não salvas"); continue; }
                try
                {
                    var smrs = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true)).ToList();
                    foreach (var (_, mat, cap0) in group)
                    {
                        float cap = over.TryGetValue(mat, out var c) ? c : cap0;
                        var roots = smrs.Where(r => r.sharedMaterials.Any(m => m != null && m.name == mat))
                            .Select(r => { var a = r.GetComponentInParent<Animator>(true); return a != null ? a.gameObject : r.gameObject; })
                            .Distinct().ToList();
                        if (roots.Count == 0) { log.AppendLine($"NÃO ACHEI {group.Key}: {mat}"); continue; }
                        foreach (var root in roots)
                        {
                            var comp = root.GetComponent<NpcFaceLightCap>();
                            bool added = comp == null;
                            if (added) comp = root.AddComponent<NpcFaceLightCap>();
                            var so = new SerializedObject(comp);
                            so.FindProperty("cap").floatValue = cap;
                            so.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(comp);
                            log.AppendLine($"{(added ? "+" : "=")} {group.Key}: {root.name} ({mat}) limite {cap:0.##}");
                        }
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    log.AppendLine($"cena {group.Key} salva");
                }
                finally
                {
                    if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
