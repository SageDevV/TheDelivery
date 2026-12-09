using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vistoria em jogo dos pontos de limbo achados pela <see cref="Act7LimboAudit"/> (Temp/Act7Audit/views.txt):
    /// a Clear é posta em cada ponto olhando para o vazamento, 1,2 s cada, com a luz real da noite.
    /// Temp/GameScreenshot.pending: "120 Assets/Scenes/Finale.unity act7limbotour" → Temp/DemoFrames (+ Temp/Act7Audit/tour_index.txt).
    /// </summary>
    [InitializeOnLoad]
    public static class Act7LimboTour
    {
        public const float Hold = 1.2f;
        static Act7LimboTour() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7limbotour") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1280, 720);
            rec.StartCoroutine(Tour(rec));
        }

        private static Act7Beat BeatFor(float z) =>
            z < 45f ? Act7Beat.AftermathHook : z < 150f ? Act7Beat.SlumAlleyPower : z < 250f ? Act7Beat.SlumCourtyardStalk :
            z < 365f ? Act7Beat.ScrapyardGateEscape : Act7Beat.PrecinctArrival;

        private static IEnumerator Tour(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var views = new List<(Vector3 p, float yaw, int n, float hold, float sweep, float pitch)>();
            bool film = File.Exists("Temp/Act7Audit/film.txt");   // modo filme: ordem do arquivo, tempo e giro por vista, com áudio
            foreach (var line in File.ReadAllLines("Temp/Act7Audit/views.txt"))
            {
                var f = line.Split(';');
                if (f.Length < 5) continue;
                float P(int i) => float.Parse(f[i], CultureInfo.InvariantCulture);
                views.Add((new Vector3(P(0), P(1), P(2)), P(3), int.Parse(f[4]), f.Length > 5 ? P(5) : Hold, f.Length > 6 ? P(6) : 0f, f.Length > 7 ? P(7) : 2f));
            }
            if (!film) views.Sort((a, b) => a.p.z.CompareTo(b.p.z));
            float total = 0f; foreach (var vv in views) total += vv.hold + 0.4f;
            var idx = new System.Text.StringBuilder();
            rec.Begin(total + 4f, 24, recordAudio: film);
            float t0 = Time.time;
            Act7Beat cur = Act7Beat.None;
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                var beat = BeatFor(v.p.z);
                if (beat != cur && dir != null) { dir.AdvanceToBeat(beat); cur = beat; yield return new WaitForSeconds(0.4f); }
                idx.AppendLine($"{i:00} t={Time.time - t0:F1}s  ({v.p.x:F1}, {v.p.z:F1}) yaw {v.yaw:F0}  vazamentos {v.n}");
                for (float t = 0f; t < v.hold; t += Time.deltaTime)
                {
                    Pacify();
                    var cc = pc.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    pc.transform.SetPositionAndRotation(v.p + Vector3.up * 0.05f, Quaternion.Euler(0f, v.yaw + v.sweep * Mathf.SmoothStep(0f, 1f, t / v.hold), 0f));
                    if (cc != null) cc.enabled = true;
                    pc.SyncCameraState(v.pitch, pc.StandEyeHeight);
                    yield return null;
                }
            }
            File.WriteAllText("Temp/Act7Audit/tour_index.txt", idx.ToString());
            Debug.Log("[Act7LimboTour] concluído");
        }

        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor") mb.enabled = false;
            }
        }
    }
}
