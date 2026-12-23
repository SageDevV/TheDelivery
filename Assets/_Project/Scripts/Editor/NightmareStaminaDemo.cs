using System.IO;
using System.Text;
using TheDelivery.Core;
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
    /// ROTEIRO DE VÍDEO "nightmarestamina" (2026-12-22): evidência do fôlego maior no pesadelo.
    /// Play pela Boot (marcador <c>Temp/GameScreenshot.pending</c> = "120 Assets/Scenes/Boot.unity
    /// nightmarestamina"): Novo Jogo → Nightmare (o caminho real, para o ajuste por cena valer
    /// como no jogo) → teleporta para o ponto do rosnado → na fuga, CORRE segurando o Shift até
    /// esgotar e mais um pouco (exausta, só anda). Mede o tempo de corrida contínua e grava a
    /// estamina a cada 0,25 s em Temp/DemoFrames/log.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareStaminaDemo
    {
        private const string Prep = "nightmarestamina";
        private const float Duration = 21f; // termina antes de a criatura alcançá-la (o Game Over trava o tempo e o áudio não seria salvo)
        private const float AfterExhaust = 3f;

        static NightmareStaminaDemo() => GameScreenshotTool.PlayReady += OnPlayReady;

        private static void OnPlayReady(string prep)
        {
            if (prep != Prep)
                return;

            double start = EditorApplication.timeSinceStartup;
            double nextTry = 0;
            void WaitMenu()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= WaitMenu; return; }
                if (Object.FindFirstObjectByType<NightmareDirector>() != null)
                {
                    EditorApplication.update -= WaitMenu;
                    WaitDirector();
                    return;
                }
                if (Object.FindFirstObjectByType<MainMenuController>() == null || EditorApplication.timeSinceStartup - start < 3 ||
                    EditorApplication.timeSinceStartup < nextTry)
                    return;
                nextTry = EditorApplication.timeSinceStartup + 2.0;
                GameManager.Instance.StartNewGame();
                Debug.Log("[NightmareStaminaDemo] Novo Jogo -> Nightmare");
            }
            EditorApplication.update += WaitMenu;
        }

        private static void WaitDirector()
        {
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                var director = Object.FindFirstObjectByType<NightmareDirector>();
                var player = Object.FindFirstObjectByType<PlayerController>();
                if (director == null || player == null || director.CurrentBeat == NightmareBeat.None)
                    return;
                EditorApplication.update -= Tick;

                var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
                Object.DontDestroyOnLoad(rec.gameObject);
                rec.RenderActiveCamera = true;
                rec.Begin(Duration, 24, true);
                rec.StartCoroutine(Script(director, player));
            }
            EditorApplication.update += Tick;
        }

        private static System.Collections.IEnumerator Script(NightmareDirector director, PlayerController player)
        {
            var log = new StringBuilder();
            float t0 = Time.time;
            void Ev(string text) { log.AppendLine($"{Time.time - t0,5:0.00}s  {text}"); Debug.Log($"[NightmareStaminaDemo] {text}"); }
            void Save()
            {
                Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
                File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
            }

            var s = StaminaSystem.Instance;
            Ev($"cena {SceneManager.GetActiveScene().name}, beat {director.CurrentBeat}");
            if (s != null)
                Ev($"estamina: dreno base x cena {s.SceneDrainMultiplier:0.00} x diretor {s.DrainMultiplier:0.00} = {s.EffectiveDrainPerSecond:0.0}/s " +
                   $"-> barra cheia dura {s.Max / Mathf.Max(0.001f, s.EffectiveDrainPerSecond):0.0} s (outros atos: {s.Max / Mathf.Max(0.001f, s.EffectiveDrainPerSecond / s.SceneDrainMultiplier):0.0} s)");

            Gamepad pad = InputSystem.AddDevice<Gamepad>("NightmareStaminaGamepad");
            var growl = GetPrivate<Transform>(director, "growlPoint");
            var abyss = GetPrivate<Transform>(director, "abyssPoint");
            var cc = player.GetComponent<CharacterController>();

            yield return new WaitForSeconds(2f);
            if (growl != null)
            {
                cc.enabled = false; player.transform.position = growl.position; player.transform.rotation = Quaternion.Euler(0f, 180f, 0f); cc.enabled = true;
                player.SyncCameraState(2f, player.EyeHeight);
                Ev("no ponto do rosnado");
            }

            float w = Time.time;
            yield return new WaitUntil(() => director.CurrentBeat == NightmareBeat.TheChase || Time.time - w > 25f);
            Ev($"beat {director.CurrentBeat}: a fuga, segura o Shift");
            if (director.CurrentBeat != NightmareBeat.TheChase)
            {
                Ev("a fuga não começou — fim");
                InputSystem.RemoveDevice(pad);
                Save();
                yield break;
            }

            var creature = GetPrivate<GameObject>(director, "creatureObject");
            float runStart = -1f, exhaustAt = -1f, nextSample = 0f, chase0 = Time.time;
            Vector3 runPos = player.transform.position;
            while (director.CurrentBeat == NightmareBeat.TheChase && Time.time - chase0 < 20f)
            {
                Vector3 target = abyss != null ? abyss.position : player.transform.position + player.transform.forward * 10f;
                Steer(pad, player, target, sprint: true);
                yield return null;

                float now = Time.time;
                if (runStart < 0f && player.IsRunning && player.IsMoving) { runStart = now; runPos = player.transform.position; Ev("começou a correr"); }
                if (runStart >= 0f && exhaustAt < 0f && s != null && s.IsExhausted)
                {
                    exhaustAt = now;
                    Ev($"ESGOTOU: {exhaustAt - runStart:0.00} s de corrida contínua, {Vector3.Distance(runPos, player.transform.position):0.0} m percorridos");
                }
                if (now - chase0 >= nextSample)
                {
                    nextSample += 0.25f;
                    float dist = creature != null ? Vector3.Distance(creature.transform.position, player.transform.position) : -1f;
                    Ev($"estamina {(s != null ? s.Normalized * 100f : -1f),3:0}%  correndo={player.IsRunning}  exausta={s?.IsExhausted}  criatura a {dist:0.0} m");
                }
                if (exhaustAt >= 0f && now - exhaustAt > AfterExhaust)
                    break;
            }
            Queue(pad, Vector2.zero, false);
            InputSystem.RemoveDevice(pad);
            Ev($"fim da medição (beat {director.CurrentBeat})");
            Save();
        }

        private static void Steer(Gamepad pad, PlayerController player, Vector3 target, bool sprint)
        {
            Vector3 to = target - player.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
                player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, want, 180f * Time.deltaTime);
            }
            Queue(pad, new Vector2(0f, 1f), sprint);
        }

        private static void Queue(Gamepad pad, Vector2 move, bool sprint)
        {
            if (pad == null || !pad.added)
                return;
            var state = new GamepadState { leftStick = move };
            if (sprint)
                state = state.WithButton(GamepadButton.LeftStick);
            InputSystem.QueueStateEvent(pad, state);
        }

        private static T GetPrivate<T>(object owner, string field) where T : class
        {
            var f = owner.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return f?.GetValue(owner) as T;
        }
    }
}
