using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Evidência do REALISMO DOS NPCs (2026-12-20): retrato de cada NPC Meshy antigo da cena, na luz da própria cena.
    /// Temp/GameScreenshot.pending: "&lt;s&gt; Assets/Scenes/X.unity npcportrait" (Cafeteria, Reception, Apartment).
    /// Para cada um: close do rosto girando ±30° (5 s) e corpo inteiro (3,5 s). Quem está desligado na cena (entregador,
    /// vizinho) entra como CÓPIA sem scripts no mesmo lugar, para nada do roteiro disparar. Câmera própria com o mesmo
    /// pós-processamento da câmera do jogo. Log com o início de cada plano em Temp/NpcPortraitFilm.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcPortraitFilm
    {
        static NpcPortraitFilm() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "npcportrait" && !p.StartsWith("npcportrait-")) return;
            only = p.StartsWith("npcportrait-") ? p.Substring(12).Split(',') : null;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.StartCoroutine(Run(rec));
        };

        private static readonly (string mat, string label)[] Targets =
        {
            ("OldLadyAttendant", "Atendente"), ("OldManDrinkingCoffee", "Senhor"), ("StudentPlaying", "Estudante"),
            ("Marina", "Marina"), ("Andre", "André"), ("Shadow", "Shadow"), ("Janitor", "Jef"),
            ("Antagonist", "Entregador"), ("Neighbor", "Vizinho"), ("Stalker", "Criatura"),
        };

        private static string[] only;   // "npcportrait-Andre,Shadow": só esses materiais
        private static readonly StringBuilder log = new StringBuilder();
        private static float tRec;

        private static void Ev(string s) { log.AppendLine($"{Time.time - tRec:0.00}s {s}"); Debug.Log("[NpcPortraitFilm] " + s); }

        private static Transform HeadOf(GameObject root, out Animator anim)
        {
            anim = root.GetComponentInChildren<Animator>(true);
            if (anim != null && anim.isHuman)
            {
                var h = anim.GetBoneTransform(HumanBodyBones.Head);
                if (h != null) return h;
            }
            return root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(x => { var n = x.name.ToLowerInvariant(); return n.EndsWith("head") && !n.Contains("top"); });
        }

        private static GameObject RootOf(SkinnedMeshRenderer r)
        {
            var a = r.GetComponentInParent<Animator>(true);
            return a != null ? a.gameObject : r.transform.parent != null ? r.transform.parent.gameObject : r.gameObject;
        }

        /// <summary>Desligado na cena → cópia sem scripts (só Animator e malha), no mesmo lugar.</summary>
        private static IEnumerator Stand(GameObject src, string mat, System.Action<GameObject> done)
        {
            if (src.activeInHierarchy) { done(src); yield break; }
            var hold = new GameObject("PortraitHold"); hold.SetActive(false);
            var copy = Object.Instantiate(src, hold.transform);
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) if (!(mb is TheDelivery.FX.NpcFaceLightCap)) Object.Destroy(mb);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var c in copy.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) Object.Destroy(c);
            yield return null;
            copy.transform.SetParent(null, false);
            copy.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            copy.transform.localScale = src.transform.lossyScale;
            copy.SetActive(true);
            foreach (var r in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMaterials.Any(m => m != null && m.name == mat)))
                for (var t = r.transform; t != null && t != copy.transform; t = t.parent) t.gameObject.SetActive(true);
            Object.Destroy(hold);
            yield return null;
            done(copy);
        }

        private static bool Clear(Vector3 from, Vector3 to, Transform self)
        {
            foreach (var h in Physics.RaycastAll(from, (to - from).normalized, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(self)) return false;
            return true;
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            log.Clear();
            yield return new WaitForSeconds(2.5f);
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (pc != null) pc.CanMove = false;

            var main = Camera.main;
            var go = new GameObject("PortraitCam");
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.nearClipPlane = 0.03f; cam.depth = 100; cam.targetTexture = null;
            var dst = cam.GetUniversalAdditionalCameraData();
            var srcData = main != null ? main.GetComponent<UniversalAdditionalCameraData>() : null;
            if (srcData != null)
            {
                dst.renderPostProcessing = srcData.renderPostProcessing;
                dst.antialiasing = srcData.antialiasing;
                dst.antialiasingQuality = srcData.antialiasingQuality;
                dst.volumeLayerMask = srcData.volumeLayerMask;
                dst.renderShadows = srcData.renderShadows;
                dst.dithering = srcData.dithering;
            }
            dst.volumeTrigger = go.transform;
            rec.RenderCamera = cam;

            var all = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>()
                .Where(r => r.gameObject.scene.IsValid() && r.GetComponentInParent<PlayerController>(true) == null).ToList();
            var found = new List<(string label, string mat, GameObject root)>();
            foreach (var (mat, label) in Targets)
            {
                if (only != null && !only.Contains(mat)) continue;
                var hits = all.Where(r => r.sharedMaterials.Any(m => m != null && m.name == mat)).ToList();
                if (hits.Count == 0) continue;
                var r0 = hits.FirstOrDefault(r => r.gameObject.activeInHierarchy) ?? hits[0];
                found.Add((label, mat, RootOf(r0)));
            }
            tRec = Time.time;
            Ev($"cena {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}: {string.Join(", ", found.Select(f => f.label + (f.root.activeInHierarchy ? "" : " (desligado → cópia)")))}");
            if (found.Count == 0) { File.WriteAllText("Temp/NpcPortraitFilm.txt", log.ToString()); rec.FinishEarly(); yield break; }

            rec.Begin(found.Count * 9.5f + 2f, 24, false);
            tRec = Time.time;
            foreach (var (label, mat, src) in found)
            {
                GameObject npc = null;
                yield return Stand(src, mat, g => npc = g);
                var head = HeadOf(npc, out var anim);
                if (head == null) { Ev($"{label}: sem osso da cabeça"); continue; }
                // quem a cena deixa com o renderer desligado (aparece depois no roteiro) é ligado só durante o retrato
                var rends = npc.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMaterials.Any(m => m != null && m.name == mat)).ToList();
                var wasOff = rends.Where(r => !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy).ToList();
                foreach (var r in rends) { r.enabled = true; r.forceRenderingOff = false; for (var tr = r.transform; tr != null && tr != npc.transform; tr = tr.parent) tr.gameObject.SetActive(true); }
                Ev($"{label}: raiz {npc.name} em {npc.transform.position} | cabeça {head.name} em {head.position} | malha em {(rends.Count > 0 ? rends[0].bounds.center.ToString() : "-")} | renderer desligado na cena: {wasOff.Count}/{rends.Count}");
                yield return null;
                Vector3 Fwd() => Vector3.ProjectOnPlane(npc.transform.forward, Vector3.up).normalized;
                Vector3 Face() => head.position + Vector3.up * 0.07f + Fwd() * 0.03f;

                // close girando
                Ev($"{label}: close");
                cam.fieldOfView = 26f;
                float t = 0f;
                while (t < 5f)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / 5f);
                    Vector3 dir = Quaternion.Euler(0f, Mathf.Lerp(-30f, 30f, k), 0f) * Fwd();
                    Vector3 f = Face();
                    go.transform.position = f + dir * 0.72f + Vector3.up * 0.02f;
                    go.transform.rotation = Quaternion.LookRotation(f - go.transform.position);
                    t += Time.deltaTime;
                    yield return null;
                }
                // corpo inteiro: primeiro ângulo/distância sem parede no caminho
                Vector3 body = head.position - Vector3.up * 0.72f;
                float useA = 15f, useD = 2.6f;
                foreach (float d in new[] { 2.6f, 2.0f, 1.5f })
                {
                    bool ok = false;
                    foreach (float a in new[] { 15f, -15f, 40f, -40f, 70f, -70f })
                    {
                        Vector3 p = body + Quaternion.Euler(0f, a, 0f) * Fwd() * d + Vector3.up * 0.15f;
                        if (Clear(body, p, npc.transform)) { useA = a; useD = d; ok = true; break; }
                    }
                    if (ok) break;
                }
                Ev($"{label}: corpo ({useA:0}°, {useD:0.0} m)");
                cam.fieldOfView = useD > 2.2f ? 38f : useD > 1.7f ? 46f : 56f;
                t = 0f;
                while (t < 3.5f)
                {
                    Vector3 b = head.position - Vector3.up * 0.72f;
                    Vector3 dir = Quaternion.Euler(0f, useA + t * 3f, 0f) * Fwd();
                    go.transform.position = b + dir * useD + Vector3.up * 0.15f;
                    go.transform.rotation = Quaternion.LookRotation(b - go.transform.position);
                    t += Time.deltaTime;
                    yield return null;
                }
                foreach (var r in wasOff) r.enabled = false;
                if (npc != src) Object.Destroy(npc);
            }
            Ev("fim");
            File.WriteAllText("Temp/NpcPortraitFilm.txt", log.ToString());
            rec.FinishEarly();
        }
    }
}
