using System.Collections;
using System.Linq;
using System.Reflection;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"roundfix" (2026-11-30): a rodada de 7 ajustes — (1) Ato 3: TV em quadros + áudio (sem VideoPlayer),
    /// com pausa no meio; o tapete rente ao piso; a sacada com o parapeito de 0,95 m; buzinas de fundo contadas.
    /// (2) Recepção: a Clear vai direto à porta do depósito e o estranhamento dispara.</summary>
    [InitializeOnLoad]
    public static class RoundFixesDemo
    {
        static RoundFixesDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "roundfix") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static void Put(PlayerController pc, Vector3 p, Vector3 look, float pitch)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (NavMesh.SamplePosition(p, out var h, 2.5f, NavMesh.AllAreas)) p = h.position;
            Vector3 f = look - p; f.y = 0f;
            cc.enabled = false; pc.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f)); cc.enabled = true;
            pc.SyncCameraState(pitch, pc.EyeHeight);
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act3, GameScene.Apartment);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindAnyObjectByType<Act3Director>() != null);
            yield return new WaitForSeconds(2f);
            var d = Object.FindAnyObjectByType<Act3Director>(); d.StopAllCoroutines();
            var pc = Object.FindAnyObjectByType<PlayerController>(); pc.CanMove = false;
            var tv = (TVScreen)typeof(Act3Director).GetField("livingRoomTV", I).GetValue(d);
            var horns = Object.FindObjectsByType<DistantHorns>(FindObjectsSortMode.None);
            rec.Begin(110f, 24, true);
            float t0 = Time.time;
            void Log(string s) => Debug.Log($"[RoundFix] {Time.time - t0:0.0}s {s}");
            // TV
            Vector3 tvp = tv.transform.position;
            Put(pc, tvp + tv.transform.forward * 2.3f, tvp, 6f);
            if (Vector3.Dot(tvp - pc.transform.position, tv.transform.forward) > 0f) Put(pc, tvp - tv.transform.forward * 2.3f, tvp, 6f);
            yield return new WaitForSeconds(1f);
            tv.TurnOn();
            Log($"TV ligada: quadros={tv.UsingFrames} duração={tv.VideoLength:0.0}s");
            for (int i = 0; i < 6; i++) { yield return new WaitForSeconds(1f); Log($"TV quadro {tv.CurrentFrame} tocando={tv.IsVideoPlaying} acabou={tv.VideoFinished}"); }
            Time.timeScale = 0f; AudioListener.pause = true; Log($"PAUSA no quadro {tv.CurrentFrame}");
            yield return new WaitForSecondsRealtime(3f);
            Log($"(pausado 3 s) quadro {tv.CurrentFrame}");
            Time.timeScale = 1f; AudioListener.pause = false; Log("RETOMA");
            for (int i = 0; i < 4; i++) { yield return new WaitForSeconds(1f); Log($"TV quadro {tv.CurrentFrame} acabou={tv.VideoFinished}"); }
            // tapete
            var rug = GameObject.Find("_Environment/LivingRoom/Rug");
            if (rug != null) { var rb = rug.GetComponent<Renderer>().bounds; Put(pc, rb.center + new Vector3(1.6f, 0, 1.2f), rb.center, 38f); yield return new WaitForSeconds(3f); Log($"tapete base {rb.min.y:0.000}"); }
            // sacada
            var balcony = (Transform)typeof(Act3Director).GetField("balconyPoint", I).GetValue(d);
            var railing = GameObject.Find("Furnishing/Balcony/BalconyRailing");
            if (balcony != null && railing != null)
            {
                Vector3 rp = railing.GetComponent<Renderer>().bounds.center;
                Vector3 bp = new Vector3(balcony.position.x, pc.transform.position.y, balcony.position.z);
                var bdoor = GameObject.Find("Furnishing/Balcony/BalconyDoor");
                Vector3 outward = rp - (bdoor != null ? bdoor.transform.position : bp); outward.y = 0f; outward.Normalize();
                Vector3 stand = new Vector3(rp.x, bp.y, rp.z) - outward * 0.75f;
                Put(pc, stand, stand + outward * 6f, 30f);
                yield return new WaitForSeconds(4f);
                Log($"sacada: corrimão topo {railing.GetComponent<Renderer>().bounds.max.y - pc.transform.position.y:0.00} m acima dos pés (olhos {pc.EyeHeight:0.00})");
            }
            Log($"buzinas tocadas até aqui: {horns.Sum(h => h.Played)}");
            // Recepção: direto à porta do depósito
            GameManager.Instance.GoToAct(GameAct.Act2, GameScene.Reception);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Reception" && Object.FindAnyObjectByType<Act2Director>() != null);
            yield return new WaitForSeconds(2f);
            var a2 = Object.FindAnyObjectByType<Act2Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            var door = (Component)typeof(Act2Director).GetField("productsRoomDoor", I).GetValue(a2);
            Log($"Recepção: beat {a2.CurrentBeat}");
            Put(pc, door.transform.position + door.transform.forward * 2.6f, door.transform.position, 4f);
            if (Physics.Linecast(pc.CameraHolder.position, door.transform.position + Vector3.up)) Put(pc, door.transform.position - door.transform.forward * 2.6f, door.transform.position, 4f);
            float tr = Time.time;
            yield return new WaitUntil(() => a2.CurrentBeat == Act2Beat.Investigation || Time.time - tr > 30f);
            Log($"Recepção: perto da porta -> beat {a2.CurrentBeat} em {Time.time - tr:0.0}s");
            yield return new WaitForSeconds(5f);
            rec.FinishEarly();
        }
    }
}
