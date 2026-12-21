using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo das peças do bar do Cortiço refeitas na Meshy (2026-12-18, "act7barmeshy"): balcão, banquetas, caixa
    /// registradora, pendentes, armário de pia e fileira de garrafas B (por trás do balcão), luminária da sinuca,
    /// barris de chope, mesas e cadeiras de ferro e o ventilador de parede. Beat SlumAlleyPower, isqueiro aceso,
    /// Lenin desligado; luz de preenchimento presa à câmera SÓ NA GRAVAÇÃO (o bar fica no escuro).
    /// Temp/GameScreenshot.pending: "140 Assets/Scenes/Finale.unity act7barmeshy" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7BarMeshyShow
    {
        static Act7BarMeshyShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7barmeshy") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(Show(rec));
        }

        private static void Mark(string what) => Debug.Log($"[Act7BarMeshyShow] {Time.time:0.0} {what}");

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7BarMeshyShow] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            var lighter = Object.FindAnyObjectByType<Act7Lighter>();
            if (lighter != null && !lighter.On) lighter.Toggle();
            FillLight(pc);

            // BALCÃO visto da entrada: balcão inteiro, banquetas, pendentes
            Teleport(pc, new Vector3(50.0f, 0.02f, 215.3f), -60f, 6f);
            yield return new WaitForSeconds(0.6f);
            rec.Begin(110f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.4f);
            Mark("BALCAO");
            yield return Look(pc, new Vector3(45.5f, 0.9f, 219.5f), 3.2f);
            yield return Walk(pc, new[] { new Vector3(47.9f, 0f, 216.9f) }, 10f);
            Mark("CAIXA");
            yield return Look(pc, new Vector3(45.5f, 1.2f, 217.35f), 2.6f);      // caixa registradora
            Mark("BANQUETAS");
            yield return Look(pc, new Vector3(46.3f, 0.5f, 218.7f), 2.4f);       // banquetas
            yield return Look(pc, new Vector3(46.95f, 0.3f, 220.1f), 2.0f);      // a tombada
            Mark("PENDENTES");
            yield return Look(pc, new Vector3(45.6f, 3.0f, 219.5f), 2.6f);       // pendentes (aceso, queimado, aceso)

            // POR TRÁS DO BALCÃO: armário de pia, garrafas, o balcão do lado do atendente
            yield return Walk(pc, new[] { new Vector3(47.0f, 0f, 223.0f), new Vector3(44.45f, 0f, 222.7f), new Vector3(44.45f, 0f, 221.7f) }, 8f);
            Mark("ARMARIO");
            yield return Look(pc, new Vector3(43.5f, 0.7f, 219.6f), 2.8f);       // armário de pia
            Mark("GARRAFAS");
            yield return Look(pc, new Vector3(43.3f, 1.75f, 219.4f), 2.8f);      // estante: fileiras A, B, C
            Mark("BALCAO_ATRAS");
            yield return Look(pc, new Vector3(45.45f, 0.8f, 218.4f), 2.4f);      // balcão pelo lado do atendente
            yield return Walk(pc, new[] { new Vector3(44.45f, 0f, 222.7f), new Vector3(47.5f, 0f, 222.5f) }, 8f);
            Mark("BEBEDOURO");   // 2026-12-18: bebedouro de garrafão no lugar do filtro de barro, parede do fundo
            yield return Look(pc, new Vector3(45.9f, 0.85f, 224.5f), 3.4f);
            yield return Walk(pc, new[] { new Vector3(50.3f, 0f, 221.2f) }, 8f);

            // SINUCA, FUNDOS, MESAS, VENTILADOR
            Mark("SINUCA");
            yield return Look(pc, new Vector3(54.0f, 2.0f, 219.8f), 2.8f);       // luminária da sinuca
            Mark("BARRIS");
            yield return Look(pc, new Vector3(54.8f, 0.4f, 224.3f), 2.6f);       // barris de chope
            yield return Walk(pc, new[] { new Vector3(50.6f, 0f, 217.6f) }, 10f);
            Mark("MESA1");
            yield return Look(pc, new Vector3(52.45f, 0.5f, 216.0f), 3.0f);      // mesa de ferro + 3 cadeiras
            Mark("VENTILADOR");
            yield return Look(pc, new Vector3(52.8f, 2.5f, 214.4f), 2.6f);       // ventilador de parede
            Mark("MESA2");
            yield return Look(pc, new Vector3(47.55f, 0.5f, 215.25f), 2.8f);     // mesa da janela
            yield return Look(pc, new Vector3(45.5f, 1.0f, 219.5f), 2.4f);       // volta ao balcão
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
