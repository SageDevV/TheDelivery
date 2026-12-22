using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// O vizinho Rafael fechando a porta (Ato 3, 2026-12-21): a mão dele não chegava na porta durante a animação "Closing".
    /// Temp/GameScreenshot.pending: "&lt;s&gt; Assets/Scenes/Apartment.unity neighborclose". Roda o encontro DUAS vezes: a 1ª
    /// na câmera do jogo (o que o jogador vê, com o close do diálogo), a 2ª com o fechamento visto do alto, do lado do
    /// corredor. A cada 0,1 s registra a fração do clipe, a abertura da porta e as mãos no referencial da porta FECHADA
    /// (origem na dobradiça): ângulo, raio e distância à folha. Log em Temp/NeighborCloseFilm.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NeighborCloseFilm
    {
        static NeighborCloseFilm() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "neighborclose" && p != "neighborclose-off") return;
            Off = p == "neighborclose-off";
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.StartCoroutine(Run(rec));
        };

        /// <summary>ANTES: fechamento antigo (porta sozinha) e o vizinho no ponto de surgir antigo, só durante o Play.</summary>
        public static bool Off;

        private static readonly StringBuilder log = new StringBuilder();
        private static float tRec;
        private const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
        private static void Ev(string s) { log.AppendLine($"{Time.time - tRec:0.00}s {s}"); Debug.Log("[NeighborClose] " + s); }
        private static string V(Vector3 v) => $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";
        private static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, I)?.GetValue(o);

        /// <summary>Distância de um ponto à caixa da folha da porta (no espaço da malha), em m.</summary>
        private static float ToLeaf(Vector3 p, MeshFilter leaf)
        {
            var b = leaf.sharedMesh.bounds;
            Vector3 l = leaf.transform.InverseTransformPoint(p);
            Vector3 c = new Vector3(Mathf.Clamp(l.x, b.min.x, b.max.x), Mathf.Clamp(l.y, b.min.y, b.max.y), Mathf.Clamp(l.z, b.min.z, b.max.z));
            return Vector3.Distance(p, leaf.transform.TransformPoint(c));
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            log.Clear();
            tRec = Time.time;
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindFirstObjectByType<Act3Director>() != null);
            yield return new WaitForSeconds(2f);
            var director = Object.FindFirstObjectByType<Act3Director>();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var cc = player.GetComponent<CharacterController>();
            var nDoor = Get<Door>(director, "neighborDoor");
            var nZone = Get<Transform>(director, "neighborDoorZone");
            var neighbor = Get<GameObject>(director, "neighbor");
            var spawn = Get<Transform>(director, "neighborSpawn");
            if (nDoor == null || nZone == null || neighbor == null) { Ev("faltou porta/zona/vizinho"); Done(rec); yield break; }
            var leaf = nDoor.GetComponentsInChildren<MeshFilter>(true).First(m => m.sharedMesh != null);
            float closedYaw = Get<float>(nDoor, "closedYaw");
            Vector3 le = nDoor.transform.localEulerAngles;
            Quaternion closedRot = (nDoor.transform.parent != null ? nDoor.transform.parent.rotation : Quaternion.identity) * Quaternion.Euler(le.x, closedYaw, le.z);
            Vector3 hinge = nDoor.transform.position;
            float floorY = spawn != null ? spawn.position.y : hinge.y - 0.98f;
            Vector3 C(Vector3 w) { Vector3 q = Quaternion.Inverse(closedRot) * (w - hinge); q.y = w.y - floorY; return q; }
            string A(Vector3 w) { Vector3 c = C(w); return $"α {Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg:0} r {new Vector2(c.x, c.z).magnitude:0.00} h {c.y:0.00}"; }
            var closer = neighbor.GetComponentInChildren<TheDelivery.Characters.NeighborDoorCloser>(true);
            TheDelivery.Characters.NeighborDoorCloser.Bypass = Off;
            if (Off && spawn != null)
            {
                Vector3 old = hinge + closedRot * new Vector3(0.874f, 0f, 0.410f);   // onde ele surgia antes de 2026-12-21
                spawn.position = new Vector3(old.x, spawn.position.y, old.z);
            }
            Ev($"porta {nDoor.name} | abre {Get<float>(nDoor, "openAngle"):0}° | surgir {(spawn != null ? V(C(spawn.position)) : "-")} (ref. fechado) | cue {Get<float>(director, "neighborClosingDoorCue"):0.00} | mão na porta: {(closer != null && closer.enabled && !Off ? "SIM (NeighborDoorCloser)" : "não (fechamento antigo)")}");

            void Put(Vector3 p, Vector3 look)
            {
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 2.5f, UnityEngine.AI.NavMesh.AllAreas)) p = h.position;
                cc.enabled = false; player.transform.position = p;
                Vector3 d = look - p; d.y = 0f; player.transform.rotation = Quaternion.LookRotation(d); cc.enabled = true;
                player.SyncCameraState(2f, player.EyeHeight);
            }

            var main = Camera.main;
            var go = new GameObject("SideCam");
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.targetTexture = null; cam.depth = 100; cam.enabled = false;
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
            // do corredor, alto e mais aberto que a Clear (ao lado dela): o vão, a mão dele na borda e a porta batendo
            Vector3 W(float x, float h, float z) => hinge + closedRot * new Vector3(x, 0f, z) + Vector3.up * (floorY + h - hinge.y);
            Vector3 camWant = W(-1.50f, 2.10f, 0.45f), camLook = W(0.55f, 0.95f, 0.65f);
            var ownCols = player.GetComponentsInChildren<Collider>(true).Concat(nDoor.GetComponentsInChildren<Collider>(true)).Concat(neighbor.GetComponentsInChildren<Collider>(true)).ToList();
            var wall = Physics.RaycastAll(camLook, (camWant - camLook).normalized, Vector3.Distance(camLook, camWant), ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !ownCols.Contains(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
            go.transform.position = wall.collider != null ? camLook + (camWant - camLook).normalized * Mathf.Max(0.5f, wall.distance - 0.15f) : camWant;
            go.transform.rotation = Quaternion.LookRotation(camLook - go.transform.position);
            Ev($"câmera do corredor em {V(C(go.transform.position))}{(wall.collider != null ? $" (parede {wall.collider.name} a {wall.distance:0.00} m)" : "")}");
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 40f; cam.fieldOfView = 62f;

            rec.RenderActiveCamera = true;
            rec.Begin(120f, 24, true);
            tRec = Time.time;
            for (int run = 0; run < 2; run++)
            {
                director.AdvanceToBeat(Act3Beat.EatAndSleep);
                yield return null;
                director.StopAllCoroutines();
                if (!nDoor.IsClosed) { nDoor.SetOpenInstant(false); yield return null; }
                neighbor.SetActive(false);
                director.StartCoroutine((IEnumerator)typeof(Act3Director).GetMethod("NeighborEncounter", I).Invoke(director, null));
                Put(nZone.position, nDoor.transform.position);
                Ev(run == 0 ? "== 1ª vez: câmera do jogo" : "== 2ª vez: fechamento visto do corredor, do alto");
                yield return new WaitForSeconds(1f);
                float tn = Time.time;
                while (nDoor.IsClosed && Time.time - tn < 15f)
                {
                    nDoor.Interact(null); Ev("bate na porta");
                    float w = Time.time; yield return new WaitUntil(() => !nDoor.IsClosed || Time.time - w > 3.5f);
                }
                yield return new WaitUntil(() => nDoor.IsOpen || Time.time - tn > 20f);
                var anim = neighbor.GetComponentInChildren<Animator>();
                Transform rh = anim.GetBoneTransform(HumanBodyBones.RightHand), lh = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                Ev($"porta aberta: vizinho em {V(C(neighbor.transform.position))} (ref. fechado) | Clear em {V(C(player.transform.position))}");

                float td = Time.time;
                yield return new WaitUntil(() => anim.GetCurrentAnimatorStateInfo(0).IsName("Closing") || anim.GetNextAnimatorStateInfo(0).IsName("Closing") || Time.time - td > 40f);
                // câmera de dentro: esconde o corpo da Clear (na 1ª pessoa ela não tem cabeça, e de fora isso confunde)
                var hidden = run == 1 ? player.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray() : new Renderer[0];
                foreach (var r in hidden) r.enabled = false;
                if (run == 1) cam.enabled = true;
                Ev($"começa a animação Closing (clipe {anim.GetCurrentAnimatorClipInfo(0).FirstOrDefault().clip?.length:0.00}s)");
                float next = 0f, bestR = 9f, bestL = 9f, nR = 0f, nL = 0f;
                int touchR = 0, touchL = 0, samples = 0;
                bool moving = false;
                while (neighbor.activeInHierarchy && Time.time - td < 50f)
                {
                    if (Time.time >= next)
                    {
                        next = Time.time + 0.1f;
                        var st = anim.GetCurrentAnimatorStateInfo(0);
                        float n = st.IsName("Closing") ? st.normalizedTime : -1f;
                        float open = Mathf.DeltaAngle(closedYaw, nDoor.transform.localEulerAngles.y);
                        float dr = ToLeaf(rh.position, leaf), dl = ToLeaf(lh.position, leaf);
                        if (open < 94f && open > 0.5f)
                        {
                            moving = true; samples++;
                            if (dr < 0.06f) touchR++;
                            if (dl < 0.06f) touchL++;
                        }
                        if (dr < bestR) { bestR = dr; nR = n; }
                        if (dl < bestL) { bestL = dl; nL = n; }
                        string grip = closer != null && closer.Running ? $" | t {closer.ClipTime:0.00}s pegada {closer.GripWeight:0.0}{(closer.GripWeight > 0.01f ? $" pulso→alvo {Vector3.Distance(lh.position, closer.GripTarget) * 100f:0.0} cm" : "")}" : "";
                        Ev($"  clipe {n:0.00}{grip} | porta {open:0}° | mão esq {A(lh.position)} → folha {dl * 100f:0} cm | mão dir → folha {dr * 100f:0} cm | raiz {V(C(neighbor.transform.position))}");
                    }
                    yield return null;
                }
                Ev($"porta fechada, vizinho some | com a porta em movimento ({samples} amostras): mão dir na folha em {touchR}, esq em {touchL} | mais perto: dir {bestR * 100f:0} cm ({nR:0.00}), esq {bestL * 100f:0} cm ({nL:0.00}){(moving ? "" : " | a porta não se mexeu?")}");
                cam.enabled = false;
                foreach (var r in hidden) if (r != null) r.enabled = true;
                yield return new WaitForSeconds(1.2f);
            }
            Ev("fim");
            Done(rec);
        }

        private static void Done(DemoFrameRecorder rec)
        {
            TheDelivery.Characters.NeighborDoorCloser.Bypass = false;
            File.WriteAllText("Temp/NeighborCloseFilm.txt", log.ToString());
            rec.FinishEarly();
        }
    }
}
