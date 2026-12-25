using System.Collections; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Narrative; using TheDelivery.Player; using UnityEngine; using UnityEditor;
namespace TheDelivery.EditorTools
{
    /// <summary>"shadestour" (cena Nightmare): para em cada gatilho das sombras e olha para onde elas passam (~55 s). Temp/ShadesOnly = trecho do nome para filmar só uma parte.</summary>
    [InitializeOnLoad]
    public static class NightmareShadesShow
    {
        static NightmareShadesShow() => GameScreenshotTool.PlayReady += p => { if (p != "shadestour") return; var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>(); Object.DontDestroyOnLoad(rec.gameObject); rec.RenderActiveCamera = true; rec.StartCoroutine(Run(rec)); };
        // u, d, giro (180 = em frente, 90 = u+, 270 = u-), inclinação, segundos
        static readonly (string n, float u, float d, float yaw, float pitch, float s)[] Stops =
        {
            ("bifurcação 1", 0, 17.2f, 180, 1, 6), ("beco 1", -3.2f, 24, 270, 0, 4), ("curva 2", 14, 44.4f, 180, 0, 6), ("corredor 1", -0.8f, 55.5f, 140, 0, 7), ("corredor 2", 0, 78, 180, 0, 4.5f), ("corredor 3", 0.5f, 102.2f, 200, -12, 6), ("bifurcação 2", 0, 131.2f, 180, 0, 6), ("beco 2", 4.5f, 142, 90, 0, 4), ("corredor 4", -13.6f, 144, 168, 0, 3.5f), ("bifurcação 3", -14, 165.2f, 180, 0, 4.5f), ("corredor 5", -10, 171.6f, 105, 0, 3), ("bifurcação 4", 8, 193.4f, 180, 0, 5), ("beco 4", 12.6f, 200, 90, 0, 4), ("reta final", 0, 204, 180, 0, 6),
        };
        static IEnumerator Run(DemoFrameRecorder rec)
        {
            var log = new StringBuilder(); yield return new WaitForSeconds(1f); var dir = Object.FindFirstObjectByType<NightmareDirector>(); var pc = Object.FindFirstObjectByType<PlayerController>(); var mz = Object.FindFirstObjectByType<NightmareMaze>(); var sh = Object.FindFirstObjectByType<NightmareShades>(); while (dir.CurrentBeat != NightmareBeat.Corridor) yield return null; yield return new WaitForSeconds(1.5f); dir.StopAllCoroutines(); pc.CanMove = false; pc.CanLookOverride = false;
            string only = File.Exists("Temp/ShadesOnly") ? File.ReadAllText("Temp/ShadesOnly").Trim() : ""; var stops = Stops.Where(s => only == "" || only.Split('|').Any(o => s.n.Contains(o))).ToArray(); rec.Begin(stops.Sum(s => s.s) + 1f, 24, true); float t0 = Time.time; var p0 = mz.Path[0]; var cc = pc.GetComponent<CharacterController>(); foreach (var d in mz.Doors.Take(3)) d.gameObject.SetActive(false);
            foreach (var s in stops)
            {
                cc.enabled = false; pc.transform.SetPositionAndRotation(new Vector3(p0.x + s.u, p0.y + 0.05f, p0.z - s.d), Quaternion.Euler(0, s.yaw, 0)); cc.enabled = true; pc.SyncCameraState(s.pitch, pc.EyeHeight); float a = Time.time; log.AppendLine($"{a - t0:F1} {s.n}");
                while (Time.time - a < s.s) { yield return new WaitForSeconds(1f); log.AppendLine($"   {Time.time - t0:F1} andando: {string.Join(", ", sh.Walks.Where(w => w.Playing).Select(w => $"{(w.wall ? "parede" : "vulto")} {w.name} {w.fade:F1} a {Vector3.Distance(w.body.transform.position, pc.transform.position):F0} m"))}"); }
            }
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir); File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString()); rec.FinishEarly(); while (!File.Exists(Path.Combine(DemoFrameRecorder.OutputDir, "done.txt"))) yield return null; yield return new WaitForSecondsRealtime(0.5f); GameScreenshotTool.FinishNow = true;
        }
    }
}
