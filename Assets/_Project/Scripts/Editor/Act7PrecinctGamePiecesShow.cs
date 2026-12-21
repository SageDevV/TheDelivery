using System.Collections;
using TheDelivery.Act7;
using TheDelivery.AI;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo das peças de jogo da delegacia refeitas na Meshy (2026-12-19, "act7delegaciajogo"): frades e câmeras da
    /// fachada, porta de vidro (caixilho da Meshy + vidro) abrindo, porta de aço com batente amassando e abrindo, luzes de
    /// emergência acesas no apagão, armário-esconderijo do Registro (entra e sai), mesa do delegado com o painel de
    /// modéstia (esconde embaixo), celas (porta 1 aberta no vão certo, porta 2 trancada barrando), armário do vestiário,
    /// armário de armas fechado e armário do arsenal. Beat PrecinctLobby, Lenin desligado.
    /// Temp/GameScreenshot.pending: "200 Assets/Scenes/Finale.unity act7delegaciajogo" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7PrecinctGamePiecesShow
    {
        private const float Y = 0.52f;

        static Act7PrecinctGamePiecesShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7delegaciajogo" && prep != "act7arsenalcor" && prep != "act7mesaesconderijo" && prep != "act7viaturas"
                && prep != "act7delegaciatextura" && prep != "act7ferrovelho3" && prep != "act7tripo1" && prep != "act7tripopuzzle" && prep != "act7tripodepot" && prep != "act7powerlabel") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(prep == "act7arsenalcor" ? Arsenal(rec) : prep == "act7mesaesconderijo" ? DeskHide(rec)
                : prep == "act7viaturas" ? Cars(rec) : prep == "act7delegaciatextura" ? Facade(rec)
                : prep == "act7ferrovelho3" ? Depot3(rec) : prep == "act7tripo1" ? Tripo1(rec) : prep == "act7tripopuzzle" ? TripoPuzzle(rec) : prep == "act7tripodepot" ? TripoDepot(rec) : prep == "act7powerlabel" ? PowerLabel(rec) : Show(rec));
        }

        private static void Mark(string what) => Debug.Log($"[Act7PrecinctGamePiecesShow] {Time.time:0.0} {what}");

        private static float Ground(float x, float z)
        {
            return Physics.Raycast(new Vector3(x, 6f, z), Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y + 0.02f : 0.05f;
        }

        private static IEnumerator Hide(string host, float secs)
        {
            var go = GameObject.Find(host);
            var hs = go != null ? go.GetComponentInChildren<HideSpot>() : null;
            if (hs == null) { Debug.LogWarning("[Act7PrecinctGamePiecesShow] sem esconderijo " + host); yield break; }
            hs.Interact(null);
            yield return new WaitForSeconds(secs);
            if (PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden) PlayerHiding.Instance.ExitHideSpot();
            yield return new WaitForSeconds(1.2f);
        }

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var interior = Object.FindAnyObjectByType<Act7PrecinctInterior>();
            if (dir == null || pc == null || interior == null) { Debug.LogWarning("[Act7PrecinctGamePiecesShow] faltam diretor/jogador/interior"); yield break; }
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            if (interior.GlassDoor != null && interior.GlassDoor.IsOpen) interior.GlassDoor.Interact(null);
            interior.SetSecurityDoorOpen01(0f);

            // FACHADA: frades e câmeras (luz de gravação só aqui fora, à noite)
            var fill = new GameObject("LuzDeGravacao_SoNoVideo");
            var cam = Camera.main != null ? Camera.main.transform : pc.transform;
            fill.transform.SetParent(cam, false); fill.transform.localPosition = new Vector3(0f, 0.7f, -0.8f);
            var fl = fill.AddComponent<Light>(); fl.type = LightType.Point; fl.range = 14f; fl.intensity = 1.3f; fl.shadows = LightShadows.None; fl.color = new Color(1f, 0.95f, 0.88f);
            Teleport(pc, new Vector3(46.6f, Ground(46.6f, 404.6f), 404.6f), -60f, 20f);
            yield return new WaitForSeconds(1.0f);
            rec.Begin(170f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.4f);
            Mark("FRADES");
            yield return Look(pc, new Vector3(45.0f, 0.30f, 406.5f), 2.8f);
            yield return Look(pc, new Vector3(42.5f, 0.30f, 406.5f), 1.8f);
            Mark("CAMERAS");
            Teleport(pc, new Vector3(46.4f, Ground(46.4f, 408.6f), 408.6f), -30f, -25f);
            yield return Look(pc, new Vector3(44.2f, 3.85f, 412.3f), 2.8f);
            yield return Look(pc, new Vector3(55.8f, 3.85f, 412.3f), 2.4f);
            yield return Look(pc, new Vector3(55.0f, 0.30f, 406.5f), 1.8f);
            Mark("PORTA_VIDRO");
            yield return Walk(pc, new[] { new Vector3(50f, 0f, 410.4f) }, 5f);
            yield return Look(pc, new Vector3(50f, 1.45f, 412.33f), 2.2f);
            if (interior.GlassDoor != null) interior.GlassDoor.Interact(null);
            yield return Look(pc, new Vector3(50f, 1.35f, 412.33f), 2.6f);
            Object.Destroy(fill);

            // ANTESSALA: porta de aço fechada no batente
            Mark("ANTESSALA");
            Teleport(pc, new Vector3(50f, Y, 412.9f), 0f, 5f);
            Pacify();
            yield return Look(pc, new Vector3(50f, 1.55f, 415f), 2.6f);
            yield return Look(pc, new Vector3(49.45f, 1.15f, 415f), 1.6f);

            // SAGUÃO: o outro lado da porta — os socos amassam a folha (malha da Meshy subdividida), depois ela abre
            Mark("AMASSA");
            Teleport(pc, new Vector3(50.2f, Y, 417.0f), 180f, 8f);
            Pacify();
            yield return Look(pc, new Vector3(50f, 1.35f, 415f), 1.4f);
            foreach (var (pt, dep) in new[] { (new Vector2(0.52f, 1.45f), 0.07f), (new Vector2(0.35f, 1.05f), 0.06f), (new Vector2(0.68f, 1.70f), 0.08f), (new Vector2(0.55f, 1.25f), 0.07f) })
            {
                interior.DentSecurityDoor(pt, dep, 0.24f);
                var door = interior.SecurityDoor;
                if (door != null) door.Jolt(2.5f, 0.3f);
                yield return Look(pc, new Vector3(50f, 1.35f, 415f), 0.9f);
            }
            yield return Look(pc, new Vector3(50f, 1.35f, 415f), 1.6f);
            Mark("ABRE_ACO");
            float t0 = Time.time;
            while (Time.time - t0 < 1.3f) { interior.SetSecurityDoorOpen01((Time.time - t0) / 1.3f); yield return null; }
            interior.SetSecurityDoorOpen01(1f);
            yield return Look(pc, new Vector3(50f, 1.35f, 415.2f), 1.6f);

            // APAGÃO: luzes de emergência da Meshy (lente vermelha acende)
            Mark("EMERGENCIA");
            interior.SetPower(false, instant: true);
            Teleport(pc, new Vector3(49.0f, Y, 418.6f), 180f, -20f);
            Pacify();
            yield return Look(pc, new Vector3(50f, 3.05f, 415.2f), 2.6f);
            yield return Look(pc, new Vector3(50f, 3.05f, 420.8f), 2.6f);
            interior.SetPower(true, instant: true);

            // REGISTRO: armário de aço (esconderijo) — de fora e de dentro
            Mark("ARMARIO_REGISTRO");
            Teleport(pc, new Vector3(41.7f, Y, 419.4f), 80f, 10f);
            Pacify();
            yield return Look(pc, new Vector3(43.5f, 1.1f, 419.9f), 2.6f);
            yield return Hide("Esconderijo_ArmarioRegistro", 3.0f);

            // DELEGADO: a mesa com o painel fechado na frente; por trás, o vão para se esconder
            Mark("MESA_DELEGADO");
            Teleport(pc, new Vector3(59.0f, Y, 414.9f), 10f, 15f);
            Pacify();
            yield return Look(pc, new Vector3(59.8f, 0.75f, 417.25f), 2.6f);
            Teleport(pc, new Vector3(60.3f, Y, 419.0f), 200f, 30f);
            Pacify();
            yield return Look(pc, new Vector3(59.8f, 0.40f, 417.2f), 3.0f);

            // CARCERAGEM: porta 1 aberta no vão certo, porta 2 trancada barrando a passagem
            Mark("CELAS");
            // a carceragem: corredor de 1,6 m na frente das grades (porta do corredor em x 42,5..43,6)
            Teleport(pc, new Vector3(43.3f, Y, 423.5f), -70f, 6f);
            Pacify();
            yield return Look(pc, new Vector3(41.6f, 1.3f, 424.6f), 2.6f);
            yield return Look(pc, new Vector3(38.0f, 1.3f, 425.0f), 2.4f);
            yield return Walk(pc, new[] { new Vector3(41.62f, 0f, 423.75f) }, 6f);
            Mark("TRANCADA");
            // empurra a porta trancada: não passa
            float tp = Time.time;
            pc.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            while (Time.time - tp < 1.8f) { pc.CanMove = false; pc.ScriptedMove = new Vector2(0f, 1f); yield return null; }
            pc.ScriptedMove = Vector2.zero;
            Mark("TRANCADA_z " + pc.transform.position.z.ToString("0.00"));
            yield return Look(pc, new Vector3(41.62f, 1.1f, 425.6f), 1.4f);
            yield return Walk(pc, new[] { new Vector3(37.6f, 0f, 423.75f), new Vector3(37.6f, 0f, 425.8f) }, 8f);
            Mark("DENTRO_CELA1");
            yield return Look(pc, new Vector3(39.2f, 1.3f, 424.6f), 2.4f);

            // VESTIÁRIO e ARSENAL
            Mark("ARMARIO_VESTIARIO");
            Teleport(pc, new Vector3(55.2f, Y, 424.4f), 80f, 10f);
            Pacify();
            yield return Look(pc, new Vector3(57.0f, 1.1f, 425.0f), 2.4f);
            Mark("ARSENAL");
            Teleport(pc, new Vector3(60.7f, Y, 424.3f), 20f, 10f);
            Pacify();
            yield return Look(pc, new Vector3(62.0f, 1.0f, 428.0f), 2.6f);
            yield return Look(pc, new Vector3(63.2f, 1.1f, 425.2f), 2.2f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// <summary>2026-12-19 ("act7arsenalcor"): o armário de armas depois de escurecido para verde-oliva.</summary>
        private static IEnumerator Arsenal(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            Teleport(pc, new Vector3(60.7f, Y, 424.3f), 20f, 10f);
            yield return new WaitForSeconds(0.6f);
            rec.Begin(20f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("ARSENAL_COR");
            yield return Look(pc, new Vector3(62.0f, 1.0f, 428.0f), 3.0f);
            yield return Walk(pc, new[] { new Vector3(61.6f, 0f, 426.4f) }, 15f);
            yield return Look(pc, new Vector3(62.0f, 1.1f, 428.0f), 2.6f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// <summary>
        /// 2026-12-19 ("act7mesaesconderijo"): esconderijo sob a mesa do delegado com a câmera DE FATO debaixo do tampo —
        /// entra pelo lado da cadeira, olha em volta (limites do esconderijo), sai; entra pelo lado da visita (a câmera
        /// passa por cima da mesa e entra pela boca do vão); e por fim o Lenin aparece na boca do vão e a arranca
        /// (HideSpotPullOut chamado direto, sem IA nem tela de morte) — arrastada rente ao chão antes de subir.
        /// </summary>
        private static IEnumerator DeskHide(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            HideSpotPullOut pullOut = null;
            foreach (var p in Object.FindObjectsByType<HideSpotPullOut>(FindObjectsInactive.Include, FindObjectsSortMode.None)) pullOut = p;
            dir.AdvanceToBeat(Act7Beat.PrecinctLobby);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            var host = GameObject.Find("Esconderijo_MesaDelegado");
            var hs = host != null ? host.GetComponentInChildren<HideSpot>() : null;
            if (hs == null) { Debug.LogWarning("[Act7PrecinctGamePiecesShow] sem esconderijo da mesa"); yield break; }

            Teleport(pc, new Vector3(60.0f, Y, 419.25f), 190f, 30f);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(60f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("LADO_CADEIRA");
            yield return Look(pc, new Vector3(59.8f, 0.85f, 417.4f), 2.4f);
            Mark("ENTRA");
            hs.Interact(null);
            yield return new WaitForSeconds(1.2f);
            Mark("OLHA_EM_VOLTA");
            yield return PanHidden(0f, -50f, 6f, 1.4f);
            yield return PanHidden(-50f, 50f, 6f, 2.6f);
            yield return PanHidden(50f, 0f, -20f, 1.4f);
            yield return PanHidden(0f, 0f, 18f, 1.0f);
            yield return PanHidden(0f, 0f, 0f, 0.8f);
            Mark("SAI");
            PlayerHiding.Instance.ExitHideSpot();
            yield return new WaitForSeconds(1.6f);

            Mark("LADO_VISITA");
            Teleport(pc, new Vector3(59.3f, Y, 415.55f), 15f, 30f);
            yield return Look(pc, new Vector3(59.8f, 0.9f, 416.9f), 1.6f);
            Mark("ENTRA_POR_CIMA");
            hs.Interact(null);
            yield return new WaitForSeconds(2.2f);
            PlayerHiding.Instance.ExitHideSpot();
            yield return new WaitForSeconds(1.8f);

            Mark("LENIN");
            Teleport(pc, new Vector3(60.0f, Y, 419.25f), 190f, 30f);
            yield return Look(pc, new Vector3(59.8f, 0.85f, 417.4f), 1.0f);
            hs.Interact(null);
            yield return new WaitForSeconds(1.2f);
            yield return PanHidden(0f, -48f, 4f, 1.2f);
            yield return PanHidden(-48f, -48f, 4f, 0.8f);
            if (pullOut != null)
            {
                var lenin = pullOut.gameObject;
                lenin.SetActive(true);
                foreach (var mb in lenin.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    string n = mb.GetType().Name;
                    if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor")
                        mb.enabled = false;
                }
                // chão da sala (raio de dentro, abaixo do forro — de 6 m ele batia no telhado)
                Vector3 ext = hs.GetExtractionPosition();
                ext.y = Physics.Raycast(new Vector3(ext.x, 1.6f, ext.z), Vector3.down, out var gh, 3f, ~0, QueryTriggerInteraction.Ignore) ? gh.point.y : 0.5f;
                Vector3 face = hs.GetHidePosition().position - ext; face.y = 0f;
                var agent = lenin.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null && agent.isOnNavMesh) { agent.Warp(ext); agent.isStopped = true; } else lenin.transform.position = ext;
                lenin.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                Mark("LENIN_NA_BOCA " + ext.ToString("F2"));
            }
            yield return PanHidden(-48f, 0f, 10f, 0.9f);
            yield return PanHidden(0f, 0f, 10f, 1.6f);
            Mark("ARRANCA");
            if (pullOut != null)
            {
                typeof(HideSpotPullOut).GetMethod("OnPlayerCaught", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(pullOut, new object[] { hs });
                float t0 = Time.time;
                yield return null;
                while (pullOut.IsPlaying && Time.time - t0 < 6f) yield return null;
            }
            yield return new WaitForSeconds(0.4f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// <summary>
        /// Escondida no modo só-câmera: gira o olhar como o mouse giraria — escreve o yaw/pitch do PlayerHiding (que
        /// aplica e limita aos ângulos do esconderijo no próprio Update).
        /// </summary>
        private static IEnumerator PanHidden(float yawFrom, float yawTo, float pitch, float secs)
        {
            var h = PlayerHiding.Instance;
            if (h == null) yield break;
            var fy = typeof(PlayerHiding).GetField("hiddenYaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var fp = typeof(PlayerHiding).GetField("hiddenPitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            float p0 = (float)fp.GetValue(h);
            float t0 = Time.time;
            while (Time.time - t0 < secs)
            {
                float k = Mathf.SmoothStep(0f, 1f, (Time.time - t0) / secs);
                fy.SetValue(h, Mathf.Lerp(yawFrom, yawTo, k));
                fp.SetValue(h, Mathf.Lerp(p0, pitch, k));
                yield return null;
            }
        }

        /// <summary>Ponto no espaço local de uma viatura (x = direita, z = frente) levado para o mundo.</summary>
        private static Vector3 CarPt(string car, float lx, float ly, float lz)
        {
            var go = GameObject.Find(car);
            return go != null ? go.transform.TransformPoint(new Vector3(lx, ly, lz)) : new Vector3(50f, ly, 400f);
        }

        /// <summary>
        /// 2026-12-19 ("act7viaturas"): as duas viaturas da frente da delegacia refeitas na Meshy (sedã preto e branco
        /// genérico, sem marca), com os adesivos POLÍCIA CIVIL do jogo nas portas e o giroflex aceso — chega pela rua,
        /// olha as duas, passa pela porta da viatura oeste, pela frente (grade e quebra-mato) e termina na traseira da leste.
        /// </summary>
        private static IEnumerator Cars(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            dir.AdvanceToBeat(Act7Beat.PrecinctArrival);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            const string W = "Viatura_4DP_Oeste", E = "Viatura_4DP_Leste";
            Vector3 P(Vector3 p) => new Vector3(p.x, Ground(p.x, p.z) + 0.05f, p.z);
            Teleport(pc, P(new Vector3(50.0f, 0f, 391.5f)), 0f, 4f);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(48f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("CHEGADA");
            yield return Look(pc, CarPt(W, 0f, 0.9f, 0f), 2.6f);
            yield return Look(pc, CarPt(E, 0f, 0.9f, 0f), 2.6f);
            Mark("OESTE_PORTA");
            yield return Walk(pc, new[] { P(CarPt(W, 2.9f, 0f, -1.2f)) }, 8f);
            yield return Look(pc, CarPt(W, 0.87f, 0.75f, 0f), 3.0f);
            Mark("OESTE_FRENTE");
            yield return Walk(pc, new[] { P(CarPt(W, 2.6f, 0f, 2.6f)), P(CarPt(W, 0.9f, 0f, 4.6f)) }, 12f);
            yield return Look(pc, CarPt(W, 0f, 0.65f, 2.2f), 3.0f);
            yield return Look(pc, CarPt(W, 0f, 1.65f, -0.2f), 2.0f);
            Mark("LESTE_PORTA");
            yield return Walk(pc, new[] { P(CarPt(E, -3.2f, 0f, 1.5f)), P(CarPt(E, -2.9f, 0f, -0.6f)) }, 8f);
            yield return Look(pc, CarPt(E, -0.85f, 0.75f, 0f), 3.0f);
            Mark("LESTE_TRASEIRA");
            yield return Walk(pc, new[] { P(CarPt(E, -2.6f, 0f, -3.4f)), P(CarPt(E, -0.6f, 0f, -5.0f)) }, 8f);
            yield return Look(pc, CarPt(E, 0f, 0.8f, -2.2f), 3.2f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// <summary>
        /// 2026-12-19 ("act7delegaciatextura"): a estrutura da delegacia sem o atlas único (13 px/m) — fachada inteira,
        /// coluna e granito de perto, janela térrea com peitoril, brises e faixa azul, e o saguão por dentro.
        /// </summary>
        private static IEnumerator Facade(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            dir.AdvanceToBeat(Act7Beat.PrecinctArrival);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            Vector3 P(float x, float z) => new Vector3(x, Ground(x, z) + 0.05f, z);
            Teleport(pc, P(50.0f, 393.5f), 0f, -8f);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(52f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("FACHADA");
            yield return Look(pc, new Vector3(50f, 6.5f, 412f), 3.5f);
            Mark("COLUNA");
            yield return Walk(pc, new[] { P(48.6f, 401.0f), P(47.6f, 406.9f) }, 0f);
            yield return Look(pc, new Vector3(46.5f, 0.7f, 409.3f), 2.6f);
            yield return Look(pc, new Vector3(46.5f, 4.2f, 409.1f), 2.4f);
            Mark("JANELA");
            yield return Walk(pc, new[] { P(43.0f, 407.2f), P(40.2f, 409.8f) }, 0f);
            yield return Look(pc, new Vector3(40.4f, 1.5f, 412.3f), 2.6f);
            yield return Look(pc, new Vector3(37.2f, 2.2f, 412.3f), 2.2f);
            Mark("BRISES");
            yield return Look(pc, new Vector3(41.0f, 8.0f, 411.6f), 3.0f);
            yield return Look(pc, new Vector3(44.0f, 5.1f, 412.0f), 2.2f);
            Mark("SAGUAO");
            Teleport(pc, new Vector3(50.0f, Y, 415.2f), 0f, 0f);
            yield return Look(pc, new Vector3(46.0f, 2.0f, 419.0f), 2.6f);
            yield return Look(pc, new Vector3(52.0f, 3.6f, 418.0f), 2.6f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// <summary>
        /// 2026-12-19 ("act7ferrovelho3"): as 3 peças do ferro-velho refeitas na Meshy — bancada e talha de motor na oficina
        /// coberta, pilha de motores no setor de composição — e o bebedouro de garrafão no lugar do filtro de barro da guarita.
        /// </summary>
        private static IEnumerator Depot3(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            Vector3 P(float x, float z) => new Vector3(x, Ground(x, z) + 0.05f, z);
            Teleport(pc, P(23.6f, 300.4f), -80f, 6f);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(48f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("BANCADA");
            yield return Look(pc, new Vector3(18.8f, 1.0f, 301.6f), 2.6f);
            yield return Walk(pc, new[] { P(21.0f, 300.6f) }, 10f);
            yield return Look(pc, new Vector3(18.6f, 1.0f, 302.6f), 2.0f);
            yield return Look(pc, new Vector3(18.4f, 1.7f, 300.6f), 2.0f);
            Mark("TALHA");
            Teleport(pc, P(25.0f, 294.6f), -130f, 8f);
            yield return Look(pc, new Vector3(21.9f, 1.1f, 292.2f), 2.6f);
            yield return Walk(pc, new[] { P(24.6f, 291.0f) }, 8f);
            yield return Look(pc, new Vector3(21.9f, 1.3f, 292.2f), 2.4f);
            Mark("MOTORES");
            Teleport(pc, P(30.0f, 273.8f), -140f, 14f);
            yield return Look(pc, new Vector3(27.0f, 0.4f, 270.2f), 2.6f);
            yield return Walk(pc, new[] { P(25.2f, 273.4f) }, 14f);
            yield return Look(pc, new Vector3(27.2f, 0.4f, 270.2f), 2.4f);
            Mark("GUARITA");
            Teleport(pc, P(68.2f, 301.3f), 90f, 4f);
            yield return Walk(pc, new[] { P(72.4f, 300.8f) }, 6f);
            yield return Look(pc, new Vector3(76.5f, 0.9f, 299.4f), 3.4f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// 2026-12-19 ("act7tripo1"): teste do Tripo — a pilha de radiadores do ferro-velho (DP_RadiatorStack)
        private static IEnumerator Tripo1(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            Vector3 P(float x, float z) => new Vector3(x, Ground(x, z) + 0.05f, z);
            Teleport(pc, P(27.4f, 276.4f), -95f, 6f);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(30f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("RADIADORES");
            yield return Look(pc, new Vector3(23.0f, 0.6f, 277.2f), 2.6f);
            yield return Walk(pc, new[] { P(25.0f, 276.8f) }, 6f);
            yield return Look(pc, new Vector3(23.0f, 0.4f, 277.2f), 2.4f);
            Mark("LADO");
            Teleport(pc, P(24.4f, 279.8f), -150f, 6f);
            yield return Look(pc, new Vector3(23.0f, 0.6f, 277.2f), 2.6f);
            yield return Look(pc, new Vector3(22.6f, 1.0f, 277.0f), 2.4f);
            yield return Look(pc, new Vector3(23.0f, 0.3f, 277.2f), 2.4f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// 2026-12-19 ("act7tripopuzzle"): peças do puzzle do portão refeitas no Tripo — fusível no galpão, comprovante 0413
        /// na guarita, teclado, caixa de força aberta e motor no portão. Só teleporte + olhar (andar travava a gravação).
        private static IEnumerator TripoPuzzle(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            Vector3 P(float x, float z) => new Vector3(x, Ground(x, z) + 0.05f, z);
            Teleport(pc, P(34.3f, 294.6f), -60f, 35f);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(40f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("FUSIVEL");
            yield return Look(pc, new Vector3(33.4f, 0.25f, 295.2f), 3.2f);
            Mark("COMPROVANTE");
            Teleport(pc, new Vector3(73.3f, 0.05f, 300.9f), 60f, 30f);
            yield return Look(pc, new Vector3(74.65f, 0.82f, 301.65f), 3.2f);
            Mark("TECLADO");
            Teleport(pc, P(49.4f, 334.6f), -20f, 5f);
            yield return Look(pc, new Vector3(47.2f, 1.42f, 337.56f), 2.8f);
            Mark("CAIXA");
            yield return Look(pc, new Vector3(52.8f, 1.42f, 337.56f), 2.8f);
            Mark("PLACA");
            Teleport(pc, P(52.8f, 336.0f), 0f, 0f);
            yield return Look(pc, new Vector3(52.8f, 1.65f, 337.8f), 2.4f);
            Mark("MOTOR");
            yield return Look(pc, new Vector3(52.95f, 0.35f, 337.4f), 2.8f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// 2026-12-19 ("act7tripodepot"): peças comuns do ferro-velho refeitas no Tripo — oficina (gerador, diesel, pneus,
        /// cabos), caixa d'água, cancela, guarita (mesa, cadeira, rádio, quadro de chaves, mural, janela), contêiner-abrigo, grade.
        private static IEnumerator TripoDepot(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            Vector3 P(float x, float z) => new Vector3(x, Ground(x, z) + 0.05f, z);
            Teleport(pc, P(25.5f, 292.8f), -130f, 15f);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(40f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("OFICINA_DIESEL_PNEUS");
            yield return Look(pc, new Vector3(21.0f, 0.7f, 288.2f), 1.8f);
            Mark("OFICINA_GERADOR_CABOS");
            Teleport(pc, P(28.6f, 294.6f), 120f, 15f);
            yield return Look(pc, new Vector3(32.4f, 0.6f, 291.2f), 1.8f);
            Mark("CAIXA_DAGUA");
            Teleport(pc, P(72.5f, 273.0f), 125f, -20f);
            yield return Look(pc, new Vector3(80.8f, 4.2f, 266.3f), 1.8f);
            Mark("CANCELA");
            Teleport(pc, P(62.8f, 295.5f), 50f, -10f);
            yield return Look(pc, new Vector3(67.2f, 1.8f, 298.8f), 1.8f);
            Mark("GUARITA_MESA");
            Teleport(pc, new Vector3(72.6f, 0.05f, 300.6f), 60f, 20f);
            yield return Look(pc, new Vector3(74.8f, 0.8f, 302.0f), 1.8f);
            Mark("GUARITA_JANELA");
            yield return Look(pc, new Vector3(69.8f, 1.3f, 304.2f), 1.8f);
            Mark("CONTEINER");
            Teleport(pc, P(71.5f, 330.0f), 90f, 5f);
            yield return Look(pc, new Vector3(78.0f, 1.2f, 331.0f), 1.8f);
            Mark("GRADE");
            Teleport(pc, P(46.0f, 333.5f), -60f, 5f);
            yield return Look(pc, new Vector3(40.0f, 1.0f, 338.0f), 1.8f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// 2026-12-19 ("act7powerlabel"): placa "FORÇA / FUSÍVEL 60A" em tinta gasta de volta na caixa de força do portão.
        private static IEnumerator PowerLabel(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) yield break;
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(1.0f);
            Pacify();
            Vector3 P(float x, float z) => new Vector3(x, Ground(x, z) + 0.05f, z);
            Teleport(pc, P(52.8f, 336.4f), 0f, 0f);
            yield return new WaitForSeconds(0.8f);
            rec.Begin(20f, 24, recordAudio: true);
            yield return new WaitForSeconds(0.3f);
            Mark("CAIXA");
            yield return Look(pc, new Vector3(52.8f, 1.42f, 337.56f), 2.2f);
            Mark("PLACA");
            Teleport(pc, P(52.8f, 336.3f), 0f, 0f);
            yield return Look(pc, new Vector3(52.8f, 1.6f, 337.8f), 2.6f);
            Mark("FIM");
            rec.FinishEarly();
        }

        /// <summary>Lenin e captura desligados (o vídeo é do cenário).</summary>
        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor")
                    mb.enabled = false;
            }
            var lenin = GameObject.Find("Act7_LeninStalker");
            if (lenin != null) lenin.SetActive(false);
        }

        private static void Teleport(PlayerController pc, Vector3 pos, float yaw, float pitch)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            pc.SyncCameraState(pitch, pc.EyeHeight);
            if (pc.CameraHolder != null) pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private static IEnumerator Walk(PlayerController pc, Vector3[] pts, float pitch)
        {
            foreach (var p in pts)
            {
                float t0 = Time.time;
                while (Time.time - t0 < 12f)
                {
                    pc.CanMove = false;
                    Pacify();
                    Vector3 to = p - pc.transform.position; to.y = 0f;
                    if (to.magnitude < 0.35f) break;
                    float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 140f * Time.deltaTime);
                    pc.ScriptedMove = new Vector2(0f, 1f);
                    float wp = Mathf.MoveTowards(pc.Pitch, pitch, 70f * Time.deltaTime);
                    pc.SyncCameraState(wp, pc.EyeHeight);
                    if (pc.CameraHolder != null) pc.CameraHolder.localRotation = Quaternion.Euler(wp, 0f, 0f);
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
                // 2026-12-18: com CanMove = false o PlayerController não reaplica a câmera — inclina o CameraHolder aqui
                float p = Mathf.MoveTowards(pc.Pitch, pitch, 70f * Time.deltaTime);
                pc.SyncCameraState(p, pc.EyeHeight);
                if (pc.CameraHolder != null) pc.CameraHolder.localRotation = Quaternion.Euler(p, 0f, 0f);
                yield return null;
            }
        }
    }
}
