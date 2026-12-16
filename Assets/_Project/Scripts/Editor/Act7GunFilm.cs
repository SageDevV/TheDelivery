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
            if (prep == "act7armorytest")
            {
                var r = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
                Object.DontDestroyOnLoad(r.gameObject);
                r.RenderActiveCamera = true;
                r.RenderSize = new Vector2Int(1920, 1080);
                r.StartCoroutine(ArmoryTest(r));
                return;
            }
            if (prep == "act7gunlogic")
            {
                var go = new GameObject("GunLogicTest");
                Object.DontDestroyOnLoad(go);
                go.AddComponent<DemoFrameRecorder>().StartCoroutine(LogicTest());
                return;
            }
            if (prep == "act7gunpose" || prep == "act7gunhand")
            {
                var r = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
                Object.DontDestroyOnLoad(r.gameObject);
                r.RenderActiveCamera = true;
                r.RenderSize = new Vector2Int(1920, 1080);
                r.StartCoroutine(prep == "act7gunhand" ? HandTest(r) : PoseTest(r));
                return;
            }
            if (prep != "act7gunvideo") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1920, 1080);
            rec.StartCoroutine(Film(rec));
        }

        /// <summary>Vídeo (2026-12-12 v2): atalho "Revólver do Agente" → pega a arma do chão ao lado do agente morto →
        /// o Lenin vem → tiro sem atraso → ele foge → ela fica parada e ele NÃO vem → ela vai atrás dele (parado num
        /// cômodo, rosnando) → segundo acerto → foge de novo.</summary>
        private static IEnumerator Film(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var interior = Object.FindAnyObjectByType<Act7PrecinctInterior>();
            var stalker = Object.FindAnyObjectByType<Act7SlumStalkerController>();
            if (dir == null || pc == null || interior == null || stalker == null) { Debug.LogWarning("[Act7GunFilm] faltou algo na cena"); yield break; }
            dir.AdvanceToBeat(Act7Beat.PrecinctArmory);
            yield return new WaitForSeconds(0.6f);
            var pickup = interior.GetComponentInChildren<Act7WeaponPickup>(true);
            Vector3 gunAt = interior.GunPickupPoint.position;
            Vector3 stand = new Vector3(pc.transform.position.x, F, pc.transform.position.z);
            Vector3 look = gunAt;
            rec.Begin(95f, 24, recordAudio: true);
            for (float t = 0f; t < 3f; t += Time.deltaTime) { KeepAlive(); Aim(pc, stand, gunAt); yield return null; }
            pickup.Take();
            yield return null;
            var health = interior.GetComponent<CreatureHealth>();
            var gun = pc.GetComponent<PlayerGun>();
            health.ReturnDelay = 6f;
            Transform lenin = stalker.LeninRoot.transform;

            // ele vem pelo saguão (antes do 1º acerto ainda caça normal)
            var agent = lenin.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled) agent.Warp(new Vector3(50f, F, 416.6f));
            if (stalker.AI != null) stalker.AI.InvestigateFromDirector(stand);
            Vector3 lobby = new Vector3(50f, 1.4f, 416.4f);
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) { KeepAlive(); look = Vector3.Lerp(look, lobby, 1f - Mathf.Exp(-3f * Time.deltaTime)); Aim(pc, stand, look); yield return null; }

            float total = 0f;
            for (int round = 1; round <= 2 && !health.Dead; round++)
            {
                // espera ele visível e a menos de 9 m (ou anda até ele, se ele está parado em outro cômodo)
                while (total < 80f)
                {
                    KeepAlive();
                    bool vis = lenin.gameObject.activeInHierarchy && health.Vulnerable;
                    float d = vis ? Vector3.Distance(lenin.position, stand) : 99f;
                    Vector3 tgt = vis ? lenin.position + Vector3.up * 1.2f : lobby;
                    look = Vector3.Lerp(look, tgt, 1f - Mathf.Exp(-5f * Time.deltaTime));
                    Aim(pc, stand, look);
                    var cam = pc.GetComponentInChildren<Camera>();
                    if (vis && d < 7f && Vector3.Angle(cam.transform.forward, tgt - cam.transform.position) < 6f) break;
                    if (round > 1 && vis && d >= 7f)
                    {
                        // vai atrás dele pelo NavMesh
                        yield return WalkToward(pc, gun, () => lenin.position, 6f, s => stand = s, l => look = l, () => look);
                        continue;
                    }
                    total += Time.deltaTime;
                    yield return null;
                }
                gun.ForceSteady = true;
                for (float t = 0f; t < 0.6f; t += Time.deltaTime) { KeepAlive(); look = Vector3.Lerp(look, lenin.position + Vector3.up * 1.2f, 1f - Mathf.Exp(-9f * Time.deltaTime)); Aim(pc, stand, look); yield return null; }
                int before = health.HitCount;
                for (int shot = 0; shot < 5 && health.HitCount == before && health.Vulnerable && gun.Loaded > 0; shot++)
                {
                    while (!gun.TryFire()) { KeepAlive(); Aim(pc, stand, look); yield return null; }
                    for (float t = 0f; t < 1.0f; t += Time.deltaTime) { KeepAlive(); if (health.Vulnerable) look = Vector3.Lerp(look, lenin.position + Vector3.up * 1.2f, 1f - Mathf.Exp(-6f * Time.deltaTime)); Aim(pc, stand, look); yield return null; }
                }
                gun.ForceSteady = false;
                Debug.Log($"[Act7GunFilm] rodada {round}: acertos {health.HitCount}");
                // vê ele fugir, recarrega e FICA no lugar: ele não vem
                for (float t = 0f; t < 2f; t += Time.deltaTime) { KeepAlive(); if (lenin.gameObject.activeInHierarchy) look = Vector3.Lerp(look, lenin.position + Vector3.up * 1.1f, 1f - Mathf.Exp(-3f * Time.deltaTime)); Aim(pc, stand, look); yield return null; }
                if (gun.Loaded < 6) gun.StartReload();
                Vector3 l0 = Vector3.zero; bool seen = false;
                for (float t = 0f; t < (round == 1 ? 16f : 10f); t += Time.deltaTime)
                {
                    KeepAlive(); Aim(pc, stand, Vector3.Lerp(look, lobby, 0.5f));
                    if (health.Vulnerable && !seen) { seen = true; l0 = lenin.position; Debug.Log($"[Act7GunFilm] reapareceu parado em {l0} a {Vector3.Distance(l0, stand):0.0} m"); }
                    yield return null;
                }
                if (seen) Debug.Log($"[Act7GunFilm] ele se mexeu {Vector3.Distance(l0, lenin.position):0.00} m enquanto ela esperava");
            }
            for (float t = 0f; t < 6f; t += Time.deltaTime) { KeepAlive(); Aim(pc, stand, look); yield return null; }
            Debug.Log("[Act7GunFilm] concluído");
        }

        /// <summary>Anda pelo NavMesh até ficar a <paramref name="stopAt"/> m do alvo, olhando para a frente.</summary>
        private static IEnumerator WalkToward(PlayerController pc, PlayerGun gun, System.Func<Vector3> target, float stopAt,
                                              System.Action<Vector3> setStand, System.Action<Vector3> setLook, System.Func<Vector3> getLook)
        {
            Vector3 pos = new Vector3(pc.transform.position.x, F, pc.transform.position.z);
            var path = new UnityEngine.AI.NavMeshPath();
            Vector3 a = pos, b = target();
            if (UnityEngine.AI.NavMesh.SamplePosition(a, out var ha, 2f, UnityEngine.AI.NavMesh.AllAreas)) a = ha.position;
            if (UnityEngine.AI.NavMesh.SamplePosition(b, out var hb, 2.5f, UnityEngine.AI.NavMesh.AllAreas)) b = hb.position;
            if (!UnityEngine.AI.NavMesh.CalculatePath(a, b, UnityEngine.AI.NavMesh.AllAreas, path) || path.corners.Length < 2) { Debug.LogWarning("[Act7GunFilm] sem caminho"); yield return null; yield break; }
            Vector3 look = getLook();
            for (int c = 1; c < path.corners.Length; c++)
            {
                Vector3 goal = path.corners[c]; goal.y = F;
                while ((pos - goal).sqrMagnitude > 0.01f)
                {
                    KeepAlive();
                    Vector3 tg = target();
                    if (Vector3.Distance(pos, tg) < stopAt)
                    {
                        Ray r = new Ray(pos + Vector3.up * pc.StandEyeHeight, (tg + Vector3.up * 1.2f) - (pos + Vector3.up * pc.StandEyeHeight));
                        if (!Physics.Raycast(r, out var h, Vector3.Distance(pos, tg) - 0.5f, ~0, QueryTriggerInteraction.Ignore) || h.collider.GetComponentInParent<Act7SlumStalkerController>() != null)
                        { setStand(pos); setLook(look); yield break; }
                    }
                    pos = Vector3.MoveTowards(pos, goal, (gun.Reloading ? 1.5f : 2.2f) * Time.deltaTime);
                    Vector3 ahead = goal - pos; ahead.y = 0f;
                    Vector3 want = Vector3.Distance(pos, tg) < 9f ? tg + Vector3.up * 1.2f : (ahead.sqrMagnitude > 0.04f ? pos + ahead.normalized * 4f + Vector3.up * 1.4f : look);
                    look = Vector3.Lerp(look, want, 1f - Mathf.Exp(-4f * Time.deltaTime));
                    Aim(pc, pos, look);
                    yield return null;
                }
            }
            setStand(pos); setLook(look);
        }

        /// <summary>Teste de pose (2026-12-12): luz acesa no arsenal; quadril → mira firme → 3 tiros (parede, armário de
        /// metal) → recarga → tiro seco. Sem o Lenin.</summary>
        private static IEnumerator PoseTest(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var interior = Object.FindAnyObjectByType<Act7PrecinctInterior>();
            if (dir == null || pc == null || interior == null) yield break;
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(0.5f);
            dir.AdvanceToBeat(Act7Beat.PrecinctShowdown);
            yield return null;
            var stalker = Object.FindAnyObjectByType<Act7SlumStalkerController>();
            var gun = pc.GetComponent<PlayerGun>();
            if (gun == null) { Debug.LogWarning("[Act7GunFilm] pose: sem PlayerGun"); yield break; }
            Vector3 stand = new Vector3(61.4f, F, 426.2f);
            Vector3 wall = new Vector3(63.6f, 1.45f, 424.6f), cabinet = new Vector3(62.0f, 1.25f, 428.1f);
            rec.Begin(24f, 24, recordAudio: true);
            float total = 0f;
            IEnumerator Hold(float secs, Vector3 look)
            {
                for (float t = 0f; t < secs; t += Time.deltaTime)
                {
                    KeepAlive();
                    if (stalker != null && stalker.LeninRoot != null) stalker.LeninRoot.SetActive(false);
                    interior.SetPower(true, instant: true);
                    Aim(pc, stand, look); total += Time.deltaTime; yield return null;
                }
            }
            yield return Hold(3f, wall);                     // quadril
            gun.ForceSteady = true;
            yield return Hold(2.5f, wall);                   // mira firme (alça e massa)
            gun.TryFire(); yield return Hold(1.2f, wall);
            gun.TryFire(); yield return Hold(1.2f, wall + Vector3.right * 0.3f);
            gun.ForceSteady = false;
            yield return Hold(0.8f, cabinet);
            gun.TryFire(); yield return Hold(1.6f, cabinet);
            gun.StartReload(); yield return Hold(4.2f, wall);
            gun.ForceSteady = true;
            yield return Hold(1.5f, wall);
            gun.TryFire(); yield return Hold(3f, wall);
            Debug.Log($"[Act7GunFilm] pose ok: {gun.Loaded}+{gun.Reserve}");
        }

        /// <summary>Calibração da mão (2026-12-12): mira firme, 1,5 s por variante de rightHandEuler (log com a ordem).</summary>
        private static readonly Vector3[] HandVariants =
        {
            new Vector3(0, 0, 0), new Vector3(-90, 0, 0), new Vector3(90, 0, 0), new Vector3(0, 0, 90),
            new Vector3(0, 0, -90), new Vector3(0, 90, 0), new Vector3(0, -90, 0), new Vector3(180, 0, 0),
            new Vector3(0, 180, 0), new Vector3(0, 0, 180), new Vector3(-90, 0, 90), new Vector3(-90, 0, -90),
        };

        private static IEnumerator HandTest(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var interior = Object.FindAnyObjectByType<Act7PrecinctInterior>();
            if (dir == null || pc == null || interior == null) yield break;
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(0.5f);
            dir.AdvanceToBeat(Act7Beat.PrecinctShowdown);
            yield return null;
            var stalker = Object.FindAnyObjectByType<Act7SlumStalkerController>();
            var gun = pc.GetComponent<PlayerGun>();
            if (gun == null) yield break;
            Vector3 stand = new Vector3(61.4f, F, 426.2f), wall = new Vector3(63.6f, 1.45f, 424.6f);
            rec.Begin(24f, 24, recordAudio: false);
            for (int v = 0; v < 4; v++)
            {
                gun.ForceSteady = true; gun.thumbSign = -1f;
                gun.rightHandOffset = new[] { new Vector3(0f, -0.012f, -0.004f), new Vector3(0f, -0.024f, -0.008f), new Vector3(0f, -0.036f, -0.012f), new Vector3(0.004f, -0.03f, -0.02f) }[v]; gun.forearmBack = v == 3 ? new Vector3(0.22f, -0.55f, -0.8f) : new Vector3(0.25f, -0.35f, -0.9f);
                for (float t = 0f; t < 2f; t += Time.deltaTime)
                {
                    KeepAlive();
                    if (stalker != null && stalker.LeninRoot != null) stalker.LeninRoot.SetActive(false);
                    interior.SetPower(true, instant: true);
                    Aim(pc, stand, wall); yield return null;
                }
            }
        }

        /// <summary>Atalho "Arsenal" da Seleção de Atos: começa no beat PrecinctArmory, olha o armário, pega a arma.</summary>
        private static IEnumerator ArmoryTest(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var interior = Object.FindAnyObjectByType<Act7PrecinctInterior>();
            dir.AdvanceToBeat(Act7Beat.PrecinctArmory);
            yield return new WaitForSeconds(1f);
            var pickup = interior.GetComponentInChildren<Act7WeaponPickup>(true);
            Debug.Log($"[ArmoryTest] beat={dir.CurrentBeat} pos={pc.transform.position} pickup.CanInteract={pickup.CanInteract} prompt dist={Vector3.Distance(pc.transform.position, pickup.transform.position):0.00}");
            rec.Begin(8f, 24, recordAudio: false);
            yield return new WaitForSeconds(3f);
            pickup.Take();
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[ArmoryTest] depois de pegar: beat={dir.CurrentBeat} arma={pc.GetComponent<PlayerGun>() != null}");
        }

        /// <summary>Teste de lógica sem gravar (2026-12-12 v2): tiro sem atraso; depois do acerto ele reaparece parado
        /// longe dela e não vem atrás. Escreve Temp/GunLogic.txt.</summary>
        private static IEnumerator LogicTest()
        {
            var log = new System.Text.StringBuilder();
            void L(string s) { log.AppendLine($"{Time.time:0.0} {s}"); Debug.Log("[GunLogic] " + s); System.IO.File.WriteAllText("Temp/GunLogic.txt", log.ToString()); }
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var interior = Object.FindAnyObjectByType<Act7PrecinctInterior>();
            dir.AdvanceToBeat(Act7Beat.PrecinctArmory);
            yield return new WaitForSeconds(0.5f);
            var pickup = interior.GetComponentInChildren<Act7WeaponPickup>(true);
            L($"arma no chão em {interior.GunPickupPoint.position}, modelo ativo={pickup.WorldModel.activeInHierarchy}, ela a {Vector3.Distance(pc.transform.position, pickup.transform.position):0.0} m");
            pickup.Take();
            yield return null;
            var gun = pc.GetComponent<PlayerGun>();
            var health = interior.GetComponent<CreatureHealth>();
            health.ReturnDelay = 4f;
            int before = gun.Loaded;
            bool fired = gun.TryFire();
            L($"tiro imediato: ok={fired} balas {before}→{gun.Loaded} no mesmo quadro");
            var stalker = Object.FindAnyObjectByType<Act7SlumStalkerController>();
            Transform lenin = stalker.LeninRoot.transform;
            yield return new WaitForSeconds(1f);
            health.ApplyHit(lenin.position + Vector3.up, Vector3.forward);
            for (float t = 0f; t < 20f && !health.Vulnerable; t += Time.deltaTime) { KeepAlive(); yield return null; }
            Vector3 p0 = lenin.position;
            L($"voltou: vulneravel={health.Vulnerable}, parado em {p0}, a {Vector3.Distance(p0, pc.transform.position):0.0} m dela");
            for (float t = 0f; t < 12f; t += Time.deltaTime) { KeepAlive(); yield return null; }
            L($"12 s depois ele andou {Vector3.Distance(p0, lenin.position):0.00} m (esperado ~0)");
            L("FIM");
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
