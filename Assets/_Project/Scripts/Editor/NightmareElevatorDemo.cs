using System.Collections; using System.IO; using System.Text; using TheDelivery.Narrative; using TheDelivery.Player; using UnityEditor; using UnityEngine; using UnityEngine.SceneManagement;
namespace TheDelivery.EditorTools
{
    /// <summary>"nightmareelevatorvideo" (2026-12-23): grava a abertura inteira pelo fluxo real do diretor (descida, queda, batida, levantar) e ela saindo
    /// andando pelo corredor. Marcador "110 Assets/Scenes/Nightmare.unity nightmareelevatorvideo".
    /// Os outros preps da cena começam no corredor: aqui o diretor é levado direto ao beat Corridor para todos eles.</summary>
    [InitializeOnLoad]
    public static class NightmareElevatorDemo
    {
        static NightmareElevatorDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (SceneManager.GetActiveScene().name != "Nightmare") return; var d = Object.FindFirstObjectByType<NightmareDirector>(); if (!d) return;
            if (p == "nmfps") return;   // mede a cabine antes e pula sozinho
            if (p != "nightmareelevatorvideo") { d.StartCoroutine(SkipToCorridor(d)); return; }
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>(); Object.DontDestroyOnLoad(rec.gameObject); rec.RenderActiveCamera = true; rec.StartCoroutine(Film(rec, d));
        };
        // a troca de beat do Start é adiada um quadro: espera o diretor assumir antes de pular
        internal static IEnumerator SkipToCorridor(NightmareDirector d) { while (d.CurrentBeat == NightmareBeat.None) yield return null; if (d.CurrentBeat != NightmareBeat.Elevator) yield break; d.AdvanceToBeat(NightmareBeat.Corridor); while (d.CurrentBeat == NightmareBeat.Elevator) yield return null; d.PlaceAtSpawnForTools(); }
        static IEnumerator Film(DemoFrameRecorder rec, NightmareDirector d)
        {
            var pl = Object.FindFirstObjectByType<PlayerController>(); var log = new StringBuilder(); while (d.CurrentBeat != NightmareBeat.Elevator) yield return null; rec.Begin(48f, 24, true); float t0 = Time.time; bool walked = false, back = false; var last = NightmareBeat.None; Vector3 start = pl.transform.position;
            while (Time.time - t0 < 47.5f)
            {
                float t = Time.time - t0; if (d.CurrentBeat != last) { last = d.CurrentBeat; log.AppendLine($"{t:0.0} beat {last} pos {pl.transform.position:F2}"); }
                if (d.CurrentBeat == NightmareBeat.Elevator && pl.CanMove)
                {   // o jogador olha em volta: porta, painel, parede do fundo, e volta à porta
                    float yaw = t < 2f ? 0f : t < 4f ? Mathf.SmoothStep(0, -34, (t - 2f) / 1.4f) : t < 7.2f ? Mathf.SmoothStep(-34, -150, (t - 4.2f) / 1.6f) : Mathf.SmoothStep(-150, 0, (t - 7.4f) / 1.8f);
                    pl.transform.rotation = Quaternion.Euler(0, 180f + yaw, 0); pl.SyncCameraState(t > 4.2f && t < 7f ? 6f : 0f, pl.StandEyeHeight);
                }
                if (d.CurrentBeat == NightmareBeat.Corridor)
                {
                    if (!walked) { walked = true; start = pl.transform.position; }
                    float m = Vector3.Distance(start, pl.transform.position); if (pl.CanMove) pl.CanMove = false; pl.ScriptedMove = back ? Vector2.zero : new Vector2(0, 1); if (m > 10.5f && !back) { back = true; log.AppendLine($"{t:0.0} andou {m:F1} m, olha para trás"); }
                    if (back) pl.transform.rotation = Quaternion.RotateTowards(pl.transform.rotation, Quaternion.Euler(0, 2f, 0), 150f * Time.deltaTime);
                }
                yield return null;
            }
            pl.ScriptedMove = Vector2.zero; log.AppendLine($"fim pos {pl.transform.position:F2}"); Directory.CreateDirectory(DemoFrameRecorder.OutputDir); File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString()); Debug.Log("[NightmareElevatorDemo] " + log);
        }
    }
}
