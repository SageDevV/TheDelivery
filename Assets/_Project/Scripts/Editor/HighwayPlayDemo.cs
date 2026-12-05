using System.Collections;
using System.Linq;
using TheDelivery.Act5;
using TheDelivery.Act6;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>"hwyplay" (2026-12-01, roteiro novo): o Ato 6 inteiro jogado por roteiro, para o vídeo de evidência.
    /// Dirige (gasolina curta) → pane → CONDOMÍNIO (portão, gaveta/fusível, caderno, disjuntor, o MORADOR na varanda, o mapa,
    /// carregar o celular) → TORRE (sinal, 190, o Lenin intercepta, bilhete) → VILA ABANDONADA (a camionete, o galão, o
    /// Lenin, esconderijo) → CARRO (abastece, entra, foge; o Lenin na beira da estrada) → cartela. Trechos a pé cortados.
    /// Registra cada passo no log com o prefixo [HwyPlay].</summary>
    [InitializeOnLoad]
    public static class HighwayPlayDemo
    {
        static HighwayPlayDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "hwyplay" && p != "hwyescape" && p != "hwycondo" && p != "hwyr5" && p != "hwymusic" && p != "hwytower" && p != "hwyyard" && p != "hwyvila" && p != "hwystorm" && p != "hwystormfast" && p != "hwytrail" && p != "hwyflow" && p != "hwyflownote") return;
            condoOnly = p == "hwycondo";   // "hwycondo": estrada (placas) + condomínio, termina com o celular carregado
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(p == "hwyescape" ? RunEscape(rec) : p == "hwyr5" ? RunMoradorShort(rec) : p == "hwymusic" ? RunMusicShort(rec) : p == "hwytower" ? RunTowerShort(rec) : p == "hwyyard" ? RunYardTour(rec) : p == "hwyvila" ? RunVillageTour(rec) : p == "hwystorm" ? RunStormTest(rec, false) : p == "hwystormfast" ? RunStormTest(rec, true) : p == "hwytrail" ? RunTrailTest(rec) : p == "hwyflow" ? RunFlowTest(rec, false) : p == "hwyflownote" ? RunFlowTest(rec, true) : Run(rec));
        };

        private static PlayerController pc;
        private static bool condoOnly;
        private static float t0;
        private static void Log(string s) => Debug.Log($"[HwyPlay] {Time.time - t0:0}s {s}");

        private static Vector3 L(Transform site, float x, float z)
        {
            Vector3 w = site.TransformPoint(new Vector3(x, 0, z));
            if (Physics.Raycast(new Vector3(w.x, w.y + 1.9f, w.z), Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) w.y = hit.point.y;
            return w;
        }

        private static void Teleport(Vector3 p, Vector3 lookAt)
        {
            var cc = pc.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            pc.transform.position = p + Vector3.up * 0.05f;
            Vector3 d = lookAt - p; d.y = 0; if (d.sqrMagnitude > 0.01f) pc.transform.rotation = Quaternion.LookRotation(d);
            if (cc) cc.enabled = true;
        }

        private static void Pitch(float pitch) { pc.SyncCameraState(pitch, pc.StandEyeHeight); pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0, 0); }

        private static IEnumerator Look(Vector3 target, float seconds = 0.6f)
        {
            Quaternion y0 = pc.transform.rotation; float p0 = pc.Pitch;
            Vector3 eye = pc.CameraHolder.position, d = target - eye;
            Vector3 flat = d; flat.y = 0;
            Quaternion y1 = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat) : y0;
            float p1 = -Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                pc.transform.rotation = Quaternion.Slerp(y0, y1, k); Pitch(Mathf.Lerp(p0, p1, k));
                yield return null;
            }
            pc.transform.rotation = y1; Pitch(p1);
        }

        private static IEnumerator Walk(params Vector3[] pts)
        {
            pc.CanMove = false;
            foreach (var target in pts)
            {
                float start = Time.time;
                while (true)
                {
                    Vector3 d = target - pc.transform.position; d.y = 0;
                    if (d.magnitude < 0.45f) break;
                    if (Time.time - start > 25f) { var stn = GameObject.Find("Estacao_MorroDoFacho"); if (stn) Log($"   (estação: ela {stn.transform.InverseTransformPoint(pc.transform.position)} alvo {stn.transform.InverseTransformPoint(target)})"); var vl = GameObject.Find("Vila_SaoBento"); Log($"Walk: preso a {d.magnitude:0.0} m do alvo | ela {(vl ? vl.transform.InverseTransformPoint(pc.transform.position) : pc.transform.position)} alvo {(vl ? vl.transform.InverseTransformPoint(target) : target)}"); break; }
                    pc.transform.rotation = Quaternion.Slerp(pc.transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 6f);
                    Pitch(Mathf.Lerp(pc.Pitch, 4f, Time.deltaTime * 3f));
                    pc.ScriptedMove = new Vector2(0f, 1f);
                    yield return null;
                }
            }
            pc.ScriptedMove = Vector2.zero;
        }

        private static Act6Usable U(string name) => Object.FindObjectsByType<Act6Usable>(FindObjectsSortMode.None).FirstOrDefault(u => u.name == name);

        private static IEnumerator UseAt(Act6Usable u, float wait)
        {
            if (u == null) { Log("SEM usable!"); yield break; }
            yield return Look(u.transform.TransformPoint(u.GetComponent<BoxCollider>() is BoxCollider b && b.isTrigger ? b.center : Vector3.zero));
            yield return new WaitForSeconds(0.5f);
            u.UseByScript();
            Log("usou " + u.name + " (" + u.Prompt + ")");
            yield return new WaitForSeconds(wait);
        }

        /// <summary>Game over (a cena recarrega e a Clear some): fecha a gravação COM o áudio em vez de deixar o roteiro quebrar.</summary>
        private static IEnumerator Watchdog(DemoFrameRecorder rec)
        {
            while (pc != null && Time.timeScale > 0f) yield return null;
            Log("GAME OVER / Clear sumiu: fechando a gravação");
            yield return new WaitForSecondsRealtime(4f);
            rec.FinishEarly();
        }

        /// <summary>De volta ao carro: abastece, entra, manobra e foge pela estrada (o Lenin na beira da pista).</summary>
        private static IEnumerator EscapeSegment(Act6Director d, DrivableCar car, RoadPath road)
        {
            // ---------------------------------------------------------------- de volta ao carro (corte: a trilha até a ponte)
            var ce = GameObject.Find("CarEntry").transform;
            if (d.CurrentBeat != Act6Beat.Escape) { Teleport(car.transform.TransformPoint(new Vector3(-3.5f, 0f, -4f)), car.transform.position); Pitch(4f); }   // ao lado de onde o carro parou de fato
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Escape);
            Log("beat Fuga");
            yield return new WaitForSeconds(1.5f);
            yield return Walk(car.transform.TransformPoint(new Vector3(2.0f, 0f, -1.2f)));
            yield return UseAt(U("TampaDoTanque"), 0.5f);
            yield return new WaitUntil(() => d.Refueled);
            Log("abasteceu");
            Teleport(car.transform.TransformPoint(new Vector3(-1.9f, 0f, 0.3f)), car.transform.TransformPoint(new Vector3(-0.9f, 1f, 0.1f)));
            yield return new WaitForSeconds(0.6f);
            yield return UseAt(U("PortaDoMotorista"), 0.5f);
            yield return new WaitUntil(() => car.EngineOn);
            Log("motor ligado: fuga");
            // em frente pela estrada (rumo à cidade) até o diretor escurecer a tela
            float m0 = Time.time;
            while (Time.time - m0 < 22f && car.Driver != null)
            {
                Vector3 target = road.PointAhead(car.transform.position, 14f), to = target - car.transform.position; to.y = 0f;
                float ang = Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), to, Vector3.up);
                float steer = Mathf.Clamp(ang / 25f, -1f, 1f);
                car.ScriptedInput = new Vector2(steer, car.ForwardSpeed < 12f - Mathf.Abs(steer) * 5f ? 0.85f : 0f);
                yield return null;
            }
        }

        /// <summary>"hwyescape": só a fuga (pula direto para o beat Escape, com o galão), para gravar o final em separado.</summary>
        private static IEnumerator RunEscape(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            var car = Object.FindAnyObjectByType<DrivableCar>();
            var road = Object.FindAnyObjectByType<RoadPath>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            t0 = Time.time;
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Escape);
            yield return new WaitUntil(() => car.Driver == null && pc.CanMove);
            yield return new WaitForSeconds(0.5f);
            rec.Begin(200f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            yield return EscapeSegment(d, car, road);
            yield return new WaitForSeconds(9f);
            Log("fim (cartela)");
            rec.FinishEarly();
        }

        /// <summary>"hwyr5" — TESTE CURTO (rodada 5, ~2 min): começa já no condomínio, sem a estrada. Guarita: a tomada
        /// ainda bloqueada → corte para a rua da casa 7: o morador varrendo, para, leva a vassoura até a mureta e volta de
        /// frente → conversa (câmera fecha no rosto) → ele volta a varrer → corte para a guarita: agora carrega.</summary>
        private static IEnumerator RunMoradorShort(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            var car = Object.FindAnyObjectByType<DrivableCar>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            Transform condo = GameObject.Find("Condominio_Mirante").transform;
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Condo);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Condo && (car == null || car.Driver == null) && pc.CanMove);
            yield return new WaitForSeconds(1f);
            t0 = Time.time;
            // 1) guarita, antes da conversa: a tomada não responde
            Teleport(L(condo, -5.2f, -33.6f), L(condo, -6.95f, -33.5f) + Vector3.up * 1.1f);
            rec.Begin(240f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            yield return new WaitForSeconds(1.5f);
            yield return Walk(L(condo, -6.2f, -33.4f), L(condo, -6.95f, -33.5f));
            var outlet = U("WallOutlet");
            Log("tomada antes da conversa: usável = " + (outlet != null && outlet.Usable));
            yield return UseAt(outlet, 3.5f);
            Log("carregando? " + d.PhoneCharged);
            // 2) a rua da casa 7: ele varrendo; ela se aproxima
            var mor = Object.FindAnyObjectByType<Act6Morador>();
            Teleport(L(condo, -1.2f, 12.5f), L(condo, -8.6f, 20.4f) + Vector3.up * 1f); Pitch(0f);
            if (mor != null) yield return Look(mor.transform.position + Vector3.up * 0.9f, 0.6f);
            yield return new WaitForSeconds(5f);   // ele varrendo, mãos fechadas no cabo
            yield return Walk(L(condo, -3.2f, 16.6f), L(condo, -5.1f, 17.3f));
            float w0 = Time.time;
            while (mor != null && !mor.ReadyToTalk && Time.time - w0 < 20f)
            {
                var lk = mor.transform.position + Vector3.up * 1.1f; Vector3 fl = lk - pc.transform.position; fl.y = 0;
                if (fl.sqrMagnitude > 0.01f) pc.transform.rotation = Quaternion.Slerp(pc.transform.rotation, Quaternion.LookRotation(fl), Time.deltaTime * 3f);
                yield return null;
            }
            Log("morador pronto para conversar: " + (mor != null && mor.ReadyToTalk) + $" ({Time.time - w0:0.0}s)");
            yield return new WaitForSeconds(0.6f);
            yield return UseAt(U("MoradorConversa"), 0.5f);
            yield return new WaitUntil(() => d.Talked);
            Log("conversou");
            if (mor != null) { yield return Look(mor.transform.position + Vector3.up * 1.0f, 0.8f); yield return new WaitForSeconds(9f); }
            // 3) guarita depois da conversa: agora carrega
            Teleport(L(condo, -5.2f, -33.6f), L(condo, -6.95f, -33.5f) + Vector3.up * 1.1f);
            yield return new WaitForSeconds(1f);
            yield return Walk(L(condo, -6.2f, -33.4f), L(condo, -6.95f, -33.5f));
            Log("tomada depois da conversa: usável = " + (outlet != null && outlet.Usable));
            yield return UseAt(outlet, 1f);
            yield return new WaitForSeconds(10.5f);
            yield return UseAt(outlet, 1f);
            yield return new WaitUntil(() => d.PhoneCharged);
            Log("celular carregado");
            yield return new WaitForSeconds(3f);
            Log("fim (hwyr5)"); rec.FinishEarly();
        }

        /// <summary>"hwymusic" — TESTE CURTO da troca de trilha (~75 s): dirige ~25 s com a música melódica da estrada,
        /// corta para ~220 m antes do ponto da pane, a gasolina acaba, ela desce → a trilha drone entra.</summary>
        private static IEnumerator RunMusicShort(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            var car = Object.FindAnyObjectByType<DrivableCar>();
            var road = Object.FindAnyObjectByType<RoadPath>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            var fuelOut = GameObject.Find("FuelOutPoint");
            t0 = Time.time;
            rec.Begin(240f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            bool cut = false;
            while (d.CurrentBeat == Act6Beat.Drive || d.CurrentBeat == Act6Beat.None || (d.CurrentBeat == Act6Beat.OutOfGas && car.Driver != null))
            {
                if (!cut && Time.time - t0 > 28f && fuelOut != null)
                {
                    cut = true;
                    int si = Mathf.Max(5, road.Closest(fuelOut.transform.position, out _) - 110);
                    var rb = car.GetComponent<Rigidbody>();
                    Vector3 dir = road.points[si + 4] - road.points[si]; dir.y = 0f;
                    car.transform.SetPositionAndRotation(road.points[si] + Vector3.up * 0.6f, Quaternion.LookRotation(dir));
                    if (rb) { rb.position = car.transform.position; rb.rotation = car.transform.rotation; rb.linearVelocity = car.transform.forward * 11f; }
                    Log("corte: perto do ponto da pane");
                }
                Vector3 target = road.PointAhead(car.transform.position, 14f);
                Vector3 to = target - car.transform.position; to.y = 0f;
                float ang = Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), to, Vector3.up);
                float steer = Mathf.Clamp(ang / 25f, -1f, 1f);
                car.ScriptedInput = new Vector2(steer, car.ForwardSpeed < 12.5f - Mathf.Abs(steer) * 5f ? 0.9f : 0f);
                yield return null;
            }
            car.ScriptedInput = Vector2.zero;
            Log("gasolina acabou e ela desceu (beat " + d.CurrentBeat + ")");
            yield return new WaitForSeconds(22f);
            Log("fim (hwymusic)"); rec.FinishEarly();
        }

        /// <summary>(2026-12-03) Estação: vai ao pé da escada, SOBE a torre (para no meio e olha para baixo), na plataforma
        /// o sinal pega e vem a ligação; depois DESCE.</summary>
        private static string PhoneInfo()
        {
            var f = Object.FindAnyObjectByType<PhoneFlashlight>();
            if (f == null) return "sem celular";
            var held = f.transform.Find("HeldPhone");
            return $"celular {(held != null && held.gameObject.activeSelf ? "NA MÃO" : "guardado")} | barras {f.SignalBars} | olhando {f.Inspect:0.0}";
        }

        private static IEnumerator ClimbAndCall(Act6Director d)
        {
            var climb = Object.FindAnyObjectByType<Act6TowerClimb>();
            if (climb == null) { Log("SEM escada da torre"); yield return new WaitUntil(() => d.Called); yield break; }
            var foot = GameObject.Find("PeDaEscada").transform;
            Vector3 front = foot.position - foot.forward * 1.4f;
            yield return Walk(Vector3.Lerp(pc.transform.position, front, 0.6f), front);
            yield return Look(foot.position + Vector3.up * 6f, 0.9f);
            yield return new WaitForSeconds(0.6f);
            yield return UseAt(climb.UpUse, 0.3f);
            Log("subindo a torre");
            climb.ScriptedInput = 1f;
            yield return new WaitForSeconds(1.5f);
            Log("na escada: " + PhoneInfo());
            bool paused = false;
            float w0 = Time.time;
            while (!climb.OnTop && Time.time - w0 < 60f)
            {
                if (!paused && climb.Height > 12f)
                {
                    paused = true; climb.ScriptedInput = 0f;
                    yield return Look(foot.position + foot.forward * -4f, 0.9f);   // olha para baixo
                    yield return new WaitForSeconds(1.6f);
                    yield return Look(foot.position + Vector3.up * 40f, 0.9f);
                    climb.ScriptedInput = 1f;
                }
                yield return null;
            }
            climb.ScriptedInput = float.NaN;
            Log($"em cima da torre: {climb.OnTop} ({Time.time - w0:0.0}s) | " + PhoneInfo());
            // lá de cima: o horizonte, a cidade longe, e o pé da torre lá embaixo
            Vector3 c = climb.transform.position;
            var city = GameObject.Find("LuzesDaCidade");
            yield return Look(c + climb.transform.forward * 120f + Vector3.up * 20f, 1.4f);
            yield return new WaitForSeconds(1.5f);
            // contorna a plataforma (anel entre a torre e o guarda-corpo) até o lado da cidade
            float ry = climb.transform.position.y + 20.12f;
            Vector3 Ring(float x, float z) { var w = climb.transform.TransformPoint(new Vector3(x, 0f, z)); w.y = ry; return w; }
            yield return Walk(Ring(2.75f, 2.75f), Ring(2.75f, -2.75f), Ring(0.6f, -2.75f));
            if (city != null) { yield return Look(city.transform.position + Vector3.up * 30f, 2.2f); yield return new WaitForSeconds(5f); }
            yield return new WaitUntil(() => d.Called);
            Log("ligação: o Lenin interceptou");
            yield return new WaitForSeconds(2.5f);
            yield return UseAt(climb.DownUse, 0.3f);
            climb.ScriptedInput = -1f;
            w0 = Time.time;
            while (climb.Climbing && Time.time - w0 < 60f) yield return null;
            climb.ScriptedInput = float.NaN;
            Log($"desceu: {!climb.OnTop} ({Time.time - w0:0.0}s)");
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>"hwyflow" / "hwyflownote" — TESTE do fluxo de verdade (2026-12-03): na estação, ("hwyflownote") liga lá de
        /// cima e lê o bilhete, ou ("hwyflow") NÃO faz nada; desce a trilha do Morro do Facho a pé até a vila. Confere que o beat
        /// vira Vila, que a tempestade começa, e que o Lenin acorda 15 s depois de ela achar o galão.</summary>
        private static IEnumerator RunFlowTest(DemoFrameRecorder rec, bool doStation)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            Transform station = GameObject.Find("Estacao_MorroDoFacho").transform, village = GameObject.Find("Vila_SaoBento").transform;
            var lenin = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            var storm = Object.FindAnyObjectByType<TheDelivery.FX.RainController>();
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Station);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Station);
            yield return new WaitForSeconds(3f);
            t0 = Time.time;
            Teleport(L(station, 1f, -27f), L(station, 4f, 0f));
            rec.Begin(400f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            if (doStation)
            {
                yield return Walk(L(station, 0.2f, -16f), L(station, 2.5f, -8f));
                yield return ClimbAndCall(d);
                yield return Walk(L(station, -4f, -6f), L(station, -9.9f, -6f));
                yield return UseAt(U("StationNote"), 3f);
                Log("bilhete lido: " + d.NoteRead);
            }
            else Log("SEM ligar e SEM ler o bilhete: direto para a trilha");
            // sai pelo portão (pela calçada: em linha reta do gerador enroscava no tanque de diesel) e desce a trilha
            if (doStation) yield return Walk(L(station, -7.5f, -9.5f), L(station, -4f, -12.5f), L(station, -1.2f, -17f));
            yield return Walk(L(station, 0.7f, -18.5f), L(station, 0.7f, -21.5f), L(station, 0f, -27f));   // pelo lado livre do portão (a folha arrombada ocupa o lado esquerdo)
            var trail = GameObject.Find("Trilha_VilaTorre"); var v = trail.GetComponent<MeshFilter>().sharedMesh.vertices;
            var c = new System.Collections.Generic.List<Vector3>(); for (int i = 0; i + 1 < v.Length; i += 2) c.Add(trail.transform.TransformPoint((v[i] + v[i + 1]) * 0.5f));
            c.Reverse(); float acc = 0f;
            for (int i = 1; i < c.Count; i++)
            {
                acc += Vector3.Distance(c[i], c[i - 1]); if (acc < 7f && i < c.Count - 1) continue; acc = 0f;
                yield return Walk(c[i]);
                if (d.CurrentBeat == Act6Beat.Village) break;
            }
            Log($"beat: {d.CurrentBeat} | tempestade: {(storm != null && storm.IsRaining)} | a {Vector3.Distance(pc.transform.position, village.position):0} m da vila");
            yield return new WaitForSeconds(2f);
            Log($"2 s depois: tempestade {(storm != null && storm.IsRaining)} | Lenin ativo {(lenin != null && lenin.gameObject.activeSelf)}");
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) fl.On = true;
            yield return Walk(L(village, 30f, -26f), L(village, 19f, -15f), L(village, 9f, -6f), L(village, 2f, -1f), L(village, -3f, 5f), L(village, -9f, 12f), L(village, -12.5f, 18f), L(village, -14.2f, 21.8f));
            var can = U("Jerrycan"); if (can != null) yield return Look(can.transform.position, 0.8f);
            Log($"no galpão | Lenin ativo {(lenin != null && lenin.gameObject.activeSelf)}");
            float w0 = Time.time;
            while (Time.time - w0 < 18f) { if (lenin != null && lenin.gameObject.activeSelf) { Log($"Lenin ACORDOU aos {Time.time - w0:0.0} s parada no galpão ({lenin.CurrentState})"); break; } yield return null; }
            yield return new WaitForSeconds(2f);
            Log("fim (" + (doStation ? "hwyflownote" : "hwyflow") + ")"); rec.FinishEarly();
        }

        /// <summary>"hwytrail" — TESTE (2026-12-03): desce a trilha da estação até a vila pelo meio da faixa de terra (a malha
        /// Trilha_VilaTorre), registrando a maior queda entre dois pontos e se ela despenca (o "cair de 75°" na chegada à vila).</summary>
        private static IEnumerator RunTrailTest(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Station);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Station);
            yield return new WaitForSeconds(3f);
            var trail = GameObject.Find("Trilha_VilaTorre");
            var m = trail.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices;
            var centers = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i + 1 < v.Length; i += 2) centers.Add(trail.transform.TransformPoint((v[i] + v[i + 1]) * 0.5f));
            centers.Reverse();   // da estação para a vila
            var way = new System.Collections.Generic.List<Vector3>(); float acc = 0f;
            for (int i = 0; i < centers.Count; i++) { if (i > 0) acc += Vector3.Distance(centers[i], centers[i - 1]); if (i == 0 || acc >= 6f || i == centers.Count - 1) { way.Add(centers[i]); acc = 0f; } }
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) fl.On = true;
            Teleport(way[0], way[Mathf.Min(2, way.Count - 1)]);
            t0 = Time.time;
            rec.Begin(150f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            yield return new WaitForSeconds(1f);
            float worstDrop = 0f, worstGrade = 0f; Vector3 last = pc.transform.position; int stuck = 0;
            for (int k = 1; k < way.Count; k++)
            {
                yield return Walk(way[k]);
                Vector3 now = pc.transform.position; float hd = Vector2.Distance(new Vector2(now.x, now.z), new Vector2(last.x, last.z));
                float drop = last.y - now.y; worstDrop = Mathf.Max(worstDrop, drop);
                if (hd > 0.5f) worstGrade = Mathf.Max(worstGrade, Mathf.Abs(drop) / hd);
                if (Vector2.Distance(new Vector2(now.x, now.z), new Vector2(way[k].x, way[k].z)) > 1.5f) stuck++;
                last = now;
            }
            var vil = GameObject.Find("Vila_SaoBento").transform;
            Log($"trilha percorrida: {way.Count} pontos | maior desnível entre pontos {worstDrop:0.0} m | rampa máx. andada {Mathf.Atan(worstGrade) * Mathf.Rad2Deg:0}° | travou {stuck}× | chegou a {Vector3.Distance(pc.transform.position, vil.position):0} m do centro da vila");
            yield return Look(vil.position + Vector3.up * 2f, 1f);
            yield return new WaitForSeconds(2f);
            Log("fim (hwytrail)"); rec.FinishEarly();
        }

        /// <summary>"hwystorm" / "hwystormfast" — TESTE CURTO (2026-12-03): chega na vila (a TEMPESTADE começa), vai pelas ruas
        /// até o galpão; "hwystorm" espera 17 s olhando o galão (o Lenin tem que acordar e começar a ronda aos 15 s) e só
        /// então pega; "hwystormfast" pega logo (o Lenin acorda do mesmo jeito e vem investigar). O galão vai PARA A MÃO.</summary>
        private static IEnumerator RunStormTest(DemoFrameRecorder rec, bool fast)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            Transform village = GameObject.Find("Vila_SaoBento").transform;
            var lenin = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            var storm = Object.FindAnyObjectByType<TheDelivery.FX.RainController>();
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Village);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Village);
            t0 = Time.time;
            rec.Begin(fast ? 60f : 110f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            yield return new WaitForSeconds(1.5f);
            Log($"tempestade: {(storm != null && storm.IsRaining)} | Lenin ativo: {(lenin != null && lenin.gameObject.activeSelf)}");
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) fl.On = true;
            if (fast) { yield return new WaitForSeconds(2.5f); var sh = GameObject.Find("GalpaoDeRedes").transform; Teleport(L(village, -11f, 15f), sh.position); yield return new WaitForSeconds(1f); }
            else
            {
                yield return new WaitForSeconds(2.5f);
                var cc = pc.GetComponent<CharacterController>();
                Log($"antes de andar: cc={(cc ? cc.enabled.ToString() : "-")} chão={(cc ? cc.isGrounded.ToString() : "-")} CanMove={pc.CanMove} pai={(pc.transform.parent ? pc.transform.parent.name : "-")} pos={village.InverseTransformPoint(pc.transform.position)}");
                var ve = GameObject.Find("VillageEntry").transform; Teleport(ve.position, L(village, 30f, -26f));
            }
            if (!fast) yield return Walk(L(village, 30f, -26f), L(village, 19f, -15f), L(village, 9f, -6f), L(village, 2f, -1f), L(village, -3f, 5f), L(village, -9f, 12f));
            yield return Walk(L(village, -12.5f, 18f), L(village, -14.2f, 21.8f));
            var can = U("Jerrycan");
            if (can != null) yield return Look(can.transform.position, 0.8f);
            Log($"no galpão | Lenin ativo: {(lenin != null && lenin.gameObject.activeSelf)}");
            if (!fast)
            {
                float w0 = Time.time;
                while (Time.time - w0 < 17f)
                {
                    if (lenin != null && lenin.gameObject.activeSelf) { Log($"Lenin ACORDOU aos {Time.time - w0:0.0} s de espera ({lenin.CurrentState})"); break; }
                    yield return null;
                }
                yield return new WaitForSeconds(1f);
            }
            yield return UseAt(can, 1.5f);
            var inv = pc.GetComponentInChildren<TheDelivery.Items.PlayerInventory>(true) ?? Object.FindAnyObjectByType<TheDelivery.Items.PlayerInventory>();
            Log($"galão pego: {d.HasGas} | na mão: {(inv != null && inv.Items.Any(i => i != null && i.name == "Item_Jerrycan"))} | Lenin ativo: {(lenin != null && lenin.gameObject.activeSelf)} estado {(lenin != null ? lenin.CurrentState.ToString() : "-")}");
            // mostra o galão na mão: olha para baixo à esquerda, anda um pouco
            yield return Look(pc.CameraHolder.position + pc.transform.forward * 1.5f - pc.transform.right * 0.8f + Vector3.down * 1.0f, 0.8f);
            yield return new WaitForSeconds(2.5f);
            yield return Walk(L(village, -12.5f, 18f), L(village, -9f, 12f));
            for (int i = 0; i < 6; i++) { if (lenin != null) Log($"Lenin {lenin.CurrentState} a {Vector3.Distance(lenin.transform.position, pc.transform.position):0} m"); yield return new WaitForSeconds(1.5f); }
            Log("fim (" + (fast ? "hwystormfast" : "hwystorm") + ")"); rec.FinishEarly();
        }

        /// <summary>"hwyvila" — TESTE CURTO (~75 s) do level design novo da vila (o Lenin só acorda com o galão ou depois de 90 s):
        /// entra pela rua principal, passa a camionete, olha as casas e os quintais cercados, a praça com o poço e a
        /// igrejinha, entra numa casa aberta (o que sobrou e o armário), sai pela rua da beira até o galpão e o terreiro dos
        /// pescadores. A lanterna fica acesa só para o vídeo mostrar a vila (no jogo ela apaga ao entrar).</summary>
        private static IEnumerator RunVillageTour(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            Transform village = GameObject.Find("Vila_SaoBento").transform;
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Village);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Village);
            yield return new WaitForSeconds(2.5f);
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) fl.On = true;
            t0 = Time.time;
            var ve = GameObject.Find("VillageEntry").transform;
            Teleport(ve.position, L(village, 19f, -15f)); Pitch(4f);
            rec.Begin(120f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            yield return new WaitForSeconds(2f);
            yield return Walk(L(village, 32f, -28f), L(village, 26f, -22f));
            Log("rua principal");
            var vig = GameObject.Find("Casa_Vigia");
            yield return Walk(L(village, 19f, -15f));
            if (vig != null) { yield return Look(vig.transform.position + Vector3.up * 1.5f, 1.0f); yield return new WaitForSeconds(1.2f); }
            yield return Walk(L(village, 13f, -9.5f), L(village, 9f, -6f));
            Log("praça");
            yield return Look(L(village, 0f, 3f) + Vector3.up * 1.2f, 1.0f);          // praça: o poço e a igrejinha
            yield return new WaitForSeconds(1.5f);
            yield return Walk(L(village, 3f, -0.5f));
            yield return Look(L(village, 0f, 14f) + Vector3.up * 3f, 1.0f);
            yield return new WaitForSeconds(1.2f);
            // entra numa casa aberta do caminho (a mais perto da praça)
            var casas = village.Find("Casas");
            var open = casas == null ? null : casas.Cast<Transform>().Where(h => h.Find("Armario") != null && h.name.StartsWith("Casa_"))
                .OrderBy(h => Vector3.Distance(h.position, pc.transform.position)).FirstOrDefault();
            if (open != null)
            {
                float dd = open.Find("Piso") != null && open.Find("Piso").GetComponent<BoxCollider>() != null ? open.Find("Piso").GetComponent<BoxCollider>().size.z : 5f;   // (a malha vira a combinada do batching estático no Play)
                var deg = open.Find("Degrau");
                Vector3 doorL = deg != null ? new Vector3(deg.localPosition.x, 0f, -dd / 2f - 1.5f) : new Vector3(-0.6f, 0f, -dd / 2f - 2.5f);
                Log($"casa aberta: {open.name} em {village.InverseTransformPoint(open.position)} escala {open.lossyScale} portaL {doorL} → {village.InverseTransformPoint(open.TransformPoint(doorL))} dd {dd}");
                yield return Walk(open.TransformPoint(doorL + new Vector3(0f, 0f, -2.5f)), open.TransformPoint(doorL));
                yield return Look(open.TransformPoint(new Vector3(doorL.x, 1.0f, 0.6f)), 1.0f);       // o interior pela porta
                yield return new WaitForSeconds(1.5f);
                yield return Look(open.TransformPoint(new Vector3(doorL.x + 1.6f, 0.7f, 0.9f)), 1.0f);
                yield return new WaitForSeconds(1.2f);
                yield return Walk(open.TransformPoint(doorL + new Vector3(0f, 0f, -3.0f)));
            }
            Log("rua da beira");
            yield return Walk(L(village, -3f, 5f), L(village, -9f, 12f));
            yield return Look(L(village, -16f, 9f) + Vector3.up * 1f, 1.0f);           // quintais cercados
            yield return new WaitForSeconds(1.2f);
            yield return Walk(L(village, -12.5f, 18f), L(village, -13.5f, 22f));
            Log("terreiro");
            yield return Look(L(village, -7f, 27f) + Vector3.up * 0.8f, 1.0f);         // terreiro: canoa, jirau
            yield return new WaitForSeconds(1.5f);
            yield return Look(L(village, -16f, 24f) + Vector3.up * 0.6f, 1.0f);        // o galpão (o galão)
            yield return new WaitForSeconds(2f);
            Log("fim (hwyvila)"); rec.FinishEarly();
        }

        /// <summary>"hwyyard" — TESTE CURTO (~75 s) da rodada 3 da estação: chega pelo trilho de pneu no portão, cruza o
        /// pátio de brita até o gerador e o diesel, contorna a casa de equipamentos (eletrodutos), vai ao pé da torre e olha
        /// para cima (antenas de micro-ondas, cabos, balizamento), passa pela guarita e pelo entulho no canto.</summary>
        private static IEnumerator RunYardTour(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            Transform station = GameObject.Find("Estacao_MorroDoFacho").transform;
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Station);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Station);
            yield return new WaitForSeconds(1.5f);
            t0 = Time.time;
            Teleport(L(station, 0.6f, -29f), L(station, 0f, -18f));
            Pitch(14f);
            rec.Begin(120f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            yield return new WaitForSeconds(2.5f);
            yield return Walk(L(station, 0.4f, -21f), L(station, -1.6f, -13.5f), L(station, -4.6f, -10.4f));
            yield return Look(L(station, -8f, -6f) + Vector3.up * 0.6f, 1.0f);        // gerador
            yield return new WaitForSeconds(1.0f);
            yield return Look(L(station, -12.6f, -6f) + Vector3.up * 0.8f, 1.0f);     // diesel
            yield return new WaitForSeconds(1.0f);
            yield return Walk(L(station, -12.6f, -2.0f), L(station, -13.2f, 3.0f));
            yield return Look(L(station, -11f, 4.2f) + Vector3.up * 1.8f, 1.0f);      // eletrodutos na parede oeste
            yield return new WaitForSeconds(1.6f);
            yield return Walk(L(station, -12.5f, 9.0f), L(station, -14.5f, 13.5f));
            // de LONGE (a plataforma dos 20 m esconde o que está acima quando se olha do pé da torre)
            yield return Look(L(station, 8f, 6f) + Vector3.up * 33f, 2.2f);           // antenas de micro-ondas e cabos
            yield return new WaitForSeconds(2.5f);
            yield return Look(L(station, 8f, 6f) + Vector3.up * 52f, 1.8f);           // balizamento 40/60 m
            yield return new WaitForSeconds(2.5f);
            // (2026-12-03) a esteira de cabos: da parede da casa até a torre, e a subida dos cabos pela torre
            yield return Walk(L(station, -3f, 9.5f), L(station, -1.5f, 7.6f));
            yield return Look(L(station, -4.9f, 5.2f) + Vector3.up * 2.6f, 1.2f);
            yield return new WaitForSeconds(1.2f);
            yield return Look(L(station, 4.4f, 5.2f) + Vector3.up * 2.7f, 1.6f);
            yield return new WaitForSeconds(1.0f);
            yield return Look(L(station, 5.0f, 5.2f) + Vector3.up * 12f, 1.6f);
            yield return new WaitForSeconds(1.5f);
            yield return Walk(L(station, 3.6f, 9.6f));
            yield return Look(L(station, 12f, -6f), 1.2f);
            yield return Walk(L(station, 12.5f, -4f), L(station, 13.5f, -10.5f));
            yield return Look(L(station, 15.6f, -16.2f), 1.0f);                       // entulho no canto
            yield return new WaitForSeconds(1.5f);
            yield return Look(L(station, 9f, -14.5f) + Vector3.up * 1.2f, 1.0f);      // guarita
            yield return new WaitForSeconds(1.5f);
            Log("fim (hwyyard)"); rec.FinishEarly();
        }

        /// <summary>"hwytower" — TESTE CURTO (~2,5 min): começa na estação; sobe a torre, liga lá de cima, desce e lê o bilhete.</summary>
        private static IEnumerator RunTowerShort(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            Transform station = GameObject.Find("Estacao_MorroDoFacho").transform;
            yield return new WaitForSeconds(1.5f);
            d.AdvanceToBeat(Act6Beat.Station);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Station);
            yield return new WaitForSeconds(1.5f);
            t0 = Time.time;
            Teleport(L(station, 1f, -27f), L(station, 4f, 0f) + Vector3.up * 6f);
            rec.Begin(300f, 24, true);
            rec.StartCoroutine(Watchdog(rec));
            yield return new WaitForSeconds(2.5f);
            Log("chegando na estação: " + PhoneInfo());
            yield return Walk(L(station, 0.2f, -16f), L(station, 2.5f, -8f));
            yield return Look(L(station, -12.6f, -6f) + Vector3.up * 1f, 1.2f);   // o diesel e o gerador
            yield return new WaitForSeconds(1.2f);
            yield return Look(L(station, 4.3f, 7f) + Vector3.up * 2f, 1.2f);      // armários e esteira de cabos
            yield return new WaitForSeconds(1.2f);
            yield return ClimbAndCall(d);
            yield return Walk(L(station, -4f, -6f), L(station, -9.9f, -6f));
            yield return UseAt(U("StationNote"), 5f);
            Log("bilhete lido: " + d.NoteRead);
            yield return new WaitForSeconds(2f);
            Log("fim (hwytower)"); rec.FinishEarly();
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Highway" && Object.FindAnyObjectByType<Act6Director>() != null);
            var d = Object.FindAnyObjectByType<Act6Director>();
            var car = Object.FindAnyObjectByType<DrivableCar>();
            var road = Object.FindAnyObjectByType<RoadPath>();
            pc = Object.FindAnyObjectByType<PlayerController>();
            t0 = Time.time;
            rec.Begin(1100f, 24, true);
            rec.StartCoroutine(Watchdog(rec));

            // ---------------------------------------------------------------- estrada
            // passa por TODAS as placas: depois de cada uma, corta para ~110 m antes da próxima (o resto da pista já
            // aparece no começo); da última placa em diante dirige de verdade até a gasolina acabar
            var signIdx = new System.Collections.Generic.List<int>();
            var placas = GameObject.Find("Placas");
            if (placas != null) foreach (Transform sgn in placas.transform) signIdx.Add(road.Closest(sgn.position, out _));
            signIdx.Sort();
            int nextSign = 0;
            while (d.CurrentBeat == Act6Beat.Drive || d.CurrentBeat == Act6Beat.None || (d.CurrentBeat == Act6Beat.OutOfGas && car.Driver != null))
            {
                int ci = road.Closest(car.transform.position, out _);
                if (nextSign < signIdx.Count - 2 && ci > signIdx[nextSign] + 15)
                {
                    nextSign++;
                    int si = Mathf.Max(5, signIdx[nextSign] - 55);
                    if (si > ci)
                    {
                        var rb = car.GetComponent<Rigidbody>();
                        Vector3 dir = road.points[si + 4] - road.points[si]; dir.y = 0f;
                        car.transform.SetPositionAndRotation(road.points[si] + Vector3.up * 0.6f, Quaternion.LookRotation(dir));
                        if (rb) { rb.position = car.transform.position; rb.rotation = car.transform.rotation; rb.linearVelocity = car.transform.forward * 11f; }
                        Log($"corte: 110 m antes da placa {nextSign}");
                    }
                }
                Vector3 target = road.PointAhead(car.transform.position, 14f);
                Vector3 to = target - car.transform.position; to.y = 0f;
                float ang = Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), to, Vector3.up);
                float steer = Mathf.Clamp(ang / 25f, -1f, 1f);
                car.ScriptedInput = new Vector2(steer, car.ForwardSpeed < 12.5f - Mathf.Abs(steer) * 5f ? 0.9f : 0f);
                yield return null;
            }
            car.ScriptedInput = Vector2.zero;
            Log("desceu do carro, beat " + d.CurrentBeat);
            yield return new WaitForSeconds(5f);

            // ---------------------------------------------------------------- condomínio (a pé, pela entrada de terra)
            Transform condo = GameObject.Find("Condominio_Mirante").transform, village = GameObject.Find("Vila_SaoBento").transform, station = GameObject.Find("Estacao_MorroDoFacho").transform;
            var access = GameObject.Find("CondoAccess").transform; var condoEntry = GameObject.Find("CondoEntry").transform;
            Vector3 mouth = access.position + Vector3.ProjectOnPlane(condoEntry.position - access.position, Vector3.up).normalized * 4f;
            yield return Walk(access.position + Vector3.ProjectOnPlane(pc.transform.position - access.position, Vector3.up).normalized * 1.5f, mouth, Vector3.Lerp(mouth, condoEntry.position, 0.35f), Vector3.Lerp(mouth, condoEntry.position, 0.7f), condoEntry.position, L(condo, 0f, -30.6f));
            yield return Walk(L(condo, 0.5f, -31.6f), L(condo, -4.6f, -33.6f), L(condo, -6.2f, -33.4f), L(condo, -6.95f, -33.5f));
            yield return UseAt(U("CadernoOcorrencias"), 6.5f);
            yield return Walk(L(condo, -6.0f, -33.4f), L(condo, -4.8f, -33.6f));
            // o morador sai na varanda da casa 7 (entra pelo portãozinho aberto do lote)
            // (2026-12-02) olha o parquinho/quiosque à direita e as casas da esquerda (telhados, fiação) antes de subir a rua
            yield return Walk(L(condo, 0f, -29f), L(condo, 0.3f, -24.8f));
            yield return Look(L(condo, 18f, -25.5f) + Vector3.up * 1.3f, 1.3f);
            yield return new WaitForSeconds(2.4f);
            yield return Look(L(condo, -15f, -13f) + Vector3.up * 4.5f, 1.5f);
            yield return new WaitForSeconds(1.6f);
            yield return Walk(L(condo, 0f, -21f), L(condo, 0f, 12f), L(condo, -3.2f, 17.3f), L(condo, -6.6f, 17.3f));
            // (rodada 3) o morador varrendo o quintal: ela para e olha antes de falar
            var morGo = GameObject.Find("Morador");
            if (morGo != null) { yield return Look(morGo.transform.position + Vector3.up * 1.0f, 1.0f); yield return new WaitForSeconds(4.5f); }
            yield return Walk(L(condo, -7.3f, 18.4f));
            yield return UseAt(U("MoradorConversa"), 1f);
            yield return new WaitUntil(() => d.Talked);
            Log("conversou com o morador");
            if (morGo != null) { yield return Look(morGo.transform.position + Vector3.up * 1.0f, 0.8f); yield return new WaitForSeconds(4f); }
            // a guarita: carregar o celular (a casa 3 agora é trancada: sem desvio)
            yield return Walk(L(condo, -6.6f, 17.3f), L(condo, -3.2f, 17.3f), L(condo, 0f, 12f), L(condo, 0f, -31f), L(condo, -4.8f, -33.6f), L(condo, -6.2f, -33.4f), L(condo, -6.95f, -33.5f));
            yield return UseAt(U("WallOutlet"), 1f);
            yield return new WaitForSeconds(10.5f);
            yield return UseAt(U("WallOutlet"), 1f);
            yield return new WaitUntil(() => d.PhoneCharged);
            Log("celular carregado (lanterna)");
            yield return new WaitForSeconds(4f);
            if (condoOnly)
            {
                // (rodada 3) a trilha dos fundos: corte até o portão de trás e anda ~35 m pela linha central da trilha
                var tr = GameObject.Find("Trilha_CondoTorre");
                var mf = tr != null ? tr.GetComponent<MeshFilter>() : null;
                if (mf != null && mf.sharedMesh.vertexCount > 20)
                {
                    var v = mf.sharedMesh.vertices; var mid = new System.Collections.Generic.List<Vector3>();
                    for (int i = 0; i + 1 < v.Length; i += 2) mid.Add(tr.transform.TransformPoint((v[i] + v[i + 1]) * 0.5f));
                    var way = new System.Collections.Generic.List<Vector3>(); float acc = 0f, next = 5f;
                    for (int i = 1; i < mid.Count && acc < 38f; i++) { acc += Vector3.Distance(mid[i], mid[i - 1]); if (acc >= next) { way.Add(mid[i]); next += 5f; } }
                    Vector3 back = mid[0] + (mid[0] - mid[Mathf.Min(6, mid.Count - 1)]).normalized * 3f;   // 3 m antes, ainda no portão
                    Teleport(back, way.Count > 1 ? way[1] : mid[6]); Pitch(-5f);
                    Log("trilha dos fundos");
                    yield return new WaitForSeconds(3.5f);
                    yield return Walk(way.ToArray());
                    yield return new WaitForSeconds(2f);
                }
                Log("fim (hwycondo)"); rec.FinishEarly(); yield break;
            }

            // ---------------------------------------------------------------- estação da torre (corte: subiu a trilha)
            Teleport(L(station, 1f, -32f), L(station, 0f, 0f)); Pitch(-6f);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Station);
            Log("beat Estação");
            yield return new WaitForSeconds(2f);
            yield return Walk(L(station, -0.4f, -24f), L(station, 0.2f, -16f), L(station, 2.5f, -8f));
            yield return ClimbAndCall(d);
            yield return Walk(L(station, -4f, -6f), L(station, -9.9f, -6f));
            yield return UseAt(U("StationNote"), 5f);
            Log("bilhete lido: " + d.NoteRead);

            // ---------------------------------------------------------------- vila abandonada (corte: desceu a trilha)
            var lenin = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            var ve = GameObject.Find("VillageEntry").transform;
            Teleport(ve.position, L(village, 0f, 0f)); Pitch(2f);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Village);
            Log("beat Vila");
            var truck = GameObject.Find("CamioneteDoLenin");
            if (truck != null) { yield return Walk(L(village, 33f, -30f)); yield return Look(truck.transform.position + Vector3.up * 0.8f, 1f); yield return new WaitForSeconds(4f); }
            // (2026-12-03) pelas RUAS novas: principal → praça → rua da beira → galpão
            yield return Walk(L(village, 30f, -26f), L(village, 19f, -15f), L(village, 9f, -6f), L(village, 2f, -1f), L(village, -3f, 5f), L(village, -9f, 12f), L(village, -12.5f, 18f), L(village, -14.6f, 22.6f));
            yield return UseAt(U("Jerrycan"), 2f);
            Log("galão: " + d.HasGas + " | Lenin ativo: " + (lenin != null && lenin.gameObject.activeSelf));
            // ele vem para o galpão (o barulho): ela corre para a sacristia da igrejinha
            var hide = Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).FirstOrDefault(h => h.transform.parent != null && h.transform.parent.name == "Sacristia")
                       ?? Object.FindObjectsByType<HideSpot>(FindObjectsSortMode.None).OrderBy(h => Vector3.Distance(h.transform.position, pc.transform.position)).FirstOrDefault();
            yield return Walk(L(village, -6f, 6f), L(village, 0f, 6.5f), L(village, 0f, 12f), L(village, 1.8f, 17.6f));
            if (hide != null)
            {
                yield return Look(hide.transform.position);
                yield return new WaitForSeconds(0.4f);
                PlayerHiding.Instance.EnterHideSpot(hide);
                Log("escondida em " + hide.transform.parent.name);
                float hid = Time.time;
                while (Time.time - hid < 26f)
                {
                    if (lenin != null && Time.frameCount % 120 == 0) Log($"Lenin {lenin.CurrentState} a {Vector3.Distance(lenin.transform.position, pc.transform.position):0} m");
                    yield return null;
                }
                PlayerHiding.Instance.ExitHideSpot();
                yield return new WaitForSeconds(1.5f);
            }
            if (Time.timeScale == 0f) { Log("PEGA pelo Lenin (game over)"); rec.FinishEarly(); yield break; }

            yield return EscapeSegment(d, car, road);
            // a gravação fecha NA CARTELA (a volta ao menu derruba o gravador antes de escrever o áudio)
            yield return new WaitForSeconds(9f);
            Log("fim (cartela)");
            rec.FinishEarly();
        }
    }
}
