using System.Collections;
using System.Linq;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"roadfix" (2026-11-30): o Interlúdio depois dos ajustes — o orelhão novo de perto, o cartaz da Helena no
    /// poste (o texto cabe no A4), o lambe-lambe rente à parede, e o anoitecer agora de 270 s (log do progresso).</summary>
    [InitializeOnLoad]
    public static class RoadFixTourDemo
    {
        static RoadFixTourDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "roadfix") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static IEnumerator Look(PlayerController pc, Transform t, Vector3 front, float dist, float height, float secs, float orbit)
        {
            var cc = pc.GetComponent<CharacterController>();
            var b = t.GetComponent<MeshRenderer>().bounds;
            Vector3 target = b.center; target.y = height;
            for (float u = 0f; u < secs; u += Time.deltaTime)
            {
                Vector3 dir = Quaternion.Euler(0f, Mathf.Lerp(-orbit, orbit, u / secs), 0f) * front;
                Vector3 eye = target + dir * dist; eye.y = height + 0.05f;
                cc.enabled = false; pc.transform.position = new Vector3(eye.x, eye.y - pc.EyeHeight, eye.z);
                pc.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(target - eye, Vector3.up));
                pc.SyncCameraState(Mathf.Atan2(eye.y - target.y, Vector3.ProjectOnPlane(target - eye, Vector3.up).magnitude) * Mathf.Rad2Deg, pc.EyeHeight);
                yield return null;
            }
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActJourney, GameScene.Road);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Road");
            yield return new WaitForSeconds(3f);
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var nf = Object.FindAnyObjectByType<NightfallController>();
            pc.CanMove = false;
            var all = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var orelhao = all.First(t => t.name == "Orelhao" && t.GetComponent<MeshFilter>() != null);
            var pole = all.First(t => t.name.StartsWith("PolePoster") && t.GetComponent<MeshFilter>() != null);
            var wall = all.First(t => t.name == "PosterWall" && t.gameObject.activeInHierarchy && t.GetComponent<MeshFilter>() != null);
            rec.Begin(40f, 24, true);
            float t0 = Time.time;
            void Log(string s) => Debug.Log($"[RoadFix] {Time.time - t0:0.0}s {s} | anoitecer {(nf != null ? nf.Progress : -1f):0.000} (rodando={nf?.IsRunning})");
            Log("início");
            yield return Look(pc, orelhao, orelhao.forward, 1.6f, 1.55f, 7f, 35f);
            Log("orelhão");
            yield return Look(pc, pole, pole.forward, 0.75f, 1.62f, 5f, 20f);
            Log("cartaz no poste");
            yield return Look(pc, wall, wall.forward, 3.0f, 1.45f, 6f, 25f);
            Log("lambe-lambe");
            float s0 = nf != null ? nf.Progress : 0f, ts = Time.time;
            yield return new WaitForSeconds(5f);
            float rate = nf != null ? (nf.Progress - s0) / (Time.time - ts) : 0f;
            Log($"ritmo do anoitecer: {rate * 100f:0.00}%/s → duração ~{(rate > 0 ? 1f / rate : 0):0} s (curva ease-in-out; no meio é mais rápido)");
            rec.FinishEarly();
        }
    }
}
