using System.IO;
using System.Reflection;
using System.Text;
using TheDelivery.Act5;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "act5pierfacetalk" (2026-12-13): o encontro com o Lenin no cais (fim do Ato 5) com o close de diálogo —
    /// risada em close de baixo, corte de volta, pensamento, e "Pode usar meu carro." com legenda.
    /// Marcador: "80 Assets/Scenes/Boot.unity act5pierfacetalk".
    /// </summary>
    [InitializeOnLoad]
    public static class Act5PierFaceTalkFilm
    {
        static Act5PierFaceTalkFilm() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "act5pierfacetalk") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static T Get<T>(object o, string f) where T : class =>
            o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o) as T;

        private static System.Collections.IEnumerator Run(DemoFrameRecorder rec)
        {
            var log = new StringBuilder();
            yield return new WaitForSeconds(2.5f);
            TheDelivery.Core.GameManager.Instance.GoToAct(TheDelivery.Core.GameAct.ActEscape, TheDelivery.Core.GameScene.Escape);
            yield return new WaitUntil(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Escape" && Object.FindAnyObjectByType<Act5Director>() != null);
            yield return new WaitForSeconds(3f);
            var d = Object.FindAnyObjectByType<Act5Director>();
            d.StopAllCoroutines();
            var gate = d.GetType().GetField("gate", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(d) as TheDelivery.Act5.ShipGate;
            if (gate != null && !gate.IsOpen) { gate.SetPowered(5); gate.Open(); }   // no jogo, os 5 geradores já abriram o portão
            typeof(Act5Director).GetMethod("SetLids", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(d, new object[] { 0f });
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var enc = Get<PierExitKillerEncounterController>(d, "pierEncounter");
            var crossing = Get<Transform>(enc, "crossing");
            ThoughtSystem.Instance?.Interrupt();
            // Clear logo depois da travessia, de frente para o cais (como quem acabou de sair do navio).
            var cc = pc.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            Vector3 at = crossing.position + crossing.forward * 1.2f;
            if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) at.y = hit.point.y + 0.05f;
            pc.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(crossing.forward, Vector3.up)));
            if (cc) cc.enabled = true;
            pc.CanMove = true;
            var inter = pc.GetComponent<PlayerInteraction>(); if (inter) inter.InteractionEnabled = true;
            float t0 = Time.time;
            rec.Begin(48f, 24, recordAudio: true);
            yield return new WaitForSeconds(1f);
            d.AdvanceToBeat(Act5Beat.Exit);
            log.AppendLine($"{Time.time - t0:0.0}s beat Exit");
            DialogueFaceCamera fc = null;
            float closeAt = -1f;
            while (Time.time - t0 < 46f)
            {
                fc ??= DialogueFaceCamera.Current;
                if (fc != null && fc.Busy && closeAt < 0f) { closeAt = Time.time; log.AppendLine($"{Time.time - t0:0.0}s close no Lenin; main={Camera.main.name} fc={fc.name} lenin a {Vector3.Distance(pc.transform.position, Get<GameObject>(enc, "actor").transform.position):0.0} m"); }
                if (fc != null && !fc.Busy && closeAt > 0f && closeAt != 1e6f || fc != null && !fc.Busy && closeAt == 1e6f) { log.AppendLine($"{Time.time - t0:0.0}s close terminou"); closeAt = -2f; }
                if (closeAt > 0f && Time.time - closeAt > 2f && closeAt < 1e5f)
                {
                    var cam = Camera.main; var len = Get<GameObject>(enc, "actor");
                    var an = len.GetComponentInChildren<Animator>();
                    var hd = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                    Vector3 hp = hd != null ? hd.position : len.transform.position + Vector3.up * 1.6f;
                    log.AppendLine($"  cam {cam.transform.position} fov {cam.fieldOfView:0.0} head {(hd != null ? hd.name : "NULL")} {hp} dist {Vector3.Distance(cam.transform.position, hp):0.00} lenin pos {len.transform.position} fwd {len.transform.forward}");
                    Vector3 dv = hp - cam.transform.position;
                    foreach (var h in Physics.RaycastAll(cam.transform.position, dv.normalized, dv.magnitude, ~0, QueryTriggerInteraction.Collide))
                        log.AppendLine($"    hit {h.collider.name} at {h.distance:0.00} trig {h.collider.isTrigger}");
                    foreach (var ps in Object.FindObjectsByType<ParticleSystem>())
                        if (Vector3.Distance(ps.transform.position, cam.transform.position) < 6f) log.AppendLine($"    ps {ps.name} a {Vector3.Distance(ps.transform.position, cam.transform.position):0.0} m");
                    foreach (var r in len.GetComponentsInChildren<Renderer>()) log.AppendLine($"    rend {r.name} {r.enabled} bounds {r.bounds.center} {r.bounds.size}");
                    closeAt = 1e6f;
                }
                if (closeAt == -2f && fc != null && fc.Busy) { log.AppendLine($"{Time.time - t0:0.0}s segundo close"); closeAt = -3f; }
                if (closeAt == -3f && fc != null && !fc.Busy) { log.AppendLine($"{Time.time - t0:0.0}s segundo close terminou; câmera local {Camera.main.transform.localPosition} fov {Camera.main.fieldOfView:0}"); closeAt = -4f; }
                yield return null;
            }
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
        }
    }
}
