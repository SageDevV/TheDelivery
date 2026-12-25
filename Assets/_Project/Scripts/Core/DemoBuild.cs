using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheDelivery.Core
{
    /// <summary>
    /// DEMONSTRAÇÃO (2026-12-24). Pedido: "gere um build do jogo somente com o ato nightmare. É como se fosse uma demo".
    /// O símbolo THEDELIVERY_DEMO entra só nessa build (GameBuild, extraScriptingDefines): o jogo normal não muda.
    /// Na demo: o menu tem fundo próprio (sem a Apartment) e só "Novo Jogo" e "Sair"; o fim do pesadelo mostra o cartão de
    /// fim (<see cref="TheDelivery.UI.DemoEndScreen"/>) e volta ao menu em vez de abrir a Cafeteria.
    /// No Editor, o arquivo Temp/Demo.on liga o mesmo comportamento, para testar sem gerar a build.
    /// </summary>
    public static class DemoBuild
    {
#if THEDELIVERY_DEMO
        public static bool On => true;
#elif UNITY_EDITOR
        public static bool On => System.IO.File.Exists("Temp/Demo.on");
#else
        public static bool On => false;
#endif

        /// <summary>Teste da demo: "The Delivery Demo.exe -beat 9" pula o menu e começa no beat dado (0 = do começo). Vale uma vez.</summary>
        public static int TakeStartBeat()
        {
            if (!On || taken) return 0;
            taken = true;
            string[] a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-beat");
            return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int b) ? b : 0;
        }
        private static bool taken;

        /// <summary>A próxima carga do pesadelo é uma nova tentativa (ver GameManager.RetryNightmare). Vale uma vez.</summary>
        public static bool Retry;
        public static bool TakeRetry() { bool r = On && Retry; Retry = false; return r; }

        /// <summary>Teste da demo: com "-fps" na linha de comando, escreve no Player.log a fluidez a cada 5 s.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartMeter()
        {
            if (!On || Array.IndexOf(Environment.GetCommandLineArgs(), "-fps") < 0) return;
            var go = new GameObject("DemoFps"); UnityEngine.Object.DontDestroyOnLoad(go); go.AddComponent<Meter>();
        }

        private sealed class Meter : MonoBehaviour
        {
            private readonly List<float> frames = new List<float>();
            private float clock;
            private void Update()
            {
                frames.Add(Time.unscaledDeltaTime); clock += Time.unscaledDeltaTime;
                if (clock < 5f) return;
                frames.Sort(); int n = frames.Count;
                Debug.Log($"[DemoFps] {Time.realtimeSinceStartup:0} s | {Screen.width}x{Screen.height} | média {n / clock:0} fps | 1% pior {1f / frames[Mathf.Clamp(n - 1 - n / 100, 0, n - 1)]:0} fps | pior quadro {frames[n - 1] * 1000f:0} ms");
                frames.Clear(); clock = 0f;
            }
        }
    }
}
