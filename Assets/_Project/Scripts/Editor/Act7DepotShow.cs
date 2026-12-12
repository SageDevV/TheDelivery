using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo do ferro-velho (2026-12-10; nível 2 em 2026-12-11, "act7depotshow"): monte + guindaste, labirinto de prensados, beco dos contêineres e abrigo, cercas, oficina, baias de triagem,
    /// caçambas e fila de desmonte, prensados, contêineres e expedição até o portão 0413. Lenin desligado durante a gravação.
    /// Temp/GameScreenshot.pending: "100 Assets/Scenes/Finale.unity act7depotshow" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7DepotShow
    {
        static Act7DepotShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7depotshow") return;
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
            if (dir == null || pc == null) { Debug.LogWarning("[Act7DepotShow] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(1.0f);
            Pacify();

            Teleport(pc, new Vector3(50.0f, 0.02f, 264.6f), 0f, -2f);
            yield return new WaitForSeconds(0.5f);
            rec.Begin(110f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.4f);

            // ENTRADA: o monte de sucata e o guindaste tapam a reta até o portão
            yield return Look(pc, new Vector3(50.0f, 3.0f, 305.0f), 2.6f);     // monte + guindaste (marco do pátio)
            yield return Look(pc, new Vector3(18.5f, 3.0f, 271.0f), 1.8f);     // letreiro principal no muro oeste
            yield return Look(pc, new Vector3(30.0f, 0.8f, 274.0f), 2.0f);     // bolsão sudoeste: motores, rodas, radiadores
            yield return Look(pc, new Vector3(37.2f, 0.9f, 267.2f), 1.6f);     // carroça de catador
            yield return Walk(pc, new[] { new Vector3(50.0f, 0, 271.0f) }, 6f);
            yield return Look(pc, new Vector3(55.6f, 1.6f, 276.0f), 1.6f);     // guarita da balança + LED
            yield return Look(pc, new Vector3(66.0f, 1.4f, 282.0f), 2.0f);     // entrada do labirinto de prensados
            // LABIRINTO DE PRENSADOS
            Teleport(pc, new Vector3(72.6f, 0.02f, 267.0f), 0f, 0f);
            Pacify();
            yield return Walk(pc, new[] { new Vector3(72.6f, 0, 282.2f), new Vector3(78.3f, 0, 282.2f), new Vector3(78.3f, 0, 294.0f) }, 2f);
            yield return Look(pc, new Vector3(61.8f, 4.5f, 305.5f), 2.0f);     // guindaste por cima dos prensados
            // EM VOLTA DO MONTE (lado leste, por baixo da lança)
            Teleport(pc, new Vector3(57.6f, 0.02f, 296.0f), 0f, 0f);
            Pacify();
            yield return Walk(pc, new[] { new Vector3(57.6f, 0, 314.0f) }, -12f);
            yield return Look(pc, new Vector3(54.0f, 2.2f, 305.5f), 1.8f);     // ímã sobre o monte
            yield return Look(pc, new Vector3(61.5f, 0.8f, 320.4f), 1.8f);     // gaiola das baterias
            // BECO DOS CONTÊINERES + ABRIGO
            Teleport(pc, new Vector3(76.6f, 0.02f, 309.0f), 0f, 2f);
            Pacify();
            yield return Walk(pc, new[] { new Vector3(76.6f, 0, 324.5f) }, 2f);
            Teleport(pc, new Vector3(73.0f, 0.02f, 331.0f), 90f, 4f);
            Pacify();
            yield return Look(pc, new Vector3(78.0f, 1.0f, 331.0f), 1.6f);     // portas abertas do contêiner
            yield return Walk(pc, new[] { new Vector3(76.6f, 0, 331.2f) }, 14f);
            yield return Look(pc, new Vector3(78.45f, 0.6f, 331.75f), 2.0f);   // velas ainda acesas no caixote
            yield return Look(pc, new Vector3(80.0f, 0.4f, 330.4f), 2.0f);     // colchão atrás da lona
            // OFICINA (fusível) e laço pela cerca do bolsão
            Teleport(pc, new Vector3(38.0f, 0.02f, 294.5f), -90f, 2f);
            Pacify();
            yield return Look(pc, new Vector3(27.5f, 2.0f, 295.0f), 1.8f);     // ônibus sob a cobertura
            yield return Walk(pc, new[] { new Vector3(36.5f, 0, 287.5f), new Vector3(30.5f, 0, 286.5f), new Vector3(24.5f, 0, 285.6f), new Vector3(24.5f, 0, 280.5f) }, 4f);
            yield return Look(pc, new Vector3(27.0f, 0.6f, 270.5f), 1.6f);     // palete de motores
            // OESTE DO MONTE: passagem estreita entre o monte e os carros, até as baias
            Teleport(pc, new Vector3(43.0f, 0.02f, 296.5f), 0f, 0f);
            Pacify();
            yield return Walk(pc, new[] { new Vector3(42.4f, 0, 318.0f) }, 0f);
            yield return Look(pc, new Vector3(32.0f, 1.2f, 321.0f), 1.6f);     // cerca do corredor das baias
            Teleport(pc, new Vector3(29.5f, 0.02f, 312.5f), -90f, 6f);
            Pacify();
            yield return Look(pc, new Vector3(20.5f, 0.9f, 311.0f), 1.4f);     // ferro
            yield return Look(pc, new Vector3(20.5f, 0.9f, 317.0f), 1.4f);     // alumínio
            yield return Look(pc, new Vector3(24.6f, 0.4f, 319.1f), 1.4f);     // bobinas + bag de cobre
            // PORTÃO
            Teleport(pc, new Vector3(57.0f, 0.02f, 322.0f), -30f, 0f);
            Pacify();
            yield return Look(pc, new Vector3(65.6f, 1.6f, 336.5f), 1.6f);     // estantes + empilhadeira
            yield return Look(pc, new Vector3(50.0f, 2.0f, 337.5f), 1.8f);     // portão 0413
            yield return Look(pc, new Vector3(50.0f, 2.5f, 306.0f), 2.2f);     // olhar de volta: monte bloqueando a vista
            Debug.Log("[Act7DepotShow] fim");
            rec.FinishEarly();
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
