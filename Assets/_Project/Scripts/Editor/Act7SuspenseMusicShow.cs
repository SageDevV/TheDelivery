using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo da trilha de suspense sem os toques de piano (2026-12-10, "act7suspensemusic"): liga a trilha de exploração
    /// (Act7Director.StartSuspenseMusic, a mesma chamada do fim da cutscene) e caminha pelos becos por ~45 s — passa da
    /// emenda do loop (33 s).
    /// Temp/GameScreenshot.pending: "150 Assets/Scenes/Finale.unity act7suspensemusic" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7SuspenseMusicShow
    {
        static Act7SuspenseMusicShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7suspensemusic") return;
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
            if (dir == null || pc == null) { Debug.LogWarning("[Act7SuspenseMusic] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(0.8f);
            var start = typeof(Act7Director).GetMethod("StartSuspenseMusic", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Teleport(pc, new Vector3(35.6f, 0.02f, 153.5f), 0f, 0f);
            yield return new WaitForSeconds(0.5f);
            rec.Begin(60f, 24, recordAudio: true);
            start?.Invoke(dir, new object[] { 1.5f });
            Debug.Log($"[Act7SuspenseMusic] trilha ligada: {(start != null)}");
            yield return Walk(pc, new[] { new Vector3(35.6f, 0, 165.0f) }, -6f);
            yield return Walk(pc, new[] { new Vector3(35.0f, 0, 169.3f), new Vector3(30.0f, 0, 169.3f), new Vector3(22.6f, 0, 169.5f) }, -4f);
            yield return Walk(pc, new[] { new Vector3(22.6f, 0, 184.0f) }, -8f);
            yield return Walk(pc, new[] { new Vector3(22.8f, 0, 187.7f), new Vector3(33.5f, 0, 187.7f), new Vector3(34.75f, 0, 192.0f) }, -6f);
            yield return Look(pc, new Vector3(34.75f, 1.6f, 205.0f), 3.0f);
            yield return Walk(pc, new[] { new Vector3(34.75f, 0, 202.0f) }, -4f);
            yield return Look(pc, new Vector3(28.0f, 2.2f, 199.0f), 3.0f);
            yield return Look(pc, new Vector3(41.0f, 2.2f, 200.0f), 3.0f);
            Debug.Log("[Act7SuspenseMusic] fim");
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
                while (Time.time - t0 < 25f)
                {
                    pc.CanMove = false;
                    Vector3 to = p - pc.transform.position; to.y = 0f;
                    if (to.magnitude < 0.35f) break;
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 140f * Time.deltaTime);
                    pc.ScriptedMove = new Vector2(0f, 1f);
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
}
