using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using UnityEditor; using UnityEngine; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>"nmfps" (2026-12-23): FPS do corredor do pesadelo em 1920x1080 (textura, não depende da janela), com e sem o relevo, as
    /// sombras e a suavização da rodada de realismo. Escreve Temp/NmFps.txt. Marcador "60 Assets/Scenes/Nightmare.unity nmfps".</summary>
    [InitializeOnLoad]
    public static class NightmareFpsProbe
    {
        static NightmareFpsProbe() => GameScreenshotTool.PlayReady += p => { if (p != "nmfps") return; new GameObject("NmFps").AddComponent<Host>().StartCoroutine(Run()); };
        sealed class Host : MonoBehaviour { }
        static IEnumerator Run()
        {
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; var sb = new StringBuilder(); yield return new WaitForSecondsRealtime(4f);
            var cam = Camera.main; var add = cam.GetUniversalAdditionalCameraData(); var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt; var player = Object.FindFirstObjectByType<Player.PlayerController>(); var cc = player.GetComponent<CharacterController>();
            { // cabine do elevador: descida e queda (o ato começa nela)
                var el = Object.FindFirstObjectByType<FX.NightmareElevator>(); float t0 = Time.unscaledTime; var a = new List<float>(); var b = new List<float>();
                while (el != null && el.Riding && Time.unscaledTime - t0 < 25f) { (el.Fx.Fall > 0f ? b : a).Add(Time.unscaledDeltaTime); yield return null; }
                foreach (var (n, l) in new[] { ("descida", a), ("queda", b) }) if (l.Count > 10) { l.Sort(); sb.AppendLine($"elevador {n}: média {l.Count / l.Sum():F0} fps, 1% pior {1f / l[Mathf.Min(l.Count - 1, (int)(l.Count * 0.99f))]:F0}"); }
                { var nd = Object.FindFirstObjectByType<Narrative.NightmareDirector>(); nd.StartCoroutine(NightmareElevatorDemo.SkipToCorridor(nd)); }; yield return new WaitForSecondsRealtime(3f);
            }
            var lamps = Object.FindObjectsByType<FX.CorridorLamp>(FindObjectsSortMode.None); var rel = lamps[0].transform.root.Find("Realism/Relief").gameObject; var fills = lamps[0].transform.root.GetComponentsInChildren<Light>(true).Where(l => l.name.StartsWith("Fill_")).ToList();
            foreach (var on in new[] { true, false, true, false })
            {
                add.antialiasing = on ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None; rel.SetActive(on); foreach (var f in fills) f.gameObject.SetActive(on); foreach (var l in lamps) { l.enabled = on; if (!on) l.GetComponent<Light>().shadows = LightShadows.None; }
                yield return new WaitForSecondsRealtime(0.5f);
                foreach (var z in new[] { 591f, 541f, 499f })     // antes do rosnado
                {
                    cc.enabled = false; player.transform.SetPositionAndRotation(new Vector3(106.68f, 180.9f, z), Quaternion.Euler(0, 180f, 0)); cc.enabled = true; yield return new WaitForSecondsRealtime(0.3f);
                    var d = new List<float>(); float t = 0; while (t < 2.5f) { float dt = Time.unscaledDeltaTime; t += dt; d.Add(dt); yield return null; }
                    d.Sort(); sb.AppendLine($"{(on ? "com" : "sem")} z {z:F0}: média {d.Count / d.Sum():F0} fps, 1% pior {1f / d[Mathf.Min(d.Count - 1, (int)(d.Count * 0.99f))]:F0}");
                }
            }
            { // a beira do abismo (com o diretor parado: passar do ponto do rosnado dispararia a fuga)
                var nd = Object.FindFirstObjectByType<Narrative.NightmareDirector>(); nd.StopAllCoroutines(); add.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; rel.SetActive(true); foreach (var f in fills) f.gameObject.SetActive(true); foreach (var l in lamps) l.enabled = true;
                foreach (var (z, p) in new[] { (345f, 0f), (323f, 5f), (316.2f, 0f), (316.2f, 46f) })
                {
                    cc.enabled = false; player.transform.SetPositionAndRotation(new Vector3(106.68f, 180.9f, z), Quaternion.Euler(0, 180f, 0)); cc.enabled = true; player.SyncCameraState(p, player.EyeHeight); yield return new WaitForSecondsRealtime(1f);
                    var d = new List<float>(); float t = 0; while (t < 2.5f) { float dt = Time.unscaledDeltaTime; t += dt; d.Add(dt); yield return null; }
                    d.Sort(); sb.AppendLine($"beira z {z:F0} olhar {p:F0}°: média {d.Count / d.Sum():F0} fps, 1% pior {1f / d[Mathf.Min(d.Count - 1, (int)(d.Count * 0.99f))]:F0}");
                }
            }
            sb.AppendLine("memória de vídeo em uso (texturas) " + (Texture.currentTextureMemory >> 20) + " MB"); cam.targetTexture = null; File.WriteAllText("Temp/NmFps.txt", sb.ToString()); EditorApplication.isPlaying = false;
        }
    }
}
