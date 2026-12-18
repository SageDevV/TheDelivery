using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo do 2º lote de peças do Ato 7 refeitas na Meshy (2026-12-17, "act7meshy2"): no bar, engradado amarelo,
    /// fileira de garrafas C e bolas de sinuca; no ferro-velho, balança, monte de sucata, pilha de rodas, labirinto de
    /// fileiras (montadas com as pilhas de prensados), prensados C, contêineres C e 40', gaiola de
    /// botijões, as 4 baias e o porta-palete B. Lenin desligado; no pátio, luz extra presa à câmera só na gravação.
    /// Temp/GameScreenshot.pending: "160 Assets/Scenes/Finale.unity act7meshy2" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7MeshyShow2
    {
        static Act7MeshyShow2() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7meshy2") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(Show(rec));
        }

        private static void Mark(string what) => Debug.Log($"[Act7MeshyShow2] {Time.time:0.0} {what}");

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7MeshyShow2] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(0.8f);
            Pacify();

            // BAR: dentro, perto do balcão; o bar está sem luz — isqueiro aceso
            Teleport(pc, new Vector3(47.6f, 0.02f, 218.0f), -90f, 4f);
            var lighter = Object.FindAnyObjectByType<Act7Lighter>();
            if (lighter != null && !lighter.On) lighter.Toggle();
            yield return new WaitForSeconds(0.6f);
            rec.Begin(150f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.4f);
            Mark("BAR_GARRAFAS");
            yield return Look(pc, new Vector3(43.4f, 1.75f, 219.4f), 3.0f);    // estante: garrafas A/B/C
            Mark("BAR_ENGRADADO_BALCAO");
            yield return Look(pc, new Vector3(44.0f, 0.25f, 222.2f), 2.4f);    // engradado amarelo atrás do balcão
            yield return Walk(pc, new[] { new Vector3(50.3f, 0, 219.0f), new Vector3(52.4f, 0, 219.6f) }, 10f);
            Mark("BAR_SINUCA");
            yield return Look(pc, new Vector3(54.0f, 0.80f, 219.8f), 3.0f);    // bolas de sinuca
            Mark("BAR_ENGRADADO_FUNDO");
            yield return Look(pc, new Vector3(56.45f, 0.45f, 224.5f), 2.4f);   // engradado amarelo no fundo

            // FERRO-VELHO
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(0.2f);
            Pacify();
            FillLight(pc);   // SÓ NA GRAVAÇÃO: o pátio à noite fica escuro demais para ver as peças
            Teleport(pc, new Vector3(50.0f, 0.02f, 268.6f), 0f, 14f);
            Mark("BALANCA");
            yield return Look(pc, new Vector3(50.0f, 0.0f, 277.0f), 2.6f);     // balança rodoviária
            Teleport(pc, new Vector3(50.0f, 0.02f, 291.5f), 0f, -8f);
            Pacify();
            Mark("MONTE");
            yield return Look(pc, new Vector3(49.5f, 2.4f, 305.5f), 3.0f);     // monte de sucata
            Teleport(pc, new Vector3(34.3f, 0.02f, 274.9f), -60f, 22f);
            Pacify();
            Mark("RODAS");
            yield return Look(pc, new Vector3(31.6f, 0.35f, 276.6f), 3.0f);    // pilha de rodas
            // labirinto: fileiras montadas com as pilhas de prensados
            Teleport(pc, new Vector3(72.6f, 0.02f, 267.0f), 0f, 0f);
            Pacify();
            Mark("LABIRINTO");
            yield return Walk(pc, new[] { new Vector3(72.6f, 0, 282.2f), new Vector3(78.3f, 0, 282.2f), new Vector3(78.3f, 0, 290.0f) }, 2f);
            Mark("PRENSADOS_C");
            yield return Look(pc, new Vector3(81.7f, 0.8f, 290.0f), 2.4f);     // pilha de prensados C (junto ao muro)
            // beco dos contêineres
            Teleport(pc, new Vector3(76.6f, 0.02f, 307.5f), 0f, -6f);
            Pacify();
            Mark("CONTEINERES");
            yield return Walk(pc, new[] { new Vector3(76.6f, 0, 314.0f) }, -10f);
            yield return Look(pc, new Vector3(71.5f, 1.4f, 318.5f), 2.0f);     // contêiner 40'
            yield return Look(pc, new Vector3(81.5f, 3.9f, 317.0f), 2.2f);     // contêiner C, empilhado
            // oficina: gaiola de botijões
            Teleport(pc, new Vector3(22.4f, 0.02f, 304.3f), -90f, 6f);
            Pacify();
            Mark("GAIOLA");
            yield return Look(pc, new Vector3(18.7f, 0.95f, 304.3f), 2.8f);
            // baias de triagem
            Teleport(pc, new Vector3(29.5f, 0.02f, 312.5f), -90f, 6f);
            Pacify();
            Mark("BAIAS");
            yield return Look(pc, new Vector3(20.7f, 0.7f, 311.0f), 1.9f);     // ferro
            yield return Look(pc, new Vector3(20.7f, 0.7f, 317.0f), 1.9f);     // alumínio
            Teleport(pc, new Vector3(29.5f, 0.02f, 325.5f), -90f, 6f);
            Pacify();
            yield return Look(pc, new Vector3(20.7f, 0.6f, 323.0f), 1.9f);     // cobre
            yield return Look(pc, new Vector3(20.7f, 0.7f, 329.0f), 1.9f);     // mista
            // expedição: porta-palete B
            Teleport(pc, new Vector3(60.5f, 0.02f, 330.0f), 20f, 0f);
            Pacify();
            Mark("PORTA_PALETE");
            yield return Look(pc, new Vector3(67.15f, 1.5f, 336.55f), 2.6f);
            yield return Look(pc, new Vector3(50.0f, 2.5f, 306.0f), 2.2f);     // de volta: o monte
            Mark("FIM");
            rec.FinishEarly();
        }

        /// <summary>Luz de preenchimento presa à câmera, só durante a gravação (não existe no jogo).</summary>
        private static void FillLight(PlayerController pc)
        {
            var cam = Camera.main != null ? Camera.main.transform : pc.transform;
            var go = new GameObject("LuzDeGravacao_SoNoVideo");
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0f, 0.4f, -0.3f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 16f; l.intensity = 3.2f; l.shadows = LightShadows.None;
            l.color = new Color(1.0f, 0.95f, 0.88f);
        }

        /// <summary>Lenin e captura desligados (o vídeo é do cenário).</summary>
        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor")
                    mb.enabled = false;
            }
            var lenin = GameObject.Find("Act7_LeninStalker");
            if (lenin != null) lenin.SetActive(false);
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
                    Pacify();
                    Vector3 to = p - pc.transform.position; to.y = 0f;
                    if (to.magnitude < 0.4f) break;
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
