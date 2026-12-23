using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using TheDelivery.Core;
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
    /// "marinawait" (2026-12-22): a espera LIVRE pela Marina no Ato 1. O caso que prendia a Clear: ela pega o celular,
    /// SENTA à mesa e liga sentada. Depois de desligar: o aviso "Aperte espaço para levantar", Espaço, ela anda pela
    /// cafeteria (gamepad virtual), a Marina entra com o pensamento chamando de volta, a Clear volta, senta (F) e o
    /// cumprimento começa. A espera da Marina é encurtada para <see cref="TestDelay"/> s SÓ no teste (no jogo é a do
    /// Inspector). Marcador "200 Assets/Scenes/Boot.unity marinawait"; log em Temp/DemoFrames/log.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class MarinaWaitDemo
    {
        private const float TestDelay = 20f;

        static MarinaWaitDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "marinawait") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static Keyboard kb;
        private static Gamepad pad;

        private static IEnumerator Tap(Key k)
        {
            // o jogo lê Keyboard.current, que pode alternar entre o teclado real e o virtual: aperta em todos
            foreach (var dev in InputSystem.devices) if (dev is Keyboard k1) InputSystem.QueueStateEvent(k1, new KeyboardState(k));
            yield return null; yield return null;
            foreach (var dev in InputSystem.devices) if (dev is Keyboard k1) InputSystem.QueueStateEvent(k1, new KeyboardState());
            yield return null;
        }

        private static void Stick(Vector2 v) { if (pad != null && pad.added) InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = v }); }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            var log = new StringBuilder();
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act1, GameScene.Cafeteria);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Cafeteria" && Object.FindAnyObjectByType<Act1Director>() != null);
            yield return new WaitForSeconds(1f);
            var d = Object.FindAnyObjectByType<Act1Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var pi = pc.GetComponentInChildren<PlayerInteraction>();
            T F<T>(string n) => (T)typeof(Act1Director).GetField(n, I).GetValue(d);
            var chair = F<SittableChair>("clearChair");
            var phone = F<DeadPhone>("marinaCallPhone");
            var prompt = F<GameObject>("standUpPrompt");
            var door = F<Transform>("marinaSpawnPoint");
            var marina = F<Component>("marina");
            float t0 = Time.time;
            void Log(string s)
            {
                string l = $"{Time.time - t0,5:0.0}s {s} | beat={d.CurrentBeat} sentada={chair.IsSeated} CanMove={pc.CanMove} aviso-levantar={(prompt != null && prompt.activeInHierarchy)} pensando={(ThoughtSystem.Instance != null && ThoughtSystem.Instance.IsShowing)} diálogo={(DialogueSystem.Instance != null && DialogueSystem.Instance.IsShowing)}";
                log.AppendLine(l); Debug.Log("[MarinaWait] " + l);
            }
            void Save() { Directory.CreateDirectory(DemoFrameRecorder.OutputDir); File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString()); }

            kb = InputSystem.AddDevice<Keyboard>("MarinaWaitKeyboard");
            pad = InputSystem.AddDevice<Gamepad>("MarinaWaitGamepad");
            typeof(Act1Director).GetField("marinaArrivalDelay", I).SetValue(d, TestDelay);

            // acorda e levanta (Espaço)
            yield return new WaitUntil(() => (prompt != null && prompt.activeInHierarchy) || Time.time - t0 > 40f);
            yield return new WaitForSeconds(0.5f);
            // o Espaço virtual às vezes não pega: insiste até o beat mudar
            for (int k = 0; k < 8 && d.CurrentBeat == Act1Beat.Awakening; k++)
            {
                yield return Tap(Key.Space);
                float w = Time.time;
                while (d.CurrentBeat == Act1Beat.Awakening && Time.time - w < 1.5f) yield return null;
            }
            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.FreeRoam && pc.CanMove || Time.time - t0 > 60f);
            Log("levantou (Espaço)");
            if (d.CurrentBeat != Act1Beat.FreeRoam)
            {
                Log("NÃO levantou no despertar: fim");
                Save(); File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "done.txt"), "falhou no despertar");
                EditorApplication.ExitPlaymode();
                yield break;
            }
            ThoughtSystem.Instance?.Interrupt();
            yield return new WaitForSeconds(0.6f);

            // pega o celular da mesa (F nele) e SENTA à mesa
            if (phone != null && phone.CanInteract) phone.Interact(pi);
            float tv = Time.realtimeSinceStartup;
            while (!ItemShowcase.IsShowing && Time.realtimeSinceStartup - tv < 4f) yield return null;
            while (ItemShowcase.IsShowing && Time.realtimeSinceStartup - tv < 14f) yield return null;
            yield return new WaitForSecondsRealtime(0.8f);
            Log($"pegou o celular: {TheDelivery.Items.JourneyItems.StateOf(Act1Director.PhoneItemId)}");
            ThoughtSystem.Instance?.Interrupt();
            chair.Interact(pi);
            yield return new WaitUntil(() => chair.IsSeated || Time.time - t0 > 70f);
            yield return new WaitForSeconds(0.4f);

            rec.Begin(110f, 24, true);
            t0 = Time.time;
            Log("GRAVANDO: sentada à mesa, vai ligar daqui");
            yield return new WaitForSeconds(1.5f);
            bool used = TheDelivery.Items.JourneyItems.Use(Act1Director.PhoneItemId);   // o que o Usar do inventário faz
            Log($"usou o celular (inventário → Usar): {used}");
            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.WaitForMarina || Time.time - t0 > 60f);
            Log("desligou: espera pela Marina começou");
            yield return new WaitForSeconds(0.5f);
            Log("depois de desligar");
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing || Time.time - t0 > 70f);
            yield return new WaitForSeconds(0.8f);
            Log("o pensamento acabou: ainda sentada, com o aviso");
            string how = "Espaço";
            for (int k = 0; k < 4 && chair.IsSeated; k++)
            {
                yield return Tap(Key.Space);
                float w = Time.time;
                while (chair.IsSeated && Time.time - w < 1.2f) yield return null;
            }
            if (chair.IsSeated) { how = "StandUp direto: o Espaço virtual não pegou"; chair.StandUp(); }
            yield return new WaitUntil(() => !chair.IsSeated && pc.CanMove || Time.time - t0 > 85f);
            yield return new WaitForSeconds(0.4f);
            Log($"levantou da mesa ({how})");

            // anda pela cafeteria: pelo caminho da NavMesh (o mesmo da Marina) até perto da porta
            Vector3 seat = chair.transform.position, start = pc.transform.position;
            Vector3 doorGoal = door != null ? door.position : pc.transform.position + pc.transform.forward * 5f;
            yield return FollowPath(pc, doorGoal, 2.2f, 12f, () => d.CurrentBeat == Act1Beat.WaitForMarina);
            // ...depois até a frente do balcão e para o lado dos sofás (a cafeteria é pequena: a porta fica ao lado da mesa)
            var counter = GameObject.Find("Counter");
            Transform sofa = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.IndexOf("Sofa", System.StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("Couch", System.StringComparison.OrdinalIgnoreCase) >= 0) { sofa = t; break; }
            Debug.Log($"[MarinaWait] balcão {(counter != null ? counter.transform.position.ToString() : "-")} sofá {(sofa != null ? sofa.name + " " + sofa.position : "-")}");
            if (counter != null && d.CurrentBeat == Act1Beat.WaitForMarina)
            {
                Vector3 c = counter.transform.position;
                var r = counter.GetComponentInChildren<Renderer>();
                if (r != null) c = r.bounds.center;
                yield return FollowPath(pc, c, 1.6f, 8f, () => d.CurrentBeat == Act1Beat.WaitForMarina);
                Log($"no balcão: {Vector3.Distance(start, pc.transform.position):0.0} m do ponto onde levantou");
            }
            if (sofa != null && d.CurrentBeat == Act1Beat.WaitForMarina)
            {
                yield return FollowPath(pc, sofa.position, 1.4f, 8f, () => d.CurrentBeat == Act1Beat.WaitForMarina);
                Log($"perto dos sofás: a {Vector3.Distance(seat, pc.transform.position):0.0} m da cadeira");
            }
            Log($"andou pela cafeteria: {Vector3.Distance(start, pc.transform.position):0.0} m, a {Vector3.Distance(seat, pc.transform.position):0.0} m da cadeira");
            // olha o salão enquanto espera
            for (float t = 0f; t < 3f && d.CurrentBeat == Act1Beat.WaitForMarina; t += Time.deltaTime)
            {
                pc.transform.Rotate(0f, 40f * Time.deltaTime, 0f);
                yield return null;
            }
            yield return new WaitUntil(() => d.CurrentBeat != Act1Beat.WaitForMarina || Time.time - t0 > 90f);
            Log($"a Marina entrou | Clear a {Vector3.Distance(seat, pc.transform.position):0.0} m da cadeira");
            // vira para a porta (ela entrando)
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                if (marina != null) { Vector3 to = marina.transform.position - pc.transform.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.LookRotation(to), 150f * Time.deltaTime); }
                yield return null;
            }
            Log("vendo a Marina");
            yield return new WaitForSeconds(1.5f);

            // volta para a mesa (o ponto ao lado da cadeira) e senta
            var exitPt = F<Transform>("standExitPoint");
            yield return FollowPath(pc, exitPt != null ? exitPt.position : seat, 0.35f, 18f, () => true);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                Vector3 to = seat - pc.transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.LookRotation(to.normalized), 200f * Time.deltaTime);
                yield return null;
            }
            Log($"de volta à mesa (a {Vector3.Distance(Flat(pc.transform.position), Flat(seat)):0.0} m da cadeira)");
            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.Conversation || Time.time - t0 > 100f);
            yield return new WaitForSeconds(0.5f);
            chair.Interact(pi);   // F na cadeira
            yield return new WaitUntil(() => chair.IsSeated || Time.time - t0 > 104f);
            Log("sentou com a Marina");
            yield return new WaitUntil(() => (DialogueSystem.Instance != null && DialogueSystem.Instance.IsShowing) || Time.time - t0 > 106f);
            Log("o cumprimento começou");
            yield return new WaitForSeconds(4f);
            Log("fim");
            InputSystem.RemoveDevice(pad); InputSystem.RemoveDevice(kb);
            Save();
            rec.FinishEarly();
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Anda (stick para a frente, virando o corpo) pelos cantos do caminho da NavMesh até <paramref name="goal"/>.</summary>
        private static IEnumerator FollowPath(PlayerController pc, Vector3 goal, float stopAt, float maxSeconds, System.Func<bool> keepGoing)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            Vector3[] corners = { goal };
            if (UnityEngine.AI.NavMesh.SamplePosition(pc.transform.position, out var a, 2f, UnityEngine.AI.NavMesh.AllAreas) &&
                UnityEngine.AI.NavMesh.SamplePosition(goal, out var b, 2f, UnityEngine.AI.NavMesh.AllAreas) &&
                UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, UnityEngine.AI.NavMesh.AllAreas, path) && path.corners.Length > 1)
                corners = path.corners;
            Debug.Log($"[MarinaWait] caminho com {corners.Length} pontos até {goal}");
            int i = corners.Length > 1 ? 1 : 0;
            float until = Time.time + maxSeconds;
            while (Time.time < until && keepGoing())
            {
                Vector3 to = corners[i] - pc.transform.position; to.y = 0f;
                bool last = i == corners.Length - 1;
                if (to.magnitude < (last ? stopAt : 0.4f)) { if (last) break; i++; continue; }
                pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.LookRotation(to.normalized), 180f * Time.deltaTime);
                float facing = Vector3.Dot(pc.transform.forward, to.normalized);
                Stick(new Vector2(0f, facing > 0.6f ? 1f : 0.25f));
                yield return null;
            }
            Stick(Vector2.zero);
        }
    }
}
