using System.Collections;
using System.Linq;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência do passe de realismo das texturas do Ato 7: passeio lento por cada zona (viela, oficina,
    /// cortiço, bar, ferro-velho, avenida, delegacia + viaturas). O Lenin fica desligado só durante a gravação.
    /// Temp/GameScreenshot.pending: "70 Assets/Scenes/Finale.unity act7texturetour" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7TextureTour
    {
        static Act7TextureTour() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7texturetour") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1920, 1080);
            rec.StartCoroutine(Tour(rec));
        }

        private struct Leg
        {
            public Act7Beat beat; public Vector3 a, b, lookA, lookB; public float secs;
            public Leg(Act7Beat beat, Vector3 a, Vector3 b, Vector3 lookA, Vector3 lookB, float secs)
            { this.beat = beat; this.a = a; this.b = b; this.lookA = lookA; this.lookB = lookB; this.secs = secs; }
        }

        private static IEnumerator Tour(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7TextureTour] sem diretor/jogador"); yield break; }

            var legs = new[]
            {
                // viela alagada (tijolo, reboco, bloquete) e a oficina do quadro de luz
                new Leg(Act7Beat.SlumAlleyPower, new Vector3(33.5f, 0.02f, 50f), new Vector3(33.2f, 0.02f, 61f), new Vector3(31f, 2.0f, 70f), new Vector3(32.5f, 2.4f, 82f), 7f),
                new Leg(Act7Beat.SlumAlleyPower, new Vector3(24.6f, 0.02f, 65.5f), new Vector3(24.0f, 0.02f, 65.5f), new Vector3(21.7f, 1.9f, 64.2f), new Vector3(21.7f, 1.5f, 66.6f), 4f),
                // cortiço: casas, bar fechado
                new Leg(Act7Beat.SlumCourtyardStalk, new Vector3(26.5f, 0.02f, 152f), new Vector3(33f, 0.02f, 166f), new Vector3(20f, 2.5f, 180f), new Vector3(44f, 2.2f, 196f), 8f),
                new Leg(Act7Beat.SlumCourtyardStalk, new Vector3(46.5f, 0.02f, 200.5f), new Vector3(48.5f, 0.02f, 205.5f), new Vector3(45f, 2.0f, 214f), new Vector3(52f, 2.3f, 214f), 6f),
                // ferro-velho: contêineres, ônibus, guarita
                new Leg(Act7Beat.ScrapyardGateEscape, new Vector3(48f, 0.02f, 274f), new Vector3(46f, 0.02f, 290f), new Vector3(30f, 2.0f, 292f), new Vector3(66f, 2.5f, 302f), 9f),
                // delegacia e viaturas da Polícia Civil
                new Leg(Act7Beat.PrecinctArrival, new Vector3(50f, 0.02f, 384f), new Vector3(50f, 0.02f, 396f), new Vector3(50f, 5.5f, 412f), new Vector3(50f, 3.8f, 412f), 6f),
                new Leg(Act7Beat.PrecinctArrival, new Vector3(47f, 0.02f, 397f), new Vector3(46f, 0.02f, 399f), new Vector3(38f, 1.1f, 404f), new Vector3(36f, 1.0f, 402f), 4f),
                new Leg(Act7Beat.PrecinctArrival, new Vector3(53f, 0.02f, 397f), new Vector3(54f, 0.02f, 399f), new Vector3(62f, 1.1f, 404f), new Vector3(64f, 1.0f, 402f), 4f),
            };
            float total = legs.Sum(l => l.secs) + legs.Select(l => l.beat).Distinct().Count() * 1.0f + 1f;
            rec.Begin(total, 24, recordAudio: true);

            Act7Beat current = Act7Beat.None;
            foreach (var leg in legs)
            {
                if (leg.beat != current)
                {
                    dir.AdvanceToBeat(leg.beat);
                    current = leg.beat;
                    yield return new WaitForSeconds(0.9f);
                    Pacify();
                }
                for (float t = 0f; t < leg.secs; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / leg.secs);
                    Place(pc, Vector3.Lerp(leg.a, leg.b, k), Vector3.Lerp(leg.lookA, leg.lookB, k));
                    Pacify();
                    yield return null;
                }
            }
            Debug.Log("[Act7TextureTour] passeio concluído");
        }

        /// <summary>Lenin e captura desligados: o vídeo é das texturas, não da perseguição.</summary>
        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor")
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
    }
}
