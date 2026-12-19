using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act5;
using TheDelivery.Act6;
using TheDelivery.Act7;
using TheDelivery.Core;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeos da névoa nova nos Atos 5, 6 e 7 (2026-12-18, branch neblina-volumetrica; ActVolumetricFogSetup).
    /// A Clear percorre trechos de cada ato (pontos de vista dos passeios dressTour, hwytour e act7texturetour), com o
    /// primeiro trecho de cada lugar SEM (névoa antiga de partículas, como era) e depois COM a névoa nova. Lenin e
    /// captura desligados. Log com o tempo de cada trecho (para as legendas).
    /// Preps: "act5fog" (pela Boot), "act6fog" (pela Boot), "act7fog" (Finale direto).
    /// </summary>
    [InitializeOnLoad]
    public static class ActFogShow
    {
        static ActFogShow() => GameScreenshotTool.PlayReady += OnPlayReady;

        private struct Leg
        {
            public string label; public bool fog; public Vector3 a, b, lookA, lookB; public float secs; public System.Action before;
        }

        private static Leg L(string label, bool fog, Vector3 a, Vector3 b, Vector3 lookA, Vector3 lookB, float secs, System.Action before = null)
            => new Leg { label = label, fog = fog, a = a, b = b, lookA = lookA, lookB = lookB, secs = secs, before = before };

        private static void OnPlayReady(string prep)
        {
            if (prep != "act5fog" && prep != "act6fog" && prep != "act7fog") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(prep == "act5fog" ? Act5(rec) : prep == "act6fog" ? Act6(rec) : Act7(rec));
        }

        // ------------------------------------------------------------------ comum

        private static GameObject fogRoot;
        private static readonly List<GameObject> oldFog = new List<GameObject>();
        private static readonly StringBuilder log = new StringBuilder();
        private static float t0;

        private static void FindFog(params string[] oldNames)
        {
            oldFog.Clear(); fogRoot = null;
            var scene = SceneManager.GetActiveScene();
            foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)))
            {
                if (t.name == "ActVolumetricFog" && t.parent == null) fogRoot = t.gameObject;
                if (oldNames.Contains(t.name)) oldFog.Add(t.gameObject);
            }
            Ev($"névoa nova {(fogRoot != null ? "ok" : "AUSENTE")}, antiga {oldFog.Count}");
        }

        private static void Fog(bool on)
        {
            if (fogRoot != null && fogRoot.activeSelf != on) fogRoot.SetActive(on);
            foreach (var o in oldFog) if (o != null && o.activeSelf == on) o.SetActive(!on);
        }

        private static void Ev(string s) { log.AppendLine($"{Time.time - t0:0.00} {s}"); Debug.Log("[ActFogShow] " + s); }

        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor" || n == "Act7KillerDread")
                    mb.enabled = false;
            }
        }

        private static void Place(PlayerController pc, Vector3 pos, Vector3 look)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 to = look - (pos + Vector3.up * pc.StandEyeHeight);
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float yaw = flat.sqrMagnitude > 0.001f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : 0f;
            float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg;
            pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            if (pc.CameraHolder != null)
            {
                pc.CameraHolder.localPosition = new Vector3(0f, pc.StandEyeHeight, 0f);
                pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
        }

        private static IEnumerator Play(DemoFrameRecorder rec, PlayerController pc, IList<Leg> legs, System.Action everyFrame = null)
        {
            float total = legs.Sum(l => l.secs) + 1f;
            rec.Begin(total, 24, true);
            t0 = Time.time;
            foreach (var leg in legs)
            {
                leg.before?.Invoke();
                Fog(leg.fog);
                Ev($"{(leg.fog ? "COM" : "SEM")} | {leg.label}");
                for (float t = 0f; t < leg.secs; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / leg.secs);
                    Place(pc, Vector3.Lerp(leg.a, leg.b, k), Vector3.Lerp(leg.lookA, leg.lookB, k));
                    Pacify();
                    everyFrame?.Invoke();
                    yield return null;
                }
            }
            Ev("FIM");
            rec.FinishEarly();
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
        }

        // ------------------------------------------------------------------ Ato 5: navio e cais

        private static IEnumerator Act5(DemoFrameRecorder rec)
        {
            log.Clear();
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActEscape, GameScene.Escape);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Escape" && Object.FindAnyObjectByType<Act5Director>() != null);
            var d = Object.FindAnyObjectByType<Act5Director>();
            while (d.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            yield return new WaitForSeconds(0.6f);
            var pc = Object.FindAnyObjectByType<PlayerController>();
            pc.CanMove = false;
            FindFog("Maresia");
            void Lamp() { var f = Object.FindAnyObjectByType<PhoneFlashlight>(); if (f != null) f.On = true; }
            var legs = new[]
            {
                L("corredor das celas, lanterna", false, new Vector3(-16f, 0f, -14.2f), new Vector3(-12f, 0f, -14.25f), new Vector3(-6f, 1.3f, -14.4f), new Vector3(-4f, 1.2f, -14.4f), 5f),
                L("corredor das celas, lanterna", true, new Vector3(-16f, 0f, -14.2f), new Vector3(-12f, 0f, -14.25f), new Vector3(-6f, 1.3f, -14.4f), new Vector3(-4f, 1.2f, -14.4f), 5f),
                L("a bruma no chão e o rastro", true, new Vector3(-12f, 0f, -14.25f), new Vector3(-8f, 0f, -14.3f), new Vector3(-9f, -0.6f, -14.3f), new Vector3(-5f, -0.6f, -14.3f), 4f),
                L("olhando para trás: o rastro", true, new Vector3(-8f, 0f, -14.3f), new Vector3(-8f, 0f, -14.3f), new Vector3(-12f, 0.1f, -14.2f), new Vector3(-14f, 0.2f, -14.2f), 3.5f),
                L("casa de máquinas", true, new Vector3(11.8f, 0f, -16.5f), new Vector3(10f, 0f, -17.6f), new Vector3(6.5f, 1.4f, -21f), new Vector3(5f, 1.2f, -21f), 5f),
                L("refeitório", true, new Vector3(16.6f, 0f, -14.2f), new Vector3(17.8f, 0f, -13f), new Vector3(20.5f, 0.4f, -10.3f), new Vector3(21f, 0.3f, -9.8f), 4.5f),
                L("cais: luzes de sódio", false, new Vector3(31f, 0f, -5.8f), new Vector3(36f, 0f, -5.5f), new Vector3(49f, 3.2f, -4.2f), new Vector3(52f, 2.8f, -4.2f), 5f),
                L("cais: luzes de sódio", true, new Vector3(31f, 0f, -5.8f), new Vector3(36f, 0f, -5.5f), new Vector3(49f, 3.2f, -4.2f), new Vector3(52f, 2.8f, -4.2f), 5f),
                L("cais até o carro", true, new Vector3(40f, 0f, -5.5f), new Vector3(48f, 0f, -5f), new Vector3(60f, 1.2f, -8f), new Vector3(63f, 1f, -9f), 5f),
            };
            yield return Play(rec, pc, legs, Lamp);
        }

        // ------------------------------------------------------------------ Ato 6: condomínio, vila e carro

        private static Vector3 Site(string site, float x, float z, float up = 0f)
        {
            var t = GameObject.Find(site).transform;
            Vector3 w = t.TransformPoint(new Vector3(x, 0f, z));
            if (Physics.Raycast(new Vector3(w.x, w.y + 40f, w.z), Vector3.down, out var hit, 160f, ~0, QueryTriggerInteraction.Ignore)) w.y = hit.point.y;
            return w + Vector3.up * (0.05f + up);
        }

        private static IEnumerator Act6(DemoFrameRecorder rec)
        {
            log.Clear();
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Condo);
            yield return new WaitForSeconds(3f);
            pc.CanMove = false;
            foreach (var u in Object.FindObjectsByType<Act6Usable>(FindObjectsSortMode.None)) if (u.name == "BreakerPanel" || u.name == "Gaveta") u.UseByScript();
            yield return new WaitForSeconds(1.5f);
            FindFog("Neblina");

            const string C = "Condominio_Mirante", V = "Vila_SaoBento";
            var car = Object.FindAnyObjectByType<DrivableCar>();
            Vector3 cp = car != null ? car.transform.position : Vector3.zero, cf = car != null ? car.transform.forward : Vector3.forward, cr = car != null ? car.transform.right : Vector3.right;
            Vector3 g = Vector3.up * 0.0f;
            var legs = new List<Leg>
            {
                L("condomínio: postes", false, Site(C, 0, -50), Site(C, 0, -44), Site(C, 0, 0, 2.5f), Site(C, 0, 6, 2.5f), 5f),
                L("condomínio: postes", true, Site(C, 0, -50), Site(C, 0, -44), Site(C, 0, 0, 2.5f), Site(C, 0, 6, 2.5f), 5f),
                L("rua do condomínio", true, Site(C, 0, -24), Site(C, -6, -4), Site(C, -17, 18, 1.2f), Site(C, -17, 22, 1.0f), 6f),
                L("a bruma no chão e o rastro", true, Site(C, -6, -4), Site(C, -9, 6), Site(C, -8, 2, -0.6f), Site(C, -11, 12, -0.6f), 4f),
            };
            if (car != null)
            {
                legs.Add(L("faróis do carro", false, cp + cr * 3.2f - cf * 1.5f + g, cp + cr * 3.4f + cf * 1.5f, cp + cf * 30f + Vector3.up * 0.6f, cp + cf * 34f + Vector3.up * 0.6f, 5f,
                    () => { car.SwitchOnHeadlights(); }));
                legs.Add(L("faróis do carro", true, cp + cr * 3.2f - cf * 1.5f, cp + cr * 3.4f + cf * 1.5f, cp + cf * 30f + Vector3.up * 0.6f, cp + cf * 34f + Vector3.up * 0.6f, 5f));
            }
            legs.Add(L("vila velha", true, Site(V, -30, -30), Site(V, -20, -20), Site(V, 0, 0, 1.6f), Site(V, 2, 4, 1.6f), 6f,
                () => { d.AdvanceToBeat(Act6Beat.Village); }));
            legs.Add(L("vila: rua principal", true, Site(V, 0, -14), Site(V, 0, -6), Site(V, 0, 14, 1.4f), Site(V, 0, 18, 1.2f), 6f));
            yield return Play(rec, pc, legs, () => { pc.CanMove = false; });
        }

        // ------------------------------------------------------------------ Ato 7: avenida, viela, cortiço, delegacia

        private static IEnumerator Act7(DemoFrameRecorder rec)
        {
            log.Clear();
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[ActFogShow] sem diretor/jogador"); yield break; }
            FindFog("NeblinaUrbana");
            System.Action Beat(Act7Beat b) => () => { if (dir.CurrentBeat != b) dir.AdvanceToBeat(b); };
            void Lighter() { var l = Object.FindAnyObjectByType<Act7Lighter>(); if (l != null && !l.On) l.SetOn(true, true); }
            var legs = new[]
            {
                L("viela alagada", false, new Vector3(33.5f, 0.02f, 50f), new Vector3(33.3f, 0.02f, 57f), new Vector3(31f, 1.8f, 70f), new Vector3(32.5f, 2.0f, 80f), 6f, Beat(Act7Beat.SlumAlleyPower)),
                L("viela alagada", true, new Vector3(33.5f, 0.02f, 50f), new Vector3(33.3f, 0.02f, 57f), new Vector3(31f, 1.8f, 70f), new Vector3(32.5f, 2.0f, 80f), 6f),
                L("a bruma no chão e o rastro", true, new Vector3(33.3f, 0.02f, 57f), new Vector3(33.1f, 0.02f, 63f), new Vector3(33f, -0.6f, 60f), new Vector3(32.8f, -0.6f, 67f), 4f),
                L("cortiço", true, new Vector3(26.5f, 0.02f, 152f), new Vector3(33f, 0.02f, 166f), new Vector3(20f, 2.0f, 180f), new Vector3(44f, 1.8f, 196f), 8f, Beat(Act7Beat.SlumCourtyardStalk)),
                L("chegada à delegacia", false, new Vector3(50f, 0.02f, 380f), new Vector3(50f, 0.02f, 390f), new Vector3(50f, 4.5f, 412f), new Vector3(50f, 3.5f, 412f), 5f, Beat(Act7Beat.PrecinctArrival)),
                L("chegada à delegacia", true, new Vector3(50f, 0.02f, 380f), new Vector3(50f, 0.02f, 390f), new Vector3(50f, 4.5f, 412f), new Vector3(50f, 3.5f, 412f), 5f),
            };
            yield return Play(rec, pc, legs, Lighter);
        }
    }
}
