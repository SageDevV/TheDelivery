using System.Collections;
using TheDelivery.AI;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo dos móveis da delegacia refeitos na Meshy (2026-12-18, "act7delegaciaprops"): Registro de Ocorrências
    /// (mesas, cadeiras, monitores, objetos de mesa, arquivos), sala do Delegado, celas (beliches), vestiário
    /// (armários, banco), arsenal (arquivos), calhas fluorescentes e o saguão (balcão, longarinas, arquivo), terminando
    /// agachada atrás do balcão (esconderijo). Beat PrecinctLobby (luzes acesas, policial no balcão), Lenin desligado.
    /// Temp/GameScreenshot.pending: "260 Assets/Scenes/Finale.unity act7delegaciaprops" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7PrecinctPropsShow
    {
        private const float Y = 0.52f;   // piso acabado da delegacia (0,50) + folga

        static Act7PrecinctPropsShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7delegaciaprops" && prep != "act7bebedouro") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(prep == "act7bebedouro" ? ShowCooler(rec) : Show(rec));
        }

        private static void Mark(string what) => Debug.Log($"[Act7PrecinctPropsShow] {Time.time:0.0} {what}");

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7PrecinctPropsShow] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(1.0f);
            Pacify();

            // REGISTRO DE OCORRÊNCIAS: do canto nordeste, vê as cadeiras por trás e as telas dos monitores
            Teleport(pc, new Vector3(42.6f, Y, 420.3f), -140f, 8f);
            yield return new WaitForSeconds(0.6f);
            rec.Begin(100f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.4f);
            Mark("REGISTRO");
            yield return Look(pc, new Vector3(41.8f, 1.05f, 417.7f), 3.0f);
            yield return Look(pc, new Vector3(38.7f, 1.05f, 414.8f), 2.6f);
            yield return Look(pc, new Vector3(36.9f, 0.95f, 413.65f), 2.2f);   // arquivos de aço na parede oeste

            // SALA DO DELEGADO: mesa (esconderijo, original), cadeira, monitor, papéis, cadeiras de visita, arquivos
            Teleport(pc, new Vector3(57.3f, Y, 420.2f), 130f, 10f);
            Pacify();
            Mark("DELEGADO");
            yield return Look(pc, new Vector3(60.0f, 1.05f, 417.2f), 3.0f);
            yield return Look(pc, new Vector3(63.1f, 0.95f, 413.75f), 2.4f);

            // CARCERAGEM: dentro da cela 1 (aberta), o beliche de concreto
            Teleport(pc, new Vector3(39.4f, Y, 425.7f), -25f, 18f);
            Pacify();
            Mark("CELAS");
            yield return Look(pc, new Vector3(38.45f, 0.70f, 427.8f), 3.4f);

            // VESTIÁRIO: armários + banco
            Teleport(pc, new Vector3(55.6f, Y, 423.7f), -30f, 8f);
            Pacify();
            Mark("VESTIARIO");
            yield return Look(pc, new Vector3(53.8f, 1.15f, 427.7f), 3.0f);
            yield return Look(pc, new Vector3(52.1f, 1.15f, 425.4f), 2.2f);

            // ARSENAL: arquivos ao lado do armário de armas
            Teleport(pc, new Vector3(61.4f, Y, 424.0f), -20f, 10f);
            Pacify();
            Mark("ARSENAL");
            yield return Look(pc, new Vector3(60.15f, 0.9f, 427.9f), 2.4f);

            // CORREDOR: calhas fluorescentes
            Teleport(pc, new Vector3(44.3f, Y, 422.0f), 90f, -30f);
            Pacify();
            Mark("CALHAS");
            yield return Look(pc, new Vector3(45.5f, 3.30f, 422.0f), 2.4f);

            // SAGUÃO (ala oeste, fora da antessala): longarinas, calha, balcão com o policial, monitor e papéis
            Teleport(pc, new Vector3(46.2f, Y, 415.9f), 180f, 15f);
            Pacify();
            Mark("SAGUAO");
            yield return Look(pc, new Vector3(45.5f, 0.75f, 413.1f), 2.4f);
            yield return Look(pc, new Vector3(44.6f, 0.75f, 419.4f), 2.2f);
            yield return Look(pc, new Vector3(47.3f, 3.35f, 416.9f), 2.0f);
            yield return Look(pc, new Vector3(50.3f, 1.35f, 418.3f), 3.0f);
            yield return Walk(pc, new[] { new Vector3(53.4f, 0f, 416.3f) }, 10f);
            yield return Look(pc, new Vector3(54.5f, 0.75f, 413.1f), 2.0f);
            yield return Look(pc, new Vector3(52.6f, 1.10f, 420.4f), 2.0f);

            // atrás do balcão: o esconderijo "Agachar atrás do balcão" continua funcionando
            yield return Walk(pc, new[] { new Vector3(52.5f, 0f, 419.3f) }, 12f);
            yield return Look(pc, new Vector3(50.4f, 1.0f, 418.5f), 1.6f);
            Mark("ESCONDE_BALCAO");
            var host = GameObject.Find("Esconderijo_Balcao");
            var hs = host != null ? host.GetComponentInChildren<HideSpot>() : null;
            if (hs != null) hs.Interact(null);
            else Debug.LogWarning("[Act7PrecinctPropsShow] esconderijo do balcão não encontrado");
            yield return new WaitForSeconds(4.5f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// <summary>
        /// 2026-12-18 ("act7bebedouro", "120 Assets/Scenes/Finale.unity act7bebedouro"): o bebedouro de garrafão da Meshy
        /// que substituiu o filtro de barro no saguão — de longe, de perto (torneiras, garrafão) e passando pela porta
        /// do Delegado ao lado (a passagem continua livre).
        /// </summary>
        private static IEnumerator ShowCooler(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7PrecinctPropsShow] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(1.0f);
            Pacify();

            Vector3 cooler = new Vector3(55.70f, 1.05f, 415.6f);
            Teleport(pc, new Vector3(51.6f, Y, 416.9f), 100f, 6f);
            yield return new WaitForSeconds(0.6f);
            rec.Begin(60f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.4f);
            Mark("SAGUAO_LONGE");
            yield return Look(pc, cooler, 3.0f);
            Mark("PERTO");
            // a ~2 m: o bebedouro inteiro (garrafão, torneiras, bandeja) — mais perto a câmera corta as torneiras
            yield return Walk(pc, new[] { new Vector3(53.75f, 0f, 415.75f) }, 12f);
            yield return Look(pc, cooler + new Vector3(0f, 0.15f, 0f), 3.4f);
            // de lado (diagonal norte): encostado na parede, ao lado da porta (teleporte: andar tão perto dá voltas)
            Teleport(pc, new Vector3(54.05f, Y, 416.95f), 125f, 14f);
            yield return Look(pc, cooler + new Vector3(0f, 0.05f, 0f), 2.8f);
            Mark("PORTA");
            yield return Walk(pc, new[] { new Vector3(55.1f, 0f, 417.0f), new Vector3(57.0f, 0f, 417.0f) }, 8f);
            yield return Look(pc, new Vector3(60.0f, 1.05f, 417.2f), 1.2f);
            Teleport(pc, new Vector3(54.3f, Y, 417.3f), 150f, 10f);
            Mark("VOLTA");
            yield return Look(pc, cooler, 2.6f);
            Mark("FIM");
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
            if (pc.CameraHolder != null) pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private static IEnumerator Walk(PlayerController pc, Vector3[] pts, float pitch)
        {
            foreach (var p in pts)
            {
                float t0 = Time.time;
                while (Time.time - t0 < 12f)
                {
                    pc.CanMove = false;
                    Pacify();
                    Vector3 to = p - pc.transform.position; to.y = 0f;
                    if (to.magnitude < 0.35f) break;
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 140f * Time.deltaTime);
                    pc.ScriptedMove = new Vector2(0f, 1f);
                    float wp = Mathf.MoveTowards(pc.Pitch, pitch, 70f * Time.deltaTime);
                    pc.SyncCameraState(wp, pc.EyeHeight);
                    if (pc.CameraHolder != null) pc.CameraHolder.localRotation = Quaternion.Euler(wp, 0f, 0f);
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
                // 2026-12-18: com CanMove = false o PlayerController não reaplica a câmera — inclina o CameraHolder aqui
                float p = Mathf.MoveTowards(pc.Pitch, pitch, 70f * Time.deltaTime);
                pc.SyncCameraState(p, pc.EyeHeight);
                if (pc.CameraHolder != null) pc.CameraHolder.localRotation = Quaternion.Euler(p, 0f, 0f);
                yield return null;
            }
        }
    }
}
