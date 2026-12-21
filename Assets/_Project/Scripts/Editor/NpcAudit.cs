using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-20: inventário de NPCs (só leitura) para a conversa livre. Abre cada cena aditiva e lista todo objeto com
    /// Animator fora do Player: caminho, posição, ativo, layer, scripts, colisores e os estados do controller.
    /// Marcador Temp/NpcAudit.pending (vazio = todas; ou nomes de cena separados por espaço) → Temp/NpcAudit.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcAudit
    {
        private const string Marker = "Temp/NpcAudit.pending";
        private static readonly string[] AllScenes = { "Cafeteria", "Road", "Reception", "Apartment", "Escape", "Highway", "Finale" };
        static NpcAudit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string arg = File.ReadAllText(Marker).Trim();
            File.Delete(Marker);
            var log = new StringBuilder();
            var layers = Enumerable.Range(0, 32).Where(i => !string.IsNullOrEmpty(LayerMask.LayerToName(i))).Select(i => $"{i}={LayerMask.LayerToName(i)}");
            log.AppendLine("layers " + string.Join(" ", layers));
            if (arg.StartsWith("illum "))   // "illum Cena x y z": luz estimada (I/d²) de cada luz nesse ponto, com a intensidade de jogo das TVs
            {
                var a = arg.Split(' ');
                try { Illum(a[1], new Vector3(float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture)), log); }
                catch (System.Exception e) { log.AppendLine("ERRO " + e); }
                log.AppendLine("FIM");
                File.WriteAllText("Temp/NpcAudit.txt", log.ToString());
                return;
            }
            if (arg.StartsWith("pos "))   // "pos Cena nome1 nome2 ...": posição, frente e pai de cada objeto com esses nomes
            {
                var a = arg.Split(' ');
                try { Positions(a[1], a.Skip(2).ToArray(), log); } catch (System.Exception e) { log.AppendLine("ERRO " + e.Message); }
                log.AppendLine("FIM");
                File.WriteAllText("Temp/NpcAudit.txt", log.ToString());
                return;
            }
            foreach (var s in string.IsNullOrEmpty(arg) ? AllScenes : arg.Split(' '))
            {
                try { Scan(s, log); } catch (System.Exception e) { log.AppendLine($"ERRO {s}: {e.Message}"); }
            }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/NpcAudit.txt", log.ToString());
        }

        private static void Illum(string name, Vector3 at, StringBuilder log)
        {
            string path = $"Assets/Scenes/{name}.unity";
            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                var tvRuntime = new Dictionary<Light, float>();
                foreach (var t in all)
                    foreach (var m in t.GetComponents<MonoBehaviour>())
                    {
                        if (m == null || m.GetType().Name != "TVScreen") continue;
                        var so = new SerializedObject(m);
                        var l = so.FindProperty("tvLight")?.objectReferenceValue as Light;
                        var i = so.FindProperty("tvLightIntensity");
                        if (l != null && i != null) tvRuntime[l] = i.floatValue;
                    }
                var rows = new List<(float c, string s)>();
                foreach (var t in all)
                {
                    var l = t.GetComponent<Light>();
                    if (l == null) continue;
                    float I = tvRuntime.TryGetValue(l, out var ri) ? ri : l.intensity;
                    float c; string note = "";
                    if (l.type == LightType.Directional) { c = I; note = "direcional"; }
                    else
                    {
                        float d = Vector3.Distance(l.transform.position, at);
                        if (d > l.range) continue;
                        c = I / Mathf.Max(d * d, 0.0001f);
                        if (l.type == LightType.Spot)
                        {
                            float ang = Vector3.Angle(l.transform.forward, at - l.transform.position);
                            if (ang > l.spotAngle * 0.5f) { c = 0; note = $"fora do cone ({ang:0}°)"; }
                        }
                        note += $" a {d:0.00} m";
                    }
                    rows.Add((c, $"{c,8:0.00}  {Act7LightAudit.PathOf(t)} | {l.type} I {I:0.##}{(tvRuntime.ContainsKey(l) ? " (TV no jogo)" : "")} alc {l.range:0.#} cor #{ColorUtility.ToHtmlStringRGB(l.color)} sombra {l.shadows} ativa {l.isActiveAndEnabled || t.gameObject.activeInHierarchy}{note}"));
                }
                foreach (var r in rows.OrderByDescending(r => r.c).Take(14)) log.AppendLine(r.s);
            }
            finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void Positions(string name, string[] names, StringBuilder log)
        {
            string path = $"Assets/Scenes/{name}.unity";
            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)))
                {
                    if (!names.Any(n => t.name.StartsWith(n))) continue;
                    var p = t.position; var f = t.forward; var r = t.GetComponentInChildren<Renderer>();
                    var l = t.GetComponent<Light>();
                    log.AppendLine($"{Act7LightAudit.PathOf(t)} | pos ({p.x:0.00},{p.y:0.00},{p.z:0.00}) frente ({f.x:0.00},{f.y:0.00},{f.z:0.00})" +
                        (r != null ? $" | caixa {r.bounds.center:F2} tam {r.bounds.size:F2}" : "") +
                        (l != null ? $" | luz {l.type} {l.intensity:0.##} alc {l.range:0.#}" : "") +
                        " | scripts " + string.Join(",", t.GetComponents<MonoBehaviour>().Where(m => m != null).Select(m => m.GetType().Name)));
                }
            }
            finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void Scan(string name, StringBuilder log)
        {
            string path = $"Assets/Scenes/{name}.unity";
            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                log.AppendLine($"== {name}");
                foreach (var a in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Animator>(true)))
                {
                    var t = a.transform;
                    if (t.GetComponentInParent<TheDelivery.Player.PlayerController>(true) != null) continue;
                    var root = t;   // sobe enquanto o pai também é "do personagem" (sem outro Animator)
                    var scripts = string.Join(",", t.GetComponentsInParent<MonoBehaviour>(true).Where(m => m != null && !(m is Animator))
                        .Select(m => m.GetType().Name).Distinct());
                    var cols = string.Join(",", t.GetComponentsInChildren<Collider>(true).Take(4)
                        .Select(c => $"{c.GetType().Name.Replace("Collider", "")}{(c.isTrigger ? "(t)" : "")}@{LayerMask.LayerToName(c.gameObject.layer)}"));
                    string states = "";
                    var ctrl = a.runtimeAnimatorController;
                    if (ctrl is AnimatorOverrideController ov) ctrl = ov.runtimeAnimatorController;
                    if (ctrl is AnimatorController ac && ac.layers.Length > 0)
                        states = string.Join("|", ac.layers[0].stateMachine.states.Select(x => x.state.name).Take(10));
                    else if (ctrl != null) states = "clipes:" + string.Join("|", ctrl.animationClips.Select(c => c.name).Distinct().Take(8));
                    bool human = a.avatar != null && a.avatar.isHuman;
                    var p = t.position;
                    log.AppendLine($"NPC {Act7LightAudit.PathOf(t)} | ({p.x:0.0},{p.y:0.0},{p.z:0.0}) {(t.gameObject.activeInHierarchy ? "ON" : "off")} {(human ? "humanoide" : "generic")} layer {LayerMask.LayerToName(t.gameObject.layer)}");
                    log.AppendLine($"    scripts [{scripts}] colisores [{cols}] estados [{states}]");
                    var near = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(false))
                        .Where(l => l.enabled && l.type != LightType.Directional && Vector3.Distance(l.transform.position, p + Vector3.up * 1.4f) < Mathf.Max(3f, l.range * 0.6f))
                        .OrderBy(l => Vector3.Distance(l.transform.position, p)).Take(5)
                        .Select(l => $"{l.name}({l.type} {l.intensity:0.##} alc {l.range:0.#} a {Vector3.Distance(l.transform.position, p + Vector3.up * 1.4f):0.0}m #{ColorUtility.ToHtmlStringRGB(l.color)})");
                    log.AppendLine($"    luzes perto [{string.Join(", ", near)}]");
                }
            }
            finally
            {
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
