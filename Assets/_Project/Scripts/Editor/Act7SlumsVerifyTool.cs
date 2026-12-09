using System.Collections;
using System.IO;
using System.Text;
using TheDelivery.Act7;
using TheDelivery.AI;
using TheDelivery.Interaction;
using TheDelivery.Items;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Validador automático em Play Mode (Game View HDR real via ScreenCapture.CaptureScreenshot)
    /// para a Parte 2 expandida (~390 m) + PBR fotográfico do Ato 7.
    /// Acionado via Temp/GameScreenshot.pending com: "90 Assets/Scenes/Finale.unity act7slumsverify".
    /// </summary>
    [InitializeOnLoad]
    public static class Act7SlumsVerifyTool
    {
        private const string OutDir = "Temp/Act7SlumsVerify";

        static Act7SlumsVerifyTool()
        {
            GameScreenshotTool.PlayReady += OnPlayReady;
        }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7slumsverify") return;
            var host = new GameObject("Act7SlumsVerifyRunner");
            Object.DontDestroyOnLoad(host);
            var runner = host.AddComponent<VerifyRunner>();
            runner.StartCoroutine(RunVerification(runner));
        }

        private sealed class VerifyRunner : MonoBehaviour { }

        private static IEnumerator RunVerification(VerifyRunner runner)
        {
            Directory.CreateDirectory(OutDir);
            var log = new StringBuilder();
            void Log(string s) { log.AppendLine(s); Debug.Log("[Act7SlumsVerify] " + s); }

            yield return new WaitForSeconds(2.0f);
            yield return CaptureHdr("00_HDR_Beat1_DrivingCheck.png", Log);

            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            var inv = pc != null ? pc.GetComponent<PlayerInventory>() : null;
            var interaction = pc != null ? pc.GetComponent<PlayerInteraction>() : null;
            var liveWire = Object.FindAnyObjectByType<Act7LiveWireHazard>();
            var breaker = Object.FindAnyObjectByType<Act7BreakerPanel>();
            var resident = Object.FindAnyObjectByType<Act7ResidentWindow>();
            var shutter = Object.FindAnyObjectByType<Act7JammedShutter>();
            var powerBox = Object.FindAnyObjectByType<Act7PowerBox>();
            var keypad = Object.FindAnyObjectByType<Act7GateKeypad>();
            var gate = Object.FindAnyObjectByType<Act7ElectricGate>();
            var stalker = Object.FindAnyObjectByType<Act7SlumStalkerController>();
            var gameOver = Object.FindAnyObjectByType<GameOverManager>();

            Log($"Refs: dir={dir != null}, pc={pc != null}, inv={inv != null}, liveWire={liveWire != null}, breaker={breaker != null}, resident={resident != null}, shutter={shutter != null}, powerBox={powerBox != null}, keypad={keypad != null}, gate={gate != null}, stalker={stalker != null}, gameOver={gameOver != null}");

            // NavMesh ao longo de TODOS os ~390 m (incluindo as novas ruas de transição!)
            CheckNavPath("Interseção → Beco Entrada", new Vector3(2.0f, 0.05f, 12.0f), new Vector3(14.0f, 0.05f, 45.5f), Log);
            CheckNavPath("Beco Entrada → Interior Oficina", new Vector3(14.0f, 0.05f, 45.5f), new Vector3(25.5f, 0.05f, 65.5f), Log);
            CheckNavPath("Beco Entrada → Travessa Escura → Cortiço", new Vector3(14.0f, 0.05f, 45.5f), new Vector3(28.5f, 0.05f, 150.8f), Log);
            CheckNavPath("Cortiço Entrada → Pé-de-Cabra (55 m)", new Vector3(28.5f, 0.05f, 150.8f), new Vector3(73.8f, 0.05f, 174.5f), Log);
            CheckNavPath("Cortiço Entrada → Frente Bar", new Vector3(28.5f, 0.05f, 150.8f), new Vector3(50.0f, 0.05f, 211.5f), Log);
            CheckNavPath("Fundos Bar → Beco Industrial → Ferro-Velho", new Vector3(50.0f, 0.05f, 223.5f), new Vector3(50.0f, 0.05f, 265.2f), Log);
            CheckNavPath("Ferro-Velho Entrada → Ônibus Fusível", new Vector3(50.0f, 0.05f, 265.2f), new Vector3(35.0f, 0.05f, 295.0f), Log);
            CheckNavPath("Ferro-Velho Entrada → Guarita 0413", new Vector3(50.0f, 0.05f, 265.2f), new Vector3(71.5f, 0.05f, 301.5f), Log);
            CheckNavPath("Ferro-Velho Entrada → Frente Portão", new Vector3(50.0f, 0.05f, 265.2f), new Vector3(50.0f, 0.05f, 335.0f), Log);
            CheckNavPath("Portão → Avenida 74 m → Delegacia", new Vector3(50.0f, 0.05f, 340.5f), new Vector3(50.0f, 0.05f, 402.0f), Log);

            // BEAT 5: Zona 1 — Viela Alagada + Oficina PBR
            dir.AdvanceToBeat(Act7Beat.SlumAlleyPower);
            yield return new WaitForSeconds(0.7f);
            PlacePlayerAndLook(pc, new Vector3(33.5f, 0.02f, 57.5f), new Vector3(32.5f, 2.4f, 82.0f));
            yield return new WaitForSeconds(0.45f);
            Log($"Z1 LiveWire inicial: energized={liveWire.IsEnergized}");
            yield return CaptureHdr("01_HDR_Zone1_AlleyLiveWire_PBR.png", Log);

            // Interior da Oficina + Quadro de Disjuntores Cycles PBR 2K!
            PlacePlayerAndLook(pc, new Vector3(24.0f, 0.02f, 65.5f), new Vector3(21.74f, 1.58f, 65.5f));
            yield return new WaitForSeconds(0.45f);
            yield return CaptureHdr("02_HDR_Zone1_BreakerShack_PBR.png", Log);

            breaker.ToggleCircuit(1);
            yield return new WaitForSeconds(0.30f);
            Log($"Z1 Após CIRC. 2: breakerCut={breaker.IsAlleyPowerCut}, liveWireEnergized={liveWire.IsEnergized}");

            // BEAT 6: Zona 2 — Cortiço expandido (60×66 m) + Casas BCG + Moradora real + Bar & Sinuca
            dir.AdvanceToBeat(Act7Beat.SlumCourtyardStalk);
            yield return new WaitForSeconds(0.8f);
            var leninAI = Object.FindAnyObjectByType<AntagonistAI>();
            Log($"Z2 Lenin: active={leninAI != null && leninAI.gameObject.activeInHierarchy}, state={(leninAI != null ? leninAI.CurrentState.ToString() : "NULL")}, micArmed={MicrophoneNoiseSensor.Instance != null && MicrophoneNoiseSensor.Instance.Armed}");

            PlacePlayerAndLook(pc, new Vector3(26.5f, 0.02f, 154.0f), new Vector3(44.0f, 2.2f, 196.0f));
            yield return new WaitForSeconds(0.50f);
            yield return CaptureHdr("03_HDR_Zone2_CourtyardPBR_Houses.png", Log);

            // Foto dedicada da janela da Moradora (Act7_ResidentWindow Cycles PBR 2K!)
            PlacePlayerAndLook(pc, new Vector3(24.2f, 0.02f, 163.5f), new Vector3(20.24f, 1.55f, 163.5f));
            yield return new WaitForSeconds(0.40f);
            yield return CaptureHdr("03b_HDR_Zone2_ResidentWindow.png", Log);

            // Foto dedicada do Bar & Sinuca + Porta de aço corrugada de 24 lâminas + mesas de plástico
            PlacePlayerAndLook(pc, new Vector3(47.2f, 0.02f, 203.5f), new Vector3(50.0f, 2.3f, 214.0f));
            yield return new WaitForSeconds(0.40f);
            yield return CaptureHdr("03c_HDR_Zone2_BarShutter.png", Log);

            // Close-up do Pé-de-Cabra forjado realista (Act7_Crowbar Cycles PBR 2K) no beco leste
            PlacePlayerAndLook(pc, new Vector3(74.2f, 0.02f, 174.5f), new Vector3(75.5f, 0.55f, 174.5f));
            yield return new WaitForSeconds(0.35f);
            yield return CaptureHdr("03d_HDR_Zone2_CrowbarNook.png", Log);

            // Coleta Pé-de-Cabra, testa alavancada na porta de aço + reação do Lenin + HideSpot
            WorldItemPickup cbPick = null;
            foreach (var p in Object.FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Exclude))
                if (p.name.Contains("PeDeCabra")) { cbPick = p; break; }
            if (cbPick != null && interaction != null) cbPick.Interact(interaction);
            if (shutter != null && interaction != null)
            {
                shutter.Interact(interaction);
                yield return new WaitForSeconds(1.7f);
                Log($"Z2 Após 1ª alavancada: stage={shutter.CurrentStage}, LeninState={(leninAI != null ? leninAI.CurrentState.ToString() : "NULL")}");
            }
            var hideSpot = Object.FindAnyObjectByType<HideSpot>();
            if (hideSpot != null && PlayerHiding.Instance != null)
            {
                PlayerHiding.Instance.EnterHideSpot(hideSpot);
                yield return new WaitForSeconds(0.35f);
                bool hidOk = PlayerHiding.Instance.IsHidden;
                PlayerHiding.Instance.ForceRelease();
                Log($"Z2 HideSpot: entrou={hidOk}, saiu={!PlayerHiding.Instance.IsHidden}");
            }

            // BEAT 7: Zona 3 — Depósito expandido (66×76 m) + Avenida de 74 m até a Delegacia ao fundo!
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(0.8f);
            var lore0413 = LoreCatalog.Instance != null ? LoreCatalog.Instance.Find("act7.pedido0413") : null;
            Log($"Z3 LoreNote 0413: found={lore0413 != null}");

            PlacePlayerAndLook(pc, new Vector3(48.0f, 0.02f, 276.0f), new Vector3(50.0f, 3.2f, 345.0f));
            yield return new WaitForSeconds(0.55f);
            yield return CaptureHdr("04_HDR_Zone3_ScrapyardExpanded.png", Log);

            WorldItemPickup fusePick = null;
            foreach (var p in Object.FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Exclude))
                if (p.name.Contains("Fusivel")) { fusePick = p; break; }
            if (fusePick != null && interaction != null) fusePick.Interact(interaction);
            if (powerBox != null && interaction != null) powerBox.Interact(interaction);
            yield return new WaitForSeconds(0.25f);
            Log($"Z3 PowerBox={powerBox.IsPowered}, Keypad={keypad.IsPowered}");

            if (gate != null)
            {
                gate.StartOpening();
                yield return new WaitForSeconds(2.6f);
                PlacePlayerAndLook(pc, new Vector3(49.2f, 0.02f, 329.5f), new Vector3(50.0f, 3.8f, 412.0f));
                yield return new WaitForSeconds(0.35f);
                Log($"Z3 Portão abrindo: isOpening={gate.IsOpening}, LeninState={(leninAI != null ? leninAI.CurrentState.ToString() : "NULL")}");
                yield return CaptureHdr("05_HDR_Zone3_GateToAvenue74m.png", Log);
            }

            // BEAT 8: Chegada à Delegacia — 4º DP (fachada PBR multi-andar + GlassDoor + 2 viaturas!)
            bool precinctEventFired = false;
            dir.PrecinctArrived += () => precinctEventFired = true;
            dir.AdvanceToBeat(Act7Beat.PrecinctArrival);
            yield return new WaitForSeconds(0.8f);
            PlacePlayerAndLook(pc, new Vector3(50.0f, 0.02f, 391.0f), new Vector3(50.0f, 4.4f, 412.0f));
            yield return new WaitForSeconds(0.55f);
            Log($"Beat 8 Delegacia: HasReachedPrecinct={dir.HasReachedPrecinct}, EventFired={precinctEventFired}, LeninAIEnabled={(leninAI != null && leninAI.enabled)}");
            yield return CaptureHdr("06_HDR_Beat8_PrecinctFacadePBR.png", Log);

            File.WriteAllText(Path.Combine(OutDir, "report.txt"), log.ToString());
            Debug.Log("[Act7SlumsVerify] Concluído!");
            EditorApplication.ExitPlaymode();
        }

        private static void PlacePlayerAndLook(PlayerController pc, Vector3 pos, Vector3 lookTarget)
        {
            if (pc == null) return;
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 to = lookTarget - (pos + Vector3.up * pc.StandEyeHeight);
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float yaw = flat.sqrMagnitude > 0.001f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : 0f;
            float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg;
            pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            if (pc.CameraHolder != null)
            {
                pc.CameraHolder.localPosition = new Vector3(0f, pc.StandEyeHeight, 0f);
                pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
        }

        private static void CheckNavPath(string label, Vector3 a, Vector3 b, System.Action<string> log)
        {
            bool sa = NavMesh.SamplePosition(a, out NavMeshHit ha, 3.5f, NavMesh.AllAreas);
            bool sb = NavMesh.SamplePosition(b, out NavMeshHit hb, 3.5f, NavMesh.AllAreas);
            if (!sa || !sb)
            {
                log($"NavMesh [{label}]: FALHOU Sample (sa={sa}, sb={sb})");
                return;
            }
            var path = new NavMeshPath();
            bool ok = NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            log($"NavMesh [{label}]: ok={ok}, status={path.status}, corners={path.corners.Length}");
        }

        private static IEnumerator CaptureHdr(string fileName, System.Action<string> log)
        {
            string full = Path.Combine(OutDir, fileName);
            if (File.Exists(full)) File.Delete(full);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(full);
            float t = 0f;
            while (!File.Exists(full) && t < 4f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            log($"HDR Shot [{fileName}]: {(File.Exists(full) ? "OK" : "TIMEOUT")}");
        }
    }
}
