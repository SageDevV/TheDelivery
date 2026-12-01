using System.Collections;
using TheDelivery.Act6;
using TheDelivery.Core;
using TheDelivery.Persistence;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>Beats do Ato 6 (A Estrada). Ordem do enum = ordem da história.</summary>
    public enum Act6Beat
    {
        None = 0,
        Drive = 1,     // dirigindo na estrada costeira (≤ 4 min de gasolina)
        OutOfGas = 2,  // o motor engasga e morre; ela desce
        Condo = 3,     // o condomínio: pedir ajuda (Fase 2)
        Village = 4,   // a vila abandonada: o Lenin caça (Fase 3)
        Station = 5,   // a estação repetidora: o rádio (Fase 4)
        Dawn = 6       // desce rumo à cidade (Fase 4)
    }

    /// <summary>
    /// "Maestro" do Ato 6 — A Estrada (2026-12-01, Fase 1). A Clear começa JÁ DIRIGINDO o carro que o Lenin deixou no
    /// cais. A gasolina (DrivableCar) dura no máximo 4 min; ou acaba antes, se ela chegar à ponte caída. Ela desce e o
    /// resto do ato é a pé: condomínio → vila → estação (Fases 2–4; aqui ficam só as zonas de passagem).
    /// A luz vermelha da torre, no alto do morro, é visível da estrada inteira (o farol do level design).
    /// </summary>
    public sealed class Act6Director : BeatDirector<Act6Beat>
    {
        [SerializeField] private Act6Beat startBeat = Act6Beat.Drive;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private DrivableCar car;
        [SerializeField] private RoadPath road;
        [Tooltip("Fim da estrada: a ponte caída. Chegando aqui, o motor morre mesmo com gasolina.")]
        [SerializeField] private Transform bridgeStop;
        [SerializeField] private float bridgeStopRadius = 45f;
        [SerializeField] private Transform condoZone, villageZone, stationZone;
        [SerializeField] private float zoneRadius = 14f;
        [Tooltip("Placas da estrada: ao passar perto, a Clear lê em voz baixa (pensamento).")]
        [SerializeField] private Transform[] signs;
        [SerializeField] private string[] signThoughts;

        private bool[] signRead;

        private void Start()
        {
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; }
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "StandUpPrompt") t.gameObject.SetActive(false);
            signRead = new bool[signs != null ? signs.Length : 0];
            AdvanceToBeat(startBeat);
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            HandleDebugKeys();
#endif
        }

        protected override IEnumerator CreateBeatRoutine(Act6Beat beat) => beat switch
        {
            Act6Beat.Drive => BeatDrive(),
            Act6Beat.OutOfGas => BeatOutOfGas(),
            Act6Beat.Condo => BeatZone(condoZone, "Uma luz acesa... ali. Alguém mora ali.", "Preciso de um telefone.", Act6Beat.Village),
            Act6Beat.Village => BeatZone(villageZone, "A vila... parece que ninguém mora aqui faz tempo.", "A trilha da torre começa do outro lado.", Act6Beat.Station),
            Act6Beat.Station => BeatZone(stationZone, "A torre. Tem que ter um rádio aqui.", "Alguém... por favor.", Act6Beat.Dawn),
            Act6Beat.Dawn => BeatDawn(),
            _ => null,
        };

        private static void Think(string s) => ThoughtSystem.Instance?.Show(s);

        private bool NearBridge => car != null && bridgeStop != null &&
                                   DirectorUtility.IsWithinRadiusXZ(car.transform.position, bridgeStop.position, bridgeStopRadius);

        // ------------------------------------------------------------------ Beat 1: a estrada
        private IEnumerator BeatDrive()
        {
            if (car == null) { AdvanceToBeat(Act6Beat.OutOfGas); yield break; }
            if (car.Driver == null) car.SeatDriver(playerController);
            if (!car.EngineOn) car.StartEngine();
            float t0 = Time.time;
            bool said1 = false, said2 = false, phoneDead = false, reserve = false;
            while (!car.OutOfFuel && !NearBridge)
            {
                float t = Time.time - t0;
                if (!said1 && t > 2.5f) { said1 = true; Think("Eu saí... eu saí de lá."); }
                if (!said2 && t > 14f) { said2 = true; Think("Preciso chegar na cidade. Na polícia."); }
                if (!phoneDead && t > 55f) { phoneDead = true; Think("O celular... morreu de vez. Não... agora não."); }
                if (!reserve && car.OnReserve) { reserve = true; Think("A luz da gasolina... está na reserva."); }
                for (int i = 0; i < signRead.Length; i++)
                    if (!signRead[i] && signs[i] != null && i < signThoughts.Length &&
                        DirectorUtility.IsWithinRadiusXZ(car.transform.position, signs[i].position, 28f))
                    { signRead[i] = true; Think(signThoughts[i]); }
                yield return null;
            }
            AdvanceToBeat(Act6Beat.OutOfGas);
        }

        // ------------------------------------------------------------------ Beat 2: a pane
        private IEnumerator BeatOutOfGas()
        {
            if (car != null)
            {
                if (car.EngineOn && NearBridge && car.FuelSecondsLeft > 6f) car.FuelSeconds = car.FuelSeconds - car.FuelSecondsLeft + 6f; // engasga ali mesmo
                while (car.EngineOn) yield return null;
                Think("Não, não, não...");
                while (car.Speed > 0.3f) yield return null;
                yield return new WaitForSeconds(1.2f);
                Think("Estava na reserva desde o começo... ele sabia.");
                yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);
                yield return car.ExitDriver();
            }
            yield return new WaitForSeconds(0.8f);
            Think("A torre... aquela luz vermelha. Tem que ter gente lá.");
            AdvanceToBeat(Act6Beat.Condo);
        }

        // ------------------------------------------------------------------ Fases 2–4 (provisório: zonas de passagem)
        private IEnumerator BeatZone(Transform zone, string arriving, string inside, Act6Beat next)
        {
            if (playerController != null) playerController.CanMove = true;
            if (zone == null) { AdvanceToBeat(next); yield break; }
            bool near = false;
            while (!DirectorUtility.IsWithinRadiusXZ(playerController.transform.position, zone.position, zoneRadius))
            {
                if (!near && DirectorUtility.IsWithinRadiusXZ(playerController.transform.position, zone.position, zoneRadius * 4f)) { near = true; Think(arriving); }
                yield return null;
            }
            Think(inside);
            yield return new WaitForSeconds(4f);
            AdvanceToBeat(next);
        }

        private IEnumerator BeatDawn()
        {
            Think("As luzes da cidade... lá embaixo.");
            yield return new WaitForSeconds(5f);
            if (GameManager.Instance != null) SaveManager.CompleteAct(GameAct.ActHighway);
        }
    }
}
