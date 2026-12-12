using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo do bar do Cortiço (2026-12-10, "act7barshow"): largo e fachada (porta de aço, letreiro), depois o interior
    /// (sinuca, balcão, garrafas, ventilador, mesas) e a porta dos fundos no batente.
    /// Temp/GameScreenshot.pending: "120 Assets/Scenes/Finale.unity act7barshow" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7BarShow
    {
        static Act7BarShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7barshow") return;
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
            if (dir == null || pc == null) { Debug.LogWarning("[Act7BarShow] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(0.8f);

            // largo na frente do bar: fachada, porta de aço, letreiro
            Teleport(pc, new Vector3(50.0f, 0.02f, 203.5f), 0f, -4f);
            yield return new WaitForSeconds(0.5f);
            // o bar está sem luz: ela entra com o isqueiro aceso (a luz do ato)
            var lighter = Object.FindAnyObjectByType<TheDelivery.Act7.Act7Lighter>();
            if (lighter != null && !lighter.On) lighter.Toggle();
            rec.Begin(80f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.5f);
            yield return Walk(pc, new[] { new Vector3(50.0f, 0, 209.0f) }, -6f);
            yield return Look(pc, new Vector3(50.0f, 1.5f, 213.6f), 2.0f);
            yield return Look(pc, new Vector3(50.0f, 3.9f, 213.6f), 1.4f);
            yield return Look(pc, new Vector3(56.0f, 1.2f, 214.5f), 1.4f);

            // interior (kit de boteco v2, 2026-12-10): serviço → sinuca → mesas → fundos
            Teleport(pc, new Vector3(50.0f, 0.02f, 214.6f), 0f, 4f);
            yield return Walk(pc, new[] { new Vector3(50.0f, 0, 216.6f) }, 6f);
            yield return Look(pc, new Vector3(45.5f, 1.1f, 219.0f), 2.4f);   // balcão inteiro
            yield return Walk(pc, new[] { new Vector3(47.6f, 0, 218.0f) }, 8f);
            yield return Look(pc, new Vector3(45.5f, 1.2f, 217.6f), 2.0f);   // caixa registradora + estufa
            yield return Look(pc, new Vector3(43.4f, 1.7f, 218.6f), 2.2f);   // estante de garrafas
            yield return Look(pc, new Vector3(43.3f, 3.1f, 219.4f), 1.8f);   // quadro de preços
            yield return Look(pc, new Vector3(45.7f, 1.1f, 220.8f), 1.8f);   // chopeira, copos largados
            // por trás do balcão: o rádio inteiro sobre o tampo inox do armário de pia, longe da prateleira
            yield return Walk(pc, new[] { new Vector3(47.0f, 0, 222.9f), new Vector3(44.45f, 0, 222.7f), new Vector3(44.45f, 0, 221.9f) }, 8f);
            yield return Look(pc, new Vector3(43.64f, 1.0f, 220.7f), 2.6f);
            yield return Walk(pc, new[] { new Vector3(44.45f, 0, 222.7f), new Vector3(47.0f, 0, 222.9f), new Vector3(47.6f, 0, 218.0f) }, 8f);
            yield return Look(pc, new Vector3(46.9f, 0.3f, 220.2f), 1.4f);   // banqueta tombada
            yield return Look(pc, new Vector3(43.4f, 1.0f, 215.2f), 1.6f);   // freezer + cigarros
            yield return Walk(pc, new[] { new Vector3(50.3f, 0, 219.0f) }, 8f);
            yield return Look(pc, new Vector3(54.0f, 0.8f, 219.8f), 2.6f);   // sinuca
            yield return Look(pc, new Vector3(54.0f, 2.0f, 219.8f), 1.2f);   // luminária
            yield return Look(pc, new Vector3(56.7f, 1.1f, 222.2f), 2.0f);   // porta-tacos + aparador
            yield return Look(pc, new Vector3(56.3f, 1.1f, 216.9f), 2.0f);   // caça-níquel + fliperama
            yield return Look(pc, new Vector3(52.45f, 0.8f, 216.0f), 1.6f);  // mesa de ferro
            yield return Walk(pc, new[] { new Vector3(50.4f, 0, 222.6f) }, 8f);
            yield return Look(pc, new Vector3(55.6f, 0.5f, 224.4f), 2.0f);   // engradados + barris
            yield return Look(pc, new Vector3(52.6f, 1.5f, 224.6f), 1.8f);   // mesa de plástico, relógio parado
            yield return Look(pc, new Vector3(47.0f, 1.3f, 224.8f), 2.0f);   // banheiro interditado
            yield return Look(pc, new Vector3(50.0f, 3.7f, 219.6f), 1.4f);   // ventilador de teto
            yield return Look(pc, new Vector3(50.0f, 1.3f, 214.0f), 2.0f);   // vista de volta para a frente
            Debug.Log("[Act7BarShow] fim");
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
