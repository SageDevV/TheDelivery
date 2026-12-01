using System.Collections;
using System.Linq;
using System.Reflection;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"act4fine" (2026-11-30): (5) como no jogo de verdade, a interação vem DESLIGADA do Ato 3 (a Clear foi
    /// dormir); a caçada começa e ela se esconde com F no primeiro esconderijo que mirar. (1) A checagem da bateria: o
    /// pensamento por cima da tela do celular.</summary>
    [InitializeOnLoad]
    public static class Act4FineDemo
    {
        static Act4FineDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "act4fine") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static IEnumerator PressF()
        {
            var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.F));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act4, GameScene.Apartment);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindAnyObjectByType<Act4Director>() != null);
            yield return new WaitForSeconds(2f);
            var d = Object.FindAnyObjectByType<Act4Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var cc = pc.GetComponent<CharacterController>();
            var pi = pc.GetComponentInChildren<PlayerInteraction>();
            rec.Begin(80f, 24, true);
            float t0 = Time.time;
            void Log(string s) => Debug.Log($"[Act4Fine] {Time.time - t0:0.0}s {s} | beat={d.CurrentBeat} interação={pi.InteractionEnabled} mira={(pi.Current != null ? pi.Current.InteractionPrompt : "-")} escondida={PlayerHiding.Instance?.IsHidden}");
            // (5) a interação chega desligada, como depois do "ir dormir" do Ato 3
            pi.InteractionEnabled = false;
            Log("interação desligada (herdada do Ato 3)");
            d.AdvanceToBeat(Act4Beat.Discovery);
            yield return null;
            // pula a passagem do vulto: espera ela poder andar
            yield return new WaitUntil(() => pc.CanMove || Time.time - t0 > 25f);
            Log("vulto passou; caçada prestes a começar");
            // esconderijo mais perto, de frente
            var spot = Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).First(h => h.name == "HideSpot_Wardrobe");
            var col = spot.GetComponentInChildren<Collider>();
            Vector3 c = col != null ? col.bounds.center : spot.transform.position;
            Vector3 front = c + spot.transform.forward * 1.1f; front.y = pc.transform.position.y;
            if (NavMesh.SamplePosition(front, out var h, 1.5f, NavMesh.AllAreas)) front = h.position;
            cc.enabled = false; pc.transform.SetPositionAndRotation(front, Quaternion.LookRotation(Vector3.ProjectOnPlane(c - front, Vector3.up))); cc.enabled = true;
            float pitch = Mathf.Atan2(pc.transform.position.y + pc.EyeHeight - c.y, Vector3.ProjectOnPlane(c - front, Vector3.up).magnitude) * Mathf.Rad2Deg;
            pc.SyncCameraState(pitch, pc.EyeHeight);
            yield return new WaitForSeconds(1f);
            Log($"diante do esconderijo {spot.transform.parent?.name}/{spot.name}");
            yield return PressF();
            yield return new WaitForSeconds(2f);
            Log("depois do F");
            if (PlayerHiding.Instance.IsHidden) { PlayerHiding.Instance.ExitHideSpot(); yield return new WaitForSeconds(1.5f); }
            // (1) a bateria: pensamento por cima do celular
            d.AdvanceToBeat(Act4Beat.DeadPhone);
            yield return null;
            var phoneObj = (GameObject)typeof(Act4Director).GetField("phoneObject", I).GetValue(d);
            var phone = phoneObj.GetComponentInChildren<DeadPhone>(true);
            yield return new WaitUntil(() => phone.CanInteract || Time.time - t0 > 50f);
            phone.Interact(null);
            Log("pegou o celular (bateria)");
            yield return new WaitUntil(() => (ThoughtSystem.Instance != null && ThoughtSystem.Instance.IsShowing) || Time.time - t0 > 70f);
            Log("pensamento na tela, com o celular");
            yield return new WaitForSeconds(4f);
            yield return new WaitUntil(() => d.CurrentBeat == Act4Beat.RunToLandline || Time.time - t0 > 76f);
            yield return new WaitForSeconds(2f);
            rec.FinishEarly();
        }
    }
}
