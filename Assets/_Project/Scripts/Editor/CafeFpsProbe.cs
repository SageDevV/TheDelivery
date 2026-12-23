using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using UnityEditor; using UnityEngine; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>"cafefps" (2026-12-23): FPS da Cafeteria em Play, sem gravar, girando 360° em 3 pontos, com e sem as sombras das lâmpadas
    /// e a suavização. Escreve Temp/CafeFps.txt. Marcador "60 Assets/Scenes/Cafeteria.unity cafefps".</summary>
    [InitializeOnLoad]
    public static class CafeFpsProbe
    {
        static CafeFpsProbe() => GameScreenshotTool.PlayReady += p => { if (p != "cafefps") return; new GameObject("CafeFps").AddComponent<Host>().StartCoroutine(Run()); };
        sealed class Host : MonoBehaviour { }
        static IEnumerator Run()
        {
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; var sb = new StringBuilder(); yield return new WaitForSecondsRealtime(4f);
            var cam = Camera.main; var add = cam.GetUniversalAdditionalCameraData(); var aa = add.antialiasing;
            var lamps = Object.FindObjectsByType<Light>().Where(l => l.name.StartsWith("Light_Inner") || l.name == "Light_Window").ToList();
            var go = new GameObject("FpsCam"); var fc = go.AddComponent<Camera>(); fc.CopyFrom(cam); fc.depth = 50; var fd = fc.GetUniversalAdditionalCameraData(); fd.renderPostProcessing = add.renderPostProcessing; cam.enabled = false;
            foreach (var on in new[] { true, false, true, false })
            {
                fd.antialiasing = on ? aa : AntialiasingMode.None; fd.antialiasingQuality = AntialiasingQuality.High; foreach (var l in lamps) l.shadows = on ? LightShadows.Soft : LightShadows.None; yield return new WaitForSecondsRealtime(0.5f);
                foreach (var pos in new[] { new Vector3(214.5f, 1.55f, 98f), new Vector3(217.5f, 1.55f, 94f), new Vector3(216f, 1.55f, 100.5f) })
                {
                    var d = new List<float>(); float t = 0; yield return null;
                    while (t < 3f) { float dt = Time.unscaledDeltaTime; t += dt; d.Add(dt); go.transform.SetPositionAndRotation(pos, Quaternion.Euler(8f, t / 3f * 360f, 0f)); yield return null; }
                    d.Sort(); sb.AppendLine($"{(on ? "sombras+suavização" : "sem (como antes)  ")} {pos:F1}: média {d.Count / d.Sum():F0} fps, 1% pior {1f / d[Mathf.Min(d.Count - 1, (int)(d.Count * 0.99f))]:F0}  tela {Screen.width}x{Screen.height}");
                }
            }
            File.WriteAllText("Temp/CafeFps.txt", sb.ToString()); EditorApplication.isPlaying = false;
        }
    }
}
