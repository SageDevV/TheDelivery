using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-19: inventário de luz do Ato 7 (só leitura). Abre a Finale aditiva e lista ambiente, névoa, volumes
    /// (com todos os parâmetros ligados) e cada luz (caminho, cor, intensidade, alcance, posição, sombra, scripts no
    /// mesmo objeto). Marcador Temp/Act7LightAudit.pending → Temp/Act7LightAudit.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7LightAudit
    {
        private const string Marker = "Temp/Act7LightAudit.pending";
        static Act7LightAudit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7LightAudit.txt", log.ToString());
        }

        public static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        private static void Run(StringBuilder log)
        {
            const string path = "Assets/Scenes/Finale.unity";
            var prev = SceneManager_GetActive();
            bool wasLoaded = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path).isLoaded;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);   // RenderSettings da Finale
                log.AppendLine($"ambiente {RenderSettings.ambientMode} cor {RenderSettings.ambientLight} céu {RenderSettings.ambientSkyColor} intensidade {RenderSettings.ambientIntensity:0.###}");
                log.AppendLine($"névoa {RenderSettings.fog} {RenderSettings.fogMode} densidade {RenderSettings.fogDensity:0.#####} cor {RenderSettings.fogColor} | reflexo {RenderSettings.reflectionIntensity:0.###} | sol {(RenderSettings.sun != null ? RenderSettings.sun.name : "-")}");

                var roots = scene.GetRootGameObjects();
                foreach (var v in roots.SelectMany(g => g.GetComponentsInChildren<Volume>(true)))
                {
                    log.AppendLine($"VOLUME {PathOf(v.transform)} ativo {v.isActiveAndEnabled} global {v.isGlobal} peso {v.weight:0.##} prioridade {v.priority} perfil {(v.sharedProfile != null ? AssetDatabase.GetAssetPath(v.sharedProfile) : "-")}");
                    if (v.sharedProfile == null) continue;
                    foreach (var c in v.sharedProfile.components)
                    {
                        var sb = new StringBuilder($"    {c.GetType().Name} {(c.active ? "on" : "off")}:");
                        foreach (var f in c.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                            if (f.GetValue(c) is VolumeParameter p && p.overrideState)
                            {
                                var val = p.GetType().GetProperty("value")?.GetValue(p);
                                sb.Append($" {f.Name}={(val is float fl ? fl.ToString("0.###") : val)}");
                            }
                        log.AppendLine(sb.ToString());
                    }
                }

                var lights = roots.SelectMany(g => g.GetComponentsInChildren<Light>(true)).ToList();
                log.AppendLine($"luzes {lights.Count} (ativas {lights.Count(l => l.isActiveAndEnabled)})");
                foreach (var l in lights.OrderBy(l => l.transform.position.z))
                {
                    var p = l.transform.position;
                    var extra = string.Join(",", l.GetComponents<MonoBehaviour>().Where(m => m != null).Select(m => m.GetType().Name));
                    log.AppendLine($"LUZ z{p.z,7:0.0} x{p.x,7:0.0} y{p.y,5:0.0} {(l.isActiveAndEnabled ? "ON " : "off")} {l.type,-11} #{ColorUtility.ToHtmlStringRGB(l.color)} T{(l.useColorTemperature ? l.colorTemperature.ToString("0") : "-")} int {l.intensity,6:0.##} alc {l.range,5:0.#} ang {l.spotAngle,4:0} sombra {l.shadows} {l.lightmapBakeType} | {PathOf(l.transform)}{(extra.Length > 0 ? " [" + extra + "]" : "")}");
                }
            }
            finally
            {
                if (prev.IsValid()) EditorSceneManager.SetActiveScene(prev);
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static UnityEngine.SceneManagement.Scene SceneManager_GetActive() => UnityEngine.SceneManagement.SceneManager.GetActiveScene();
    }
}
