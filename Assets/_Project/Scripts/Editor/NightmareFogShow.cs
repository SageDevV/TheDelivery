using System.Collections;
using System.IO;
using System.Text;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "nightmarefog" (2026-12-18, branch neblina-volumetrica): vídeo de TESTE da neblina volumétrica (URP Volumetric
    /// Fog, Cristian Qiu) no corredor do pesadelo. Antes/depois no spawn (plugin desligado → ligado), caminhada na zona 1, zona 2
    /// (portas 302, parede de cartazes), zona 3, olhar para o chão (a camada rasteira) e a beira. Diretor parado (sem
    /// rosnado nem criatura). Marcador: "200 Assets/Scenes/Nightmare.unity nightmarefog".
    /// Mundo: corredor em x 106,7, piso y 180,8, de z 835 (spawn) a z 316 (beira).
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareFogShow
    {
        private const float X = 106.68f, Y = 180.9f;

        static NightmareFogShow() => GameScreenshotTool.PlayReady += OnPlayReady;

        private static void OnPlayReady(string prep)
        {
            if (prep != "nightmarefog") return;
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

        private static void Mark(string what) => Debug.Log($"[NightmareFogShow] {Time.time:0.0} {what}");

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            var log = new StringBuilder();
            var director = Object.FindFirstObjectByType<NightmareDirector>();
            if (director != null) director.StopAllCoroutines();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var fog = GameObject.Find("NightmareVolumetricFog");
            if (player == null) { Debug.LogWarning("[NightmareFogShow] sem jogador"); yield break; }
            if (fog == null) Debug.LogWarning("[NightmareFogShow] sem o Volume NightmareVolumetricFog na cena");
            // a neblina de partículas antiga fica desativada na cena; aqui ela é ligada desde o início (simulando o
            // tempo todo) e só a RENDERIZAÇÃO alterna: no SEM ela aparece, no COM some — antes/depois fiel
            var oldFog = Object.FindObjectsByType<TheDelivery.FX.DreamFog>(FindObjectsInactive.Include);
            foreach (var o in oldFog) o.gameObject.SetActive(true);
            // névoa de distância: a ORIGINAL (azul-escura, Exp² 0,041) no SEM; a da cena (cinza, mais densa) no COM
            Color newFogColor = RenderSettings.fogColor; float newFogDensity = RenderSettings.fogDensity;
            void Old(bool on)
            {
                foreach (var o in oldFog) foreach (var r in o.GetComponentsInChildren<ParticleSystemRenderer>(true)) r.enabled = on;
                RenderSettings.fogColor = on ? new Color(0.0014844656f, 0f, 0.2f) : newFogColor;
                RenderSettings.fogDensity = on ? 0.041f : newFogDensity;
            }

            // em cada ponto: plugin DESLIGADO (só a névoa de distância e a neblina onírica de partículas que já
            // existiam) e depois LIGADO, no mesmo enquadramento; o log guarda os tempos (desde o início da gravação)
            Place(player, 833f, 700f, 0f, 2f);
            if (fog != null) fog.SetActive(false); Old(true);
            yield return new WaitForSeconds(0.6f);
            rec.Begin(80f, 24, true);
            float t0 = Time.time;
            IEnumerator Spot(string label, float z, float lz, float lx, float pitch, float off, float on)
            {
                Place(player, z, lz, lx, pitch);
                if (fog != null) fog.SetActive(false); Old(true);
                log.AppendLine($"{Time.time - t0:0.00} OFF {label}"); Mark("OFF " + label);
                yield return Hold(player, off, pitch);
                if (fog != null) fog.SetActive(true); Old(false);
                log.AppendLine($"{Time.time - t0:0.00} ON {label}"); Mark("ON " + label);
                yield return Hold(player, on, pitch);
            }
            yield return Spot("spawn", 833f, 700f, 0f, 2f, 2.2f, 3.2f);
            // zona 1: caminhando com o plugin ligado — a névoa fica no lugar e ela atravessa
            log.AppendLine($"{Time.time - t0:0.00} ON zona1_andando"); Mark("ON zona1_andando");
            yield return Walk(player, 4.2f, 14f);
            yield return Spot("zona2", 735f, 650f, 0f, 2f, 2.0f, 3.0f);
            yield return Spot("cartazes", 579f, 573f, 1.6f, 6f, 2.0f, 2.8f);
            yield return Spot("zona3", 470f, 380f, 0f, -2f, 2.0f, 3.0f);
            yield return Spot("chao", 733f, 650f, 0f, 26f, 1.8f, 3.2f);
            yield return Spot("beira", 326f, 300f, 0f, 14f, 2.2f, 3.2f);
            log.AppendLine($"{Time.time - t0:0.00} FIM"); Mark("FIM");
            rec.FinishEarly();
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
        }

        private static void Place(PlayerController p, float z, float lz, float lx, float pitch)
        {
            var cc = p.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            p.transform.position = new Vector3(X, Y, z);
            p.transform.rotation = Quaternion.LookRotation(new Vector3(lx, 0f, lz - z));
            if (cc != null) cc.enabled = true;
            Pitch(p, pitch);
        }

        // com CanMove = false o PlayerController não reaplica a câmera: inclina o CameraHolder direto
        private static void Pitch(PlayerController p, float pitch)
        {
            p.SyncCameraState(pitch, p.EyeHeight);
            if (p.CameraHolder != null) p.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private static IEnumerator Hold(PlayerController p, float secs, float pitch)
        {
            float t0 = Time.time, start = p.Pitch;
            while (Time.time - t0 < secs)
            {
                p.CanMove = false;
                p.ScriptedMove = Vector2.zero;
                Pitch(p, Mathf.MoveTowards(p.Pitch, pitch, 40f * Time.deltaTime));
                yield return null;
            }
        }

        private static IEnumerator Walk(PlayerController p, float secs, float pitch)
        {
            float t0 = Time.time;
            while (Time.time - t0 < secs)
            {
                p.CanMove = false;
                p.ScriptedMove = new Vector2(0f, 1f);
                Pitch(p, Mathf.MoveTowards(p.Pitch, pitch, 40f * Time.deltaTime));
                yield return null;
            }
            p.ScriptedMove = Vector2.zero;
        }
    }
}
