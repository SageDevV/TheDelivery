using System.Collections;
using System.Reflection;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace TheDelivery.EditorTools
{
    /// <summary>"tvtest" (2026-11-30): diagnóstico da TV do Ato 3 — a Clear no sofá olhando a TV, liga como o diretor
    /// liga e registra a cada 0,5 s o estado do VideoPlayer (preparado, tocando, tempo, quadro, áudio).</summary>
    [InitializeOnLoad]
    public static class TVTestDemo
    {
        static TVTestDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "tvtest") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act3, GameScene.Apartment);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindFirstObjectByType<Act3Director>() != null);
            yield return new WaitForSeconds(2f);
            var director = Object.FindFirstObjectByType<Act3Director>();
            director.StopAllCoroutines();
            var tv = (TVScreen)typeof(Act3Director).GetField("livingRoomTV", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(director);
            var vp = (VideoPlayer)typeof(TVScreen).GetField("videoPlayer", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(tv);
            var aud = vp.GetTargetAudioSource(0);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            var cc = pc.GetComponent<CharacterController>();
            Vector3 tvPos = tv.transform.position;
            Vector3 at = tvPos - tv.transform.forward * -2.2f; // na frente da tela (testa os dois lados abaixo)
            Vector3 eye = at; eye.y = pc.transform.position.y;
            if (UnityEngine.AI.NavMesh.SamplePosition(eye, out var h, 2f, UnityEngine.AI.NavMesh.AllAreas)) eye = h.position;
            cc.enabled = false; pc.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(Vector3.ProjectOnPlane(tvPos - eye, Vector3.up))); cc.enabled = true;
            pc.SyncCameraState(6f, pc.EyeHeight);
            Debug.Log($"[TVTest] clip={vp.clip?.name} len={vp.clip?.length:0.0}s frames={vp.clip?.frameCount} fps={vp.clip?.frameRate:0.##} {vp.clip?.width}x{vp.clip?.height} audioTracks={vp.clip?.audioTrackCount} mode={vp.audioOutputMode} src={(aud != null ? aud.name : "null")} srcVol={(aud != null ? aud.volume : -1):0.00} rt={vp.targetTexture?.name} loop={vp.isLooping} timeMode={vp.timeUpdateMode} skip={vp.skipOnDrop}");
            vp.errorReceived += (v, m) => Debug.Log("[TVTest] ERRO " + m);
            vp.loopPointReached += v => Debug.Log($"[TVTest] FIM do vídeo em {Time.time:0.0}");
            float len = vp.clip != null ? (float)vp.clip.length : 30f;
            rec.Begin(len + 12f, 24, true);
            float t0 = Time.time;
            yield return new WaitForSeconds(1f);
            tv.TurnOn();
            long lastFrame = -1; float stuck = 0f;
            yield return new WaitForSeconds(5f);
            // PAUSA como o PauseMenu faz (timeScale 0 + AudioListener.pause) por 6 s reais
            Debug.Log($"[TVTest] PAUSA: video t={vp.time:0.0}");
            Time.timeScale = 0f; AudioListener.pause = true;
            for (int i = 0; i < 6; i++) { yield return new WaitForSecondsRealtime(1f); Debug.Log($"[TVTest] (pausado) playing={vp.isPlaying} t={vp.time:0.0} frame={vp.frame} acabou={tv.VideoFinished} audio={(aud != null && aud.isPlaying)}"); }
            Time.timeScale = 1f; AudioListener.pause = false;
            Debug.Log($"[TVTest] RETOMA: video t={vp.time:0.0}");
            while (Time.time - t0 < len + 10f)
            {
                yield return new WaitForSeconds(0.5f);
                if (vp.frame == lastFrame && vp.isPlaying) stuck += 0.5f; else stuck = 0f;
                lastFrame = vp.frame;
                Debug.Log($"[TVTest] {Time.time - t0:0.0}s on={tv.IsOn} prepared={vp.isPrepared} playing={vp.isPlaying} paused={vp.isPaused} t={vp.time:0.0} frame={vp.frame} acabou={tv.VideoFinished} audio={(aud != null && aud.isPlaying)}");
            }
            Debug.Log($"[TVTest] sinal de fim (VideoFinished)={tv.VideoFinished}"); tv.TurnOff();
            yield return new WaitForSeconds(2f);
            rec.FinishEarly();
        }
    }
}
