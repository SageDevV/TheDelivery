using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "cafestudyvideo" (2026-12-22): o ESTUDO do Ato 1 gravado — a Clear já sentada, a Marina chega e senta, o
    /// cumprimento ("pega suas anotações aí"), o F em "Pegar as anotações" (vitrine), a leitura com a folha virando e a
    /// Marina escrevendo, "30 minutos depois", o relógio em 18h18 e o resto da conversa até a Marina levantar.
    /// Marcador "200 Assets/Scenes/Boot.unity cafestudyvideo"; log em Temp/DemoFrames/study.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class CafeStudyDemo
    {
        static CafeStudyDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "cafestudyvideo") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static void Keys(params Key[] k)
        {
            var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(kb, new KeyboardState(k));
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            var log = new StringBuilder();
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act1, GameScene.Cafeteria);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Cafeteria" && Object.FindAnyObjectByType<Act1Director>() != null);
            yield return new WaitForSeconds(1.0f);
            var d = Object.FindAnyObjectByType<Act1Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var pi = pc.GetComponentInChildren<PlayerInteraction>();
            T F<T>(object o, string n) => (T)o.GetType().GetField(n, I).GetValue(o);
            var chair = F<SittableChair>(d, "clearChair");
            var session = F<CafeStudySession>(d, "studySession");
            var clock = Object.FindAnyObjectByType<CafeClock>();
            var pickup = session != null ? F<DeadPhone>(session, "notesPickup") : null;
            var writing = session != null ? F<CafeWritingIK>(session, "marinaWriting") : null;
            var reader = session != null ? F<CafeSeatedReaderIK>(session, "clearReader") : null;
            var lights = session != null ? F<Light[]>(session, "dimLights") : null;
            float t0 = Time.time;
            void Log(string s)
            {
                string l = $"{Time.time - t0:0.0}s {s} | beat={d.CurrentBeat} relógio={(clock != null ? $"{clock.Hour}h{clock.Minute:00}" : "-")} mira={(pi.Current != null ? pi.Current.InteractionPrompt : "-")} diálogo={(DialogueSystem.Instance != null && DialogueSystem.Instance.IsShowing)}";
                log.AppendLine(l); Debug.Log("[CafeStudy] " + l);
            }
            if (session == null) { Log("SEM studySession no Act1Director"); rec.FinishEarly(); yield break; }

            // já sentada à mesa, como quem espera a amiga
            ThoughtSystem.Instance?.Interrupt();
            d.AdvanceToBeat(Act1Beat.MarinaArrives);
            yield return null;
            if (!chair.IsSeated) chair.Interact(pi);
            yield return new WaitUntil(() => chair.IsSeated || Time.time - t0 > 6f);
            rec.Begin(170f, 24, true);
            t0 = Time.time;
            Log($"gravando | sentada {chair.IsSeated} | luzes {(lights != null ? string.Join(", ", System.Array.ConvertAll(lights, l => $"{l.name} {l.intensity:0.00}")) : "-")}");

            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.Conversation || Time.time - t0 > 40f);
            Log("a Marina sentou: cumprimento");
            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.Study || Time.time - t0 > 70f);
            Log("beat Study");
            yield return new WaitUntil(() => (pickup != null && pickup.CanInteract && pi.Current == (IInteractable)pickup) || Time.time - t0 > 80f);
            Log($"mirando as anotações (pode pegar {pickup != null && pickup.CanInteract})");
            yield return new WaitForSeconds(1.4f);
            Keys(Key.F); yield return null; yield return null; Keys();
            float tv = Time.realtimeSinceStartup;
            while (!ItemShowcase.IsShowing && Time.realtimeSinceStartup - tv < 3f) yield return null;
            if (!ItemShowcase.IsShowing && pickup != null && pickup.CanInteract) { Log("F não pegou pela mira: Interact direto"); pickup.Interact(pi); }
            while (!ItemShowcase.IsShowing && Time.realtimeSinceStartup - tv < 5f) yield return null;
            Log($"vitrine {(ItemShowcase.IsShowing ? "aberta" : "NÃO abriu")} | item {TheDelivery.Items.JourneyItems.StateOf("notes_cafe")}");
            while (ItemShowcase.IsShowing && Time.realtimeSinceStartup - tv < 14f) yield return null;
            Log("vitrine fechou: leitura");
            yield return new WaitUntil(() => (reader != null && reader.Ready) || Time.time - t0 > 100f);
            Log($"corpo da Clear pronto | Marina escrevendo {(writing != null ? writing.Weight : 0):0.00}");
            // o estudo longo: falas, as pausas da Marina, as folhas, o corte da câmera
            {
                bool wasBusy = false, wasTalk = false; int page = 0;
                var sheets = F<Transform[]>(session, "flipSheets");
                var eye = pc.CameraHolder.GetComponentInChildren<Camera>();
                Log($"leitura: plano de corte da câmera {(eye != null ? eye.nearClipPlane : -1f):0.###}");
                while (!session.Done && Time.time - t0 < 190f)
                {
                    bool busy = writing != null && writing.Busy, talk = DialogueSystem.Instance != null && DialogueSystem.Instance.IsShowing;
                    if (busy != wasBusy) Log(busy ? "Marina: pausa (gole/espreguiçar) começou" : "Marina: voltou a escrever");
                    if (talk != wasTalk) Log(talk ? $"fala: {DialogueSystem.Instance.CurrentSpeaker}" : "fala terminou");
                    int flipped = 0; if (sheets != null) foreach (var s in sheets) if (s != null && Quaternion.Angle(s.localRotation, Quaternion.identity) > 90f) flipped++;
                    if (flipped != page) Log($"folha virada ({flipped}/{(sheets != null ? sheets.Length : 0)})");
                    wasBusy = busy; wasTalk = talk; page = flipped;
                    yield return null;
                }
                Log($"fim da leitura: plano de corte {(eye != null ? eye.nearClipPlane : -1f):0.###}");
            }
            Log($"meia hora passou | item {TheDelivery.Items.JourneyItems.StateOf("notes_cafe")} | luzes {(lights != null ? string.Join(", ", System.Array.ConvertAll(lights, l => $"{l.name} {l.intensity:0.00}")) : "-")}");
            yield return new WaitUntil(() => DialogueSystem.Instance != null && DialogueSystem.Instance.IsShowing || Time.time - t0 > 200f);
            Log("o resto da conversa");
            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.MarinaLeaves || Time.time - t0 > 240f);
            Log("a Marina levanta");
            yield return new WaitForSeconds(2.5f);
            Log("FIM");
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "study.txt"), log.ToString());
            rec.FinishEarly();
        }
    }
}
