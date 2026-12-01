using System.Collections;
using System.Reflection;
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
    /// <summary>"heightshow" (2026-11-30): a Clear com 1,56 m no apartamento — olhar a bancada e a geladeira em pé,
    /// agachar e levantar (Ctrl), sentar no sofá e levantar (a câmera volta à altura dos olhos do Player, não a 1,65 fixo).
    /// Registra a altura da câmera acima dos pés e o alvo da interação.</summary>
    [InitializeOnLoad]
    public static class HeightShowDemo
    {
        static HeightShowDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "heightshow") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(Run(rec));
        };

        private static void Keys(params Key[] k)
        {
            var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(kb, new KeyboardState(k));
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.Act3, GameScene.Apartment);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Apartment" && Object.FindAnyObjectByType<Act3Director>() != null);
            yield return new WaitForSeconds(2f);
            var d = Object.FindAnyObjectByType<Act3Director>();
            d.StopAllCoroutines();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var cc = pc.GetComponent<CharacterController>();
            var pi = pc.GetComponentInChildren<PlayerInteraction>();
            pc.CanMove = true; pi.InteractionEnabled = true;
            var fridge = (Transform)typeof(Act3Director).GetField("fridgeZone", I).GetValue(d);
            var sofa = (SittableChair)typeof(Act3Director).GetField("sofaChair", I).GetValue(d);
            var cam = pc.CameraHolder;
            void Put(Vector3 p, Vector3 look, float pitch)
            {
                if (NavMesh.SamplePosition(p, out var h, 2.5f, NavMesh.AllAreas)) p = h.position;
                Vector3 f = look - p; f.y = 0f;
                cc.enabled = false; pc.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f)); cc.enabled = true;
                pc.SyncCameraState(pitch, pc.EyeHeight);
            }
            void Log(string tag)
            {
                string target = pi.Current != null ? $"{(pi.Current as Component)?.name} \"{pi.Current.InteractionPrompt}\"" : "-";
                Debug.Log($"[HeightShow] {tag}: olhos={cam.position.y - pc.transform.position.y:0.00} m acima dos pés  capsula={cc.height:0.00}  agachada={pc.IsCrouching} podeMover={pc.CanMove} Ctrl={(Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed)}  mira={target}");
            }
            rec.Begin(34f, 24, true);
            // 1. geladeira em pé (olhando para ela)
            if (fridge != null) { Put(fridge.position - fridge.forward * 0.2f, fridge.position + fridge.forward, 8f); }
            yield return new WaitForSeconds(2.5f); Log("em pé, diante da geladeira");
            // 2. agacha (Ctrl segurado) e levanta
            pc.CanMove = true; Keys(Key.LeftCtrl); yield return new WaitForSeconds(0.3f); Log("Ctrl apertado"); yield return new WaitForSeconds(2.2f); Log("agachada");
            Keys(); yield return new WaitForSeconds(2.5f); Log("levantou");
            // 3. olha para baixo: o próprio corpo (1,56 m) sob a câmera
            pc.SyncCameraState(70f, pc.EyeHeight); yield return new WaitForSeconds(2.5f); Log("olhando para os pés");
            pc.SyncCameraState(5f, pc.EyeHeight);
            // 4. sofá: senta e levanta
            if (sofa != null)
            {
                Vector3 sp = sofa.transform.position;
                Put(sp + sofa.transform.forward * 1.1f, sp, 15f);
                yield return new WaitForSeconds(1.5f); Log("diante do sofá");
                sofa.Interact(pi);
                yield return new WaitUntil(() => sofa.IsSeated);
                yield return new WaitForSeconds(3f); Log("sentada");
                sofa.StandUp();
                yield return new WaitUntil(() => !sofa.IsSeated);
                yield return new WaitForSeconds(2.5f); Log("levantou do sofá");
            }
            yield return new WaitForSeconds(2f);
            rec.FinishEarly();
        }
    }
}
