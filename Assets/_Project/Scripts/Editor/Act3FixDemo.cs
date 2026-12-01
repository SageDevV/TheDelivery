using System.Collections;
using System.Reflection;
using TheDelivery.Core;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"act3fix" (2026-11-30): (1) Beat 3 — a Clear para diante da geladeira FECHADA (nenhum pensamento), abre a
    /// porta → "A geladeira está vazia" → "Vou pedir alguma coisa"; (2) sacada — o entregador encara, a lâmpada apaga, ele
    /// sai andando e, ao sumir atrás do prédio, a câmera solta e o controle volta.</summary>
    [InitializeOnLoad]
    public static class Act3FixDemo
    {
        static Act3FixDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "act3fix") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act3, GameScene.Apartment);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindAnyObjectByType<Act3Director>() != null);
            yield return new WaitForSeconds(2f);
            var d = Object.FindAnyObjectByType<Act3Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var cc = pc.GetComponent<CharacterController>();
            var pi = pc.GetComponentInChildren<PlayerInteraction>();
            T F<T>(string n) => (T)typeof(Act3Director).GetField(n, I).GetValue(d);
            void Put(Vector3 p, Vector3 look, float pitch)
            {
                if (NavMesh.SamplePosition(p, out var h, 2.5f, NavMesh.AllAreas)) p = h.position;
                Vector3 f = look - p; f.y = 0f;
                cc.enabled = false; pc.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f)); cc.enabled = true;
                pc.SyncCameraState(pitch, pc.EyeHeight);
            }
            float t0 = 0f;
            void Log(string s) => Debug.Log($"[Act3Fix] {Time.time - t0:0.0}s {s} | pensando={(ThoughtSystem.Instance != null && ThoughtSystem.Instance.IsShowing)} podeMover={pc.CanMove}");

            var fridgeZone = F<Transform>("fridgeZone");
            var door = (FridgeDoor)typeof(Act3Director).GetMethod("ResolveFridgeDoor", I).Invoke(d, null);
            Log($"porta da geladeira: {(door != null ? door.name : "NENHUMA")} fechada={door?.IsClosed}");

            rec.Begin(80f, 24, true);
            t0 = Time.time;
            d.AdvanceToBeat(Act3Beat.HungerAndOrder);
            yield return null;
            Log("Beat 3: fome");
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);
            // diante da geladeira fechada — antes, só chegar aqui já disparava o pensamento
            Vector3 front = door.transform.position + door.transform.forward * 0.9f;
            Put(front, door.transform.position, 12f);
            for (int i = 0; i < 8; i++) { yield return new WaitForSeconds(0.5f); if (i % 2 == 1) Log("diante da geladeira FECHADA"); }
            door.Interact(pi); Log("ABRE a geladeira");
            for (int i = 0; i < 10; i++) { yield return new WaitForSeconds(0.5f); if (i % 2 == 1) Log("depois de abrir"); }
            yield return new WaitUntil(() => (ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing) || Time.time - t0 > 35f);
            yield return new WaitForSeconds(1f);
            Log("pensamentos da geladeira terminaram");

            // (2) sacada
            d.StopAllCoroutines();
            var balcony = F<Transform>("balconyPoint");
            var dman = F<GameObject>("deliveryman");
            var bpoint = F<Transform>("deliverymanBalconyPoint");
            if (balcony != null) Put(balcony.position, bpoint != null ? bpoint.position : balcony.position + balcony.forward, 10f);
            // como no jogo: RevealBalconyDeliveryman o põe lá embaixo, no ponto da sacada, encarando-a
            typeof(Act3Director).GetMethod("ActivateDeliverymanAt", I).Invoke(d, new object[] { bpoint, true });
            yield return new WaitForSeconds(1f);
            Log($"na sacada (entregador em {bpoint?.position})");
            var sight = (IEnumerator)typeof(Act3Director).GetMethod("BalconyDeliverymanSighting", I).Invoke(d, null);
            bool done = false;
            d.StartCoroutine(Wrap(sight, () => done = true));
            float last = -1f; bool wasFocus = false;
            while (!done && Time.time - t0 < 78f)
            {
                bool focus = typeof(Act3Director).GetField("cameraFocusRoutine", I).GetValue(d) != null;
                if (focus != wasFocus) { Log(focus ? "câmera TRAVADA no entregador" : $"câmera SOLTA (entregador ativo={dman != null && dman.activeInHierarchy}, dist={(dman != null ? Vector3.Distance(dman.transform.position, pc.transform.position) : -1):0.0})"); wasFocus = focus; }
                if (Time.time - last > 1f) { last = Time.time; Log($"entregador ativo={dman != null && dman.activeInHierarchy} pos={(dman != null ? dman.transform.position.ToString("0.0") : "-")}"); }
                yield return null;
            }
            Log("fim da cena da sacada");
            yield return new WaitForSeconds(2f);
            rec.FinishEarly();
        }

        private static IEnumerator Wrap(IEnumerator inner, System.Action onDone)
        {
            yield return inner;
            onDone();
        }
    }
}
