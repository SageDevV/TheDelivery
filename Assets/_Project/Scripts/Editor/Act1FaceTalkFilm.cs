using System.IO;
using System.Reflection;
using System.Text;
using TheDelivery.Characters;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "act1facetalk" (2026-12-12): valida o diálogo PRESENCIAL na cafeteria — pensamento antes
    /// (tem que sair SEM clique), Clear senta, Marina já sentada, conversa em close no rosto da
    /// Marina com texto digitado + clique por letra, e a volta da câmera ao fim.
    /// Temp/GameScreenshot.pending: "500 Assets/Scenes/Cafeteria.unity act1facetalk".
    /// </summary>
    [InitializeOnLoad]
    public static class Act1FaceTalkFilm
    {
        static Act1FaceTalkFilm() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "act1facetalk") return;
            var director = Object.FindFirstObjectByType<Act1Director>();
            if (director == null) { Debug.LogError("[Act1FaceTalkFilm] sem Act1Director"); return; }
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.Begin(58f, 24, recordAudio: true);
            rec.StartCoroutine(Script(director));
        };

        private static T Get<T>(object o, string f) where T : class =>
            o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o) as T;

        private static System.Collections.IEnumerator Script(Act1Director director)
        {
            var log = new StringBuilder();
            float t0 = Time.time;
            void Ev(string s) { log.AppendLine($"{Time.time - t0:0.00}s {s}"); }

            var player = Object.FindFirstObjectByType<PlayerController>();
            var chair = Get<SittableChair>(director, "clearChair");
            var marina = Get<Marina>(director, "marina");
            var sit = Get<Transform>(director, "marinaSitPoint");
            var interaction = player.GetComponentInChildren<PlayerInteraction>();
            var cam = Camera.main;

            yield return new WaitForSeconds(2.5f);
            // Pula o despertar: Clear de pé ao lado da cadeira, olhar reto.
            director.AdvanceToBeat(Act1Beat.Conversation);
            yield return null;
            ThoughtSystem.Instance?.Interrupt();
            player.CameraHolder.localRotation = Quaternion.identity;
            player.CameraHolder.localPosition = new Vector3(0f, player.StandEyeHeight, 0f);
            player.SyncCameraState(0f, player.StandEyeHeight);
            player.CanLookOverride = false;
            player.CanMove = true;

            // Marina já na mesa.
            marina.transform.SetPositionAndRotation(sit.position, sit.rotation);
            marina.gameObject.SetActive(true);
            marina.Sit(sit);
            Ev("Marina sentada");

            // Pensamento ANTES da conversa — tem que aparecer sem clique de digitação.
            ThoughtSystem.Instance?.Show("Ela chegou... deixa eu sentar.", 3.5f);
            Ev("pensamento (sem clique)");
            yield return new WaitForSeconds(4.2f);

            if (chair != null && interaction != null) chair.Interact(interaction);
            Ev("Clear senta");
            yield return new WaitUntil(() => chair == null || chair.IsSeated || Time.time - t0 > 15f);
            yield return new WaitForSeconds(0.3f);
            Vector3 before = cam.transform.position;
            Ev($"conversa começa (beat {director.CurrentBeat}); câmera em {before}");

            float closest = 99f;
            Transform head = null;
            var anim = marina.GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman) head = anim.GetBoneTransform(HumanBodyBones.Head);
            while (director.CurrentBeat == Act1Beat.Conversation && Time.time - t0 < 56f)
            {
                if (head != null) closest = Mathf.Min(closest, Vector3.Distance(cam.transform.position, head.position));
                yield return null;
            }
            Ev($"conversa terminou -> beat {director.CurrentBeat}; menor distância câmera-cabeça {closest:0.00} m");
            Ev($"câmera ao fim {cam.transform.position} (antes {before}), FOV {cam.fieldOfView:0}, local {cam.transform.localPosition}");

            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
        }
    }
}
