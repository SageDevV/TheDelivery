using System.Collections;
using System.Linq;
using System.Reflection;
using TheDelivery.Act5;
using TheDelivery.AI;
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
    /// <summary>
    /// Vídeo da música de perseguição na vila do Ato 6 (2026-12-10, "hwychase"): tempestade na vila com a drone → o Lenin
    /// (motosserra) vê a lanterna e persegue → o ChaseMusic entra BAIXO, por baixo da serra, e cai mais quando ele chega
    /// perto → ela se esconde na sacristia → ele a perde → chase some e a drone volta.
    /// Só nesta demo: ele persegue mais devagar e não captura; ela "corre" com a caminhada acelerada.
    /// Temp/GameScreenshot.pending: "150 Assets/Scenes/Boot.unity hwychase" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act6ChaseMusicShow
    {
        static Act6ChaseMusicShow() { GameScreenshotTool.PlayReady += OnPlayReady; }
        private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static PlayerController pc;

        private static void OnPlayReady(string prep)
        {
            if (prep != "hwychase") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(Show(rec));
        }

        private static Vector3 L(Transform site, float x, float z)
        {
            Vector3 w = site.TransformPoint(new Vector3(x, 0, z));
            if (Physics.Raycast(new Vector3(w.x, w.y + 1.9f, w.z), Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) w.y = hit.point.y;
            return w;
        }

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            var music = Object.FindAnyObjectByType<ChaseMusic>();
            Transform village = GameObject.Find("Vila_SaoBento").transform;
            var lenin = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (music == null || lenin == null) { Debug.LogWarning($"[HwyChase] faltam chaseMusic={music != null} lenin={lenin != null}"); yield break; }
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Village);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Village);
            yield return new WaitForSeconds(4f);   // o ResumeAt do beat leva a Clear à entrada da vila: espera assentar

            Teleport(L(village, -6f, 6f), L(village, -14f, 22f));
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) fl.On = true;
            // a drone já tocando (como depois de minutos na vila)
            typeof(Act6Director).GetField("ambMusic", BF)?.SetValue(d, 0.5f);
            var drone = (AudioSource)typeof(Act6Director).GetField("musicSrc", BF)?.GetValue(d);
            var revSrc = lenin.GetComponentsInChildren<AudioSource>(true).FirstOrDefault(a => a.name == "ChainsawRevAudio");

            // a aparição relâmpago (silhueta na capela) já "aconteceu": senão ela some com ele no meio da demo
            var vh = Object.FindAnyObjectByType<TheDelivery.Act6.Act6VillageHorror>();
            typeof(TheDelivery.Act6.Act6VillageHorror).GetProperty("SilhouetteTeaseDone", BF)?.GetSetMethod(true)?.Invoke(vh, new object[] { true });

            rec.Begin(55f, 24, recordAudio: true);
            rec.StartCoroutine(LogLoop(lenin, music, drone, revSrc));
            Debug.Log("[HwyChase] gravando: drone + tempestade (Lenin ainda dormindo)");
            yield return Look(L(village, -3f, 14f) + Vector3.up * 1.6f, 2.5f);
            yield return Look(L(village, -14f, 22f) + Vector3.up * 1.6f, 2.5f);

            // acorda o Lenin no galpão; só na demo: não captura, persegue mais devagar e não "ataca" de longe
            typeof(Act6Director).GetMethod("WakeLenin", BF)?.Invoke(d, new object[] { null });
            yield return null;
            var capture = lenin.GetComponent<KillerCapture>(); if (capture != null) capture.enabled = false;
            typeof(AntagonistAI).GetField("chaseSpeed", BF)?.SetValue(lenin, 1.9f);
            typeof(AntagonistAI).GetField("attackRange", BF)?.SetValue(lenin, 0.2f);
            var agent = lenin.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled) agent.Warp(L(village, -13.5f, 21.5f));
            Debug.Log($"[HwyChase] Lenin acordou no galpão a {Vector3.Distance(lenin.transform.position, pc.transform.position):0.0} m ({lenin.CurrentState})");
            float t0 = Time.time;
            while (!music.IsChasing && Time.time - t0 < 4f) yield return LookStep(lenin.transform.position + Vector3.up * 1.6f);
            if (!music.IsChasing) typeof(AntagonistAI).GetMethod("TransitionTo", BF)?.Invoke(lenin, new object[] { AntagonistAI.AIState.Chase });
            Debug.Log($"[HwyChase] perseguição (estado {lenin.CurrentState}, a {Vector3.Distance(lenin.transform.position, pc.transform.position):0.0} m)");
            float t1 = Time.time;
            while (Time.time - t1 < 1.2f) yield return LookStep(lenin.transform.position + Vector3.up * 1.6f);
            // foge para a igrejinha e se esconde na sacristia
            float walk = pc.WalkSpeed; pc.WalkSpeed = 3.3f;
            yield return Walk(L(village, 0f, 6.5f), L(village, 0f, 12f), L(village, 1.8f, 17.6f));
            pc.WalkSpeed = walk;
            var hide = Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).FirstOrDefault(h => h.transform.parent != null && h.transform.parent.name == "Sacristia")
                       ?? Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).OrderBy(h => Vector3.Distance(h.transform.position, pc.transform.position)).FirstOrDefault();
            Debug.Log($"[HwyChase] esconde em {(hide != null ? hide.transform.parent.name : "nenhum")} (Lenin {lenin.CurrentState} a {Vector3.Distance(lenin.transform.position, pc.transform.position):0.0} m)");
            if (hide != null) { yield return Look(hide.transform.position, 0.5f); PlayerHiding.Instance.EnterHideSpot(hide); }

            float t2 = Time.time;
            while (Time.time - t2 < 24f)
            {
                if (!music.Active && music.Level01 <= 0.001f && Time.time - t2 > 12f) break;
                yield return null;
            }
            yield return new WaitForSeconds(4f);
            Debug.Log("[HwyChase] fim");
            rec.FinishEarly();
        }

        private static IEnumerator LogLoop(AntagonistAI ai, ChaseMusic music, AudioSource drone, AudioSource rev)
        {
            while (true)
            {
                float dist = pc != null ? Vector3.Distance(ai.transform.position, pc.transform.position) : -1f;
                Debug.Log($"[HwyChase] t={Time.time:0.0} lenin={ai.CurrentState} dist={dist:0.0} chase={music.Level01:0.00} ganho={music.ExternalGain:0.00} drone={(drone != null ? drone.volume : -1f):0.00} serraRev={(rev != null ? rev.volume : -1f):0.00} escondida={(PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden)}");
                yield return new WaitForSeconds(0.5f);
            }
        }

        private static void Teleport(Vector3 p, Vector3 lookAt)
        {
            var cc = pc.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            pc.transform.position = p + Vector3.up * 0.05f;
            Vector3 dd = lookAt - p; dd.y = 0; if (dd.sqrMagnitude > 0.01f) pc.transform.rotation = Quaternion.LookRotation(dd);
            if (cc) cc.enabled = true;
        }

        private static IEnumerator Walk(params Vector3[] pts)
        {
            foreach (var p in pts)
            {
                float t0 = Time.time;
                while (Time.time - t0 < 12f)
                {
                    pc.CanMove = false;
                    Vector3 to = p - pc.transform.position; to.y = 0f;
                    if (to.magnitude < 0.4f) break;
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 260f * Time.deltaTime);
                    pc.ScriptedMove = new Vector2(0f, 1f);
                    pc.SyncCameraState(0f, pc.EyeHeight);
                    yield return null;
                }
            }
            pc.ScriptedMove = Vector2.zero;
        }

        private static IEnumerator Look(Vector3 target, float hold)
        {
            float t0 = Time.time;
            while (Time.time - t0 < hold) yield return LookStep(target);
        }

        private static IEnumerator LookStep(Vector3 target)
        {
            pc.ScriptedMove = Vector2.zero;
            pc.CanMove = false;
            Vector3 eye = pc.transform.position + Vector3.up * pc.EyeHeight;
            Vector3 to = target - eye; Vector3 flat = new Vector3(to.x, 0f, to.z);
            float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.05f, flat.magnitude)) * Mathf.Rad2Deg;
            pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 150f * Time.deltaTime);
            pc.SyncCameraState(pitch, pc.EyeHeight);
            yield return null;
        }
    }
}
