using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência (2026-12-11): entrada da Delegacia com as portas interativas e a cutscene do policial refeita.
    /// Praça → abre a porta de vidro → antessala → abre a porta de aço → fala com o policial (modelo novo, sentado) →
    /// ele pede e a Clear vai FECHAR a porta de aço → socos (sem risada) → apagão: ela de costas, ele surge atrás do
    /// policial em silêncio, só o drone grave → decapitação → começo da caçada.
    /// Temp/GameScreenshot.pending: "300 Assets/Scenes/Finale.unity act7precinctdoors".
    /// </summary>
    [InitializeOnLoad]
    public static class Act7PrecinctDoorsFilm
    {
        static Act7PrecinctDoorsFilm() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7precinctdoors") return;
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
            var hub = Object.FindAnyObjectByType<Act7PrecinctInterior>();
            if (dir == null || pc == null || hub == null) { Debug.LogWarning("[Act7PrecinctDoorsFilm] sem diretor/jogador/hub"); yield break; }

            dir.AdvanceToBeat(Act7Beat.PrecinctArrival);
            yield return new WaitForSeconds(1.0f);
            foreach (var ai in Object.FindObjectsByType<TheDelivery.AI.AntagonistAI>(FindObjectsSortMode.None)) ai.SuspendForDirector();
            Teleport(pc, new Vector3(47.5f, 0.05f, 393.5f), 20f, 24f);
            yield return new WaitForSeconds(0.6f);
            rec.Begin(170f, 24, recordAudio: true);

            // chão da praça em frente à Delegacia (antes: asfalto e praça no mesmo plano → z-fighting), em ângulo rasante
            yield return Look(pc, new Vector3(50f, 0f, 401f), 1.6f);
            yield return Walk(pc, new[] { new Vector3(48.5f, 0, 401.5f) }, 26f);
            yield return Look(pc, new Vector3(56f, 0f, 405f), 1.6f);
            yield return Look(pc, new Vector3(44f, 0f, 405f), 1.8f);
            yield return Walk(pc, new[] { new Vector3(50f, 0, 408.4f) }, 14f);
            yield return Look(pc, new Vector3(50f, 0.48f, 411.9f), 1.4f);   // soleira

            // porta de vidro: fechada, ela abre
            yield return Walk(pc, new[] { new Vector3(50f, 0, 411.35f) }, 6f);
            yield return Look(pc, new Vector3(50.6f, 1.2f, 412.3f), 1.2f);
            var glass = hub.GlassDoor;
            if (glass != null) glass.Interact(null);
            yield return Look(pc, new Vector3(50f, 1.3f, 415f), 1.6f);
            yield return Walk(pc, new[] { new Vector3(50f, 0, 413.5f) }, 6f);
            if (dir.CurrentBeat != Act7Beat.PrecinctLobby) dir.AdvanceToBeat(Act7Beat.PrecinctLobby);

            // porta de aço: começa FECHADA
            yield return Look(pc, new Vector3(50f, 1.4f, 415f), 1.8f);
            yield return Walk(pc, new[] { new Vector3(50f, 0, 414.15f) }, 8f);
            var steel = hub.SecurityDoor;
            for (float w = 0f; steel != null && !steel.CanInteract && w < 6f; w += Time.deltaTime) yield return null;
            yield return Look(pc, new Vector3(50.6f, 1.3f, 415f), 0.8f);
            if (steel != null) steel.Interact(null);
            yield return Look(pc, new Vector3(50f, 1.5f, 419f), 1.4f);
            yield return Walk(pc, new[] { new Vector3(50f, 0, 416.6f) }, 6f);
            yield return Look(pc, hub.CopHeadBone != null ? hub.CopHeadBone.position : new Vector3(50f, 1.6f, 419.3f), 1.5f);

            var talk = Object.FindAnyObjectByType<Act7PrecinctCopTalk>();
            for (float w = 0f; talk != null && !talk.Available && w < 12f; w += Time.deltaTime) yield return null;
            if (talk != null && talk.Available) talk.Interact(null);
            else dir.AdvanceToBeat(Act7Beat.PrecinctAmbush);
            rec.StartCoroutine(WatchTerror(dir));

            // o policial pede: ela mesma vai fechar a porta de aço
            var ambush = hub.GetComponent<Act7PrecinctAmbush>();
            for (float w = 0f; ambush != null && !ambush.WaitingForDoor && w < 20f; w += Time.deltaTime) yield return null;
            if (ambush != null && ambush.WaitingForDoor)
            {
                yield return new WaitForSeconds(0.8f);
                yield return Look(pc, new Vector3(50f, 1.4f, 415f), 1.0f);
                yield return Walk(pc, new[] { new Vector3(50.3f, 0, 416.0f) }, 10f);
                yield return Look(pc, new Vector3(49.6f, 1.3f, 414.4f), 0.9f);
                if (steel != null) steel.Interact(null);
                yield return Look(pc, new Vector3(50f, 1.4f, 415f), 1.2f);
            }

            float guard = 0f;
            while (dir.CurrentBeat != Act7Beat.PrecinctHunt && guard < 100f) { guard += Time.deltaTime; yield return null; }
            Debug.Log($"[Act7PrecinctDoorsFilm] emboscada terminou em {guard:0.0}s");
            foreach (var c in Object.FindObjectsByType<TheDelivery.AI.KillerCapture>(FindObjectsSortMode.None)) c.enabled = false;
            yield return new WaitForSeconds(1.3f);
            foreach (var c in Object.FindObjectsByType<TheDelivery.AI.KillerCapture>(FindObjectsSortMode.None)) c.enabled = false;
            foreach (var ai in Object.FindObjectsByType<TheDelivery.AI.AntagonistAI>(FindObjectsSortMode.None)) ai.SuspendForDirector();
            yield return new WaitForSeconds(3f);
            rec.FinishEarly();
            Debug.Log("[Act7PrecinctDoorsFilm] concluído");
        }

        /// <summary>Mede o "raio de terror" (batimento/FearGrain) e o pavor do Lenin durante a cutscene e no começo da caçada.</summary>
        private static IEnumerator WatchTerror(Act7Director dir)
        {
            float fearCut = 0f, grainCut = 0f, dreadCut = 0f, fearHunt = 0f, dreadHunt = 0f, t = 0f;
            var grain = Object.FindAnyObjectByType<TheDelivery.FX.FearGrain>();
            while (t < 140f)
            {
                bool hunt = dir.CurrentBeat == Act7Beat.PrecinctHunt;
                float f = TheDelivery.Player.ProximityHeartbeat.Fear, g = grain != null ? grain.Strength : 0f, d = Act7KillerDread.Level;
                if (!hunt) { fearCut = Mathf.Max(fearCut, f); grainCut = Mathf.Max(grainCut, g); dreadCut = Mathf.Max(dreadCut, d); }
                else { fearHunt = Mathf.Max(fearHunt, f); dreadHunt = Mathf.Max(dreadHunt, d); if (t > 0f && fearHunt > 0f && dreadHunt > 0f) break; }
                t += Time.deltaTime;
                yield return null;
            }
            Debug.Log($"[Act7PrecinctDoorsFilm] terror na cutscene: batimento {fearCut:0.00}, granulado {grainCut:0.00}, pavor {dreadCut:0.00} | na caçada: batimento {fearHunt:0.00}, pavor {dreadHunt:0.00}");
        }

        private static void Teleport(PlayerController pc, Vector3 pos, float yaw, float pitch)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            pc.SyncCameraState(pitch, pc.EyeHeight);
        }

        private static IEnumerator Walk(PlayerController pc, Vector3[] pts, float pitch)
        {
            foreach (var p in pts)
            {
                float t0 = Time.time;
                while (Time.time - t0 < 12f)
                {
                    pc.CanMove = false;
                    Vector3 to = p - pc.transform.position; to.y = 0f;
                    if (to.magnitude < 0.3f) break;
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 140f * Time.deltaTime);
                    pc.ScriptedMove = new Vector2(0f, 1f);
                    pc.SyncCameraState(pitch, pc.EyeHeight);
                    yield return null;
                }
            }
            pc.ScriptedMove = Vector2.zero;
        }

        private static IEnumerator Look(PlayerController pc, Vector3 target, float hold)
        {
            pc.ScriptedMove = Vector2.zero;
            float t0 = Time.time;
            while (Time.time - t0 < hold)
            {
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
}
