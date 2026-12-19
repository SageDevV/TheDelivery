using System.IO;
using System.Text;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "killerred" (2026-12-18, branch neblina-volumetrica): vídeo do VERMELHO DO KILLER (<see cref="NightmareKillerRed"/>).
    /// O pesadelo roda de verdade (diretor ligado, gamepad virtual, como o "nightmarevideo"): a Clear começa alguns metros
    /// antes do ponto do rosnado, anda até ele, o killer aparece (a virada para olhá-lo é do diretor) e ela foge correndo
    /// enquanto névoa e luzes vão ao vermelho. O log guarda o beat e o quanto de vermelho a cada segundo.
    /// Marcador: "120 Assets/Scenes/Nightmare.unity killerred". "killerspawn": a mesma coisa desde o INÍCIO da caminhada
    /// (sem teletransporte), para ver onde e quando o killer aparece; foge 12 s.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareKillerRedShow
    {
        private const float StartBehindGrowl = 7f, ChaseSeconds = 21f;

        static NightmareKillerRedShow() => GameScreenshotTool.PlayReady += OnPlayReady;

        private static void OnPlayReady(string prep)
        {
            if (prep != "killerred" && prep != "killerspawn") return;
            bool fromStart = prep == "killerspawn";   // a caminhada inteira desde o início (para ver ONDE o killer aparece)
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                var director = Object.FindAnyObjectByType<NightmareDirector>();
                var player = Object.FindAnyObjectByType<PlayerController>();
                if (director == null || player == null || director.CurrentBeat != NightmareBeat.Corridor) return;
                EditorApplication.update -= Tick;
                var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
                Object.DontDestroyOnLoad(rec.gameObject);
                rec.RenderActiveCamera = true;
                rec.RenderSize = new Vector2Int(1600, 900);
                rec.StartCoroutine(Script(rec, director, player, fromStart));
            }
            EditorApplication.update += Tick;
        }

        private static System.Collections.IEnumerator Script(DemoFrameRecorder rec, NightmareDirector director, PlayerController player, bool fromStart)
        {
            var log = new StringBuilder();
            var red = Object.FindAnyObjectByType<NightmareKillerRed>();
            var growl = GetPrivate<Transform>(director, "growlPoint");
            var abyss = GetPrivate<Transform>(director, "abyssPoint");
            if (red == null) Debug.LogWarning("[NightmareKillerRedShow] sem NightmareKillerRed na cena (rode o setup da neblina)");

            // começa alguns metros antes do rosnado, olhando corredor abaixo
            if (!fromStart && growl != null && abyss != null)
            {
                Vector3 dir = abyss.position - growl.position; dir.y = 0f; dir.Normalize();
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                Vector3 p = growl.position - dir * StartBehindGrowl; p.y = player.transform.position.y;
                player.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
                if (cc != null) cc.enabled = true;
                player.SyncCameraState(0f, player.EyeHeight);
            }
            yield return new WaitForSeconds(0.8f);

            Gamepad pad = InputSystem.AddDevice<Gamepad>("KillerRedGamepad");
            rec.Begin(fromStart ? 100f : 60f, 24, true);
            float t0 = Time.time, nextLog = 0f;
            void Ev(string text) { log.AppendLine($"{Time.time - t0:0.00} {text}"); Debug.Log($"[NightmareKillerRedShow] {text}"); }
            void Sample()
            {
                if (Time.time - t0 < nextLog) return;
                nextLog += 1f;
                Ev($"beat {director.CurrentBeat}, vermelho {(red != null ? red.Redness : -1f):0.00}");
            }

            Ev("ANDA ate o rosnado");
            Vector3 start = player.transform.position;
            while (director.CurrentBeat == NightmareBeat.Corridor && Time.time - t0 < 90f && growl != null)
            {
                Steer(pad, player, growl.position, false);
                Sample();
                yield return null;
            }
            Queue(pad, Vector2.zero, false);
            Ev($"KILLER aparece (rosnado) — andou {Vector3.Distance(new Vector3(start.x, 0, start.z), new Vector3(player.transform.position.x, 0, player.transform.position.z)):0.0} m desde o início do take");
            float gs = Time.time;
            while (director.CurrentBeat == NightmareBeat.TheGrowl && Time.time - gs < 15f) { Sample(); yield return null; }

            Ev("FOGE");
            float cs = Time.time;
            while (director.CurrentBeat == NightmareBeat.TheChase && Time.time - cs < (fromStart ? 12f : ChaseSeconds))
            {
                Vector3 target = abyss != null ? abyss.position : player.transform.position + player.transform.forward * 10f;
                Steer(pad, player, target, true);
                Sample();
                yield return null;
            }
            Queue(pad, Vector2.zero, false);
            InputSystem.RemoveDevice(pad);
            Ev($"FIM (beat {director.CurrentBeat}, vermelho {(red != null ? red.Redness : -1f):0.00})");
            rec.FinishEarly();
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
        }

        private static void Steer(Gamepad pad, PlayerController player, Vector3 target, bool sprint)
        {
            Vector3 to = target - player.transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, Quaternion.LookRotation(to.normalized, Vector3.up), 180f * Time.deltaTime);
            Queue(pad, new Vector2(0f, 1f), sprint);
        }

        private static void Queue(Gamepad pad, Vector2 move, bool sprint)
        {
            if (pad == null || !pad.added) return;
            var state = new GamepadState { leftStick = move };
            if (sprint) state = state.WithButton(GamepadButton.LeftStick);
            InputSystem.QueueStateEvent(pad, state);
        }

        private static T GetPrivate<T>(object owner, string field) where T : class
        {
            var f = owner.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return f?.GetValue(owner) as T;
        }
    }
}
