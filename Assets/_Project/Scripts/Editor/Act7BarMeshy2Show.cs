using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo do 2º lote do bar do Cortiço na Meshy (2026-12-19, "act7barmeshy2"): balcão e armário de pia (imagem→3D),
    /// chopeira, balde de gelo, ventilador de teto girando, geladeira, mesa e cadeiras de plástico,
    /// cadeira caída, engradados verdes e fliperama. Mesmo esquema do act7barmeshy (beat SlumAlleyPower, isqueiro aceso,
    /// Lenin desligado, luz de preenchimento só na gravação).
    /// Temp/GameScreenshot.pending: "140 Assets/Scenes/Finale.unity act7barmeshy2" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7BarMeshy2Show
    {
        static Act7BarMeshy2Show() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7barmeshy2") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(Show(rec));
        }

        private static void Mark(string what) => Debug.Log($"[Act7BarMeshy2Show] {Time.time:0.0} {what}");

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7BarMeshy2Show] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            var lighter = Object.FindAnyObjectByType<Act7Lighter>();
            if (lighter != null && !lighter.On) lighter.Toggle();
            FillLight(pc);

            // BALCÃO visto da entrada
            Teleport(pc, new Vector3(50.0f, 0.02f, 215.3f), -60f, 6f);
            yield return new WaitForSeconds(0.6f);
            rec.Begin(110f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.4f);
            Mark("BALCAO");
            yield return Look(pc, new Vector3(45.5f, 0.7f, 219.5f), 3.4f);
            yield return Walk(pc, new[] { new Vector3(47.9f, 0f, 216.9f) }, 10f);
            Mark("CHOPEIRA");
            yield return Look(pc, new Vector3(45.43f, 1.3f, 220.45f), 2.6f);     // chopeira
            Mark("BALDE");
            yield return Look(pc, new Vector3(45.5f, 1.2f, 221.85f), 2.4f);      // balde de gelo no balcão
            Mark("VENTILADOR_TETO");
            yield return Look(pc, new Vector3(50.0f, 3.75f, 219.6f), 3.2f);      // ventilador de teto (pás giram)

            // GELADEIRA de frente, depois por trás do balcão: armário de pia e o lado do atendente
            yield return Walk(pc, new[] { new Vector3(47.0f, 0f, 223.0f) }, 8f);
            Mark("GELADEIRA");
            yield return Look(pc, new Vector3(44.4f, 0.95f, 223.2f), 3.2f);
            yield return Walk(pc, new[] { new Vector3(45.0f, 0f, 222.6f), new Vector3(44.45f, 0f, 221.7f) }, 8f);
            Mark("ARMARIO");
            yield return Look(pc, new Vector3(43.5f, 0.6f, 219.6f), 3.0f);       // armário de pia
            Mark("BALCAO_ATRAS");
            yield return Look(pc, new Vector3(45.45f, 0.7f, 218.4f), 2.6f);      // balcão pelo lado do atendente
            yield return Walk(pc, new[] { new Vector3(45.0f, 0f, 222.6f), new Vector3(47.5f, 0f, 222.5f), new Vector3(50.3f, 0f, 221.4f) }, 8f);

            // FUNDOS: mesa de plástico, cadeira caída, engradados verdes
            Mark("MESA_PLASTICO");
            yield return Look(pc, new Vector3(52.5f, 0.45f, 223.4f), 3.0f);
            Mark("CADEIRA_CAIDA");
            yield return Look(pc, new Vector3(51.6f, 0.2f, 221.7f), 2.6f);
            Mark("ENGRADADOS");
            yield return Look(pc, new Vector3(55.92f, 0.5f, 224.55f), 2.6f);

            // FLIPERAMA
            yield return Walk(pc, new[] { new Vector3(50.6f, 0f, 217.7f), new Vector3(52.2f, 0f, 217.8f), new Vector3(53.4f, 0f, 217.8f) }, 8f);
            Mark("FLIPERAMA");
            yield return Look(pc, new Vector3(56.0f, 1.2f, 215.7f), 3.2f);
            yield return Look(pc, new Vector3(45.5f, 1.0f, 219.5f), 2.6f);       // volta ao balcão
            Mark("FIM");
            rec.FinishEarly();
        }

        private static void FillLight(PlayerController pc)
        {
            var cam = Camera.main != null ? Camera.main.transform : pc.transform;
            var go = new GameObject("LuzDeGravacao_SoNoVideo");
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0f, 0.7f, -0.8f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 12f; l.intensity = 1.1f; l.shadows = LightShadows.None;
            l.color = new Color(1.0f, 0.95f, 0.88f);
        }

        /// <summary>Lenin, captura e pavor desligados (o vídeo é do cenário).</summary>
        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor" || n == "Act7KillerDread")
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
                float p = Mathf.MoveTowards(pc.Pitch, pitch, 70f * Time.deltaTime);
                pc.SyncCameraState(p, pc.EyeHeight);
                if (pc.CameraHolder != null) pc.CameraHolder.localRotation = Quaternion.Euler(p, 0f, 0f);
                yield return null;
            }
        }
    }
}
