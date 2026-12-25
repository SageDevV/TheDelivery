using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using UnityEditor; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>"ritualcost" (2026-12-24): congela o ritual (velas acesas, TVs no ar) e desliga uma coisa por vez, para achar o que pesa.
    /// Temp/RitualCostAt = segundo do ritual em que congela (padrão 14,6). Escreve Temp/RitualCost.txt.</summary>
    [InitializeOnLoad]
    static class NightmareRitualCost
    {
        static NightmareRitualCost() => GameScreenshotTool.PlayReady += p => { if (p != "ritualcost") return; new GameObject("RitualCost").AddComponent<Host>().StartCoroutine(Run()); };
        sealed class Host : MonoBehaviour { }
        static IEnumerator Run()
        {
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; var sb = new StringBuilder(); var nd = Object.FindFirstObjectByType<Narrative.NightmareDirector>(); while (nd.CurrentBeat == Narrative.NightmareBeat.None) yield return null; yield return new WaitForSecondsRealtime(1.5f);
            float at = File.Exists("Temp/RitualCostAt") ? float.Parse(File.ReadAllText("Temp/RitualCostAt"), System.Globalization.CultureInfo.InvariantCulture) : 14.6f; nd.AdvanceToBeat(Narrative.NightmareBeat.TheRitual); while (!nd.Ritual.Running || nd.Ritual.T < at) yield return null;
            nd.StopAllCoroutines(); Time.timeScale = 0f; var cam = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "RitualCamera"); cam.targetTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32); var add = cam.GetUniversalAdditionalCameraData();
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled).ToArray(); var rs = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.forceRenderingOff).ToArray();
            string Group(Transform t) { var w = nd.Wake.transform; var chain = new List<string>(); while (t != null && t != w) { chain.Add(t.name); t = t.parent; } chain.Reverse(); return (t == w ? "" : "fora:") + string.Join("/", chain.Take(t == w ? 2 : 2)); }
            var tests = new List<(string n, System.Action off, System.Action on)> { ("base", null, null) };
            foreach (var g in rs.GroupBy(r => Group(r.transform)).Where(g => g.Count() > 0).OrderByDescending(g => g.Count()).Take(26)) { var a = g.ToArray(); tests.Add(($"sem {g.Key} ({a.Length})", () => { foreach (var r in a) r.forceRenderingOff = true; }, () => { foreach (var r in a) r.forceRenderingOff = false; })); }
            tests.Add(("base", null, null));
            foreach (var g in lights.GroupBy(l => l.name)) { var a = g.ToArray(); tests.Add(($"sem luz {g.Key} ({a.Length}, sombra {a.Count(l => l.shadows != LightShadows.None)})", () => { foreach (var l in a) l.enabled = false; }, () => { foreach (var l in a) l.enabled = true; })); }
            var sh = lights.Where(l => l.shadows != LightShadows.None).ToDictionary(l => l, l => l.shadows); tests.Add(($"sem sombra nenhuma ({sh.Count})", () => { foreach (var l in sh.Keys) l.shadows = LightShadows.None; }, () => { foreach (var l in sh) l.Key.shadows = l.Value; }));
            var aa = add.antialiasing; tests.Add(("sem suavização", () => add.antialiasing = AntialiasingMode.None, () => add.antialiasing = aa)); tests.Add(("sem pós", () => add.renderPostProcessing = false, () => add.renderPostProcessing = true));
            var feats = new List<ScriptableRendererFeature>(); foreach (var d in UniversalRenderPipeline.asset.rendererDataList.ToArray()) if (d != null) feats.AddRange(d.rendererFeatures.Where(f => f != null && f.isActive)); foreach (var f in feats) { var q = f; tests.Add(($"sem efeito {q.name}", () => q.SetActive(false), () => q.SetActive(true))); }
            float lod = QualitySettings.meshLodThreshold; tests.Add(("LOD 3", () => QualitySettings.meshLodThreshold = 3f, () => QualitySettings.meshLodThreshold = lod)); tests.Add(("sem tessellation", () => Shader.SetGlobalFloat("_TessOff", 1), () => Shader.SetGlobalFloat("_TessOff", 0))); tests.Add(("base", null, null));
            if (File.Exists("Temp/RitualCostLotes"))
            {   // só o que não é objeto comum: desenho em lote, volumes e a névoa
                tests = new() { ("base", null, null) };
                foreach (var g in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m && m.enabled && (m is Volume || (m.GetType().Namespace ?? "").StartsWith("TheDelivery.FX") && !(m is FX.NightmareRitual) && !(m is FX.NightmareWake) || m.GetType().Name == "VolumetricAdditionalLight")).GroupBy(m => m is Volume ? "Volume " + m.name : m.GetType().Name)) { var a = g.ToArray(); tests.Add(($"sem {g.Key} ({a.Length})", () => { foreach (var m in a) if (m) m.enabled = false; }, () => { foreach (var m in a) if (m) m.enabled = true; })); }
                tests.Add(("base", null, null));
            }
            foreach (var x in tests)
            {
                x.off?.Invoke(); for (float w = 0; w < 0.25f; w += Time.unscaledDeltaTime) yield return null; int n = 0; float t = 0; while (t < 0.75f) { yield return null; t += Time.unscaledDeltaTime; n++; }
                sb.AppendLine($"{1000f * t / n,6:F1} ms  {x.n,-46} {UnityStats.triangles / 1000}k tri, {UnityStats.setPassCalls} setpass, {UnityStats.shadowCasters} projetores"); x.on?.Invoke();
            }
            cam.targetTexture = null; Time.timeScale = 1f; File.WriteAllText("Temp/RitualCost.txt", sb.ToString()); EditorApplication.isPlaying = false;
        }
    }
}
