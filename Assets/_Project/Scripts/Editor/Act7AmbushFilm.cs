using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência da EMBOSCADA NO BALCÃO (Ato 7, fase B): entra no saguão, fala com o policial, socos na
    /// porta de aço, deboche, apagão, Lenin revelado atrás dele, decapitação, e o começo da caçada.
    /// Temp/GameScreenshot.pending: "130 Assets/Scenes/Finale.unity act7ambushvideo" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7AmbushFilm
    {
        static Act7AmbushFilm() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7ambushvideo") return;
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
            if (dir == null || pc == null) { Debug.LogWarning("[Act7AmbushFilm] sem diretor/jogador"); yield break; }

            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(1.0f);
            rec.Begin(72f, 24, recordAudio: true);
            yield return new WaitForSeconds(3.0f);

            var talk = Object.FindAnyObjectByType<Act7PrecinctCopTalk>();
            for (float w = 0f; talk != null && !talk.Available && w < 12f; w += Time.deltaTime) yield return null;
            if (talk != null && talk.Available) talk.Interact(null);
            else dir.AdvanceToBeat(Act7Beat.PrecinctAmbush);

            float guard = 0f;
            while (dir.CurrentBeat != Act7Beat.PrecinctHunt && guard < 85f) { guard += Time.deltaTime; yield return null; }
            Debug.Log($"[Act7AmbushFilm] emboscada terminou em {guard:0.0}s");

            // começo da caçada: ela recua para o lado do registro de ocorrências (sem captura no vídeo)
            foreach (var c in Object.FindObjectsByType<TheDelivery.AI.KillerCapture>(FindObjectsSortMode.None)) c.enabled = false;
            yield return new WaitForSeconds(1.3f);   // deixa o Lenin arrancar na direção dela
            foreach (var c in Object.FindObjectsByType<TheDelivery.AI.KillerCapture>(FindObjectsSortMode.None)) c.enabled = false;
            foreach (var ai in Object.FindObjectsByType<TheDelivery.AI.AntagonistAI>(FindObjectsSortMode.None)) ai.SuspendForDirector();
            Vector3 a = pc.transform.position, b = new Vector3(45.6f, a.y, 416.9f);
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                pc.CanMove = false;
                var cc = pc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                pc.transform.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / 1.6f));
                if (cc != null) cc.enabled = true;
                yield return null;
            }
            yield return new WaitForSeconds(4f);
            Debug.Log("[Act7AmbushFilm] concluído");
        }
    }
}
