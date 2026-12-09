using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência: o celular da Clear morre ao acordar (tela trincada, pisca e apaga, ela o larga no asfalto),
    /// o isqueiro acende no cortiço escuro, e na delegacia o isqueiro vai para a mão esquerda com o revólver na direita.
    /// Temp/GameScreenshot.pending: "120 Assets/Scenes/Finale.unity act7lightervideo" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7LighterFilm
    {
        static Act7LighterFilm() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7lightervideo") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1920, 1080);
            rec.StartCoroutine(Film(rec));
        }

        private static IEnumerator Film(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7LighterFilm] sem diretor/jogador"); yield break; }

            // 1) despertar: o celular morre
            dir.AdvanceToBeat(Act7Beat.AftermathHook);
            yield return null;
            rec.Begin(40f, 24, recordAudio: true);
            yield return new WaitForSeconds(13.5f);
            Pacify();

            // 2) cortiço no escuro: o isqueiro aceso, ela olha em volta, apaga e acende de novo
            dir.AdvanceToBeat(Act7Beat.SlumCourtyardStalk);
            yield return new WaitForSeconds(0.6f);
            Pacify();
            var lighter = Object.FindAnyObjectByType<Act7Lighter>();
            float y0 = pc.transform.eulerAngles.y;
            for (float t = 0f; t < 10f; t += Time.deltaTime)
            {
                Pacify();
                if (lighter != null)
                {
                    if (t > 0.2f && t < 0.3f && !lighter.On) lighter.Toggle();
                    if (t > 5.2f && t < 5.3f && lighter.On) lighter.Toggle();
                    if (t > 6.8f && t < 6.9f && !lighter.On) lighter.Toggle();
                }
                pc.transform.rotation = Quaternion.Euler(0f, y0 + Mathf.Sin(t * 0.5f) * 40f, 0f);
                pc.SyncCameraState(8f + Mathf.Sin(t * 0.7f) * 6f, pc.StandEyeHeight);
                yield return null;
            }

            // 3) delegacia no apagão: isqueiro na esquerda, revólver na direita
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(0.3f);
            dir.AdvanceToBeat(Act7Beat.PrecinctShowdown);
            yield return new WaitForSeconds(0.3f);
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.SetPositionAndRotation(new Vector3(50f, 0.52f, 417.0f), Quaternion.Euler(0f, 0f, 0f));
            if (cc != null) cc.enabled = true;
            for (float t = 0f; t < 9f; t += Time.deltaTime)
            {
                Pacify();
                pc.transform.rotation = Quaternion.Euler(0f, -60f + t * 14f, 0f);
                pc.SyncCameraState(4f, pc.StandEyeHeight);
                yield return null;
            }
            Debug.Log("[Act7LighterFilm] concluído");
        }

        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "MicrophoneNoiseSensor") mb.enabled = false;
            }
            var st = Object.FindAnyObjectByType<Act7SlumStalkerController>();
            if (st != null && st.LeninRoot != null && st.LeninRoot.activeSelf) st.LeninRoot.SetActive(false);
        }
    }
}
