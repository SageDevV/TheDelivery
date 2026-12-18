using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo do quadro de 3 disjuntores do Ato 7 (2026-12-17, "act7breakerlever"): quadro aberto montado com peças da Meshy
    /// (etiquetas 1: OFICINA / 2: POSTE (CHUVA) / 3: PLACA à vista) e a alavanca com curso animado — desce ao
    /// desligar e sobe ao religar. Aciona as chaves pelo mesmo Interact do jogador: CIRC. 1 desliga/religa,
    /// CIRC. 3 desliga/religa, CIRC. 2 corta o poste (começa a cutscene do Lenin).
    /// Temp/GameScreenshot.pending: "60 Assets/Scenes/Finale.unity act7breakerlever" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7BreakerLeverShow
    {
        static Act7BreakerLeverShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7breakerlever") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(Show(rec));
        }

        private static void Mark(string what) => Debug.Log($"[Act7BreakerLeverShow] {Time.time:0.0} {what}");

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var panel = Object.FindAnyObjectByType<Act7BreakerPanel>();
            if (dir == null || pc == null || panel == null) { Debug.LogWarning("[Act7BreakerLeverShow] faltam diretor/jogador/quadro"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(1.0f);

            var sw = new Act7BreakerSwitch[3];
            foreach (var s in panel.GetComponentsInChildren<Act7BreakerSwitch>(true))
            {
                int k = s.name.EndsWith("1") ? 0 : s.name.EndsWith("2") ? 1 : 2;
                sw[k] = s;
            }
            Vector3 P(int i) => sw[i] != null ? sw[i].transform.position + Vector3.up * 0.02f : panel.transform.position + Vector3.up * 0.4f;

            Teleport(pc, new Vector3(24.6f, 0.02f, 65.5f), -92f, 4f);
            rec.Begin(60f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.8f);
            yield return Walk(pc, new[] { new Vector3(22.85f, 0f, 65.5f) }, 14f);
            Mark("QUADRO_ABERTO");
            yield return Look(pc, panel.transform.position + Vector3.up * 0.75f, 2.2f);   // placa "QUADRO GERAL"
            yield return Look(pc, panel.transform.position + Vector3.up * 0.30f, 2.0f);   // etiquetas e as 3 chaves

            Mark("CIRC1_DESLIGA");
            yield return Look(pc, P(0), 1.0f);
            if (sw[0] != null) sw[0].Interact(null);
            yield return Look(pc, P(0), 2.6f);
            Mark("CIRC1_RELIGA");
            if (sw[0] != null) sw[0].Interact(null);
            yield return Look(pc, P(0), 2.4f);

            Mark("CIRC3_DESLIGA");
            yield return Look(pc, P(2), 1.0f);
            if (sw[2] != null) sw[2].Interact(null);
            yield return Look(pc, P(2), 2.4f);
            Mark("CIRC3_RELIGA");
            if (sw[2] != null) sw[2].Interact(null);
            yield return Look(pc, P(2), 2.2f);

            Mark("CIRC2_CORTA");
            yield return Look(pc, P(1), 1.0f);
            if (sw[1] != null) sw[1].Interact(null);
            yield return Look(pc, P(1), 1.6f);       // a alavanca do poste desce e trava
            yield return new WaitForSeconds(6.0f);   // começo da cutscene do Lenin
            Mark("FIM");
            rec.FinishEarly();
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
                while (Time.time - t0 < 10f)
                {
                    pc.CanMove = false;
                    Vector3 to = p - pc.transform.position; to.y = 0f;
                    if (to.magnitude < 0.25f) break;
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 140f * Time.deltaTime);
                    pc.ScriptedMove = new Vector2(0f, 0.6f);
                    pc.SyncCameraState(pitch, pc.EyeHeight);
                    yield return null;
                }
            }
            pc.ScriptedMove = Vector2.zero;
        }

        private static IEnumerator Look(PlayerController pc, Vector3 target, float hold)
        {
            pc.ScriptedMove = Vector2.zero;
            float t0 = Time.time;
            while (Time.time - t0 < hold)
            {
                if (pc.CanMove) pc.CanMove = false;
                Vector3 eye = pc.transform.position + Vector3.up * pc.EyeHeight;
                Vector3 to = target - eye; Vector3 flat = new Vector3(to.x, 0f, to.z);
                float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.05f, flat.magnitude)) * Mathf.Rad2Deg;
                pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 120f * Time.deltaTime);
                pc.SyncCameraState(pitch, pc.EyeHeight);
                yield return null;
            }
        }
    }
}
