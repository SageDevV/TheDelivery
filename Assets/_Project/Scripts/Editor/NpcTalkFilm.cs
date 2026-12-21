using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TheDelivery.Act6;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Evidência da CONVERSA LIVRE (2026-12-20). Temp/GameScreenshot.pending:
    ///   "400 Assets/Scenes/Cafeteria.unity npctalkcafe"  — Ato 1: idoso (2 conversas: cumprimento + sorteada), atendente, estudante.
    ///   "400 Assets/Scenes/Road.unity npctalkroad"       — Interlúdio: estivador e moça; o par para de conversar e o outro escuta.
    ///   "400 Assets/Scenes/Highway.unity npctalkmorador" — Ato 6: antes da conversa do roteiro não há "Conversar"; a do roteiro
    ///                                                      roda inteira; depois ele aceita conversa livre (para de varrer, volta).
    /// Ela fica de frente para o NPC (vaga livre achada por sondagem), espera o prompt "[F] Conversar" aparecer e aperta
    /// (chama o mesmo Interact do PlayerInteraction). Log em Temp/NpcTalkFilm.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcTalkFilm
    {
        static NpcTalkFilm() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "npctalkcafe" && p != "npctalkroad" && p != "npctalkmorador") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(p == "npctalkcafe" ? Cafe(rec) : p == "npctalkroad" ? Road(rec) : Morador(rec));
        };

        private static readonly StringBuilder log = new StringBuilder();
        private static float t0;
        private static PlayerController pc;
        private static PlayerInteraction pi;
        private static readonly System.Collections.Generic.Dictionary<NPCInteractable, (Vector3, Quaternion)> Origins = new System.Collections.Generic.Dictionary<NPCInteractable, (Vector3, Quaternion)>();
        private static void Ev(string s) { log.AppendLine($"{Time.time - t0:0.0}s {s}"); Debug.Log("[NpcTalkFilm] " + s); }
        private static void Flush() => File.WriteAllText("Temp/NpcTalkFilm.txt", log.ToString());

        // 2026-12-20 (realismo dos NPCs): memória das texturas de personagem e quadro médio antes da gravação, para comparar antes/depois.
        private static IEnumerator MemAndFps()
        {
            float acc = 0; int n = 0;
            while (n < 120) { yield return null; acc += Time.unscaledDeltaTime; n++; }
            var texs = new System.Collections.Generic.HashSet<Texture>();
            long tris = 0;
            foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.GetComponentInParent<PlayerController>() != null || r.sharedMesh == null) continue;
                for (int i = 0; i < r.sharedMesh.subMeshCount; i++) tris += r.sharedMesh.GetIndexCount(i) / 3;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    foreach (var p in m.GetTexturePropertyNames()) { var t = m.GetTexture(p); if (t != null) texs.Add(t); }
                }
            }
            long npcTex = texs.Sum(t => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t));
            Ev($"MEMÓRIA texturas dos NPCs {npcTex / 1048576f:0.0} MB ({texs.Count} texturas) | triângulos dos NPCs {tris / 1000f:0} mil | texturas na cena {Texture.currentTextureMemory / 1048576f:0} MB (desejado {Texture.desiredTextureMemory / 1048576f:0}, total {Texture.totalTextureMemory / 1048576f:0}) | driver gráfico {UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f:0} MB | quadro médio {acc / n * 1000f:0.0} ms (Editor, sem gravar)");
        }

        private static void Grab()
        {
            pc = Object.FindAnyObjectByType<PlayerController>();
            pi = pc != null ? pc.GetComponentInChildren<PlayerInteraction>() : null;
        }

        private static void Teleport(Vector3 p, Vector3 look)
        {
            var cc = pc.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            pc.transform.position = p + Vector3.up * 0.05f;
            Vector3 d = look - p; d.y = 0f; if (d.sqrMagnitude > 0.01f) pc.transform.rotation = Quaternion.LookRotation(d);
            if (cc) cc.enabled = true;
        }

        private static void Aim(Vector3 target)
        {
            Vector3 eye = pc.CameraHolder.position, d = target - eye, flat = d; flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f) pc.transform.rotation = Quaternion.LookRotation(flat);
            float pitch = -Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg;
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
            pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private static Vector3 Head(Transform npc)
        {
            foreach (var a in npc.GetComponentsInChildren<Animator>(true))
            {
                if (a.isHuman) { var h = a.GetBoneTransform(HumanBodyBones.Head); if (h != null) return h.position; }
            }
            var t = npc.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name.ToLowerInvariant().EndsWith("head"));
            return t != null ? t.position : npc.position + Vector3.up * 1.55f;
        }

        /// <summary>Vaga de pé na frente do NPC (no chão dele, sem móvel no caminho, mira caindo nele).</summary>
        private static bool StandSpot(NPCInteractable npc, float dist, out Vector3 spot)
        {
            Transform t = npc.transform;
            Vector3 fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            int playerMask = ~(1 << pc.gameObject.layer);
            int focusMask = (1 << 0) | (1 << LayerMask.NameToLayer("Interactable"));
            float floorY = t.position.y;
            foreach (float dd in new[] { dist, dist + 0.3f, dist - 0.25f })
            foreach (float a in new[] { 0f, 25f, -25f, 50f, -50f, 75f, -75f, 100f, -100f, 140f, -140f })
            {
                Vector3 p = t.position + Quaternion.Euler(0f, a, 0f) * fwd * dd;
                if (!Physics.Raycast(new Vector3(p.x, floorY + 1.4f, p.z), Vector3.down, out var hit, 3f, playerMask, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.point.y - floorY) > 0.35f) continue;
                p = hit.point;
                if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.26f, playerMask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 eye = p + Vector3.up * pc.StandEyeHeight, head = Head(t), dir = head - eye;
                if (!Physics.SphereCast(eye, 0.1f, dir.normalized, out var h2, 2.5f, focusMask, QueryTriggerInteraction.Collide)) continue;
                if (h2.collider.GetComponentInParent<NPCInteractable>() != npc) continue;
                spot = p; return true;
            }
            spot = t.position + fwd * dist; return false;
        }

        private static string PromptText()
        {
            var ui = Object.FindAnyObjectByType<InteractionPromptUI>();
            if (ui == null) return "-";
            var cg = ui.GetComponent<CanvasGroup>();
            var label = ui.GetComponentInChildren<TMP_Text>(true);
            return $"\"{(label != null ? label.text : "?")}\" alfa {(cg != null ? cg.alpha : -1f):0.00}";
        }

        /// <summary>Para de frente, espera o prompt e aperta F (o mesmo Interact do PlayerInteraction).</summary>
        /// <summary>Diagnóstico do olhar: eixo calibrado do DialogueGaze, ângulo rosto→câmera, giro da cabeça sobre o corpo.</summary>
        private static string GazeDiag(NPCInteractable npc)
        {
            var g = npc.GetComponent<DialogueGaze>();
            var cam = Camera.main;
            if (g == null || cam == null) return "olhar: sem DialogueGaze";
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var head = typeof(DialogueGaze).GetField("head", bf).GetValue(g) as Transform;
            var lf = (Vector3)typeof(DialogueGaze).GetField("localFacing", bf).GetValue(g);
            float w = (float)typeof(DialogueGaze).GetField("w", bf).GetValue(g);
            if (head == null) return "olhar: sem cabeça";
            Vector3 face = head.rotation * lf;
            float toCam = Vector3.Angle(face, cam.transform.position - head.position);
            float toBody = Vector3.Angle(face, npc.transform.forward);
            float camFront = Vector3.Angle(npc.transform.forward, Vector3.ProjectOnPlane(cam.transform.position - npc.transform.position, Vector3.up));
            return $"olhar: cabeça {head.name} eixo {lf} peso {w:0.00} | rosto→câmera {toCam:0}° | rosto→frente do corpo {toBody:0}° | câmera a {camFront:0}° da frente | cabeça local {head.localEulerAngles}";
        }

        private static IEnumerator Visit(NPCInteractable npc, float dist, string label, bool approach = true)
        {
            if (npc == null) { Ev($"{label}: NPC não encontrado"); yield break; }
            // origem = a pose dele na primeira visita (antes de qualquer conversa); a 2ª visita compara com a mesma origem
            if (!Origins.TryGetValue(npc, out var o0)) { o0 = (npc.transform.position, npc.transform.rotation); Origins[npc] = o0; }
            Vector3 p0 = o0.Item1; Quaternion r0 = o0.Item2;
            Ev($"{label}: antes de chamar ele está a {Vector3.Distance(p0, npc.transform.position) * 100f:0.0} cm e {Quaternion.Angle(r0, npc.transform.rotation):0.0}° da origem");
            if (npc == null) { Ev($"{label}: NPC não encontrado"); yield break; }
            if (approach)
            {
                bool ok = StandSpot(npc, dist, out var spot);
                Teleport(spot, npc.transform.position);
                yield return null;
                Ev($"{label}: de frente a {Vector3.Distance(spot, npc.transform.position):0.0} m (vaga {(ok ? "boa" : "SEM MIRA LIMPA")})");
            }
            Aim(Head(npc.transform) - Vector3.up * 0.15f);
            float wa = Time.time;
            while (pi.Current != (IInteractable)npc && Time.time - wa < 3f) { Aim(Head(npc.transform) - Vector3.up * 0.15f); yield return null; }
            yield return new WaitForSeconds(1.2f);
            Ev($"{label}: na mira = {(pi.Current is Component c ? c.GetType().Name + " " + c.name : "nada")} | pode = {npc.CanInteract} | prompt {PromptText()}");
            if (pi.Current == (IInteractable)npc && npc.CanInteract) pi.Current.Interact(pi);
            else { Ev($"{label}: sem prompt — interagindo direto para a gravação"); ((IInteractable)npc).Interact(pi); }
            yield return null;
            Ev($"   Hm?: {(NPCInteractable.LastHm ?? "sem take ainda (Resources/NpcTalkHm vazio)")} | voz {npc.Voice}");
            float s = Time.time;
            string lastSpeaker = null;
            float nextDiag = Time.time + 0.6f;
            float maxTurn = 0f, maxMove = 0f;
            while (npc != null && npc.Talking && Time.time - s < 60f)
            {
                if (Time.time >= nextDiag) { nextDiag = Time.time + 0.5f; Ev("   " + GazeDiag(npc)); }
                maxTurn = Mathf.Max(maxTurn, Quaternion.Angle(r0, npc.transform.rotation)); maxMove = Mathf.Max(maxMove, Vector3.Distance(p0, npc.transform.position));
                var ds = DialogueSystem.Instance;
                if (ds != null && ds.CurrentSpeaker != lastSpeaker && ds.CurrentSpeaker != null) { lastSpeaker = ds.CurrentSpeaker; var an = npc.GetComponent<Animator>(); Ev($"   fala: {lastSpeaker} | andar travado {(pc.CanMove ? "NÃO" : "sim")} | NPC no idle {(an != null && (an.GetCurrentAnimatorStateInfo(0).IsName("TalkIdle") || an.GetCurrentAnimatorStateInfo(0).IsName("Idle") || an.GetCurrentAnimatorStateInfo(0).IsName("FaceIdle")) ? "sim" : "NÃO")}"); }
                yield return null;
            }
            Ev($"{label}: fim da conversa em {Time.time - s:0.0}s | andar {(pc.CanMove ? "liberado" : "TRAVADO")} | interação {(pi.InteractionEnabled ? "ligada" : "DESLIGADA")} | pode de novo já = {npc.CanInteract}");
            // (2026-12-21) volta ao ponto de origem: a câmera fica nele enquanto ele volta; mede a distância e o giro da origem
            float wr = Time.time;
            while (npc != null && Time.time - wr < 2.5f) { Aim(Head(npc.transform) - Vector3.up * 0.15f); yield return null; }
            if (npc != null) { var an0 = npc.GetComponent<Animator>(); Ev($"   volta: durante a conversa girou {maxTurn:0}° e saiu {maxMove * 100f:0.0} cm do lugar | 2,5 s depois: {Vector3.Distance(p0, npc.transform.position) * 100f:0.0} cm e {Quaternion.Angle(r0, npc.transform.rotation):0.0}° da origem | raiz animada {(an0 != null && an0.applyRootMotion ? "sim" : "não")}"); }
        }

        // ------------------------------------------------------------------ Ato 1
        private static IEnumerator Cafe(DemoFrameRecorder rec)
        {
            log.Clear(); Origins.Clear();
            yield return new WaitForSeconds(2.5f);
            var director = Object.FindFirstObjectByType<Act1Director>();
            Grab();
            director.AdvanceToBeat(Act1Beat.FreeRoam);
            yield return new WaitForSeconds(1f);
            ThoughtSystem.Instance?.Interrupt();
            pc.CanMove = true;
            pi.InteractionEnabled = true;   // o despertar (pulado aqui) religa a interação ao levantar da cadeira
            t0 = Time.time;
            var npcs = Object.FindObjectsByType<NPCInteractable>(FindObjectsSortMode.None);
            NPCInteractable N(string n) => npcs.FirstOrDefault(x => x.name == n);
            Ev($"Ato 1, beat {director.CurrentBeat}: {npcs.Length} NPCs com conversa livre");
            yield return MemAndFps();
            float we = Time.time;
            while (!pi.InteractionEnabled && Time.time - we < 15f) yield return null;
            Ev($"interação do ato ligada depois de {Time.time - we:0.0}s");
            rec.Begin(170f, 24, true);
            yield return Visit(N("OldManDrinkingCoffee"), 1.35f, "idoso (1ª)");
            yield return new WaitForSeconds(4.2f);   // passa o intervalo
            yield return Visit(N("OldManDrinkingCoffee"), 1.35f, "idoso (2ª)", false);
            yield return Visit(N("OldLadyAttendant"), 1.5f, "atendente");
            yield return Visit(N("StudentPlaying"), 1.35f, "estudante");
            Flush();
            rec.FinishEarly();
        }

        // ------------------------------------------------------------------ Interlúdio
        private static IEnumerator Road(DemoFrameRecorder rec)
        {
            log.Clear(); Origins.Clear();
            yield return new WaitForSeconds(3f);
            Grab();
            pc.CanMove = true;
            ThoughtSystem.Instance?.Interrupt();
            t0 = Time.time;
            var npcs = Object.FindObjectsByType<NPCInteractable>(FindObjectsSortMode.None);
            NPCInteractable N(string n) => npcs.FirstOrDefault(x => x.name == n);
            Ev($"Interlúdio: {npcs.Length} NPCs com conversa livre");
            float we = Time.time;
            while (!pi.InteractionEnabled && Time.time - we < 15f) yield return null;
            Ev($"interação do ato ligada depois de {Time.time - we:0.0}s");
            rec.Begin(120f, 24, true);
            yield return Visit(N("NPC8_Estivador"), 1.7f, "estivador");
            yield return Visit(N("NPC11_Moca"), 1.7f, "moça");
            Flush();
            rec.FinishEarly();
        }

        private static string MoradorHome(Act6Morador m) => $"origem: {Vector3.Distance(m.HomePosition, m.transform.position) * 100f:0.0} cm e {Quaternion.Angle(m.HomeRotation, m.transform.rotation):0.0}° dela";

        // ------------------------------------------------------------------ Ato 6
        private static IEnumerator Morador(DemoFrameRecorder rec)
        {
            log.Clear(); Origins.Clear();
            yield return new WaitForSeconds(2f);
            var d = Object.FindAnyObjectByType<Act6Director>();
            Grab();
            d.AdvanceToBeat(Act6Beat.Condo);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Condo && pc.CanMove);
            yield return new WaitForSeconds(1f);
            t0 = Time.time;
            var mor = Object.FindAnyObjectByType<Act6Morador>();
            var free = mor != null ? mor.GetComponent<NPCInteractable>() : null;
            Transform condo = GameObject.Find("Condominio_Mirante").transform;
            Vector3 Lc(float x, float z)
            {
                Vector3 w = condo.TransformPoint(new Vector3(x, 0, z));
                if (Physics.Raycast(new Vector3(w.x, w.y + 1.9f, w.z), Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) w.y = hit.point.y;
                return w;
            }
            rec.Begin(200f, 24, true);
            // 1) antes da conversa do roteiro: ele varre e NÃO há "Conversar"
            Teleport(Lc(-1.2f, 12.5f), mor.transform.position);
            Aim(mor.transform.position + Vector3.up * 1.2f);
            yield return new WaitForSeconds(3f);
            Ev($"antes do roteiro: conversa livre pode = {free?.CanInteract} (esperado False) | conversou = {d.Talked}");
            // 2) a conversa do roteiro (prioridade): ela chega perto, ele encosta a vassoura e vem; "Falar com o morador"
            Teleport(Lc(-3.2f, 16.6f), mor.transform.position);
            float w0 = Time.time;
            while (!mor.ReadyToTalk && Time.time - w0 < 20f) { Aim(mor.transform.position + Vector3.up * 1.5f); yield return null; }
            yield return new WaitForSeconds(0.8f);
            var use = typeof(Act6Director).GetField("moradorUse", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(d) as Act6Usable;
            Ev($"roteiro: pronto {mor.ReadyToTalk} | interação do roteiro \"{use?.InteractionPrompt}\" disponível {use?.CanInteract} | conversa livre pode = {free?.CanInteract} (esperado False)");
            if (use != null) { Aim(use.transform.position + Vector3.up * 0.2f); yield return new WaitForSeconds(1f); Ev($"na mira: {(pi.Current is Component c0 ? c0.GetType().Name : "nada")} | prompt {PromptText()}"); use.UseByScript(); }
            yield return null;
            float s = Time.time;
            while (!d.Talked && Time.time - s < 90f) yield return null;
            Ev($"roteiro terminou em {Time.time - s:0.0}s");
            // 3) ele volta a varrer; depois aceita conversa livre
            s = Time.time;
            while ((mor.Busy || mor.ReadyToTalk) && Time.time - s < 25f) yield return null;
            yield return new WaitForSeconds(1.5f);
            Ev($"varrendo de novo: conversa livre pode = {free?.CanInteract} | {MoradorHome(mor)}");
            yield return Visit(free, 1.7f, "morador (livre)");
            s = Time.time;
            while ((mor.Busy || mor.ReadyToTalk) && Time.time - s < 25f) { Aim(mor.transform.position + Vector3.up * 1.2f); yield return null; }
            Ev($"depois da conversa livre: varrendo de novo = {!mor.Busy && !mor.ReadyToTalk} | {MoradorHome(mor)}");
            yield return new WaitForSeconds(2.5f);
            Flush();
            rec.FinishEarly();
        }
    }
}
