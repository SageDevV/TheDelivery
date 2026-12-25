using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using UnityEditor; using UnityEngine; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>"nmcost": quanto custa cada parte do corredor em alta definição (tessellation, sombras, malhas, texturas). Escreve Temp/NmCost.txt.</summary>
    [InitializeOnLoad]
    static class NightmareCostProbe
    {
        static NightmareCostProbe() => GameScreenshotTool.PlayReady += p => { if (p != "nmcost") return; new GameObject("NmCost").AddComponent<Host>().StartCoroutine(Run()); };
        sealed class Host : MonoBehaviour { }
        static IEnumerator Run()
        {
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; var sb = new StringBuilder(); yield return new WaitForSecondsRealtime(3f); var cam = Camera.main; cam.targetTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32); var player = Object.FindFirstObjectByType<Player.PlayerController>(); var cc = player.GetComponent<CharacterController>();
            { var nd = Object.FindFirstObjectByType<Narrative.NightmareDirector>(); nd.StartCoroutine(NightmareElevatorDemo.SkipToCorridor(nd)); } yield return new WaitForSecondsRealtime(3f);
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.shadows != LightShadows.None).ToDictionary(l => l, l => l.shadows); var lamps = Object.FindObjectsByType<FX.CorridorLamp>(FindObjectsSortMode.None); var rs = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None); float lod = QualitySettings.meshLodThreshold;
            List<MeshRenderer> Of(params string[] ns) => rs.Where(r => r.enabled && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh && ns.Any(n => f.sharedMesh.name.StartsWith(n))).ToList(); var doors = Of("Door_", "Frame_"); var relief = Of("NmPil", "NmBeam", "NmPipes"); var rub = Of("NmRubble"); var paint = Of("NZ_");
            void Hide(List<MeshRenderer> l, bool h) { foreach (var r in l) r.forceRenderingOff = h; } void Cast(List<MeshRenderer> l, bool on) { foreach (var r in l) r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; }
            foreach (var z in new[] { 591f, 541f })
            {
                cc.enabled = false; player.transform.SetPositionAndRotation(new Vector3(106.68f, 180.9f, z), Quaternion.Euler(0, 180f, 0)); cc.enabled = true;
                foreach (var v in File.Exists("Temp/CostBase") ? new[] { "base", "sem sombra", "base" } : new[] { "base", "sem tessellation", "sem sombra", "LOD 2", "LOD 4", "sem portas", "sem relevo", "sem entulho", "portas/relevo sem sombra", "sem superficies", "base" })
                {
                    Shader.SetGlobalFloat("_TessOff", v == "sem tessellation" ? 1 : 0); foreach (var l in lamps) l.enabled = v != "sem sombra"; foreach (var l in lights) if (l.Key) l.Key.shadows = v == "sem sombra" ? LightShadows.None : l.Value; QualitySettings.meshLodThreshold = v == "LOD 2" ? 2 : v == "LOD 4" ? 4 : lod;
                    Hide(doors, v == "sem portas"); Hide(relief, v == "sem relevo"); Hide(rub, v == "sem entulho"); Hide(paint, v == "sem superficies"); if (v == "portas/relevo sem sombra") { Cast(doors, false); Cast(relief, false); }
                    yield return new WaitForSecondsRealtime(0.4f); var d = new List<float>(); float t = 0; while (t < 1.4f) { t += Time.unscaledDeltaTime; d.Add(Time.unscaledDeltaTime); yield return null; }
                    sb.AppendLine($"z {z:F0} {v,-26} {1000f * d.Sum() / d.Count:F1} ms  ({d.Count / d.Sum():F0} fps)  {UnityStats.triangles / 1000}k tri, {UnityStats.setPassCalls} setpass, {UnityStats.shadowCasters} projetores"); if (v == "portas/relevo sem sombra") { Cast(doors, true); Cast(relief, true); }
                }
            }
            cam.targetTexture = null; Shader.SetGlobalFloat("_TessOff", 0); QualitySettings.meshLodThreshold = lod; File.WriteAllText("Temp/NmCost.txt", sb.ToString()); EditorApplication.isPlaying = false;
        }
    }
}
