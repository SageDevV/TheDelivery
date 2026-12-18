using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act5;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "act5hunttune" (2026-12-16): evidência da afinação da caçada do Ato 5, em 3 trechos com legenda e painel ao vivo.
    /// 1) breu: lanterna apagada, ele a 5,5 m não a vê; a 3,5 m vê (alcance no escuro 8 → 4,5 m).
    /// 2) facho: lanterna acesa virada para o outro lado, ele a ~15 m não nota; ela se vira para ele e ele a vê.
    /// 3) água: ele atravessa a área inundada correndo atrás dela e desacelera (0,55×) como ela.
    /// A demo suspende o Lenin perto dela para não acabar em game over. Marcador: "90 Assets/Scenes/Boot.unity act5hunttune".
    /// </summary>
    [InitializeOnLoad]
    public static class Act5HuntTuneDemo
    {
        static Act5HuntTuneDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "act5hunttune") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static Text caption, hud;
        private static readonly StringBuilder log = new StringBuilder();

        private static IEnumerator PressF()
        {
            var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.F));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
        }

        private static void BuildOverlay()
        {
            var go = new GameObject("HuntTuneOverlay");
            var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 200;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text Make(string n, Vector2 anchor, int size, TextAnchor align, float y)
            {
                var t = new GameObject(n).AddComponent<Text>(); t.transform.SetParent(go.transform, false);
                t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white;
                var sh = t.gameObject.AddComponent<Outline>(); sh.effectColor = new Color(0, 0, 0, 0.9f); sh.effectDistance = new Vector2(2, -2);
                var r = t.rectTransform; r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, anchor.y);
                r.sizeDelta = new Vector2(1800, 140); r.anchoredPosition = new Vector2(0, y);
                return t;
            }
            caption = Make("Caption", new Vector2(0.5f, 1f), 38, TextAnchor.UpperCenter, -40);
            hud = Make("Hud", new Vector2(0.5f, 0f), 30, TextAnchor.LowerCenter, 40);
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActEscape, GameScene.Escape);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Escape" && Object.FindAnyObjectByType<Act5Director>() != null);
            var d = Object.FindAnyObjectByType<Act5Director>();
            while (d.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            d.StopAllCoroutines();
            typeof(Act5Director).GetMethod("SetLids", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(d, new object[] { 0f });
            ThoughtSystem.Instance?.Interrupt();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var cc = pc.GetComponent<CharacterController>();
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>();
            pc.CanMove = false;
            if (fl != null) fl.LowBattery = false;                    // sem as falhas de bateria: a demo mede a regra, não o acaso
            var ai = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderByDescending(a => a.name == "Lenin").First();
            ai.gameObject.SetActive(true);
            var agent = ai.GetComponent<NavMeshAgent>();
            var vision = ai.GetComponent<AIVision>();
            var wader = ai.GetComponent<WaterWader>();
            BuildOverlay();
            float t0 = 0f;
            float yaw = 90f;

            void PlaceClear(Vector3 p, float y)
            {
                yaw = y;
                if (NavMesh.SamplePosition(p, out var h, 2f, NavMesh.AllAreas)) p = h.position;
                cc.enabled = false; pc.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, y, 0f)); cc.enabled = true;
                pc.SyncCameraState(2f, pc.EyeHeight);
            }
            IEnumerator PlaceLenin(Vector3 p, bool hold)
            {
                ai.SuspendForDirector();
                if (NavMesh.SamplePosition(p, out var h, 2f, NavMesh.AllAreas)) p = h.position;
                Vector3 look = Vector3.ProjectOnPlane(pc.transform.position - p, Vector3.up);
                ai.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look));
                agent.enabled = true; agent.Warp(p);
                ai.ResumeFromDirector();
                yield return null;
                if (hold) agent.isStopped = true;
                ai.transform.rotation = Quaternion.LookRotation(look);
            }
            float Dist() => Vector3.Distance(Vector3.ProjectOnPlane(ai.transform.position, Vector3.up), Vector3.ProjectOnPlane(pc.transform.position, Vector3.up));
            void Hud()
            {
                string luz = fl != null && fl.On ? "ACESA" : "apagada";
                string agua = wader != null && wader.InWater ? " · na água" : "";
                hud.text = $"lanterna {luz} · Lenin: {ai.CurrentState} · distância {Dist():0.0} m · velocidade {agent.velocity.magnitude:0.00} m/s{agua}";
                log.AppendLine($"{Time.time - t0:0.00}s luz={luz} estado={ai.CurrentState} dist={Dist():0.0} vel={agent.velocity.magnitude:0.00} agua={(wader != null && wader.InWater)} pela_luz={vision.SawByLight} speed={agent.speed:0.00}");
            }
            IEnumerator Hold(float secs) { float e = Time.time + secs; while (Time.time < e) { Hud(); yield return null; } }

            // ---------- 1) breu
            Vector3 clearA = new Vector3(-15.8f, 0f, -14.1f);
            PlaceClear(clearA, 90f);
            fl.On = false; yield return null;
            yield return PlaceLenin(clearA + new Vector3(5.5f, 0f, 0f), true);
            yield return new WaitForSeconds(0.4f);
            rec.Begin(62f, 24, true);
            t0 = Time.time;
            caption.text = "1. BREU — lanterna apagada, ele a 5,5 m e de frente para ela\nAntes ele a via a 8 m no escuro total. Agora só a 4,5 m.";
            log.AppendLine("== 1 breu, 5,5 m");
            yield return Hold(5f);
            caption.text = "1. BREU — ele chega a 3,5 m: agora ele a vê";
            log.AppendLine("== 1 breu, 3,5 m");
            yield return PlaceLenin(clearA + new Vector3(3.5f, 0f, 0f), true);
            float until = Time.time + 3f;
            while (Time.time < until && ai.CurrentState != AntagonistAI.AIState.Chase) { Hud(); yield return null; }
            log.AppendLine($"  viu? {ai.CurrentState}");
            fl.On = true;                                            // acende para mostrar quem está ali
            yield return Hold(0.6f);
            ai.SuspendForDirector(); agent.isStopped = true;
            yield return Hold(1.6f);

            // ---------- 2) facho
            PlaceClear(clearA, 270f);                                 // de costas para o corredor (o facho para o outro lado)
            fl.On = true; yield return null;
            yield return PlaceLenin(new Vector3(-0.8f, 0f, -14.2f), true);
            caption.text = "2. FACHO — lanterna acesa, mas virada para o outro lado; ele a ~15 m\nFora do facho, só o brilho: ele nota a 11 m (antes, 22 m em quase todas as direções).";
            log.AppendLine("== 2 facho para longe");
            yield return Hold(5f);
            caption.text = "2. FACHO — ela vira a luz para ele: a 22 m o facho a denuncia";
            log.AppendLine("== 2 vira para ele");
            float turn0 = Time.time;
            while (Time.time - turn0 < 1.2f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (Time.time - turn0) / 1.2f);
                pc.transform.rotation = Quaternion.Euler(0f, Mathf.Lerp(270f, 450f, k), 0f); pc.SyncCameraState(2f, pc.EyeHeight);
                Hud(); yield return null;
            }
            until = Time.time + 6f;
            while (Time.time < until && Dist() > 4.5f) { Hud(); yield return null; }
            ai.SuspendForDirector(); agent.isStopped = true;
            log.AppendLine($"  parou a {Dist():0.0} m");
            yield return Hold(1.2f);

            // ---------- 3) água
            var zone = Object.FindAnyObjectByType<WaterZone>();
            if (zone != null)
            {
                var b = zone.GetComponent<Collider>().bounds;
                Vector3 axis = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
                float ext = Vector3.Scale(b.extents, axis).magnitude;
                Vector3 c = new Vector3(b.center.x, b.min.y, b.center.z);
                Vector3 clearC = c + axis * (ext - 1.5f), leninC = c - axis * (ext - 1.0f);   // os dois dentro da água, nas pontas
                PlaceClear(clearC, Quaternion.LookRotation(-axis).eulerAngles.y);
                fl.On = true; yield return null;
                yield return PlaceLenin(leninC, true);
                caption.text = "3. ÁGUA — ele corre atrás dela pela área inundada\nAntes, só ela ficava lenta na água. Agora ele também desacelera (0,55×).";
                log.AppendLine($"== 3 água: zona {b.center} {b.size}");
                yield return Hold(1.5f);
                ai.ChaseFromDirector(0f);
                until = Time.time + 14f;
                while (Time.time < until && Dist() > 3f) { Hud(); yield return null; }
                ai.SuspendForDirector(); agent.isStopped = true;
                log.AppendLine($"  parou a {Dist():0.0} m");
                yield return Hold(1.5f);
            }
            else log.AppendLine("SEM WaterZone");
            caption.text = ""; hud.text = "";
            yield return new WaitForSeconds(0.5f);
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString());
            rec.FinishEarly();
        }
    }
}
