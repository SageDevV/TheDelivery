using System.Collections;
using System.Linq;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência do INTERIOR DA DELEGACIA (Ato 7, fase A): praça, antessala, saguão com o policial, alas,
    /// corredor, carceragem, arquivo, vestiário, arsenal (revólver), delegado e o teste do apagão.
    /// Temp/GameScreenshot.pending: "70 Assets/Scenes/Finale.unity act7precincttour" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7PrecinctTour
    {
        static Act7PrecinctTour() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7precincttour") return;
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
            if (dir == null || pc == null) { Debug.LogWarning("[Act7PrecinctTour] sem diretor/jogador"); yield break; }

            var legs = new[]
            {
                // praça → portas de vidro
                new Leg(Act7Beat.PrecinctArrival, new Vector3(50f, 0.02f, 401f), new Vector3(50f, 0.02f, 409.5f), new Vector3(50f, 2.6f, 418f), new Vector3(50f, 1.9f, 418f), 5f),
                // antessala → porta de aço aberta → saguão com o policial no balcão
                new Leg(Act7Beat.PrecinctLobby, new Vector3(50f, F, 413.0f), new Vector3(50f, F, 416.5f), new Vector3(50f, 1.9f, 419.5f), new Vector3(50f, 1.5f, 419.5f), 6f),
                new Leg(Act7Beat.PrecinctLobby, new Vector3(50f, F, 416.6f), new Vector3(50.2f, F, 416.4f), new Vector3(44.5f, 1.4f, 414f), new Vector3(56f, 1.4f, 414f), 5f),
                // registro de ocorrências
                new Leg(Act7Beat.PrecinctLobby, new Vector3(45.2f, F, 417.0f), new Vector3(42.6f, F, 416.4f), new Vector3(39f, 1.2f, 415.5f), new Vector3(37.5f, 1.1f, 419.5f), 5f),
                // corredor inteiro (oeste → leste)
                new Leg(Act7Beat.PrecinctLobby, new Vector3(39.5f, F, 422f), new Vector3(61.5f, F, 422f), new Vector3(63.5f, 1.6f, 422f), new Vector3(63.5f, 1.6f, 422f), 7f),
                // salas dos fundos: carceragem, arquivo, vestiário, arsenal (revólver)
                new Leg(Act7Beat.PrecinctLobby, new Vector3(43.0f, F, 422.4f), new Vector3(42.9f, F, 423.8f), new Vector3(39.5f, 1.2f, 426.5f), new Vector3(38.0f, 1.1f, 427.0f), 4f),
                new Leg(Act7Beat.PrecinctLobby, new Vector3(47.6f, F, 422.4f), new Vector3(47.6f, F, 425.5f), new Vector3(47.6f, 1.4f, 428f), new Vector3(45.0f, 1.2f, 427.2f), 4f),
                new Leg(Act7Beat.PrecinctLobby, new Vector3(54.5f, F, 422.4f), new Vector3(54.4f, F, 424.4f), new Vector3(53f, 1.3f, 428f), new Vector3(57f, 1.3f, 425f), 4f),
                new Leg(Act7Beat.PrecinctLobby, new Vector3(59.1f, F, 422.4f), new Vector3(60.8f, F, 426.3f), new Vector3(61.5f, 1.5f, 428f), new Vector3(62f, 1.3f, 428.1f), 5f),
                // sala do delegado
                new Leg(Act7Beat.PrecinctLobby, new Vector3(60.5f, F, 422.0f), new Vector3(60.2f, F, 419.8f), new Vector3(59.8f, 1.0f, 416.5f), new Vector3(58.5f, 1.0f, 414.5f), 4f),
            };
            float total = legs.Sum(l => l.secs) + legs.Select(l => l.beat).Distinct().Count() * 1.0f + 1f + 8f;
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
            // teste do apagão: de volta ao saguão, as fluorescentes engasgam e a emergência vermelha entra
            var interior = Object.FindAnyObjectByType<TheDelivery.Act7.Act7PrecinctInterior>();
            for (float t = 0f; t < 8f; t += Time.deltaTime)
            {
                Place(pc, new Vector3(50f, F, 416.2f), new Vector3(50f, 1.45f, 420.5f));
                if (t >= 1.5f && interior != null && interior.PowerOn) interior.SetPower(false);
                Pacify();
                yield return null;
            }
            Debug.Log("[Act7PrecinctTour] passeio concluído");
        }

        private const float F = 0.52f;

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
