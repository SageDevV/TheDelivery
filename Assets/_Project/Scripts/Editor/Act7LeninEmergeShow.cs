using System.Collections;
using System.Reflection;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência da cutscene "Lenin emerge das chamas" (Ato 7, 2026-12-08): a Clear está na oficina, aciona
    /// o CIRC. 2 do quadro de disjuntores (primeiro puzzle) e o Act7Director dispara a cutscene pelo evento real.
    /// Temp/GameScreenshot.pending: "90 Assets/Scenes/Finale.unity act7leninemerge" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7LeninEmergeShow
    {
        static Act7LeninEmergeShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7leninemerge") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1920, 1080);
            rec.StartCoroutine(Show(rec));
        }

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var panel = Object.FindAnyObjectByType<Act7BreakerPanel>();
            if (dir == null || pc == null || panel == null) { Debug.LogWarning("[Act7LeninEmergeShow] faltam diretor/jogador/quadro"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(1.0f);

            Vector3 at = new Vector3(24.6f, 0.02f, 65.5f), look = new Vector3(21.7f, 1.55f, 65.4f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime) { Place(pc, at, look); yield return null; }

            rec.Begin(32f, 24, recordAudio: true);
            for (float t = 0f; t < 2.2f; t += Time.deltaTime) { Place(pc, at, look); yield return null; }

            // aciona o circuito que alimenta o cabo da viela (como o jogador faria)
            var field = typeof(Act7BreakerPanel).GetField("circuits", BindingFlags.NonPublic | BindingFlags.Instance);
            var slots = field?.GetValue(panel) as System.Array;
            int idx = -1;
            if (slots != null)
                for (int i = 0; i < slots.Length; i++)
                {
                    var s = slots.GetValue(i);
                    if ((bool)s.GetType().GetField("controlsAlleyWire").GetValue(s)) { idx = i; break; }
                }
            if (idx < 0) { Debug.LogWarning("[Act7LeninEmergeShow] circuito da viela não encontrado"); yield break; }
            panel.ToggleCircuit(idx);
            Debug.Log($"[Act7LeninEmergeShow] CIRC. {idx + 1} cortado — cutscene deve começar");
        }

        private static void Place(PlayerController pc, Vector3 pos, Vector3 look)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 to = look - (pos + Vector3.up * pc.StandEyeHeight);
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float yaw = flat.sqrMagnitude > 0.001f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : 0f;
            float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg;
            pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            if (pc.CameraHolder != null)
            {
                pc.CameraHolder.localPosition = new Vector3(0f, pc.StandEyeHeight, 0f);
                pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
        }
    }
}
