using System.Collections;
using System.Linq;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"hideaudio" (2026-11-30): esconderijo no navio — respiração, microfone escutando com o Lenin caçando,
    /// barulho simulado no microfone → ele ouve, vai ao armário, abre e puxa (som da porta, agarrão, grito).</summary>
    [InitializeOnLoad]
    public static class HideAudioDemo
    {
        static HideAudioDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "hideaudio") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActEscape, GameScene.Escape);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Escape" && Object.FindAnyObjectByType<Act5Director>() != null);
            var d = Object.FindAnyObjectByType<Act5Director>();
            while (d.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var cc = pc.GetComponent<CharacterController>();
            var spot = Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).First(h => h.transform.parent != null && h.transform.parent.name == "Locker_Hide_A");
            Vector3 front = spot.transform.position + spot.transform.forward * 0.9f; front.y = 0f;
            Vector3 look = spot.transform.position - front; look.y = 0f;
            cc.enabled = false; pc.transform.SetPositionAndRotation(front, Quaternion.LookRotation(look)); cc.enabled = true;
            pc.SyncCameraState(5f, pc.EyeHeight);
            // o Lenin acordado, patrulhando a uns 8 m
            var ai = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).First();
            ai.gameObject.SetActive(true);
            ai.transform.SetPositionAndRotation(new Vector3(22f, 0f, -14f), Quaternion.Euler(0f, 180f, 0f));
            var agent = ai.GetComponent<UnityEngine.AI.NavMeshAgent>(); agent.enabled = true; agent.Warp(ai.transform.position);
            ai.ResumeFromDirector();
            rec.Begin(40f, 24, true);
            float t0 = Time.time;
            var mic = MicrophoneNoiseSensor.Instance;
            void Log(string tag)
            {
                var hb = HidingBreath.Active; var src = hb != null ? hb.GetComponent<AudioSource>() : null;
                Debug.Log($"[HideAudio] {Time.time - t0:0.0}s {tag} escondida={PlayerHiding.Instance?.IsHidden} respiracao={(src != null ? src.volume : -1f):0.00} microfone_escutando={mic?.IsListening} armado_diretor={mic?.Armed} lenin={ai.CurrentState} dist={Vector3.Distance(ai.transform.position, pc.transform.position):0.0}");
            }
            yield return new WaitForSeconds(1f);
            spot.Interact(pc.GetComponentInChildren<PlayerInteraction>());
            for (int i = 0; i < 10; i++) { yield return new WaitForSeconds(0.5f); Log("escondida"); }
            mic?.DebugSimulateNoise(1.4f);                     // um grito no microfone
            yield return new WaitForSeconds(1.2f);
            mic?.DebugSimulateNoise(-1f);
            Log("depois do grito");
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForSeconds(0.5f);
                Log("caça");
                if (PlayerHiding.Instance != null && PlayerHiding.Instance.IsCaptured) { Log("CAPTURADA"); break; }
            }
            yield return new WaitForSeconds(6f);
            rec.FinishEarly();
        }
    }
}
