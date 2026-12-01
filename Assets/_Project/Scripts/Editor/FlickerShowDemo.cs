using System.Collections;
using TheDelivery.Act5;
using TheDelivery.Core;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"flickershow" (2026-11-30): lanterna com bateria fraca no Ato 5 — a Clear no corredor com a lanterna acesa;
    /// a primeira falha vem sozinha (4–9 s depois de acender) e outras são forçadas para caberem no vídeo.</summary>
    [InitializeOnLoad]
    public static class FlickerShowDemo
    {
        static FlickerShowDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "flickershow") return;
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

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActEscape, GameScene.Escape);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Escape" && Object.FindAnyObjectByType<Act5Director>() != null);
            var d = Object.FindAnyObjectByType<Act5Director>();
            while (d.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var cc = pc.GetComponent<CharacterController>();
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>();
            cc.enabled = false; pc.transform.SetPositionAndRotation(new Vector3(-15.8f, 0f, -14.1f), Quaternion.Euler(0f, 90f, 0f)); cc.enabled = true;
            pc.SyncCameraState(4f, pc.EyeHeight);
            if (fl.On) yield return PressF();
            yield return new WaitForSeconds(0.5f);
            rec.Begin(26f, 24, true);
            float t0 = Time.time;
            yield return new WaitForSeconds(1f);
            yield return PressF();                                   // acende
            Debug.Log($"[FlickerShow] {Time.time - t0:0.0}s acesa={fl.On}");
            float[] force = { 12f, 18f };
            int fi = 0, last = 0; float minLevel = 1f;
            while (Time.time - t0 < 24f)
            {
                if (fi < force.Length && Time.time - t0 >= force[fi]) { fl.FlickerNow(); fi++; }
                minLevel = Mathf.Min(minLevel, fl.FlickerLevel);
                if (fl.FlickerEpisodes != last)
                {
                    last = fl.FlickerEpisodes;
                    Debug.Log($"[FlickerShow] {Time.time - t0:0.0}s FALHA #{last} (lanterna para o jogo: acesa={fl.On}, PlayerLight={TheDelivery.AI.PlayerLight.On})");
                }
                yield return null;
            }
            Debug.Log($"[FlickerShow] fim: falhas={fl.FlickerEpisodes} brilho_minimo={minLevel:0.00} acesa={fl.On}");
            rec.FinishEarly();
        }
    }
}
