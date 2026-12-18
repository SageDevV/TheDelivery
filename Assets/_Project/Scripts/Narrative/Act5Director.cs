using System.Collections;
using System.Collections.Generic;
using TheDelivery.Act5;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Player;
using TheDelivery.Persistence;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;

namespace TheDelivery.Narrative
{
    public enum Act5Beat
    {
        None = 0,
        Wake = 1,        // acorda presa na cela, no fundo do navio
        CellPuzzle = 2,  // a chave do lado de fora: chapa solta (barra), balde (arame), gancho, chave, cela
        Explore = 3,     // geradores 1 e 2: o Lenin ainda não caça, só sinais (passos, porta, cantarolar)
        Hunt = 4,        // do 3º gerador em diante: o Lenin caça de verdade
        Powered = 5,     // os 5 geradores: o portão abre
        Exit = 6         // fuga pelo cais e partida do carro
    }

    /// <summary>
    /// Maestro do Ato 5 — O Navio (2026-11-26). A Clear acorda presa num navio naufragado, resolve o puzzle da cela, liga
    /// 5 geradores espalhados (em qualquer ordem) e sai pelo portão que eles abrem. O Lenin (o estranho do Interlúdio,
    /// agora o captor) só deixa SINAIS nos dois primeiros geradores; no 3º ele aparece e caça. No fim, ela atravessa o cais e foge de carro.
    /// </summary>
    public sealed class Act5Director : BeatDirector<Act5Beat>
    {
        [Header("Cena")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private Act5Beat startBeat = Act5Beat.Wake;
        [SerializeField] private Door cellDoor;
        [SerializeField] private string cellLockId = "CellLock";
        [SerializeField] private GeneratorStation[] generators;
        [SerializeField] private ShipGate gate;
        [SerializeField] private Transform exitZone;
        [SerializeField] private EscapeCar escapeCar;
        [SerializeField] private PierExitKillerEncounterController pierEncounter;
        [SerializeField] private float exitRadius = 2.5f;

        [Header("O Lenin")]
        [Tooltip("O captor (AntagonistAI). Começa desligado; acorda no gerador de número huntAtGenerator.")]
        [SerializeField] private GameObject lenin;
        [SerializeField] private AudioClip captureAttackLoop, captureImpact;
        [SerializeField] private Transform[] leninSpawnPoints;
        [SerializeField] private int huntAtGenerator = 3;
        [SerializeField] private AudioClip huntSting;
        [SerializeField] private AudioClip stalledStarter;
        [SerializeField] private AudioClip huntDoor;
        [Tooltip("Afastamento adicional da Clear, em metros, depois que o gerador da caçada fica verde.")]
        [SerializeField, Min(0.1f)] private float huntDoorDepartureDistance = 3f;
        [Tooltip("Onde ele fica parado, olhando, no fim (no vão do portão).")]
        [SerializeField] private Transform leninWatchPoint;

        [Header("Afinação da caçada (no breu)")]
        [Tooltip("Sem lanterna, até onde ele a enxerga no breu (m). Era 8: no escuro total ele a via quase como de dia.")]
        [SerializeField] private float leninDarkViewRadius = 4.5f;
        [Tooltip("Meio-ângulo do facho (graus): apontado para ele, a luz denuncia a 22 m; fora do facho, só o brilho.")]
        [SerializeField] private float leninBeamHalfAngle = 40f;
        [Tooltip("Fração do alcance da luz quando o facho não aponta para ele (22 m × 0,5 = 11 m).")]
        [SerializeField, Range(0f, 1f)] private float leninOffBeamFactor = 0.5f;
        [Tooltip("Corrida dele (m/s). Ela corre 4,5 com fôlego para ~5 s: escapa correndo, mas o fôlego importa.")]
        [SerializeField] private float leninChaseSpeed = 3.8f;

        [Header("Sinais (antes da caçada)")]
        [SerializeField] private AudioClip[] signalClips;
        [SerializeField] private Vector2 signalInterval = new Vector2(22f, 38f);

        [Header("Tempos")]
        [SerializeField] private float wakeBlack = 2.5f;
        [SerializeField] private float wakeFade = 3f;

        [Header("Celular (lanterna)")]
        [SerializeField] private GameObject phoneModel;
        [Tooltip("Passos da Clear no piso de aço do navio (trocam os do prefab).")]
        [SerializeField] private AudioClip[] shipFootsteps;
        [Tooltip("Clique ao ligar/desligar a lanterna (F sem alvo).")]
        [SerializeField] private AudioClip flashlightClick;
        [Tooltip("Chiados curtos de mau contato da lanterna com bateria fraca (falhas intermitentes).")]
        [SerializeField] private AudioClip[] flashlightFlicker;
        private PhoneFlashlight flashlight;

        private CanvasGroup black;
        private TextMeshProUGUI endText;
        private int running;
        private bool panelDiscovered;
        private Coroutine signalsRoutine;
        private AudioSource signalSource;
        private Transform huntDoorPoint;
        private GeneratorStation huntStation;
        private float? huntDoorTriggerRadius;
        private Vector3? generatorNoisePosition;

        private void Start()
        {
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
            BuildOverlay();
            // a ÚNICA luz que ela carrega: a lanterna do celular, na mão direita
            if (Camera.main != null) flashlight = PhoneFlashlight.Create(Camera.main, phoneModel, playerController, flashlightClick, flashlightFlicker);
            if (shipFootsteps != null && shipFootsteps.Length > 0 && playerController != null) playerController.SetFootstepSurface(shipFootsteps);
            // noite fechada: sem céu (a cena não tem skybox) o fundo é a cor da névoa, não o azul padrão da câmera
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; }
            // o aviso 'Aperte espaço para levantar' (do Ato 4) vem ligado no prefab do Player: aqui ele não existe
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "StandUpPrompt") t.gameObject.SetActive(false);
            if (lenin != null)
            {
                // suspende ANTES de desligar: desligar mata a rotina da patrulha e ela ficaria marcada como ativa
                var captureShot = lenin.AddComponent<KillerCaptureShot>();
                captureShot.attackLoop = captureAttackLoop;
                captureShot.impact = captureImpact;
                var ai0 = lenin.GetComponent<AntagonistAI>(); if (ai0 != null) ai0.SuspendForDirector();
                if (ai0 != null) ai0.ChaseSpeed = leninChaseSpeed;
                var vision0 = lenin.GetComponentInChildren<AIVision>(true); if (vision0 != null) vision0.TuneForDark(leninDarkViewRadius, leninBeamHalfAngle, leninOffBeamFactor);
                if (lenin.GetComponent<WaterWader>() == null) lenin.AddComponent<WaterWader>();   // a água o freia como a ela
                lenin.SetActive(false);
            }
            Act5Inventory.Clear();   // sem lista no HUD (2026-12-17): o que ela carrega fica no inventário (I)
            var go = new GameObject("Act5Signals"); signalSource = go.AddComponent<AudioSource>();
            signalSource.spatialBlend = 1f; signalSource.maxDistance = 45f; signalSource.rolloffMode = AudioRolloffMode.Linear;
            AdvanceToBeat(startBeat);
        }

        private void OnEnable()
        {
            GeneratorStation.Started += OnGeneratorStarted;
            PuzzleInteractable.Used += OnPuzzleUsed;
        }
        private void OnDisable()
        {
            if (pierEncounter) pierEncounter.Cancel();
            GeneratorStation.Started -= OnGeneratorStarted;
            PuzzleInteractable.Used -= OnPuzzleUsed;
        }

        protected override IEnumerator CreateBeatRoutine(Act5Beat beat) => beat switch
        {
            Act5Beat.Wake => BeatWake(),
            Act5Beat.CellPuzzle => BeatCellPuzzle(),
            Act5Beat.Explore => BeatExplore(),
            Act5Beat.Hunt => BeatHunt(),
            Act5Beat.Powered => BeatPowered(),
            Act5Beat.Exit => BeatExit(),
            _ => null
        };

        // ------------------------------------------------------------------ beats
        /// <summary>
        /// O DESPERTAR (2026-11-26): ela está caída de lado no chão da cela, atordoada. As pálpebras abrem com esforço,
        /// a visão inclinada balança, a lanterna do celular caída rente ao chão. Ela se apoia, senta e levanta, erguendo o
        /// celular na mão até a posição de sempre. Só então anda.
        /// </summary>
        private IEnumerator BeatWake()
        {
            playerController.CanMove = false;
            Transform cam = playerController.CameraHolder;
            float eye = playerController.EyeHeight;
            if (flashlight != null) flashlight.Raise = 0f;
            // caída de lado, a cabeça no aço, olhando para as grades
            Vector3 lyingPos = new Vector3(0.05f, 0.2f, 0f); Quaternion lyingRot = Quaternion.Euler(4f, -8f, 78f);
            Vector3 sitPos = new Vector3(0f, 0.85f, -0.1f); Quaternion sitRot = Quaternion.Euler(22f, 6f, 8f);
            Vector3 standPos = new Vector3(0f, eye, 0f); Quaternion standRot = Quaternion.Euler(6f, 0f, 0f);
            if (cam != null) { cam.localPosition = lyingPos; cam.localRotation = lyingRot; }
            SetLids(1f);
            black.alpha = 1f;
            yield return new WaitForSeconds(wakeBlack * 0.6f);
            black.alpha = 0f;                                         // daqui em diante, quem fecha a vista são as pálpebras

            IEnumerator Lid(float from, float to, float dur, bool falling)
            {
                for (float t = 0f; t < dur; t += Time.deltaTime)
                {
                    float u = Mathf.Clamp01(t / dur);
                    SetLids(Mathf.Lerp(from, to, falling ? 1f - (1f - u) * (1f - u) : Mathf.SmoothStep(0f, 1f, u)));
                    yield return null;
                }
                SetLids(to);
            }
            IEnumerator Move(Vector3 p0, Quaternion r0, Vector3 p1, Quaternion r1, float dur, float raise0, float raise1)
            {
                for (float t = 0f; t < dur && cam != null; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / dur);
                    cam.localPosition = Vector3.Lerp(p0, p1, k);
                    cam.localRotation = Quaternion.Slerp(r0, r1, k);
                    if (flashlight != null) flashlight.Raise = Mathf.Lerp(raise0, raise1, k);
                    yield return null;
                }
                if (cam != null) { cam.localPosition = p1; cam.localRotation = r1; }
                if (flashlight != null) flashlight.Raise = raise1;
            }

            // os olhos abrem com esforço: abre um pouco, pesa, fecha, abre de novo
            yield return Lid(1f, 0.55f, 1.6f, false);
            yield return new WaitForSeconds(0.7f);
            yield return Lid(0.55f, 1f, 0.5f, true);
            yield return new WaitForSeconds(0.6f);
            Think("...Onde... eu estou?");
            yield return Lid(1f, 0.25f, 1.8f, false);
            yield return new WaitForSeconds(1.2f);
            yield return Lid(0.25f, 0.7f, 0.35f, true);
            yield return Lid(0.7f, 0f, 1.2f, false);
            yield return WaitThought();

            // apoia o corpo e senta (zonza: a cabeça pende um pouco para a frente)
            yield return Move(cam != null ? cam.localPosition : lyingPos, cam != null ? cam.localRotation : lyingRot, sitPos, sitRot, 2.2f, 0f, 0.35f);
            Think("Isso balança... é um navio?");
            yield return new WaitForSeconds(1.4f);
            yield return Lid(0f, 0.6f, 0.25f, true);                  // uma tontura
            yield return Lid(0.6f, 0f, 0.6f, false);
            yield return WaitThought();

            // levanta, erguendo o celular
            yield return Move(sitPos, sitRot, standPos, standRot, 2.0f, 0.35f, 1f);
            playerController.SyncCameraState(6f, eye);
            SetLids(0f);
            playerController.CanMove = true;
            Think("Estou trancada. A chave... está ali fora.");
            yield return WaitThought();
            AdvanceToBeat(Act5Beat.CellPuzzle);
        }

        // pálpebras (0 = aberto, 1 = fechado), como no Ato 4
        private Canvas lidsCanvas; private RectTransform upperLid, lowerLid;
        private void SetLids(float closed)
        {
            closed = Mathf.Clamp01(closed);
            if (lidsCanvas == null)
            {
                if (closed <= 0f) return;
                var go = new GameObject("Act5Eyelids", typeof(Canvas));
                lidsCanvas = go.GetComponent<Canvas>();
                lidsCanvas.renderMode = RenderMode.ScreenSpaceOverlay; lidsCanvas.sortingOrder = 30000;
                RectTransform Bar(string n)
                {
                    var b = new GameObject(n, typeof(RectTransform), typeof(Image));
                    b.transform.SetParent(go.transform, false);
                    var img = b.GetComponent<Image>(); img.color = Color.black; img.raycastTarget = false;
                    var rt = (RectTransform)b.transform; rt.offsetMin = rt.offsetMax = Vector2.zero;
                    return rt;
                }
                upperLid = Bar("UpperLid"); lowerLid = Bar("LowerLid");
            }
            lidsCanvas.gameObject.SetActive(closed > 0f);
            float half = 0.5f * closed + (closed >= 1f ? 0.02f : 0f);
            upperLid.anchorMin = new Vector2(0f, 1f - half); upperLid.anchorMax = new Vector2(1f, 1f);
            lowerLid.anchorMin = new Vector2(0f, 0f); lowerLid.anchorMax = new Vector2(1f, half);
        }

        private bool cellOpen;
        private IEnumerator BeatCellPuzzle()
        {
            // The two materials can be collected in either order, even during the end of Wake.
            // 2026-12-17: o gancho é COMBINADO no inventário (I, depois C: a barra com o arame). Com as duas partes
            // na mão ela pensa nisso uma vez e aparece a dica das teclas; o inventário do ato acompanha a
            // combinação (Act5Inventory ouve JourneyItems.Combined) e a chave pede o gancho como antes.
            bool hinted = false;
            while (!cellOpen)
            {
                if (!hinted && Act5Inventory.HasHookMaterials)
                {
                    hinted = true;
                    yield return WaitThought();
                    if (Act5Inventory.HasHookMaterials)
                    {
                        var recipe = TheDelivery.Items.JourneyItems.RecipeMaking("hook");
                        Think(recipe != null ? recipe.Hint : "Se eu dobrar o arame na ponta da barra... vira um gancho.");
                        TheDelivery.UI.InventoryMenu.Hint(TheDelivery.UI.InventoryMenu.CombineHint);
                    }
                }
                yield return null;
            }
            Think("Preciso achar um jeito de sair desse navio.");
            AdvanceToBeat(Act5Beat.Explore);
        }

        private IEnumerator BeatExplore()
        {
            if (signalsRoutine == null) signalsRoutine = StartCoroutine(Signals());
            while (running < huntAtGenerator) yield return null;
        }

        private IEnumerator BeatHunt()
        {
            if (signalsRoutine != null) { StopCoroutine(signalsRoutine); signalsRoutine = null; }
            if (huntDoorPoint != null)
            {
                // Clear recognizes Lenin after hearing the door and his chuckle.
                while (huntDoorTriggerRadius.HasValue) yield return null;
                yield return new WaitForSeconds(huntDoor.length);
                while (signalSource.isPlaying || Time.timeScale == 0f) yield return null;
            }
            else
            {
                if (huntSting == null) yield break;
                while (lenin != null && !lenin.activeSelf) yield return null;
                var sting = JumpscareAudio.Play(huntSting);
                while (sting != null && sting.timeSamples == 0) yield return null;
                if (sting == null) yield break;
                yield return new WaitForSeconds(0.6f);
            }
            ThoughtSystem.Instance?.ShowImmediate("Ele está aqui.");
            while (running < (generators != null ? generators.Length : 5)) yield return null;
        }

        private IEnumerator BeatPowered()
        {
            if (gate != null && !gate.IsOpen)
            {
                gate.SetPowered(running);
                gate.Open();
                ThoughtSystem.Instance?.ShowImmediate("O portão de saída está abrindo. É por ali!");
            }
            if (exitZone == null) yield break;
            while (!DirectorUtility.IsWithinRadiusXZ(playerController.transform.position, exitZone.position, exitRadius)
                && Vector3.Dot(playerController.transform.position - exitZone.position, exitZone.forward) < 0f)
                yield return null;
            AdvanceToBeat(Act5Beat.Exit);
        }

        private IEnumerator BeatExit()
        {
            yield return pierEncounter.StartCoroutine(pierEncounter.Play(playerController, lenin, leninWatchPoint, escapeCar.transform));
            escapeCar.Available = true;
            ThoughtSystem.Instance?.Show("Um carro no cais. Preciso chegar até ele.");
            while (escapeCar.Driver == null) yield return null;

            yield return escapeCar.Board(playerController, flashlight);

            yield return escapeCar.StartAndDrive(endText);
            yield return escapeCar.FadeDeparture(black);
            if (GameManager.Instance != null) SaveManager.CompleteAct(GameAct.ActEscape);
            // 2026-12-01: a fuga continua na ESTRADA (Ato 6) — o mesmo carro, já andando, sem voltar ao menu.
            yield return new WaitForSeconds(1.2f);
            if (GameManager.Instance != null) GameManager.Instance.GoToAct(GameAct.ActHighway, GameScene.Highway);
            else SceneManager.LoadScene(GameScene.Highway.ToString());
        }

        // ------------------------------------------------------------------ eventos
        private void OnPuzzleUsed(PuzzleInteractable p)
        {
            if (p.Id == cellLockId && cellDoor != null)
            {
                cellDoor.IsLocked = false;
                cellDoor.Open();
                cellOpen = true;
            }
        }

        private void OnGeneratorStarted(GeneratorStation g)
        {
            running = 0;
            if (generators != null) foreach (var x in generators) if (x != null && x.Running) running++;
            int total = generators != null ? generators.Length : 5;
            if (gate != null) gate.SetPowered(running);
            Debug.Log($"[Act5Director] Gerador {g.Id} ligado: {running}/{total}");
            if (running == huntAtGenerator)
            {
                generatorNoisePosition = playerController.transform.position;
                if (huntDoorPoint != null)
                {
                    huntStation = g;
                    var offset = playerController.transform.position - g.transform.position;
                    offset.y = 0f;
                    huntDoorTriggerRadius = offset.magnitude + huntDoorDepartureDistance;
                }
                else FindAnyObjectByType<AmbientOneShots>()?.PlayNow();
            }
            if (running >= total) { AdvanceToBeat(Act5Beat.Powered); return; }
            if (running >= huntAtGenerator && CurrentBeat == Act5Beat.Explore) { AdvanceToBeat(Act5Beat.Hunt); return; }
            if (running == 1)
                Think(panelDiscovered ? "Um... faltam quatro." : "Um... funcionou.");
            else if (running == 2)
                Think("Dois. Esse barulho todo...");
            else
            {
                string count = running == 4 ? "Quatro" : running.ToString();
                int remaining = total - running;
                if (!panelDiscovered) Think($"{count} ligados.");
                else Think(remaining == 1 ? $"{count}... falta um." : $"{count}... faltam {remaining}.");
            }
            if (running < huntAtGenerator) PlaySignalFar();
        }

        // ------------------------------------------------------------------ o Lenin
        private const float minSpawnDistance = 35f;
        private NavMeshPath spawnPath;

        // Conservative envelope of the animated body, including arms and a margin at screen edges.
        private static readonly Vector3 spawnBodySize = new Vector3(2.2f, 2.6f, 2.2f);
        private readonly Plane[] viewPlanes = new Plane[6];
        private float nextSpawnCheck;

        private static Bounds BodyAt(Vector3 feet) =>
            new Bounds(feet + Vector3.up * 1.15f, spawnBodySize);

        public AudioClip PrepareHuntCrank(GeneratorStation station)
        {
            if (CurrentBeat != Act5Beat.Explore || running + 1 != huntAtGenerator || huntStation != null ||
                stalledStarter == null || huntDoor == null || signalSource == null || lenin == null ||
                generators == null || System.Array.IndexOf(generators, station) < 0) return null;

            var agent = lenin.GetComponent<NavMeshAgent>();
            var cam = Camera.main;
            if (agent == null || cam == null) return null;
            huntDoorPoint = SelectSpawn(cam, agent, forCue: true, out _);
            if (huntDoorPoint == null) return null;
            huntStation = station;
            signalSource.Stop();
            return stalledStarter;
        }

        private void PlayHuntDoorAfterDeparture()
        {
            if (!huntDoorTriggerRadius.HasValue || DirectorUtility.IsWithinRadiusXZ(
                    playerController.transform.position, huntStation.transform.position, huntDoorTriggerRadius.Value)) return;
            huntDoorTriggerRadius = null;
            signalSource.transform.position = huntDoorPoint.position + Vector3.up * 1.5f;
            // Keep the door and chuckle audible from the selected entrance across the ship.
            float distance = Vector3.Distance(signalSource.transform.position, playerController.transform.position);
            signalSource.maxDistance = distance + 27f;
            signalSource.minDistance = distance;
            signalSource.PlayOneShot(huntDoor);
        }

        public void CancelHuntCrank(GeneratorStation station)
        {
            if (station != huntStation) return;
            signalSource.Stop();
            huntStation = null;
            huntDoorPoint = null;
            huntDoorTriggerRadius = null;
        }

        private void LateUpdate()
        {
            if (Time.timeScale == 0f) return;
            if (!panelDiscovered && (CurrentBeat == Act5Beat.Explore || CurrentBeat == Act5Beat.Hunt || CurrentBeat == Act5Beat.Powered)
                && gate != null && gate.CanReadPanel(Camera.main))
            {
                panelDiscovered = true;
                if (!gate.IsOpen) Think("Cinco luzes no painel do portão... uma para cada gerador.");
            }
            if (CurrentBeat != Act5Beat.Hunt && CurrentBeat != Act5Beat.Powered) return;
            PlayHuntDoorAfterDeparture();
            if (lenin == null || lenin.activeSelf || Time.time < nextSpawnCheck) return;

            nextSpawnCheck = Time.time + 0.12f;
            var cam = Camera.main;
            if (cam == null || leninSpawnPoints == null) return;
            var agent = lenin.GetComponent<NavMeshAgent>();
            if (agent == null) return;
            var best = SelectSpawn(cam, agent, forCue: false, out var placement);
            if (best == null) return;

            lenin.transform.SetPositionAndRotation(placement, best.rotation);
            lenin.SetActive(true);
            agent.enabled = true;
            if (!agent.Warp(placement) || GeometryUtility.TestPlanesAABB(viewPlanes, BodyAt(lenin.transform.position)))
            {
                lenin.SetActive(false);
                return;
            }
            var ai = lenin.GetComponent<AntagonistAI>();
            if (huntDoorTriggerRadius.HasValue) huntDoorPoint = best;
            if (ai != null) ai.InvestigateFromDirector(generatorNoisePosition ?? playerController.transform.position);
            Debug.Log($"[Act5Director] O Lenin acordou em {best.name} — a caçada começou.");
        }

        private Transform SelectSpawn(Camera cam, NavMeshAgent agent, bool forCue, out Vector3 placement)
        {
            placement = default;
            if (leninSpawnPoints == null) return null;
            GeometryUtility.CalculateFrustumPlanes(cam, viewPlanes);
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            Vector3 player = playerController.transform.position;
            if (!NavMesh.SamplePosition(player, out var destination, 3f, filter)) return null;
            spawnPath ??= new NavMeshPath();
            Transform best = null;
            bool bestVisible = false;
            float bestDistanceSq = 0f;
            foreach (var marker in leninSpawnPoints)
            {
                if (marker == null || !NavMesh.SamplePosition(marker.position, out var hit, 1.5f, filter)) continue;
                var offset = hit.position - player;
                float distanceSq = offset.x * offset.x + offset.z * offset.z;
                if (distanceSq < minSpawnDistance * minSpawnDistance) continue;
                bool visible = GeometryUtility.TestPlanesAABB(viewPlanes, BodyAt(hit.position));
                if (visible && !forCue) continue;
                if (!NavMesh.CalculatePath(hit.position, destination.position, filter, spawnPath) ||
                    spawnPath.status != NavMeshPathStatus.PathComplete) continue;

                if (!forCue && marker == huntDoorPoint)
                {
                    placement = hit.position;
                    return marker;
                }
                // Cue a hidden entrance first, then prefer the farthest eligible marker.
                if (best != null && (visible != bestVisible ? visible : distanceSq <= bestDistanceSq)) continue;
                bestVisible = visible;
                bestDistanceSq = distanceSq;
                best = marker;
                placement = hit.position;
            }
            return best;
        }

        private IEnumerator Signals()
        {
            yield return new WaitForSeconds(8f);
            while (true)
            {
                PlaySignalFar();
                yield return new WaitForSeconds(Random.Range(signalInterval.x, signalInterval.y));
            }
        }

        /// <summary>Um sinal dele, LONGE: passos, uma porta batendo, o cantarolar — de um ponto a 15–25 m dela.</summary>
        private void PlaySignalFar()
        {
            if (huntStation != null || signalClips == null || signalClips.Length == 0 || signalSource == null) return;
            Vector3 p = playerController.transform.position;
            Vector3 at = p + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(15f, 25f);
            if (leninSpawnPoints != null && leninSpawnPoints.Length > 0)
            {
                var far = leninSpawnPoints[Random.Range(0, leninSpawnPoints.Length)];
                if (far != null && Vector3.Distance(far.position, p) > 10f) at = far.position;
            }
            signalSource.transform.position = at + Vector3.up * 1.5f;
            signalSource.minDistance = 3f;
            signalSource.maxDistance = 45f;
            var clip = signalClips[Random.Range(0, signalClips.Length)];
            if (clip != null) signalSource.PlayOneShot(clip, 1f);
        }

        // ------------------------------------------------------------------ utilidades
        private static void Think(string text) { if (ThoughtSystem.Instance != null) ThoughtSystem.Instance.Show(text); }
        private static IEnumerator WaitThought()
        {
            yield return null;
            while (ThoughtSystem.Instance != null && ThoughtSystem.Instance.IsShowing) yield return null;
        }

        private void BuildOverlay()
        {
            var go = new GameObject("Act5Overlay", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 900;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
            var bg = new GameObject("Black", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            bg.transform.SetParent(go.transform, false);
            var rt = (RectTransform)bg.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = bg.GetComponent<Image>(); img.color = Color.black; img.raycastTarget = false;
            black = bg.GetComponent<CanvasGroup>(); black.alpha = 0f; black.blocksRaycasts = false;
            var tx = new GameObject("EndText", typeof(RectTransform), typeof(TextMeshProUGUI));
            tx.transform.SetParent(go.transform, false);
            endText = tx.GetComponent<TextMeshProUGUI>();
            var trt = endText.rectTransform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            endText.alignment = TextAlignmentOptions.Center; endText.fontSize = 64; endText.color = new Color(0.85f, 0.82f, 0.75f); endText.alpha = 0f; endText.text = "";
        }

    }
}
