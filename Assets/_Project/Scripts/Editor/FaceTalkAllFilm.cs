using System.IO;
using System.Reflection;
using System.Text;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Validação do diálogo presencial fora do Ato 1 (2026-12-12):
    /// "act2facetalk" (Reception — zelador) e "roadfacetalk" (Road — estranho encostado).
    /// Marcador: "300 Assets/Scenes/Reception.unity act2facetalk" / "300 Assets/Scenes/Road.unity roadfacetalk".
    /// </summary>
    [InitializeOnLoad]
    public static class FaceTalkAllFilm
    {
        static FaceTalkAllFilm() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "act2facetalk" && p != "roadfacetalk") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.Begin(p == "act2facetalk" ? 66f : 66f, 24, recordAudio: true);
            rec.StartCoroutine(p == "act2facetalk" ? Janitor() : Leaning());
        };

        private static T Get<T>(object o, string f) where T : class =>
            o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o) as T;

        private static void Save(StringBuilder log)
        {
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
        }

        private static System.Collections.IEnumerator Janitor()
        {
            var log = new StringBuilder();
            float t0 = Time.time;
            yield return new WaitForSeconds(2f);
            var d = Object.FindAnyObjectByType<Act2Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var jan = Get<Transform>(d, "janitorTransform");
            ThoughtSystem.Instance?.Interrupt();
            // Zelador a 1,4 m à frente da Clear, de frente para ela (o susto do Beat 4 é pulado).
            Vector3 f = Vector3.ProjectOnPlane(pc.transform.forward, Vector3.up).normalized;
            Vector3 at = pc.transform.position + f * 1.4f;
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 4f)) at.y = hit.point.y;
            jan.gameObject.SetActive(true);
            jan.SetPositionAndRotation(at, Quaternion.LookRotation(-f, Vector3.up));
            d.AdvanceToBeat(Act2Beat.JanitorDialogue);
            log.AppendLine($"{Time.time - t0:0.0}s conversa com o zelador");
            yield return null; yield return null;
            yield return new WaitUntil(() => d.CurrentBeat != Act2Beat.JanitorDialogue || Time.time - t0 > 60f);
            log.AppendLine($"{Time.time - t0:0.0}s fim -> {d.CurrentBeat}; câmera local {Camera.main.transform.localPosition} fov {Camera.main.fieldOfView:0}");
            Save(log);
        }

        private static System.Collections.IEnumerator Leaning()
        {
            var log = new StringBuilder();
            float t0 = Time.time;
            yield return new WaitForSeconds(2f);
            var d = Object.FindAnyObjectByType<JourneyDirector>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var actor = Get<Transform>(d, "leaningActor");
            ThoughtSystem.Instance?.Interrupt();
            // Clear a ~5 m do estranho, olhando para ele.
            Vector3 toMe = Vector3.ProjectOnPlane(actor.forward, Vector3.up).normalized;
            Vector3 at = actor.position + toMe * 5f;
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-toMe, Vector3.up));
            if (cc != null) cc.enabled = true;
            d.AdvanceToBeat(JourneyBeat.LeaningNotice);
            log.AppendLine($"{Time.time - t0:0.0}s estranho");
            yield return new WaitUntil(() => d.CurrentBeat == JourneyBeat.LeaningRelease || Time.time - t0 > 60f);
            yield return new WaitForSeconds(2.5f);
            log.AppendLine($"{Time.time - t0:0.0}s fim -> {d.CurrentBeat}; câmera local {Camera.main.transform.localPosition} fov {Camera.main.fieldOfView:0}");
            Save(log);
        }
    }
}
