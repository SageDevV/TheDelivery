using System.Collections;
using System.Reflection;
using TheDelivery.Core;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"marinacall" (2026-11-30): Ato 1 — acorda, levanta, o objetivo de ligar para a Marina, mira o celular na
    /// mesa e aperta F ("Ligar para a Marina"), a chamada (chamando → atende → conversa → desliga → bolso), o próximo
    /// objetivo, e a Marina chegando pela porta.</summary>
    [InitializeOnLoad]
    public static class MarinaCallDemo
    {
        static MarinaCallDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "marinacall") return;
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
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act1, GameScene.Cafeteria);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Cafeteria" && Object.FindAnyObjectByType<Act1Director>() != null);
            var d = Object.FindAnyObjectByType<Act1Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var pi = pc.GetComponentInChildren<PlayerInteraction>();
            T F<T>(string n) => (T)typeof(Act1Director).GetField(n, I).GetValue(d);
            var phone = F<DeadPhone>("marinaCallPhone");
            var prompt = F<GameObject>("standUpPrompt");
            rec.Begin(110f, 24, true);
            float t0 = Time.time;
            void Log(string s) => Debug.Log($"[MarinaCall] {Time.time - t0:0.0}s {s} | beat={d.CurrentBeat} mira={(pi.Current != null ? pi.Current.InteractionPrompt : "-")} pensando={(ThoughtSystem.Instance != null && ThoughtSystem.Instance.IsShowing)} dialogo={(DialogueSystem.Instance != null && DialogueSystem.Instance.IsShowing)}");

            yield return new WaitUntil(() => (prompt != null && prompt.activeInHierarchy) || Time.time - t0 > 40f);
            yield return new WaitForSeconds(0.8f);
            Keys(Key.Space); yield return new WaitForSeconds(0.2f); Keys();
            Log("Espaço: levanta");
            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.FreeRoam && pc.CanMove || Time.time - t0 > 50f);
            yield return new WaitForSeconds(0.5f);
            Log("FreeRoam");
            // olha para o celular na mesa (a mira pega "Ligar para a Marina")
            Transform cam = pc.CameraHolder;
            Vector3 ph = phone.transform.position;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                Vector3 flat = Vector3.ProjectOnPlane(ph - pc.transform.position, Vector3.up);
                pc.transform.rotation = Quaternion.Slerp(pc.transform.rotation, Quaternion.LookRotation(flat), t / 1.2f);
                float pitch = Mathf.Atan2(cam.position.y - ph.y, flat.magnitude) * Mathf.Rad2Deg;
                pc.SyncCameraState(Mathf.Lerp(0f, pitch, t / 1.2f), pc.EyeHeight);
                yield return null;
            }
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing || Time.time - t0 > 70f);
            yield return new WaitForSeconds(1f);
            Log("mirando o celular");
            Keys(Key.F); yield return null; yield return null; Keys();
            yield return new WaitForSeconds(0.5f);
            Log("F: ligar");
            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.WaitForMarina || Time.time - t0 > 95f);
            Log("desligou: esperar a Marina");
            yield return new WaitUntil(() => d.CurrentBeat == Act1Beat.MarinaArrives || Time.time - t0 > 100f);
            Log("a Marina chega");
            pc.SyncCameraState(5f, pc.EyeHeight);
            var marinaSpawn = F<Transform>("marinaSpawnPoint");
            if (marinaSpawn != null) pc.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(marinaSpawn.position - pc.transform.position, Vector3.up));
            yield return new WaitForSeconds(6f);
            Log("fim");
            rec.FinishEarly();
        }
    }
}
