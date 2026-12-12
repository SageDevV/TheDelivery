using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência (2026-12-10, "act7wadeexit"): (1) a Clear atravessa a viela alagada com o cabo já sem energia e
    /// SAI da água — os passos de vadear têm que parar na hora e voltar o passo normal no calçamento (bug: a água seguia
    /// tocando); (2) caminhada pelos becos do Cortiço v2 olhando fachadas, lajes e fios (nada solto no ar).
    /// Temp/GameScreenshot.pending: "120 Assets/Scenes/Finale.unity act7wadeexit" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7WadeExitShow
    {
        static Act7WadeExitShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7wadeexit") return;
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
            if (dir == null || pc == null) { Debug.LogWarning("[Act7WadeExit] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(0.8f);
            foreach (var hz in Object.FindObjectsByType<Act7LiveWireHazard>(FindObjectsSortMode.None)) hz.SetEnergized(false);

            Teleport(pc, new Vector3(33.4f, 0.02f, 71.0f), 0f, 8f);
            yield return new WaitForSeconds(0.5f);
            rec.Begin(60f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.6f);
            // atravessa a poça (passos de água) e sai no calçamento seco (passo normal de volta)
            yield return Walk(pc, new[] { new Vector3(33.4f, 0, 80f), new Vector3(33.2f, 0, 88f) }, 14f);
            Debug.Log($"[Act7WadeExit] ainda na água: passos={pc.CurrentFootstepClips?[0]?.name}");
            yield return Walk(pc, new[] { new Vector3(33.4f, 0, 96f), new Vector3(33.4f, 0, 104f) }, 10f);
            Debug.Log($"[Act7WadeExit] fora da água: passos={(pc.CurrentFootstepClips != null && pc.CurrentFootstepClips.Length > 0 ? pc.CurrentFootstepClips[0].name : "loop genérico")}");
            yield return Look(pc, new Vector3(33.2f, 0.1f, 86f), 1.6f);   // olha para trás: a poça ficou para trás

            // becos do Cortiço
            Teleport(pc, new Vector3(35.6f, 0.02f, 153.5f), 0f, 0f);
            yield return Walk(pc, new[] { new Vector3(35.6f, 0, 165.0f) }, -10f);
            yield return Walk(pc, new[] { new Vector3(35.0f, 0, 169.3f), new Vector3(30.0f, 0, 169.3f), new Vector3(22.6f, 0, 169.5f) }, -6f);
            yield return Walk(pc, new[] { new Vector3(22.6f, 0, 184.0f) }, -12f);
            yield return Look(pc, new Vector3(26.0f, 3.6f, 188.0f), 1.6f);
            yield return Walk(pc, new[] { new Vector3(22.8f, 0, 187.7f), new Vector3(33.5f, 0, 187.7f) }, -14f);
            Debug.Log("[Act7WadeExit] fim");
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
