using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "nightmarelookback" (2026-12-22): grava o rosnado e a VIRADA do pesadelo, para ouvir o susto da virada
    /// (<c>NightmareDirector.lookBackStingSound</c>) no quadro em que a criatura entra na tela. Ela é posta no ponto
    /// do rosnado e o diretor faz o resto, como no jogo.
    ///
    /// Candidato opcional: <c>Temp/LookBackStingCandidate.txt</c> com "caminho do clipe|segundo do golpe" troca o
    /// susto só nesta gravação (a cena não é alterada). O log quadro a quadro vai para
    /// <c>Temp/DemoFrames/lookback.txt</c>: tempo desde o rosnado, ângulo até a criatura, se ela está na tela e
    /// quando o susto tocou. Marcador: "90 Assets/Scenes/Nightmare.unity nightmarelookback" (o número é tempo REAL de
    /// Play; a gravação anda mais devagar que o relógio, então precisa de folga).
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareLookBackDemo
    {
        private const string CandidateFile = "Temp/LookBackStingCandidate.txt";
        private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        static NightmareLookBackDemo() => GameScreenshotTool.PlayReady += OnPlayReady;

        private static void OnPlayReady(string prep)
        {
            if (prep != "nightmarelookback") return;
            double at = EditorApplication.timeSinceStartup + 1.0;
            void Wait()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Wait; return; }
                if (EditorApplication.timeSinceStartup < at) return;
                EditorApplication.update -= Wait;
                var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
                Object.DontDestroyOnLoad(rec.gameObject);
                rec.RenderActiveCamera = true;
                rec.StartCoroutine(Script(rec));
            }
            EditorApplication.update += Wait;
        }

        private static IEnumerator Script(DemoFrameRecorder rec)
        {
            var log = new StringBuilder();
            var director = Object.FindFirstObjectByType<NightmareDirector>();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var cc = player.GetComponent<CharacterController>();
            var growl = typeof(NightmareDirector).GetField("growlPoint", Priv)?.GetValue(director) as Transform;
            var creature = typeof(NightmareDirector).GetField("creatureObject", Priv)?.GetValue(director) as GameObject;

            // candidato só desta gravação
            if (File.Exists(CandidateFile))
            {
                string[] parts = File.ReadAllText(CandidateFile).Trim().Split('|');
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(parts[0].Trim());
                float hit = parts.Length > 1 && float.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float h) ? h : 0f;
                if (clip != null)
                {
                    typeof(NightmareDirector).GetField("lookBackStingSound", Priv)?.SetValue(director, clip);
                    typeof(NightmareDirector).GetField("lookBackStingHitTime", Priv)?.SetValue(director, hit);
                    TheDelivery.FX.JumpscareAudio.Preload(clip);
                    log.AppendLine($"candidato: {parts[0].Trim()} | golpe aos {hit:0.00}s do clipe");
                }
                else log.AppendLine($"candidato NÃO encontrado: {parts[0].Trim()} (fica o da cena)");
            }
            var sting = typeof(NightmareDirector).GetField("lookBackStingSound", Priv)?.GetValue(director) as AudioClip;
            log.AppendLine($"susto da virada: {(sting != null ? sting.name : "(nenhum)")}");

            yield return new WaitForSeconds(1.5f);
            rec.Begin(6f, 24, true); // termina ~5 s depois do rosnado: antes de a criatura alcançá-la parada
            float t0 = Time.time;
            yield return new WaitForSeconds(1.0f);

            if (growl != null)
            {
                cc.enabled = false;
                player.transform.position = growl.position;
                player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                cc.enabled = true;
                player.SyncCameraState(2f, player.EyeHeight);
            }
            log.AppendLine($"{Time.time - t0:0.00}s no ponto do rosnado");

            float w = Time.time;
            while (director.CurrentBeat != NightmareBeat.TheGrowl && Time.time - w < 10f)
                yield return null;
            float tg = Time.time;
            log.AppendLine($"{tg - t0:0.00}s rosnado (beat {director.CurrentBeat}) — tempos abaixo contados daqui");

            var cam = player.CameraHolder != null ? player.CameraHolder.GetComponentInChildren<Camera>() : Camera.main;
            if (cam == null) cam = Camera.main;
            float halfH = Mathf.Atan(Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect) * Mathf.Rad2Deg;
            log.AppendLine($"campo de visão horizontal ±{halfH:0.0}° (vertical {cam.fieldOfView:0}°, aspecto {cam.aspect:0.00})");

            bool wasOn = false, stingLogged = false;
            float firstOn = -1f;
            while (Time.time - tg < 3.2f)
            {
                float a = 999f;
                if (creature != null && creature.activeInHierarchy)
                {
                    Vector3 f = cam.transform.forward; f.y = 0f;
                    Vector3 d = creature.transform.position - cam.transform.position; d.y = 0f;
                    a = Vector3.SignedAngle(f, d, Vector3.up);
                }
                bool on = Mathf.Abs(a) < halfH;
                if (on && !wasOn && firstOn < 0f) firstOn = Time.time - tg;
                if (!stingLogged && director.LookBackStingStartedAt >= 0f)
                {
                    stingLogged = true;
                    log.AppendLine($"  >> SUSTO tocou aos {director.LookBackStingStartedAt - tg:0.000}s (começando em {director.LookBackStingSkipped:0.00}s do clipe) | revelação prevista aos {director.LookBackRevealAt - tg:0.000}s");
                }
                log.AppendLine($"  {Time.time - tg:0.000}s | criatura a {a,7:0.0}° do centro | {(on ? "NA TELA" : "fora")}");
                wasOn = on;
                yield return null;
            }
            log.AppendLine($"criatura entrou na tela aos {firstOn:0.000}s | revelação prevista {director.LookBackRevealAt - tg:0.000}s | susto aos {(director.LookBackStingStartedAt >= 0f ? (director.LookBackStingStartedAt - tg).ToString("0.000") + "s" : "NÃO TOCOU")}");

            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "lookback.txt"), log.ToString());
        }
    }
}
