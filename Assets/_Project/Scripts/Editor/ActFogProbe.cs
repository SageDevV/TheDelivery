using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Sonda (2026-12-18, branch neblina-volumetrica): levanta, nas cenas dos Atos 5/6/7, o que a névoa volumétrica
    /// precisa — terrenos, luzes (tipo, nome, posição), névoa antiga, Volumes, extensão do mundo e onde a Clear nasce.
    /// Só lê; não salva nada. Marcador Temp/ActFogProbe.pending → Temp/ActFogProbe.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class ActFogProbe
    {
        private const string Marker = "Temp/ActFogProbe.pending";
        private static readonly string[] Scenes = { "Assets/Scenes/Escape.unity", "Assets/Scenes/Highway.unity", "Assets/Scenes/Finale.unity" };

        static ActFogProbe() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            foreach (var path in Scenes)
            {
                try { Probe(path, log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/ActFogProbe.txt", log.ToString());
        }

        private static string P(Transform t) { var s = t.name; for (int i = 0; i < 2 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; } return s; }

        private static void Probe(string path, StringBuilder log)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = !(scene.IsValid() && scene.isLoaded);
            if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                log.AppendLine($"######## {path}");
                var roots = scene.GetRootGameObjects();
                log.AppendLine("raízes: " + string.Join(", ", roots.Select(r => $"{r.name}{(r.activeSelf ? "" : "(off)")}[{r.transform.childCount}]")));
                var prev = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(scene);
                log.AppendLine($"RenderSettings: fog {RenderSettings.fog} {RenderSettings.fogMode} {RenderSettings.fogDensity} {RenderSettings.fogColor}; ambiente {RenderSettings.ambientMode} {RenderSettings.ambientLight}; sol {(RenderSettings.sun != null ? RenderSettings.sun.name : "-")}");
                if (prev.IsValid() && prev.isLoaded) SceneManager.SetActiveScene(prev);

                foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<Terrain>(true)))
                    log.AppendLine($"TERRAIN {P(t.transform)} pos {t.transform.position} tamanho {(t.terrainData != null ? t.terrainData.size.ToString() : "-")} ativo {t.gameObject.activeInHierarchy} desenha {t.drawHeightmap}");

                var rends = roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)).Where(r => r.gameObject.activeInHierarchy).ToList();
                if (rends.Count > 0)
                {
                    var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                    log.AppendLine($"mundo (MeshRenderers ativos {rends.Count}): min {b.min} max {b.max}");
                }

                var lights = roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)).ToList();
                log.AppendLine($"luzes: {lights.Count} (dir {lights.Count(l => l.type == LightType.Directional)}, ponto {lights.Count(l => l.type == LightType.Point)}, spot {lights.Count(l => l.type == LightType.Spot)}, outras {lights.Count(l => l.type != LightType.Directional && l.type != LightType.Point && l.type != LightType.Spot)})");
                foreach (var grp in lights.GroupBy(l => (l.type, l.transform.parent != null ? l.transform.parent.name : "-", l.name)).OrderByDescending(g => g.Count()).Take(45))
                {
                    var l = grp.First();
                    log.AppendLine($"  {grp.Count()}x {l.type} {P(l.transform)} int {l.intensity:0.##} alc {l.range:0.#} cor {l.color} ativo {l.gameObject.activeInHierarchy && l.enabled} modo {l.lightmapBakeType} em {l.transform.position}");
                }

                var vols = roots.SelectMany(r => r.GetComponentsInChildren<Volume>(true)).ToList();
                foreach (var v in vols)
                    log.AppendLine($"VOLUME {P(v.transform)} global {v.isGlobal} prio {v.priority} perfil {(v.sharedProfile != null ? v.sharedProfile.name + " [" + string.Join(",", v.sharedProfile.components.Select(c => c.GetType().Name)) + "]" : "-")}");

                foreach (var ps in roots.SelectMany(r => r.GetComponentsInChildren<ParticleSystem>(true)))
                {
                    string n = (ps.name + " " + (ps.transform.parent != null ? ps.transform.parent.name : "")).ToLowerInvariant();
                    if (n.Contains("fog") || n.Contains("mist") || n.Contains("névoa") || n.Contains("nevoa") || n.Contains("neblina") || n.Contains("bruma") || n.Contains("smoke") || n.Contains("fum"))
                        log.AppendLine($"PARTÍCULA {P(ps.transform)} ativo {ps.gameObject.activeInHierarchy}");
                }
                foreach (var mb in roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).Where(m => m != null))
                {
                    string tn = mb.GetType().Name;
                    if (tn.Contains("Mist") || tn.Contains("Fog") || tn.EndsWith("Director") || tn == "PlayerController" || tn.Contains("DrivableCar") || tn.Contains("Killer") || tn.Contains("Creature") || tn.Contains("Lenin") || tn.Contains("PhoneFlashlight") || tn.Contains("Lighter"))
                        log.AppendLine($"COMP {tn} em {P(mb.transform)} pos {mb.transform.position} ativo {mb.gameObject.activeInHierarchy}");
                }
                var cams = roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).ToList();
                foreach (var c in cams) log.AppendLine($"CAM {P(c.transform)} far {c.farClipPlane} clear {c.clearFlags} ativo {c.gameObject.activeInHierarchy}");
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
