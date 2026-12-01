using System.Collections;
using System.Linq;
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
    /// <summary>"pocketshow" (2026-11-30): Ato 4, Beat 4 — a Clear pega o celular na cabeceira, vê a bateria vazia e
    /// GUARDA no bolso (o aparelho desce para fora da tela com o farfalhar da roupa; o modelo da cabeceira some).</summary>
    [InitializeOnLoad]
    public static class PocketShowDemo
    {
        static PocketShowDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "pocketshow") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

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
            var phoneObj = (GameObject)typeof(Act4Director).GetField("phoneObject", I).GetValue(d);
            var phone = phoneObj.GetComponentInChildren<DeadPhone>(true);
            float t0 = Time.time;
            int Visible() => phoneObj.GetComponentsInChildren<Renderer>(true).Count(r => r.enabled);
            void Log(string s) => Debug.Log($"[PocketShow] {Time.time - t0:0.0}s {s} | beat={d.CurrentBeat} renderers_visiveis={Visible()} interativo={phone.CanInteract} podeMover={pc.CanMove}");

            d.AdvanceToBeat(Act4Beat.DeadPhone);
            yield return null;
            // na frente da cabeceira, olhando o celular
            Vector3 ph = phone.transform.position;
            Vector3 dir = Vector3.ProjectOnPlane(pc.transform.position - ph, Vector3.up).normalized;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            Vector3 at = ph + dir * 0.8f; at.y = pc.transform.position.y;
            if (NavMesh.SamplePosition(at, out var h, 1.5f, NavMesh.AllAreas)) at = h.position;
            cc.enabled = false; pc.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(ph - at, Vector3.up))); cc.enabled = true;
            float pitch = Mathf.Atan2(at.y + pc.EyeHeight - ph.y, Vector3.Distance(new Vector3(at.x, 0, at.z), new Vector3(ph.x, 0, ph.z))) * Mathf.Rad2Deg;
            pc.SyncCameraState(pitch, pc.EyeHeight);
            rec.Begin(40f, 24, true);
            t0 = Time.time;
            yield return new WaitUntil(() => phone.CanInteract || Time.time - t0 > 15f);
            yield return new WaitForSeconds(0.8f);
            Log("celular na cabeceira, armado");
            phone.Interact(null);
            Log("pegou o celular");
            yield return new WaitUntil(() => d.CurrentBeat == Act4Beat.RunToLandline || Time.time - t0 > 35f);
            Log("guardou no bolso");
            yield return new WaitForSeconds(4f);
            Log("fim");
            rec.FinishEarly();
        }
    }
}
