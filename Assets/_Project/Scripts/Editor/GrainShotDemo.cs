using System.Collections;
using System.IO;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"grainshot": captura da TELA (com overlays) sem e com o granulado forçado no máximo, no Ato 5.</summary>
    [InitializeOnLoad]
    public static class GrainShotDemo
    {
        static GrainShotDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "grainshot") return;
            var go = new GameObject("GrainShot"); Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>().StartCoroutine(Run());
        };
        private sealed class Runner : MonoBehaviour { }

        private static IEnumerator Run()
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActEscape, GameScene.Escape);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Escape");
            yield return new WaitForSeconds(8f);
            Directory.CreateDirectory("Temp/GrainShot");
            FearGrain.DebugForce = -1f; yield return new WaitForSeconds(2f);
            ScreenCapture.CaptureScreenshot("Temp/GrainShot/off.png"); yield return new WaitForSeconds(0.5f);
            FearGrain.DebugForce = 1f; yield return new WaitForSeconds(2f);
            var fg = Object.FindAnyObjectByType<FearGrain>();
            Debug.Log($"[GrainShot] fg={(fg != null)} strength={(fg != null ? fg.Strength : -1):0.00} screen={Screen.width}x{Screen.height}");
            ScreenCapture.CaptureScreenshot("Temp/GrainShot/on.png"); yield return new WaitForSeconds(0.5f);
            // o mesmo quadro pelo gravador (câmera + overlays convertidos)
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            rec.RenderActiveCamera = true;
            rec.Begin(1.5f, 24, false);
            yield return new WaitForSeconds(2.5f);
            FearGrain.DebugForce = -1f;
            File.WriteAllText("Temp/GrainShot/done.txt", "ok");
            EditorApplication.isPlaying = false;
        }
    }
}
