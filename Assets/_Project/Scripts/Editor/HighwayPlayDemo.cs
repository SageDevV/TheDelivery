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
            if (p != "hwyplay" && p != "hwyescape" && p != "hwycondo") return;
            condoOnly = p == "hwycondo";   // "hwycondo": estrada (placas) + condomínio, termina com o celular carregado
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(p == "hwyescape" ? RunEscape(rec) : Run(rec));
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
                    if (d.magnitude < 0.45f || Time.time - start > 25f) break;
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
            yield return Walk(L(condo, 0f, -21f), L(condo, 0f, 12f), L(condo, -3.2f, 17.3f), L(condo, -6.6f, 17.3f), L(condo, -9.6f, 17.8f));
            yield return new WaitForSeconds(2f);
            yield return UseAt(U("MoradorConversa"), 1f);
            yield return new WaitUntil(() => d.Talked);
            Log("conversou com o morador");
            yield return new WaitForSeconds(2.5f);
            // a casa 3 (vazia): o mapa
            yield return Walk(L(condo, -6.6f, 17.3f), L(condo, -3.2f, 17.3f), L(condo, 0f, 2.7f), L(condo, 3.5f, 2.7f), L(condo, 6.6f, 2.7f), L(condo, 10.2f, 2.0f), L(condo, 13.6f, 2.0f), L(condo, 16.6f, 1.2f));
            yield return UseAt(U("MapNote"), 8f);
            // a guarita: carregar o celular
            yield return Walk(L(condo, 13.6f, 2.0f), L(condo, 10.2f, 2.0f), L(condo, 6.6f, 2.7f), L(condo, 3.0f, 2.7f), L(condo, 0f, 0f), L(condo, 0f, -31f), L(condo, -4.8f, -33.6f), L(condo, -6.2f, -33.4f), L(condo, -6.95f, -33.5f));
            yield return UseAt(U("WallOutlet"), 1f);
            yield return new WaitForSeconds(10.5f);
            yield return UseAt(U("WallOutlet"), 1f);
            yield return new WaitUntil(() => d.PhoneCharged);
            Log("celular carregado (lanterna)");
            yield return new WaitForSeconds(4f);
            if (condoOnly) { Log("fim (hwycondo)"); rec.FinishEarly(); yield break; }

            // ---------------------------------------------------------------- estação da torre (corte: subiu a trilha)
            Teleport(L(station, 1f, -32f), L(station, 0f, 0f)); Pitch(-6f);
            yield return new WaitUntil(() => d.CurrentBeat == Act6Beat.Station);
            Log("beat Estação");
            yield return new WaitForSeconds(2f);
            yield return Walk(L(station, -0.4f, -24f), L(station, 0.2f, -16f), L(station, 2.5f, -8f));
            yield return new WaitUntil(() => d.Called);
            Log("ligação: o Lenin interceptou");
            yield return new WaitForSeconds(2f);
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
            yield return Walk(L(village, 20f, -20f), L(village, 4f, -10f), L(village, -6f, 6f), L(village, -12.5f, 18f), L(village, -14.6f, 22.6f));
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
