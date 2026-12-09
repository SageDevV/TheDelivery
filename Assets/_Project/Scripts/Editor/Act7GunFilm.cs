using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência do CONFRONTO COM O REVÓLVER (Ato 7, fase C): pega a arma no arsenal, o Lenin entra, cada
    /// acerto o faz reagir/fugir/voltar (retorno encurtado para o vídeo), o 5º acerto o mata e o ato termina.
    /// A mira é guiada para o peito dele, mas o tremor e o recuo são os reais da arma.
    /// Temp/GameScreenshot.pending: "220 Assets/Scenes/Finale.unity act7gunvideo" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7GunFilm
    {
        static Act7GunFilm() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private const float F = 0.52f;

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7gunvideo") return;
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
            var interior = Object.FindAnyObjectByType<Act7PrecinctInterior>();
            if (dir == null || pc == null || interior == null) { Debug.LogWarning("[Act7GunFilm] sem diretor/jogador/interior"); yield break; }

            // arsenal no escuro, diante do armário de armas
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(0.5f);
            interior.SetPower(false, instant: true);
            Place(pc, new Vector3(61.2f, F, 426.6f), new Vector3(62.0f, 1.55f, 428.1f));
            yield return new WaitForSeconds(0.5f);
            rec.Begin(118f, 24, recordAudio: true);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { Place(pc, new Vector3(61.2f, F, 426.6f), new Vector3(62.0f, 1.55f, 428.1f)); yield return null; }

            dir.AdvanceToBeat(Act7Beat.PrecinctShowdown);   // pega o revólver (Take) e arma a vida do Lenin
            yield return null;
            var health = interior.GetComponent<CreatureHealth>();
            var gun = pc.GetComponent<PlayerGun>();
            if (health == null || gun == null) { Debug.LogWarning("[Act7GunFilm] sem CreatureHealth/PlayerGun"); yield break; }
            health.ReturnDelay = 3.5f;
            var stalker = Object.FindAnyObjectByType<Act7SlumStalkerController>();

            // vira para a porta do corredor e espera
            Vector3 stand = new Vector3(61.6f, F, 427.0f);
            Vector3 door = new Vector3(59.15f, 1.35f, 423.0f);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                Place(pc, Vector3.Lerp(new Vector3(61.2f, F, 426.6f), stand, t / 1.2f), Vector3.Lerp(new Vector3(62.0f, 1.55f, 428.1f), door, Mathf.SmoothStep(0f, 1f, t / 1.2f)));
                yield return null;
            }

            int round = 0;
            float total = 0f;
            Vector3 look = door;
            while (!health.Dead && total < 105f)
            {
                round++;
                // espera ele estar visível, vulnerável e perto
                float wait = 0f;
                while (total < 105f)
                {
                    KeepAlive();
                    Transform lenin = stalker != null && stalker.LeninRoot != null ? stalker.LeninRoot.transform : null;
                    bool visible = lenin != null && lenin.gameObject.activeInHierarchy && health.Vulnerable;
                    float d = visible ? Vector3.Distance(lenin.position, stand) : 99f;
                    Vector3 target = visible && d < 14f ? lenin.position + Vector3.up * 1.2f : door;
                    look = Vector3.Lerp(look, target, 1f - Mathf.Exp(-5f * Time.deltaTime));
                    Aim(pc, stand, look);
                    if (visible && d < 6.5f && Vector3.Angle(pc.GetComponentInChildren<Camera>().transform.forward, target - (stand + Vector3.up * pc.StandEyeHeight)) < 6f) break;
                    wait += Time.deltaTime; total += Time.deltaTime;
                    if (visible && wait > 10f && lenin != null)
                    {
                        // fallback: põe ele no corredor diante da porta, vindo atrás dela
                        var agent = lenin.GetComponent<UnityEngine.AI.NavMeshAgent>();
                        if (agent != null && agent.enabled) agent.Warp(new Vector3(59.15f, F, 421.9f));
                        if (stalker.AI != null) stalker.AI.InvestigateFromDirector(stand);
                        wait = 0f;
                    }
                    yield return null;
                }
                // firma a mira e atira (primeiro tiro de cada rodada sai do quadril, às vezes erra)
                gun.ForceSteady = round > 1;
                for (float t = 0f; t < (round > 1 ? 0.55f : 0.15f); t += Time.deltaTime)
                {
                    KeepAlive();
                    Transform lenin = stalker.LeninRoot.transform;
                    look = Vector3.Lerp(look, lenin.position + Vector3.up * 1.2f, 1f - Mathf.Exp(-9f * Time.deltaTime));
                    Aim(pc, stand, look); total += Time.deltaTime;
                    yield return null;
                }
                int before = health.HitCount;
                for (int shot = 0; shot < 3 && health.HitCount == before && !health.Dead; shot++)
                {
                    while (!gun.TryFire()) { KeepAlive(); Aim(pc, stand, look); total += Time.deltaTime; yield return null; }
                    for (float t = 0f; t < 0.8f; t += Time.deltaTime)
                    {
                        KeepAlive();
                        Transform lenin = stalker.LeninRoot.transform;
                        if (health.Vulnerable) look = Vector3.Lerp(look, lenin.position + Vector3.up * 1.2f, 1f - Mathf.Exp(-6f * Time.deltaTime));
                        Aim(pc, stand, look); total += Time.deltaTime;
                        yield return null;
                    }
                }
                gun.ForceSteady = false;
                Debug.Log($"[Act7GunFilm] rodada {round}: acertos {health.HitCount}/{health.MaxHits}, balas {gun.Loaded}+{gun.Reserve}");
                // acompanha a reação e a fuga; recarrega se precisar
                for (float t = 0f; t < 2.5f && !health.Dead; t += Time.deltaTime)
                {
                    KeepAlive();
                    Transform lenin = stalker.LeninRoot.transform;
                    if (lenin.gameObject.activeInHierarchy) look = Vector3.Lerp(look, lenin.position + Vector3.up * 1.1f, 1f - Mathf.Exp(-3f * Time.deltaTime));
                    Aim(pc, stand, look); total += Time.deltaTime;
                    yield return null;
                }
                if (!health.Dead && gun.Loaded < 3)
                {
                    var r = typeof(PlayerGun).GetMethod("StartReload", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    r?.Invoke(gun, null);
                }
            }
            Debug.Log($"[Act7GunFilm] Lenin morto={health.Dead} em {total:0.0}s");
            // fica olhando o corpo enquanto o ato fecha
            for (float t = 0f; t < 22f; t += Time.deltaTime)
            {
                if (stalker != null && stalker.LeninRoot != null)
                    look = Vector3.Lerp(look, stalker.LeninRoot.transform.position + Vector3.up * 0.3f, 1f - Mathf.Exp(-2f * Time.deltaTime));
                if (pc.CanMove) Aim(pc, stand, look);
                yield return null;
            }
            Debug.Log("[Act7GunFilm] concluído");
        }

        /// <summary>O vídeo não pode terminar em captura: a pegada do Lenin fica desligada.</summary>
        private static void KeepAlive()
        {
            foreach (var c in Object.FindObjectsByType<TheDelivery.AI.KillerCapture>(FindObjectsSortMode.None)) c.enabled = false;
        }

        private static void Aim(PlayerController pc, Vector3 pos, Vector3 look)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 to = look - (pos + Vector3.up * pc.StandEyeHeight);
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float yaw = flat.sqrMagnitude > 0.001f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : pc.transform.eulerAngles.y;
            float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg;
            pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
            if (pc.CameraHolder != null) pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private static void Place(PlayerController pc, Vector3 pos, Vector3 look) => Aim(pc, pos, look);
    }
}
