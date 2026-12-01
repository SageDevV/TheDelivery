using System.Collections;
using System.Linq;
using System.Reflection;
using TheDelivery.Act5;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"feargrain" (2026-11-30): (1) Ato 3 colada no entregador e (2) Interlúdio colada no estranho do beco —
    /// sem batimento (só log); (3) Ato 5 gravado: lanterna acesa, o Lenin vem de ~15 m e o granulado cresce com o coração.</summary>
    [InitializeOnLoad]
    public static class FearGrainDemo
    {
        static FearGrainDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "feargrain") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static IEnumerator PressF()
        {
            var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.F));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
        }

        private static int beats;

        private static IEnumerator CheckNear(string label, GameObject actor)
        {
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (actor == null || pc == null) { Debug.Log($"[FearGrain] {label}: ator NÃO encontrado"); yield break; }
            actor.SetActive(true);
            var cc = pc.GetComponent<CharacterController>();
            Vector3 p = actor.transform.position + actor.transform.forward * 1.8f; p.y = pc.transform.position.y;
            cc.enabled = false; pc.transform.position = p; cc.enabled = true;
            beats = 0;
            yield return new WaitForSeconds(4f);
            var fg = pc.GetComponentInChildren<FearGrain>();
            Debug.Log($"[FearGrain] {label}: ato={GameManager.Instance.CurrentAct} dist={Vector3.Distance(actor.transform.position, pc.transform.position):0.0} medo={ProximityHeartbeat.Fear:0.00} batidas_em_4s={beats} grao={(fg != null ? fg.Strength : -1f):0.00}");
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            ProximityHeartbeat.Beat += _ => beats++;
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            yield return new WaitForSeconds(2f);

            // (1) Ato 3: o entregador
            GameManager.Instance.GoToAct(GameAct.Act3, GameScene.Apartment);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindFirstObjectByType<Act3Director>() != null);
            yield return new WaitForSeconds(2f);
            var a3 = Object.FindFirstObjectByType<Act3Director>();
            a3.StopAllCoroutines();
            yield return CheckNear("Ato 3 (entregador)", (GameObject)typeof(Act3Director).GetField("deliveryman", I).GetValue(a3));

            // (2) Interlúdio: o estranho encostado no beco
            GameManager.Instance.GoToAct(GameAct.ActJourney, GameScene.Road);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Road" && Object.FindFirstObjectByType<JourneyDirector>() != null);
            yield return new WaitForSeconds(3f);
            var jd = Object.FindFirstObjectByType<JourneyDirector>();
            var lean = (Transform)typeof(JourneyDirector).GetField("leaningActor", I).GetValue(jd);
            yield return CheckNear("Interlúdio (estranho do beco)", lean != null ? lean.gameObject : null);

            // (3) Ato 5: o Lenin vem pela lanterna
            GameManager.Instance.GoToAct(GameAct.ActEscape, GameScene.Escape);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Escape" && Object.FindAnyObjectByType<Act5Director>() != null);
            var d = Object.FindAnyObjectByType<Act5Director>();
            while (d.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            var pcx = Object.FindAnyObjectByType<PlayerController>();
            var ccx = pcx.GetComponent<CharacterController>();
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>();
            var grain = pcx.GetComponentInChildren<FearGrain>();
            ccx.enabled = false; pcx.transform.SetPositionAndRotation(new Vector3(-15.8f, 0f, -14.1f), Quaternion.Euler(0f, 90f, 0f)); ccx.enabled = true;
            pcx.SyncCameraState(2f, pcx.EyeHeight);
            if (fl.On) yield return PressF();
            var ai = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).First();
            ai.gameObject.SetActive(true);
            ai.transform.SetPositionAndRotation(new Vector3(-0.8f, 0f, -14.2f), Quaternion.Euler(0f, 0f, 0f));
            var agent = ai.GetComponent<UnityEngine.AI.NavMeshAgent>(); agent.enabled = true; agent.Warp(ai.transform.position);
            ai.ResumeFromDirector();
            yield return null;
            agent.isStopped = true;
            yield return new WaitForSeconds(0.3f);
            rec.Begin(30f, 24, true);
            float t0 = Time.time;
            void Log(string tag) => Debug.Log($"[FearGrain] {Time.time - t0:0.0}s {tag} ato={GameManager.Instance.CurrentAct} lenin={ai.CurrentState} dist={Vector3.Distance(ai.transform.position, pcx.transform.position):0.0} medo={ProximityHeartbeat.Fear:0.00} grao={(grain != null ? grain.Strength : -1f):0.00} batidas={beats}");
            for (int i = 0; i < 6; i++) { Log("longe"); yield return new WaitForSeconds(0.5f); }
            yield return PressF();
            for (int i = 0; i < 40; i++)
            {
                Log("vindo");
                if (Vector3.Distance(ai.transform.position, pcx.transform.position) < 1.8f) { ai.SuspendForDirector(); Log("(demo) parado a 1,8 m"); break; }
                yield return new WaitForSeconds(0.5f);
            }
            for (int i = 0; i < 8; i++) { yield return new WaitForSeconds(0.5f); Log("colado"); }
            rec.FinishEarly();
        }
    }
}
