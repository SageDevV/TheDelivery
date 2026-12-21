using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Characters;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Close do GOLE do senhor da Cafeteria (Ato 1, 2026-12-21): a xícara entrava no rosto dele.
    /// Temp/GameScreenshot.pending: "&lt;s&gt; Assets/Scenes/Cafeteria.unity oldmancup" (com a correção) ou "oldmancup-off" (sem).
    /// Dois planos de um ciclo inteiro da animação cada: perfil do lado da xícara e três-quartos. A cada 0,25 s registra quanto
    /// a xícara entraria no rosto, quanto o braço recuou e quanto sobrou (CupFaceGuard). Log em Temp/OldManCupFilm.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class OldManCupFilm
    {
        static OldManCupFilm() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "oldmancup" && p != "oldmancup-off") return;
            CupFaceGuard.Bypass = p == "oldmancup-off";
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.StartCoroutine(Run(rec));
        };

        private static readonly StringBuilder log = new StringBuilder();
        private static float tRec;
        private static void Ev(string s) { log.AppendLine($"{Time.time - tRec:0.00}s {s}"); Debug.Log("[OldManCup] " + s); }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            log.Clear();
            tRec = Time.time;
            yield return new WaitForSeconds(2.5f);
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (pc != null) pc.CanMove = false;

            var att = Object.FindObjectsByType<BoneAttachment>(FindObjectsInactive.Include).FirstOrDefault();
            if (att == null || att.Bone == null) { Ev("sem BoneAttachment"); Done(rec); yield break; }
            var anim = att.GetComponentInParent<Animator>();
            var root = anim != null ? anim.transform : att.transform.parent;
            var guard = root.GetComponent<CupFaceGuard>();
            var head = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == "mixamorig:Head");
            var cupR = att.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault();
            var lt = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == "mixamorig:LeftToeBase");
            var lf = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == "mixamorig:LeftFoot");
            var rt = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == "mixamorig:RightToeBase");
            var rf = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == "mixamorig:RightFoot");
            var clip = anim != null ? anim.GetCurrentAnimatorClipInfo(0) : null;
            float clipLen = clip != null && clip.Length > 0 ? clip[0].clip.length : 8.9f;
            Ev($"xícara presa a {att.Bone.name} | cabeça {head?.name} | animação {clipLen:0.00}s | correção {(guard == null ? "AUSENTE" : CupFaceGuard.Bypass ? "DESLIGADA (antes)" : guard.Ready ? "ligada" : "sem dados")}");
            if (head == null || cupR == null) { Done(rec); yield break; }
            Vector3 Fwd() => lt != null && lf != null && rt != null && rf != null
                ? Vector3.ProjectOnPlane(lt.position + rt.position - lf.position - rf.position, Vector3.up).normalized
                : Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
            Vector3 fwd0 = Fwd();
            // lado da xícara: o da mão que a segura
            float side = Vector3.Dot(att.Bone.position - head.position, Vector3.Cross(Vector3.up, fwd0)) >= 0f ? 1f : -1f;

            var main = Camera.main;
            var go = new GameObject("CupCam");
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.nearClipPlane = 0.02f; cam.depth = 100; cam.targetTexture = null;
            var dst = cam.GetUniversalAdditionalCameraData();
            var srcData = main != null ? main.GetComponent<UniversalAdditionalCameraData>() : null;
            if (srcData != null)
            {
                dst.renderPostProcessing = srcData.renderPostProcessing;
                dst.antialiasing = srcData.antialiasing;
                dst.volumeLayerMask = srcData.volumeLayerMask;
                dst.renderShadows = srcData.renderShadows;
            }
            dst.volumeTrigger = go.transform;
            rec.RenderCamera = cam;
            rec.Begin(clipLen * 2f + 1.5f, 24, false);
            tRec = Time.time;
            float maxPen = 0f, maxPush = 0f, maxAfter = 0f, nextLog = 0f;
            foreach (var (ang, dist, label) in new[] { (88f * side, 0.62f, "perfil do lado da xícara"), (40f * side, 0.72f, "três-quartos") })
            {
                Ev($"plano {label}");
                cam.fieldOfView = 30f;
                float t = 0f;
                while (t < clipLen)
                {
                    Vector3 mouth = head.position + Vector3.up * 0.02f + fwd0 * 0.06f;
                    Vector3 dir = Quaternion.Euler(0f, ang, 0f) * fwd0;
                    go.transform.position = mouth + dir * dist + Vector3.up * 0.04f;
                    go.transform.rotation = Quaternion.LookRotation(mouth - go.transform.position);
                    if (guard != null && Time.time >= nextLog)
                    {
                        nextLog = Time.time + 0.25f;
                        float pen = CupFaceGuard.Bypass ? guard.Penetration() : guard.LastPenetration;
                        maxPen = Mathf.Max(maxPen, pen); maxPush = Mathf.Max(maxPush, guard.LastPush); maxAfter = Mathf.Max(maxAfter, CupFaceGuard.Bypass ? pen : guard.PenetrationAfter);
                        float ni = anim.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
                        if (pen > 0f || guard.LastPush > 0f || guard.Closest().w < 0.06f)
                            Ev($"  ciclo {ni:0.00}: entraria {pen * 100f:0.0} cm no rosto | braço recuou {guard.LastPush * 100f:0.0} cm | sobrou {(CupFaceGuard.Bypass ? pen : guard.PenetrationAfter) * 100f:0.0} cm | xícara-cabeça {Vector3.Distance(cupR.bounds.center, head.position) * 100f:0} cm | borda presa ao lábio {(guard.Sipping ? "sim" : "não")} | ponto mais perto (animação) r={guard.Closest().x * 100f:0.0} u={guard.Closest().y * 100f:0.0} f={guard.Closest().z * 100f:0.0} folga={guard.Closest().w * 100f:0.0} cm");
                    }
                    t += Time.deltaTime;
                    yield return null;
                }
            }
            Ev($"máximo: entraria {maxPen * 100f:0.0} cm | recuo {maxPush * 100f:0.0} cm | sobrou {maxAfter * 100f:0.0} cm");
            Ev("fim");
            Done(rec);
        }

        private static void Done(DemoFrameRecorder rec)
        {
            CupFaceGuard.Bypass = false;
            File.WriteAllText("Temp/OldManCupFilm.txt", log.ToString());
            rec.FinishEarly();
        }
    }
}
