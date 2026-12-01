using System.Collections;
using System.Linq;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"convshow" (2026-11-30): as duplas novas do Interlúdio — a Clear chega perto de cada uma (as cabeças
    /// viram para ela), fica um pouco vendo a conversa alternar, segue; depois a noite fecha e elas somem da rua.</summary>
    [InitializeOnLoad]
    public static class ConversationShowDemo
    {
        static ConversationShowDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "convshow") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static void Stick(Gamepad pad, Vector2 v) { if (pad != null && pad.added) InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = v }); }

        private static IEnumerator Visit(PlayerController pc, Gamepad pad, StreetConversation conv, float t0, string label)
        {
            var cc = pc.GetComponent<CharacterController>();
            Transform g = conv.transform;
            var members = g.GetComponentsInChildren<Animator>();
            Vector3 c = members.Aggregate(Vector3.zero, (s, a) => s + a.transform.position) / members.Length;
            Vector3 along = (members[1].transform.position - members[0].transform.position); along.y = 0f; along.Normalize();
            Vector3 street = Vector3.Cross(Vector3.up, along); if (Vector3.Dot(street, members[0].transform.forward + members[1].transform.forward) < 0f) street = -street;
            // começa 7 m antes, na beira da calçada, e anda passando a ~1,6 m deles
            Vector3 start = c - along * 7f + street * 1.6f; start.y = pc.transform.position.y;
            cc.enabled = false; pc.transform.SetPositionAndRotation(start, Quaternion.LookRotation(along)); cc.enabled = true;
            pc.SyncCameraState(6f, pc.EyeHeight);
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[ConvShow] {Time.time - t0:0.0}s {label}: chegando | {conv.DebugState}");
            Stick(pad, new Vector2(0f, 0.55f));
            for (float t = 0f; t < 3.2f; t += Time.deltaTime) yield return null;
            Stick(pad, Vector2.zero);
            // para do lado e olha para eles
            Vector3 look = c - pc.transform.position; look.y = 0f;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime) { pc.transform.rotation = Quaternion.Slerp(pc.transform.rotation, Quaternion.LookRotation(look), t / 0.8f); yield return null; }
            for (int i = 0; i < 9; i++) { yield return new WaitForSeconds(1f); Debug.Log($"[ConvShow] {Time.time - t0:0.0}s {label}: parada perto | {conv.DebugState}"); }
            pc.transform.rotation = Quaternion.LookRotation(along);
            Stick(pad, new Vector2(0f, 0.6f));
            for (float t = 0f; t < 4f; t += Time.deltaTime) yield return null;
            Stick(pad, Vector2.zero);
            // olha para trás: já não olham mais
            pc.transform.rotation = Quaternion.LookRotation(-along);
            yield return new WaitForSeconds(2.5f);
            Debug.Log($"[ConvShow] {Time.time - t0:0.0}s {label}: longe | {conv.DebugState}");
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActJourney, GameScene.Road);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Road");
            yield return new WaitForSeconds(3f);
            var pc = Object.FindAnyObjectByType<PlayerController>();
            pc.CanMove = true;
            var pad = InputSystem.AddDevice<Gamepad>("ConvShowPad");
            var convs = Object.FindObjectsByType<StreetConversation>(FindObjectsSortMode.None).OrderBy(c => c.name).ToArray();
            var nf = Object.FindAnyObjectByType<NightfallController>();
            rec.Begin(80f, 24, true);
            float t0 = Time.time;
            foreach (var c in convs) yield return Visit(pc, pad, c, t0, c.name);
            // a noite fecha: elas saem da rua
            var last = convs.Last();
            var ms = last.GetComponentsInChildren<Animator>(true);
            Vector3 cen = ms.Aggregate(Vector3.zero, (s, a) => s + a.transform.position) / ms.Length;
            var cc = pc.GetComponent<CharacterController>();
            Vector3 eye = cen + (ms[0].transform.forward + ms[1].transform.forward).normalized * 5f; eye.y = pc.transform.position.y;
            cc.enabled = false; pc.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(Vector3.ProjectOnPlane(cen - eye, Vector3.up))); cc.enabled = true;
            pc.SyncCameraState(4f, pc.EyeHeight);
            yield return new WaitForSeconds(2f);
            Debug.Log($"[ConvShow] {Time.time - t0:0.0}s antes da noite: ativos={convs.Sum(c => c.GetComponentsInChildren<Animator>(false).Length)}");
            nf?.SkipToNight();
            yield return new WaitForSeconds(3f);
            Debug.Log($"[ConvShow] {Time.time - t0:0.0}s noite fechada (anoitecer {nf?.Progress:0.00}): ativos={convs.Sum(c => c.GetComponentsInChildren<Animator>(false).Length)}");
            yield return new WaitForSeconds(2f);
            InputSystem.RemoveDevice(pad);
            rec.FinishEarly();
        }
    }
}
