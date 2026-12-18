using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TheDelivery.FX;
using TheDelivery.Player;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "clearidle" (2026-12-17): prova do idle novo da Clear (ClearBreathingIdle = Breathing Idle do vizinho do
    /// Ato 3, ver <see cref="ClearIdleRetarget"/>). Na calçada da rua A, de dia, a Clear (Prefabs/Clear.prefab)
    /// e o vizinho (Animation/BreathingIdle.fbx + Neighbor.controller) lado a lado, os dois idles começando no
    /// mesmo quadro: 0–9 s de frente, 9–16 s em 3/4, 16–24 s só a Clear com a câmera dando a volta, 24–32 s
    /// ela anda e para (andar → idle). Luz neutra só na gravação (a rua é autorada em pôr do sol vermelho). Play: "300 Assets/Scenes/Road.unity clearidle". 4 s de aquecimento.
    /// </summary>
    [InitializeOnLoad]
    public static class ClearIdleFilm
    {
        private const float Warmup = 4f;
        private const float Length = 32f;
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;

        static ClearIdleFilm() => GameScreenshotTool.PlayReady += OnPlayReady;

        private static void OnPlayReady(string prep)
        {
            if (prep != "clearidle") return;
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                var player = Object.FindAnyObjectByType<PlayerController>();
                if (player == null || Camera.main == null) return;
                EditorApplication.update -= Tick;
                var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
                Object.DontDestroyOnLoad(rec.gameObject);
                rec.Begin(Warmup + Length + 1f, 24, true);
                rec.StartCoroutine(Film(player));
            }
            EditorApplication.update += Tick;
        }

        private static IEnumerator Film(PlayerController player)
        {
            var log = new StringBuilder();
            float t0 = Time.time;
            void Ev(string s) { log.AppendLine($"{Time.time - t0:0.0}  {s}"); Debug.Log($"[ClearIdleFilm] {Time.time - t0:0.0}s {s}"); }
            float T() => Time.time - t0 - Warmup;

            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(240f, 0.5f, 300f), Quaternion.identity);
            if (cc != null) cc.enabled = true;

            Camera gameCam = Camera.main;
            var camGo = new GameObject("ClearIdleCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(gameCam);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = Mathf.Max(gameCam.farClipPlane, 600f);
            var src = gameCam.GetUniversalAdditionalCameraData();
            var dst = cam.GetUniversalAdditionalCameraData();
            dst.renderPostProcessing = src.renderPostProcessing;
            dst.antialiasing = src.antialiasing;
            dst.volumeLayerMask = src.volumeLayerMask;
            dst.volumeTrigger = camGo.transform;
            cam.depth = gameCam.depth + 10f;
            foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude)) l.enabled = false;
            camGo.AddComponent<AudioListener>();
            gameCam.enabled = false;
            camGo.tag = "MainCamera";
            var host = Object.FindAnyObjectByType<DemoFrameRecorder>();
            host.RenderCamera = cam;

            var nightfall = Object.FindAnyObjectByType<NightfallController>();
            MethodInfo apply = typeof(NightfallController).GetMethod("Apply", F);
            Light sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).FirstOrDefault(l => l.type == LightType.Directional && l.name.Contains("Sun"));
            bool filming = true;
            IEnumerator Upkeep()
            {
                while (filming)
                {
                    foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                        if (cv.renderMode == RenderMode.ScreenSpaceOverlay && cv.enabled) cv.enabled = false;
                    if (nightfall != null)
                    {
                        if (nightfall.IsRunning) nightfall.Stop();
                        apply?.Invoke(nightfall, new object[] { 0.20f });
                    }
                    // SÓ NA GRAVAÇÃO: a rua do Interlúdio é autorada num pôr do sol vermelho (sol 1,0/0,16/0,01 e névoa
                    // vermelha) — luz neutra aqui para o movimento dos dois idles ficar legível. A cena não muda.
                    if (sun != null) { sun.color = new Color(1f, 0.95f, 0.88f); sun.intensity = 1.6f; }
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(0.50f, 0.50f, 0.53f);
                    RenderSettings.fogColor = new Color(0.72f, 0.74f, 0.78f);
                    yield return null;
                }
            }
            host.StartCoroutine(Upkeep());

            Vector3 Ground(Vector3 p)
            {
                if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
                return p;
            }
            Vector3 clearPos = Ground(new Vector3(258.0f, 0f, 226f));
            Vector3 neighborPos = Ground(new Vector3(259.3f, 0f, 226f));

            var clear = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Clear.prefab"), clearPos, Quaternion.identity);
            clear.name = "Clear (idle)";
            var anim = clear.GetComponent<Animator>();

            var neighborModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Animation/BreathingIdle.fbx");
            var neighbor = Object.Instantiate(neighborModel, neighborPos, Quaternion.identity);
            neighbor.name = "Vizinho (idle)";
            if (!neighbor.TryGetComponent(out Animator nAnim)) nAnim = neighbor.AddComponent<Animator>();
            nAnim.avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Animation/BreathingIdle.fbx").OfType<Avatar>().FirstOrDefault();
            nAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Animation/Controllers/Neighbor.controller");
            nAnim.applyRootMotion = false;
            var rs = neighbor.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                if (bb.size.y > 0.01f) neighbor.transform.localScale = Vector3.one * (1.76f / bb.size.y);
            }
            // os dois idles no mesmo quadro
            anim.Play("Idle", 0, 0f);
            nAnim.Play("Breathing Idle", 0, 0f);

            string idleClip = anim.runtimeAnimatorController.animationClips.Select(c => c.name).FirstOrDefault(n => n.Contains("Idle"));
            Ev($"Clear em ({clearPos.x:0.0},{clearPos.y:0.00},{clearPos.z:0.0}) idle={idleClip}; vizinho escala {neighbor.transform.localScale.x:0.000}");

            TextMeshPro Label(string text, Transform who, float h)
            {
                var go = new GameObject("Label " + text);
                go.transform.SetParent(who, false);
                go.transform.position = who.position + Vector3.up * h;
                var tmp = go.AddComponent<TextMeshPro>();
                tmp.text = text; tmp.fontSize = 2.4f; tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(1f, 0.96f, 0.88f); tmp.outlineWidth = 0.25f; tmp.outlineColor = new Color32(20, 16, 12, 255);
                tmp.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
                return tmp;
            }
            var l1 = Label("Clear", clear.transform, 1.92f);
            var l2 = Label("Vizinho (Ato 3)", neighbor.transform, 2.02f);

            void Pose(Vector3 pos, Vector3 look) => camGo.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
            float Ease(float x) => x * x * (3f - 2f * x);
            Vector3 Mid() => (clear.transform.position + neighbor.transform.position) * 0.5f + Vector3.up * 0.92f;
            Vector3 Body() => clear.transform.position + Vector3.up * 0.9f;
            void FaceLabels() { foreach (var l in new[] { l1, l2 }) if (l != null) l.transform.rotation = Quaternion.LookRotation(l.transform.position - camGo.transform.position); }

            cam.fieldOfView = 36f;
            Ev("FRENTE");
            while (T() < 9f)
            {
                float u = Ease(Mathf.Clamp01(T() / 9f));
                Pose(Mid() + new Vector3(0f, 0.2f, Mathf.Lerp(5.0f, 4.2f, u)), Mid());
                FaceLabels();
                yield return null;
            }
            Ev("TRES_QUARTOS");
            while (T() < 16f)
            {
                float u = Ease(Mathf.Clamp01((T() - 9f) / 7f));
                float a = Mathf.Lerp(35f, 55f, u) * Mathf.Deg2Rad;
                Pose(Mid() + new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 4.4f + Vector3.up * 0.1f, Mid());
                FaceLabels();
                yield return null;
            }
            Object.Destroy(l1.gameObject); Object.Destroy(l2.gameObject);
            neighbor.SetActive(false);
            Ev("SO_CLEAR");
            cam.fieldOfView = 34f;
            while (T() < 24f)
            {
                float u = Ease(Mathf.Clamp01((T() - 16f) / 8f));
                float a = Mathf.Lerp(-30f, 200f, u) * Mathf.Deg2Rad;
                Pose(Body() + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 2.7f + Vector3.up * 0.15f, Body());
                yield return null;
            }
            Ev("ANDA");
            anim.SetBool("Walking", true);
            bool stopped = false;
            while (T() < Length)
            {
                if (!stopped && T() >= 27f) { stopped = true; anim.SetBool("Walking", false); Ev("PARA"); }
                if (!stopped) clear.transform.position += Vector3.forward * 1.25f * Time.deltaTime;
                Pose(Body() + new Vector3(-3.0f, 0.2f, 1.2f), Body() + Vector3.forward * 0.3f);
                yield return null;
            }

            filming = false;
            Ev("CORTE_FIM");
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
        }
    }
}
