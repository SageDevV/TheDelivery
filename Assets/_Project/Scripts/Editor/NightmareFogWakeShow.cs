using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.FX;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "fogwake" (2026-12-18, branch neblina-volumetrica): vídeo do RASTRO na névoa rastejante — a névoa reage a quem passa
    /// (<see cref="FogWakeField"/>). Câmera de fora atrás da Clear SEM e COM reação, câmera parada de lado vendo-a passar e a
    /// esteira atrás, primeira pessoa olhando os pés e, por fim, ela para, vira e olha o rastro se fechando. Nas câmeras de
    /// fora o corpo de primeira pessoa (sem cabeça) some e o modelo de sombra (com cabeça) aparece. Diretor parado.
    /// Marcador: "120 Assets/Scenes/Nightmare.unity fogwake".
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareFogWakeShow
    {
        private const float X = 106.68f, Y = 180.9f;

        static NightmareFogWakeShow() => GameScreenshotTool.PlayReady += OnPlayReady;

        private static void OnPlayReady(string prep)
        {
            if (prep != "fogwake") return;
            double at = EditorApplication.timeSinceStartup + 1.0;
            void Wait()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Wait; return; }
                if (EditorApplication.timeSinceStartup < at) return;
                EditorApplication.update -= Wait;
                var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
                Object.DontDestroyOnLoad(rec.gameObject);
                rec.RenderActiveCamera = true;
                rec.RenderSize = new Vector2Int(1600, 900);
                rec.StartCoroutine(Show(rec));
            }
            EditorApplication.update += Wait;
        }

        private static void Mark(string what) => Debug.Log($"[NightmareFogWakeShow] {Time.time:0.0} {what}");

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            var log = new StringBuilder();
            var director = Object.FindAnyObjectByType<NightmareDirector>();
            if (director != null) director.StopAllCoroutines();
            var player = Object.FindAnyObjectByType<PlayerController>();
            var field = Object.FindAnyObjectByType<FogWakeField>();
            if (player == null) { Debug.LogWarning("[NightmareFogWakeShow] sem jogador"); yield break; }
            if (field == null) Debug.LogWarning("[NightmareFogWakeShow] sem FogWakeField na cena (rode o setup da neblina)");
            log.AppendLine($"fonte na Clear: {player.GetComponent<FogWakeSource>() != null}, campo: {field != null}");

            // câmera de fora (mesmos ajustes da câmera do jogador, depth maior: o gravador pega a de maior depth)
            var pcam = player.GetComponentInChildren<Camera>();
            var ext = new GameObject("FogWakeExtCam").AddComponent<Camera>();
            if (pcam != null) { ext.CopyFrom(pcam); ext.depth = pcam.depth + 10f; }
            ext.fieldOfView = 55f; ext.nearClipPlane = 0.05f;
            var extData = ext.GetUniversalAdditionalCameraData();
            extData.renderPostProcessing = true;
            if (pcam != null) extData.antialiasing = pcam.GetUniversalAdditionalCameraData().antialiasing;
            ext.enabled = false;

            var body = player.GetComponentInChildren<FirstPersonBody>(true);
            var bodyR = body != null && body.BodyAnimator != null ? body.BodyAnimator.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            var shadowR = body != null && body.ShadowAnimator != null ? body.ShadowAnimator.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            void Outside(bool on)
            {
                ext.enabled = on;
                foreach (var r in bodyR) r.forceRenderingOff = on;
                foreach (var r in shadowR) r.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            }
            void Wake(bool on) { if (field != null) { field.Clear(); field.enabled = on; } }

            Place(player, 828f, 0f);
            Wake(false);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(60f, 24, true);
            float t0 = Time.time;
            void Log(string what) { log.AppendLine($"{Time.time - t0:0.00} {what}"); Mark(what); }

            // 1) do alto, atrás dela — SEM e COM reação, mesmo trajeto (de cima o corredor aberto aparece inteiro)
            foreach (bool on in new[] { false, true })
            {
                Place(player, 828f, 0f);
                Wake(on);
                Outside(true);
                Log(on ? "COM alto" : "SEM alto");
                yield return Walk(player, 5.5f, 0f, () => ChaseHigh(ext, player));
            }
            // 1b) atrás dela, na altura do ombro
            Place(player, 818f, 0f);
            Wake(true);
            Log("COM atras");
            yield return Walk(player, 5.0f, 0f, () => Chase(ext, player));

            // 2) câmera parada encostada na parede: ela vem, passa e a câmera acompanha a esteira atrás dela
            Place(player, 812f, 0f);
            Wake(true);
            var camPos = new Vector3(105.55f, Y + 1.45f, 805.5f);
            Log("COM lateral");
            yield return Walk(player, 6.5f, 0f, () =>
            {
                Vector3 look = player.transform.position + Vector3.up * 0.55f;
                ext.transform.position = camPos;
                var want = Quaternion.LookRotation(look - camPos);
                ext.transform.rotation = Quaternion.Slerp(ext.transform.rotation, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            }, snapFirst: () => ext.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(player.transform.position + Vector3.up * 0.55f - camPos)));
            Outside(false);

            // 3) primeira pessoa olhando os pés
            Place(player, 790f, 48f);
            Wake(true);
            Log("COM pes");
            yield return Walk(player, 4.5f, 48f, null);

            // 4) anda, para, vira e olha o rastro se fechando
            Place(player, 776f, 14f);
            Wake(true);
            Log("COM vira");
            yield return Walk(player, 3.6f, 14f, null);
            float yaw0 = player.transform.eulerAngles.y, tt = 0f;
            while (tt < 1.6f)
            {
                tt += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, tt / 1.6f);
                player.transform.rotation = Quaternion.Euler(0f, yaw0 + 180f * k, 0f);
                Pitch(player, Mathf.Lerp(14f, 24f, k));
                yield return null;
            }
            Log("COM rastro");
            yield return Hold(player, 4.5f, 26f);

            Log("FIM");
            rec.FinishEarly();
            Object.Destroy(ext.gameObject);
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
        }

        // bem alto (perto do teto) e atrás, olhando para baixo: o rastro inteiro no chão entre a câmera e ela
        private static void ChaseHigh(Camera cam, PlayerController p)
        {
            Vector3 f = p.transform.forward; f.y = 0f; f.Normalize();
            Vector3 feet = p.transform.position;
            cam.transform.position = feet - f * 3.4f + Vector3.up * 4.6f;
            cam.transform.rotation = Quaternion.LookRotation(feet + f * 0.6f - cam.transform.position);
        }

        // terceira pessoa atrás e acima, olhando um pouco à frente dos pés dela
        private static void Chase(Camera cam, PlayerController p)
        {
            Vector3 f = p.transform.forward; f.y = 0f; f.Normalize();
            Vector3 feet = p.transform.position;
            cam.transform.position = feet - f * 3.1f + Vector3.up * 1.85f + p.transform.right * 0.35f;
            cam.transform.rotation = Quaternion.LookRotation(feet + f * 1.6f + Vector3.up * 0.35f - cam.transform.position);
        }

        private static void Place(PlayerController p, float z, float pitch)
        {
            var cc = p.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            p.transform.position = new Vector3(X, Y, z);
            p.transform.rotation = Quaternion.LookRotation(Vector3.back);
            if (cc != null) cc.enabled = true;
            Pitch(p, pitch);
        }

        private static void Pitch(PlayerController p, float pitch)
        {
            p.SyncCameraState(pitch, p.EyeHeight);
            if (p.CameraHolder != null) p.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private static IEnumerator Hold(PlayerController p, float secs, float pitch)
        {
            float t0 = Time.time;
            while (Time.time - t0 < secs)
            {
                p.CanMove = false;
                p.ScriptedMove = Vector2.zero;
                Pitch(p, Mathf.MoveTowards(p.Pitch, pitch, 30f * Time.deltaTime));
                yield return null;
            }
        }

        private static IEnumerator Walk(PlayerController p, float secs, float pitch, System.Action each, System.Action snapFirst = null)
        {
            float t0 = Time.time;
            snapFirst?.Invoke();
            if (snapFirst == null) each?.Invoke();
            while (Time.time - t0 < secs)
            {
                p.CanMove = false;
                p.ScriptedMove = new Vector2(0f, 1f);
                Pitch(p, Mathf.MoveTowards(p.Pitch, pitch, 40f * Time.deltaTime));
                yield return null;
                each?.Invoke();
            }
            p.ScriptedMove = Vector2.zero;
        }
    }
}
