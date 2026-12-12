using System.Collections;
using System.Reflection;
using TheDelivery.Act7;
using TheDelivery.AI;
using TheDelivery.FX;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo da música de perseguição no Ato 7 (2026-12-10, "act7chasemusic"): Cortiço (Beat 6) com o suspense tocando →
    /// o Lenin vê a Clear (isqueiro aceso) e entra em Chase → ChaseMusic entra e o suspense some por baixo → ela foge, dobra
    /// a esquina e se esconde no quartinho → ele a perde → chase some e o suspense volta devagar.
    /// Só nesta demo: o Lenin persegue mais devagar e não captura (para a fuga caber no vídeo); a Clear "corre" com a
    /// caminhada acelerada (o ScriptedMove não aperta Shift).
    /// Temp/GameScreenshot.pending: "150 Assets/Scenes/Finale.unity act7chasemusic" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7ChaseMusicShow
    {
        static Act7ChaseMusicShow() { GameScreenshotTool.PlayReady += OnPlayReady; }
        private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7chasemusic") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(Show(rec));
        }

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var music = Object.FindAnyObjectByType<ChaseMusic>();
            if (dir == null || pc == null || music == null) { Debug.LogWarning($"[Act7ChaseMusic] faltam diretor={dir != null} jogador={pc != null} chaseMusic={music != null}"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumCourtyardStalk);
            yield return new WaitForSeconds(1.0f);

            var stalker = Object.FindAnyObjectByType<Act7SlumStalkerController>();
            var ai = stalker != null ? stalker.AI : null;
            if (ai == null) { Debug.LogWarning("[Act7ChaseMusic] sem Lenin"); yield break; }
            if (stalker.Capture != null) stalker.Capture.enabled = false;            // só na demo: não captura
            typeof(AntagonistAI).GetField("chaseSpeed", BF)?.SetValue(ai, 2.2f);     // só na demo: fuga cabe no vídeo
            var agent = ai.GetComponent<NavMeshAgent>();
            // longe dela no começo (patrulha do outro lado), para ouvir o suspense sozinho
            if (agent != null && agent.enabled) agent.Warp(new Vector3(60f, 0f, 150f));

            var src = (AudioSource)typeof(Act7Director).GetField("suspenseSource", BF).GetValue(dir);
            Teleport(pc, new Vector3(33.6f, 0.02f, 169.3f), 160f, 0f);
            yield return new WaitForSeconds(0.5f);

            rec.Begin(50f, 24, recordAudio: true);
            rec.StartCoroutine(LogLoop(ai, music, src));
            Debug.Log("[Act7ChaseMusic] gravando: suspense sozinho");
            yield return Look(pc, new Vector3(30f, 1.8f, 160f), 2.5f);
            yield return Look(pc, new Vector3(35.0f, 1.4f, 160f), 2.5f);

            // ele aparece no fim do beco, vindo do sul, e a vê com o isqueiro aceso
            if (agent != null && agent.enabled) agent.Warp(new Vector3(35.3f, 0f, 160.2f));   // ao lado do barril de fogo: a chama o revela
            ai.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            ai.InvestigateFromDirector(pc.transform.position);
            float t0 = Time.time;
            while (!music.IsChasing && Time.time - t0 < 10f)
            {
                yield return LookStep(pc, ai.transform.position + Vector3.up * 1.6f);
            }
            Debug.Log($"[Act7ChaseMusic] chase={music.IsChasing} após {Time.time - t0:0.0}s (estado {ai.CurrentState})");
            float t1 = Time.time;
            while (Time.time - t1 < 2.0f) yield return LookStep(pc, ai.transform.position + Vector3.up * 1.6f);

            // foge: oeste pelo beco, dobra a esquina para o norte e se esconde no quartinho
            float walk = pc.WalkSpeed;
            pc.WalkSpeed = 3.3f;
            yield return Walk(pc, new[] { new Vector3(30.0f, 0, 169.3f), new Vector3(22.6f, 0, 169.5f), new Vector3(22.6f, 0, 176.6f) }, 0f);
            pc.WalkSpeed = walk;
            HideSpot spot = null;
            foreach (var h in Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None))
                if (h.transform.parent != null && h.transform.parent.name.Contains("HideSpot_Z2_Banheiro")) { spot = h; break; }
            if (spot == null)
                foreach (var h in Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None))
                    if (spot == null || (h.transform.position - pc.transform.position).sqrMagnitude < (spot.transform.position - pc.transform.position).sqrMagnitude) spot = h;
            Debug.Log($"[Act7ChaseMusic] esconde em {(spot != null ? spot.transform.parent.name : "nenhum")} (Lenin {ai.CurrentState}, a {Vector3.Distance(ai.transform.position, pc.transform.position):0.0} m)");
            if (spot != null && PlayerHiding.Instance != null) PlayerHiding.Instance.EnterHideSpot(spot);

            // escondida: espera a perseguição acabar e o suspense voltar
            float t2 = Time.time;
            while (Time.time - t2 < 24f)
            {
                if (!music.Active && music.Level01 <= 0.001f && Time.time - t2 > 14f) break;
                yield return null;
            }
            yield return new WaitForSeconds(4f);
            Debug.Log("[Act7ChaseMusic] fim");
            rec.FinishEarly();
        }

        private static IEnumerator LogLoop(AntagonistAI ai, ChaseMusic music, AudioSource suspense)
        {
            while (true)
            {
                Debug.Log($"[Act7ChaseMusic] t={Time.time:0.0} lenin={ai.CurrentState} chase={music.Level01:0.00} ativo={music.Active} suspense={(suspense != null ? suspense.volume : -1f):0.00} escondida={(PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden)}");
                yield return new WaitForSeconds(0.5f);
            }
        }

        private static void Teleport(PlayerController pc, Vector3 pos, float yaw, float pitch)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            pc.SyncCameraState(pitch, pc.EyeHeight);
        }

        private static IEnumerator Walk(PlayerController pc, Vector3[] pts, float pitch)
        {
            foreach (var p in pts)
            {
                float t0 = Time.time;
                while (Time.time - t0 < 12f)
                {
                    pc.CanMove = false;
                    Vector3 to = p - pc.transform.position; to.y = 0f;
                    if (to.magnitude < 0.35f) break;
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 260f * Time.deltaTime);
                    pc.ScriptedMove = new Vector2(0f, 1f);
                    pc.SyncCameraState(pitch, pc.EyeHeight);
                    yield return null;
                }
            }
            pc.ScriptedMove = Vector2.zero;
        }

        private static IEnumerator Look(PlayerController pc, Vector3 target, float hold)
        {
            float t0 = Time.time;
            while (Time.time - t0 < hold) yield return LookStep(pc, target);
        }

        private static IEnumerator LookStep(PlayerController pc, Vector3 target)
        {
            pc.ScriptedMove = Vector2.zero;
            pc.CanMove = false;
            Vector3 eye = pc.transform.position + Vector3.up * pc.EyeHeight;
            Vector3 to = target - eye; Vector3 flat = new Vector3(to.x, 0f, to.z);
            float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.05f, flat.magnitude)) * Mathf.Rad2Deg;
            pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 150f * Time.deltaTime);
            pc.SyncCameraState(pitch, pc.EyeHeight);
            yield return null;
        }
    }
}
