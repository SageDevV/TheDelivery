using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TheDelivery.Act5;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência da rodada de 2026-12-10 do Ato 7 ("act7alleyround"): a Clear corta o CIRC. 2 → cutscene do Lenin
    /// com a trilha dela → ao voltar o controle entra o suspense novo → ela sai da oficina e atravessa a poça (já sem
    /// energia: anéis, respingos e passos na água do Ato 5) passando pelo cabo rompido → becos novos do Cortiço →
    /// largo e porta de aço do bar → interior do bar → porta dos fundos.
    /// Temp/GameScreenshot.pending: "170 Assets/Scenes/Finale.unity act7alleyround" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7AlleyRoundShow
    {
        static Act7AlleyRoundShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7alleyround") return;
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
            if (dir == null || pc == null || panel == null) { Debug.LogWarning("[Act7AlleyRound] faltam diretor/jogador/quadro"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(1.0f);

            Teleport(pc, new Vector3(24.6f, 0.02f, 65.5f), -92f, 4f);
            rec.Begin(160f, 24, recordAudio: true);
            yield return new WaitForSeconds(2.0f);

            // corta o circuito da viela (como o jogador faria): cutscene do Lenin com a trilha dela
            var field = typeof(Act7BreakerPanel).GetField("circuits", BindingFlags.NonPublic | BindingFlags.Instance);
            var slots = field?.GetValue(panel) as System.Array;
            int idx = -1;
            if (slots != null)
                for (int i = 0; i < slots.Length; i++)
                    if ((bool)slots.GetValue(i).GetType().GetField("controlsAlleyWire").GetValue(slots.GetValue(i))) { idx = i; break; }
            if (idx >= 0) panel.ToggleCircuit(idx);
            float tc = Time.time;
            while (pc.CanMove && Time.time - tc < 5f) yield return null;        // cutscene começou (tira o controle)
            while (!pc.CanMove && Time.time - tc < 60f) yield return null;      // voltou o controle: suspense entra aqui
            Debug.Log($"[Act7AlleyRound] cutscene terminou em {Time.time - tc:F1}s — suspense de exploração começa");
            yield return new WaitForSeconds(1.2f);

            // sai da oficina e atravessa a poça, olhando o cabo rompido
            yield return Walk(pc, new[] { new Vector3(28.4f, 0, 62.8f), new Vector3(31.4f, 0, 62.8f), new Vector3(33.4f, 0, 65.5f), new Vector3(33.4f, 0, 78.5f) }, 8f);
            yield return Walk(pc, new[] { new Vector3(33.6f, 0, 81.0f) }, 28f);
            yield return Look(pc, new Vector3(33.0f, 0.05f, 83.2f), 2.2f);
            yield return Walk(pc, new[] { new Vector3(33.2f, 0, 86.0f), new Vector3(33.4f, 0, 93.0f) }, 22f);

            // becos novos do Cortiço (sem passar pelo gatilho da zona 2: o Lenin segue fora de cena)
            Teleport(pc, new Vector3(35.6f, 0.02f, 157.0f), 0f, 0f);
            yield return Walk(pc, new[] { new Vector3(35.6f, 0, 168.5f), new Vector3(37.0f, 0, 169.3f), new Vector3(46.0f, 0, 169.3f) }, 0f);
            Teleport(pc, new Vector3(77.6f, 0.02f, 163.0f), 0f, 0f);
            yield return Walk(pc, new[] { new Vector3(77.6f, 0, 171.5f) }, 6f);
            yield return Look(pc, new Vector3(75.5f, 0.6f, 174.5f), 1.8f);       // recuo do pé-de-cabra
            yield return Walk(pc, new[] { new Vector3(77.6f, 0, 182.0f) }, 0f);
            Teleport(pc, new Vector3(49.5f, 0.02f, 197.5f), 0f, 0f);
            yield return Walk(pc, new[] { new Vector3(49.6f, 0, 207.6f) }, -6f);
            yield return Look(pc, new Vector3(50f, 1.6f, 213.6f), 1.6f);         // porta de aço encaixada na fachada

            // interior do bar e porta dos fundos
            Teleport(pc, new Vector3(50.0f, 0.02f, 215.0f), 0f, 2f);
            yield return Walk(pc, new[] { new Vector3(50.0f, 0, 218.0f) }, 4f);
            yield return Look(pc, new Vector3(53.9f, 0.8f, 219.8f), 1.8f);       // sinuca
            yield return Look(pc, new Vector3(43.4f, 1.6f, 219.6f), 2.2f);       // garrafas atrás do balcão
            yield return Look(pc, new Vector3(50.0f, 3.7f, 219.6f), 1.4f);       // ventilador
            yield return Walk(pc, new[] { new Vector3(50.0f, 0, 223.3f) }, 2f);
            yield return Look(pc, new Vector3(50.0f, 1.1f, 225.0f), 1.6f);       // porta dos fundos no batente
            Debug.Log("[Act7AlleyRound] fim");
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

        /// <summary>Anda de verdade (ScriptedMove: passos, água, ruído) passando pelos pontos, virando para cada um.</summary>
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
                pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 120f * Time.deltaTime);
                pc.SyncCameraState(pitch, pc.EyeHeight);
                yield return null;
            }
        }
    }
}
