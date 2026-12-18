using System;
using System.Collections;
using TheDelivery.Act5;
using TheDelivery.Act7;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Persistence;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>Beats do Ato 7 (Ato Final) — valores explícitos estáveis.</summary>
    public enum Act7Beat
    {
        None = 0,
        NightDriveCutscene = 1,  // Cutscene controlada de direção noturna
        SideImpact = 2,          // Emboscada na esquina e colisão na lateral esquerda
        PostCrashWake = 3,       // Despertar desnorteado no asfalto + revelação da camionete em chamas
        AftermathHook = 4,       // Controle restaurado + gancho de perigo imediato
        SlumAlleyPower = 5,      // Zona 1: Viela alagada, cabo energizado e quadro de disjuntores
        SlumCourtyardStalk = 6,  // Zona 2: Cortiço, moradora, pé-de-cabra, porta de aço e Lenin patrulhando
        ScrapyardGateEscape = 7, // Zona 3: Depósito/Ferro-velho, fusível, código 0413 e fuga pelo portão elétrico
        PrecinctArrival = 8,     // Chegada à fachada iluminada da Delegacia (gancho pronto p/ desfecho futuro)
        PrecinctLobby = 9,       // Interior: antessala → saguão iluminado, policial no balcão (breve segurança)
        PrecinctAmbush = 10,     // Conversa com o policial, socos na porta de aço, apagão, decapitação
        PrecinctHunt = 11,       // Perseguição no escuro, esconderijos, pegar o revólver do agente morto
        PrecinctShowdown = 12,   // Combate com o revólver: 5 acertos derrubam a criatura
        ActEnd = 13,             // Desfecho do ato
        PrecinctArmory = 14,     // Atalho de teste (Seleção de Atos): a Clear começa ao lado do agente morto, o revólver dele no chão, com a caçada rolando
    }

    /// <summary>
    /// DIRETOR DO ATO 7 (ATO FINAL) — A Emboscada e o Despertar.
    ///
    /// Dá continuidade direta à fuga noturna do Ato 6:
    ///   1. <see cref="Act7Beat.NightDriveCutscene"/>: direção noturna tensa na entrada da cidade sob chuva.
    ///   2. <see cref="Act7Beat.SideImpact"/>: camionete do Lenin surge na esquina cega à esquerda e acerta a porta do motorista.
    ///   3. <see cref="Act7Beat.PostCrashWake"/>: Clear desperta desnorteada no asfalto (pálpebras orgânicas, tentativa falha
    ///      de erguer a cabeça, visão turva pulsante, zumbido e abafamento limpo) e se levanta com esforço diante da camionete em chamas.
    ///   4. <see cref="Act7Beat.AftermathHook"/>: checkpoint pós-choque, recuperação gradual da marcha, entrada suave do celular
    ///      e gancho da porta empenada rangendo sobre o banco do motorista vazio.
    /// </summary>
    public sealed class Act7Director : BeatDirector<Act7Beat>
    {
        [Header("Referências da cena")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private Act7CrashCutscene crashCutscene;
        [SerializeField] private Act7ConcussionFX concussionFX;
        [SerializeField] private RainController rainController;
        [SerializeField] private GameObject phoneModel;

        [Header("Áudios — Direção e Ambiência")]
        [SerializeField] private AudioClip carEngineLoop;
        [SerializeField] private AudioClip rainOnCarLoop;
        [SerializeField] private AudioClip cityDistantBedLoop;
        [SerializeField] private AudioClip tensionDriveMusicLoop;
        [Tooltip("Trilha sinistra do Lenin (loop sem emenda): entra quando ele se ergue das chamas e segue até o fim do ato.")]
        [SerializeField] private AudioClip leninScoreLoop;
        [Range(0f, 1f)] [SerializeField] private float leninScoreVolume = 1f;
        [Tooltip("Suspense de exploração (ElevenLabs): entra quando a Clear recupera o controle depois da cutscene do Lenin se erguendo.")]
        [SerializeField] private AudioClip suspenseExploreLoop;
        [Range(0f, 1f)] [SerializeField] private float suspenseExploreVolume = 0.6f;

        [Header("Áudios — Perseguição (mesmo ChaseMusic dos Atos 4/5)")]
        [Tooltip("ChaseMusic da cena (KillerChaseLoop/Sting). Entra sozinho quando o Lenin passa a Chase/Attack.")]
        [SerializeField] private ChaseMusic chaseMusic;
        [Tooltip("Quanto sobra da trilha de exploração (suspense / trilha do Lenin) enquanto a perseguição toca: 0 = some.")]
        [Range(0f, 1f)] [SerializeField] private float chaseBedDuck = 0f;
        [Tooltip("Segundos para a trilha de exploração sumir quando a perseguição entra.")]
        [SerializeField] private float chaseDuckAttack = 0.6f;
        [Tooltip("Segundos para a trilha de exploração voltar depois que ele a perde.")]
        [SerializeField] private float chaseDuckRelease = 4f;

        [Header("Áudios — Despertar e Corpo")]
        [SerializeField] private AudioClip heartbeatLoop;
        [SerializeField] private AudioClip wakeGaspClip;
        [SerializeField] private AudioClip pantingLoop;
        [SerializeField] private AudioClip clothRustleClip;
        [SerializeField] private AudioClip phoneToggleClip;
        [SerializeField] private AudioClip[] phoneFlickerClips;
        [Tooltip("2026-12-08: o celular da Clear quebra na batida; a luz do ato é este isqueiro (molde escondido).")]
        [SerializeField] private GameObject lighterModel;
        [Tooltip("Poste derrubado na batida atravessado na avenida (fecha o sul depois do despertar).")]
        [SerializeField] private GameObject southBlockade;
        [SerializeField] private AudioClip lighterIgniteClip;
        [SerializeField] private AudioClip lighterLoopClip;
        [SerializeField] private AudioClip lighterOffClip;
        [SerializeField] private AudioClip phoneDeadClip;

        [Header("Referências da Periferia até a Delegacia (Beats 5–8)")]
        [SerializeField] private Act7SlumStalkerController stalkerController;
        [SerializeField] private Act7BreakerPanel breakerPanel;
        [Tooltip("Cutscene do primeiro puzzle: o Lenin carbonizado se ergue das chamas da camionete quando o CIRC. 2 é cortado.")]
        [SerializeField] private Act7LeninEmergeCutscene leninEmergeCutscene;
        [SerializeField] private Act7JammedShutter barJammedShutter;
        [SerializeField] private Act7PowerBox scrapyardPowerBox;
        [SerializeField] private Act7GateKeypad scrapyardKeypad;
        [SerializeField] private Act7ElectricGate scrapyardGate;
        [SerializeField] private Act7ZoneTrigger alleyEntryTrigger;
        [SerializeField] private Act7ZoneTrigger courtyardEntryTrigger;
        [SerializeField] private Act7ZoneTrigger scrapyardEntryTrigger;
        [SerializeField] private Act7ZoneTrigger precinctArrivalTrigger;
        [SerializeField] private Transform alleySpawnPoint;
        [SerializeField] private Transform courtyardSpawnPoint;
        [SerializeField] private Transform scrapyardSpawnPoint;
        [SerializeField] private Transform precinctSpawnPoint;
        [SerializeField] private SirenLightEffect[] precinctSirens;
        [SerializeField] private Act7PrecinctInterior precinctInterior;

        [Header("Início / Debug")]
        [SerializeField] private Act7Beat startBeat = Act7Beat.NightDriveCutscene;
        [SerializeField] private bool autoStartForDebug = true;

        /// <summary>Disparado quando o gancho pós-colisão (porta rangendo / cabine vazia) é revelado ao jogador.</summary>
        public event Action AftermathHookTriggered;
        public bool AftermathHookCompleted { get; private set; }

        /// <summary>Disparado quando Clear alcança a fachada iluminada da Delegacia (gancho limpo p/ o desfecho final).</summary>
        public event Action PrecinctArrived;
        public bool HasReachedPrecinct { get; private set; }

        private AudioSource engineSource;
        private AudioSource rainCabinSource;
        private AudioSource cityBedSource;
        /// <summary>Cama distante da cidade (a Delegacia abafa lá dentro).</summary>
        public AudioSource CityBedSource => cityBedSource;
        private AudioSource musicSource;
        private AudioSource leninScoreSource;
        private AudioSource suspenseSource;
        private AudioSource heartbeatSource;
        private AudioSource breathingSource;
        private AudioSource foleySource;

        // perseguição × trilha de exploração (2026-12-10)
        private bool emergeCutscenePlaying;
        private float chaseDuck = 1f;
        private readonly BedDuck suspenseDuck = new BedDuck(), scoreDuck = new BedDuck();

        private Act7Lighter flashlight;   // o isqueiro (nome mantido: é a luz da mão em todo o ato)
        private float baseWalkSpeed = 1.6f;
        private float baseRunSpeed = 3.2f;
        private float baseCameraFov = 60f;
        private Coroutine walkRecoveryRoutine;
        private Coroutine phoneRaiseRoutine;

        private void Awake()
        {
            if (playerController != null)
            {
                baseWalkSpeed = playerController.WalkSpeed;
                baseRunSpeed = playerController.RunSpeed;
                var cam = playerController.GetComponentInChildren<Camera>(true);
                if (cam != null) baseCameraFov = cam.fieldOfView;

                foreach (var t in playerController.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "StandUpPrompt" || t.name == "RunPrompt")
                        t.gameObject.SetActive(false);
                }
            }

            engineSource = Make2DSource("DriveEngineAudio", loop: true);
            rainCabinSource = Make2DSource("RainCabinAudio", loop: true);
            cityBedSource = Make2DSource("CityNightBedAudio", loop: true);
            musicSource = Make2DSource("TensionMusicAudio", loop: true, bypassEffects: true);
            leninScoreSource = Make2DSource("LeninScoreAudio", loop: true, bypassEffects: true);
            suspenseSource = Make2DSource("SuspenseExploreAudio", loop: true, bypassEffects: true);
            heartbeatSource = Make2DSource("HeartbeatAudio", loop: true, bypassEffects: true);
            breathingSource = Make2DSource("BreathingAudio", loop: true, bypassEffects: true);
            foleySource = Make2DSource("WakeFoleyAudio", loop: false, bypassEffects: true);

            if (alleyEntryTrigger != null) alleyEntryTrigger.PlayerEntered += OnZoneTriggerEntered;
            if (courtyardEntryTrigger != null) courtyardEntryTrigger.PlayerEntered += OnZoneTriggerEntered;
            if (scrapyardEntryTrigger != null) scrapyardEntryTrigger.PlayerEntered += OnZoneTriggerEntered;
            if (precinctArrivalTrigger != null) precinctArrivalTrigger.PlayerEntered += OnZoneTriggerEntered;
            if (precinctInterior != null && precinctInterior.InteriorEntryTrigger != null) precinctInterior.InteriorEntryTrigger.PlayerEntered += OnZoneTriggerEntered;
            if (breakerPanel != null) breakerPanel.AlleyPowerCut += OnAlleyPowerCut;
            if (chaseMusic == null) chaseMusic = FindFirstObjectByType<ChaseMusic>();
            if (chaseMusic != null) { chaseMusic.ChaseStarted += OnChaseStarted; chaseMusic.ChaseLost += OnChaseLost; chaseMusic.ChaseEnded += OnChaseEnded; }
        }

        private void OnDestroy()
        {
            if (alleyEntryTrigger != null) alleyEntryTrigger.PlayerEntered -= OnZoneTriggerEntered;
            if (courtyardEntryTrigger != null) courtyardEntryTrigger.PlayerEntered -= OnZoneTriggerEntered;
            if (scrapyardEntryTrigger != null) scrapyardEntryTrigger.PlayerEntered -= OnZoneTriggerEntered;
            if (precinctArrivalTrigger != null) precinctArrivalTrigger.PlayerEntered -= OnZoneTriggerEntered;
            if (precinctInterior != null && precinctInterior.InteriorEntryTrigger != null) precinctInterior.InteriorEntryTrigger.PlayerEntered -= OnZoneTriggerEntered;
            if (breakerPanel != null) breakerPanel.AlleyPowerCut -= OnAlleyPowerCut;
            if (chaseMusic != null) { chaseMusic.ChaseStarted -= OnChaseStarted; chaseMusic.ChaseLost -= OnChaseLost; chaseMusic.ChaseEnded -= OnChaseEnded; }
        }

        private void OnZoneTriggerEntered(Act7ZoneTrigger trigger)
        {
            if (trigger == null) return;
            if (trigger == alleyEntryTrigger && CurrentBeat == Act7Beat.AftermathHook)
                AdvanceToBeat(Act7Beat.SlumAlleyPower);
            else if (trigger == courtyardEntryTrigger && (CurrentBeat == Act7Beat.SlumAlleyPower || CurrentBeat == Act7Beat.AftermathHook))
                AdvanceToBeat(Act7Beat.SlumCourtyardStalk);
            else if (trigger == scrapyardEntryTrigger && CurrentBeat == Act7Beat.SlumCourtyardStalk)
                AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            else if (trigger == precinctArrivalTrigger && (int)CurrentBeat < (int)Act7Beat.PrecinctArrival && (int)CurrentBeat >= (int)Act7Beat.SlumAlleyPower)
                AdvanceToBeat(Act7Beat.PrecinctArrival);
            else if (precinctInterior != null && trigger == precinctInterior.InteriorEntryTrigger &&
                     (int)CurrentBeat < (int)Act7Beat.PrecinctLobby && (int)CurrentBeat >= (int)Act7Beat.SlumAlleyPower)
                AdvanceToBeat(Act7Beat.PrecinctLobby);
        }

        private void Start()
        {
            if (concussionFX != null)
                concussionFX.CollectWorldMuffleSources();

            if (precinctSirens != null)
            {
                foreach (var s in precinctSirens)
                    if (s != null) s.StartSiren(playAudio: false);
            }

            var gm = GameManager.Instance;
            if (gm == null || gm.CurrentAct == GameAct.ActFinal || (gm.CurrentAct == GameAct.None && autoStartForDebug))
                AdvanceToBeat(startBeat);
        }

        private void Update()
        {
            if (chaseMusic != null) chaseMusic.Suppressed = ChaseMusicBlocked();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!Act7GateKeypad.AnyOpen)
                HandleDebugKeys();
#endif
        }

        protected override void OnBeatExit(Act7Beat nextBeat)
        {
            emergeCutscenePlaying = false;   // a cutscene do Lenin se erguendo foi cortada pela troca de beat
            // o poste caído só existe depois da batida (o carro da introdução passa por ali)
            if (southBlockade != null) southBlockade.SetActive(nextBeat >= Act7Beat.PostCrashWake);
            // a cena do celular morrendo foi interrompida (troca de beat/checkpoint): some com o aparelho e devolve o controle
            if (dyingPhone != null)
            {
                Destroy(dyingPhone);
                dyingPhone = null;
                if (playerController != null) playerController.CanMove = true;
            }
            if (walkRecoveryRoutine != null)
            {
                StopCoroutine(walkRecoveryRoutine);
                walkRecoveryRoutine = null;
            }
            if (phoneRaiseRoutine != null)
            {
                StopCoroutine(phoneRaiseRoutine);
                phoneRaiseRoutine = null;
            }

            if (playerController != null)
            {
                playerController.WalkSpeed = baseWalkSpeed;
                playerController.RunSpeed = baseRunSpeed;
                playerController.CanRun = true;
                var cam = playerController.GetComponentInChildren<Camera>(true);
                if (cam != null) cam.fieldOfView = baseCameraFov;
            }

            bool seamlessDriveToImpact = CurrentBeat == Act7Beat.NightDriveCutscene && nextBeat == Act7Beat.SideImpact;
            bool seamlessImpactToWake = CurrentBeat == Act7Beat.SideImpact && nextBeat == Act7Beat.PostCrashWake;
            bool seamlessWakeToAftermath = CurrentBeat == Act7Beat.PostCrashWake && nextBeat == Act7Beat.AftermathHook;
            bool seamlessSlumTraversal = (int)CurrentBeat >= (int)Act7Beat.AftermathHook && (int)nextBeat >= (int)Act7Beat.SlumAlleyPower;

            if (!seamlessDriveToImpact)
            {
                StopSource(engineSource);
                StopSource(rainCabinSource);
                StopSource(musicSource);
            }

            if (!seamlessImpactToWake && !seamlessWakeToAftermath && !seamlessSlumTraversal)
            {
                StopSource(heartbeatSource);
                StopSource(breathingSource);
                if (concussionFX != null) concussionFX.ResetAll();
            }

            if (nextBeat == Act7Beat.NightDriveCutscene || nextBeat == Act7Beat.SideImpact ||
                nextBeat == Act7Beat.PostCrashWake || nextBeat == Act7Beat.AftermathHook ||
                nextBeat == Act7Beat.SlumAlleyPower || nextBeat == Act7Beat.PrecinctArrival)
            {
                if (MicrophoneNoiseSensor.Instance != null)
                    MicrophoneNoiseSensor.Instance.SetArmed(false);
            }

            if (nextBeat == Act7Beat.NightDriveCutscene || nextBeat == Act7Beat.SideImpact ||
                nextBeat == Act7Beat.PostCrashWake || nextBeat == Act7Beat.AftermathHook ||
                nextBeat == Act7Beat.SlumAlleyPower)
            {
                if (stalkerController != null)
                    stalkerController.DeactivateStalker();
            }

            if (nextBeat == Act7Beat.NightDriveCutscene || nextBeat == Act7Beat.SideImpact)
            {
                if (flashlight != null) { flashlight.On = false; flashlight.Raise = 0f; flashlight.gameObject.SetActive(false); }
            }
        }

        protected override IEnumerator CreateBeatRoutine(Act7Beat beat) => beat switch
        {
            Act7Beat.NightDriveCutscene => BeatNightDriveCutscene(),
            Act7Beat.SideImpact => BeatSideImpact(),
            Act7Beat.PostCrashWake => BeatPostCrashWake(),
            Act7Beat.AftermathHook => BeatAftermathHook(),
            Act7Beat.SlumAlleyPower => BeatSlumAlleyPower(),
            Act7Beat.SlumCourtyardStalk => BeatSlumCourtyardStalk(),
            Act7Beat.ScrapyardGateEscape => BeatScrapyardGateEscape(),
            Act7Beat.PrecinctArrival => BeatPrecinctArrival(),
            Act7Beat.PrecinctLobby => BeatPrecinctLobby(),
            Act7Beat.PrecinctAmbush => BeatPrecinctAmbush(),
            Act7Beat.PrecinctHunt => BeatPrecinctHunt(),
            Act7Beat.PrecinctShowdown => BeatPrecinctShowdown(),
            Act7Beat.ActEnd => BeatActEnd(),
            Act7Beat.PrecinctArmory => BeatPrecinctArmory(),
            _ => null,
        };

        // ------------------------------------------------------------------ Beat 1: Abertura — Direção Noturna
        private IEnumerator BeatNightDriveCutscene()
        {
            AftermathHookCompleted = false;
            if (rainController != null) rainController.SetRaining(true);
            if (concussionFX != null)
            {
                concussionFX.ResetAll();
                concussionFX.SetBlackout(1f);
            }

            StartLoop(engineSource, carEngineLoop, 0.46f, pitch: 1.06f);
            StartLoop(rainCabinSource, rainOnCarLoop, 0.36f);
            StartLoop(cityBedSource, cityDistantBedLoop, 0.22f);
            StartLoop(musicSource, tensionDriveMusicLoop, 0.34f);

            // Fade-in cinematográfico do preto (continuidade direta do encerramento do Ato 6)
            if (concussionFX != null)
                concussionFX.FadeBlackout(0f, 1.35f);

            bool thought1 = false;
            bool thought2 = false;

            yield return crashCutscene.PlayNightDrive(playerController, elapsed =>
            {
                // Leve queda de rotação do motor ao se aproximar do cruzamento
                if (engineSource != null && elapsed > 8.5f)
                {
                    float slowT = Mathf.Clamp01((elapsed - 8.5f) / 4.0f);
                    engineSource.pitch = Mathf.Lerp(1.06f, 0.97f, slowT);
                }

                if (!thought1 && elapsed >= 2.2f)
                {
                    thought1 = true;
                    Think("As luzes da cidade... quase lá.");
                }
                else if (!thought2 && elapsed >= 7.2f)
                {
                    thought2 = true;
                    Think("As ruas estão desertas... não passa ninguém.");
                }
            });

            AdvanceToBeat(Act7Beat.SideImpact);
        }

        // ------------------------------------------------------------------ Beat 2: O Impacto — Colisão Lateral Esquerda
        private IEnumerator BeatSideImpact()
        {
            if (rainController != null) rainController.SetRaining(true);
            StartLoop(cityBedSource, cityDistantBedLoop, 0.24f);
            if (engineSource != null && !engineSource.isPlaying)
                StartLoop(engineSource, carEngineLoop, 0.48f, pitch: 1.02f);
            if (rainCabinSource != null && !rainCabinSource.isPlaying)
                StartLoop(rainCabinSource, rainOnCarLoop, 0.36f);
            if (musicSource != null && !musicSource.isPlaying)
                StartLoop(musicSource, tensionDriveMusicLoop, 0.36f);

            ThoughtSystem.Instance?.Interrupt();

            yield return crashCutscene.PlaySideImpact(playerController, concussionFX,
                onCutMusic: () =>
                {
                    StopSource(musicSource);
                },
                onImpact: () =>
                {
                    // Motor morre imediatamente na pancada lateral para não continuar zumbindo por baixo do impacto
                    StopSource(engineSource);
                    if (rainCabinSource != null) rainCabinSource.volume = 0.12f;
                });

            // Corte seco para o preto: motor morre, entram zumbido + batimento cardíaco pesado e cena faz o swap pós-choque.
            StopSource(engineSource);
            StopSource(rainCabinSource);

            if (concussionFX != null)
                concussionFX.SetTinnitus(1.0f);
            StartLoop(heartbeatSource, heartbeatLoop, 0.62f, pitch: 0.88f);

            yield return new WaitForSeconds(0.50f);
            crashCutscene.ApplyPostCrashState(playerController);
            PlaceClearLyingOnAsphalt();

            yield return new WaitForSeconds(1.55f);
            AdvanceToBeat(Act7Beat.PostCrashWake);
        }

        // ------------------------------------------------------------------ Beat 3: Despertar e Carro do Killer em Chamas
        private IEnumerator BeatPostCrashWake()
        {
            if (rainController != null) rainController.SetRaining(true);
            StartLoop(cityBedSource, cityDistantBedLoop, 0.28f);

            if (crashCutscene != null)
                crashCutscene.ApplyPostCrashState(playerController);
            PlaceClearLyingOnAsphalt();

            if (concussionFX != null)
            {
                concussionFX.SetConcussionLevel(1.0f, muffle01: 0.96f);
                concussionFX.SetLids(1f);
                concussionFX.SetTinnitus(0.95f);
                concussionFX.SetBlackout(0f);
            }

            if (heartbeatSource != null && !heartbeatSource.isPlaying)
                StartLoop(heartbeatSource, heartbeatLoop, 0.58f, pitch: 0.92f);

            PlayFoley(wakeGaspClip, 0.80f);
            StartLoop(breathingSource, pantingLoop, 0.38f, pitch: 0.95f);

            Transform cam = playerController != null ? playerController.CameraHolder : null;
            Camera unityCam = cam != null ? cam.GetComponentInChildren<Camera>(true) : null;

            // Pose 0: caída de lado no asfalto molhado, enquadrando os reflexos das chamas e cacos rumo à camionete em chamas!
            SetFirstPersonBodyVisible(false);
            Vector3 liePos = new Vector3(0f, 0.25f, 0f);
            Quaternion lieRot = ComputeLocalLookAt(liePos, crashCutscene != null ? crashCutscene.BurningTruckFocusPoint : null, rollDeg: 62f)
                                * Quaternion.Euler(5.5f, -5f, 0f);
            if (cam != null) { cam.localPosition = liePos; cam.localRotation = lieRot; }

            // Ciclo 1: pálpebras pesadas se entreabrem enquanto a cabeça respira e treme no asfalto molhado
            if (concussionFX != null)
            {
                concussionFX.AnimateLids(1f, 0.48f, 1.35f, heavyDrop: false);
                yield return AnimateGroundHeadBreath(cam, unityCam, liePos, lieRot, liePos + new Vector3(0f, 0.015f, 0f), lieRot * Quaternion.Euler(-2f, 2f, -3f), 1.80f, dizzyFovAmp: 2.2f);

                // Pálpebra pesa e fecha de novo
                concussionFX.AnimateLids(0.48f, 1f, 0.38f, heavyDrop: true);
                yield return AnimateGroundHeadBreath(cam, unityCam,
                    cam != null ? cam.localPosition : liePos,
                    cam != null ? cam.localRotation : lieRot,
                    liePos, lieRot, 0.68f, dizzyFovAmp: 1.5f);

                // Ciclo 2: tenta erguer a cabeça com esforço, mas a vertigem puxa de volta para o chão
                PlayFoley(clothRustleClip, 0.42f);
                concussionFX.RampConcussion(0.72f, 3.4f, targetMuffle: 0.68f);
                concussionFX.AnimateLids(1f, 0.22f, 1.45f, heavyDrop: false);

                Vector3 tryLiftPos = new Vector3(-0.04f, 0.36f, 0.02f);
                Quaternion tryLiftRot = ComputeLocalLookAt(tryLiftPos, crashCutscene != null ? crashCutscene.BurningTruckFocusPoint : null, rollDeg: 46f);
                yield return AnimateGroundHeadBreath(cam, unityCam, liePos, lieRot, tryLiftPos, tryLiftRot, 1.85f, dizzyFovAmp: 3.0f);

                // Fraqueja um instante — piscada pesada + cabeça cede um pouco
                concussionFX.AnimateLids(0.22f, 0.68f, 0.26f, heavyDrop: true);
                Vector3 slumpPos = new Vector3(-0.02f, 0.29f, 0.01f);
                Quaternion slumpRot = ComputeLocalLookAt(slumpPos, crashCutscene != null ? crashCutscene.BurningTruckFocusPoint : null, rollDeg: 54f);
                yield return AnimateGroundHeadBreath(cam, unityCam, tryLiftPos, tryLiftRot, slumpPos, slumpRot, 0.36f, dizzyFovAmp: 2.2f);

                concussionFX.AnimateLids(0.68f, 0.06f, 0.85f, heavyDrop: false);
                yield return AnimateGroundHeadBreath(cam, unityCam, slumpPos, slumpRot, tryLiftPos, tryLiftRot, 0.85f, dizzyFovAmp: 1.8f);
            }

            // Clear apoia a palma no asfalto e ergue o tronco com esforço até os joelhos, enquadrando a camionete em chamas!
            PlayFoley(clothRustleClip, 0.68f);
            Vector3 fromPos = cam != null ? cam.localPosition : liePos;
            Quaternion fromRot = cam != null ? cam.localRotation : lieRot;
            Vector3 kneelPos = new Vector3(0f, 0.96f, 0f);
            Quaternion lookAtBurningTruck = ComputeLocalLookAt(kneelPos, crashCutscene != null ? crashCutscene.BurningTruckFocusPoint : null, rollDeg: 7.5f);

            if (concussionFX != null)
            {
                concussionFX.RampConcussion(0.30f, 5.2f, targetMuffle: 0.12f);
                concussionFX.FadeTinnitus(0f, 5.8f);
            }

            yield return MoveCameraEffortful(cam, unityCam, fromPos, fromRot, kneelPos, lookAtBurningTruck,
                duration: 2.45f, dipAmount: 0.045f, swayAmp: 3.4f, fovDelta: 2.5f);

            // Foco no carro capotado em chamas — áudio do fogo abre por completo
            ThinkNow("Ele... era a camionete dele...");
            StartCoroutine(FadeAudioVolume(heartbeatSource, 0.16f, 3.6f));
            StartCoroutine(FadeAudioVolume(breathingSource, 0.18f, 3.6f));

            // Respiração pesada ajoelhada enquanto pisca de vertigem diante das chamas
            yield return AnimateGroundHeadBreath(cam, unityCam, kneelPos, lookAtBurningTruck,
                kneelPos + new Vector3(0.015f, 0.02f, 0f),
                ComputeLocalLookAt(kneelPos, crashCutscene != null ? crashCutscene.BurningTruckFocusPoint : null, rollDeg: 4.5f),
                1.45f, dizzyFovAmp: 1.4f);

            if (concussionFX != null)
            {
                yield return concussionFX.AnimateLids(0.06f, 0.44f, 0.20f, heavyDrop: true);
                yield return concussionFX.AnimateLids(0.44f, 0f, 0.58f, heavyDrop: false);
            }
            yield return AnimateGroundHeadBreath(cam, unityCam,
                cam != null ? cam.localPosition : kneelPos,
                cam != null ? cam.localRotation : lookAtBurningTruck,
                kneelPos, lookAtBurningTruck, 0.70f, dizzyFovAmp: 0.9f);

            // Clear se põe de pé com esforço, cambaleando de leve ao firmar os pés no asfalto molhado
            PlayFoley(clothRustleClip, 0.74f);
            float standEye = playerController != null ? playerController.StandEyeHeight : 1.65f;
            Vector3 standPos = new Vector3(0f, standEye, 0f);
            Quaternion standLook = ComputeLocalLookAt(standPos, crashCutscene != null ? crashCutscene.BurningTruckFocusPoint : null, rollDeg: 0f);

            yield return MoveCameraEffortful(cam, unityCam,
                cam != null ? cam.localPosition : kneelPos,
                cam != null ? cam.localRotation : lookAtBurningTruck,
                standPos, standLook,
                duration: 2.05f, dipAmount: 0.035f, swayAmp: 2.6f, fovDelta: 1.2f);

            if (unityCam != null) unityCam.fieldOfView = baseCameraFov;

            // Sincroniza a câmera do PlayerController sem solavanco
            SetFirstPersonBodyVisible(true);
            if (playerController != null)
            {
                Vector3 euler = standLook.eulerAngles;
                float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
                float yawDelta = euler.y > 180f ? euler.y - 360f : euler.y;
                playerController.transform.rotation *= Quaternion.Euler(0f, yawDelta, 0f);
                if (cam != null) cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                playerController.SyncCameraState(pitch, standEye);
            }

            if (concussionFX != null)
            {
                concussionFX.SetLids(0f);
                concussionFX.RampConcussion(0f, 3.8f, targetMuffle: 0f);
            }

            StartCoroutine(FadeAndStop(heartbeatSource, 2.5f));
            StartCoroutine(FadeAndStop(breathingSource, 2.8f));

            AdvanceToBeat(Act7Beat.AftermathHook);
        }

        // ------------------------------------------------------------------ Beat 4: Controle Restaurado + Gancho de Perigo
        private IEnumerator BeatAftermathHook()
        {
            if (rainController != null) rainController.SetRaining(true);
            StartLoop(cityBedSource, cityDistantBedLoop, 0.28f);

            if (crashCutscene != null)
                crashCutscene.ApplyPostCrashState(playerController);

            SetFirstPersonBodyVisible(true);
            if (playerController != null && (playerController.GetComponent<CharacterController>() == null || !playerController.GetComponent<CharacterController>().enabled))
                PlaceClearStandingAtWakeSpot();

            if (concussionFX != null)
            {
                concussionFX.SetBlackout(0f);
                concussionFX.SetLids(0f);
                if (concussionFX.ConcussionLevel > 0.45f)
                    concussionFX.RampConcussion(0f, 2.0f, targetMuffle: 0f);
            }

            // 2026-12-08: o celular não sobreviveu à batida — ela tenta ligar, a tela trincada pisca e morre, e ela o
            // larga no asfalto. A luz do resto do ato é o isqueiro do bolso.
            yield return PhoneDiesRoutine();
            TheDelivery.Items.JourneyItems.Break("phone");   // inventário da jornada: o celular do Ato 6 quebrou na batida
            // 2026-12-17: ela PEGA o isqueiro no bolso (F) e ele aparece na vitrine de item novo
            if (playerController != null)
            {
                Camera pocketCam = Camera.main != null ? Camera.main : playerController.GetComponentInChildren<Camera>(true);
                ThinkNow("O isqueiro... ainda tá no bolso.");
                yield return TheDelivery.Interaction.ScriptedItemPrompt.WaitInFrontOfCamera(pocketCam, "Pegar o isqueiro no bolso");
                yield return TheDelivery.Items.JourneyItems.PickAndWait("lighter", lighterModel, "Isqueiro");
            }
            EnsureFlashlight();
            if (flashlight != null)
            {
                flashlight.gameObject.SetActive(true);
                flashlight.Raise = 0f;
                phoneRaiseRoutine = StartCoroutine(SmoothRaisePhoneRoutine(0.95f));
            }

            if (playerController != null)
            {
                playerController.CanMove = true;
                walkRecoveryRoutine = StartCoroutine(RecoverWalkSpeedRoutine(3.4f));
            }

            SaveManager.SaveCheckpoint("act7-aftermath", includePose: true);

            // Gancho imediato de perigo: espera 3,8 s OU a Clear se aproximar a < 11,8 m da camionete em chamas
            float waited = 0f;
            while (waited < 3.8f)
            {
                waited += Time.deltaTime;
                if (playerController != null && crashCutscene != null)
                {
                    float dist = Vector3.Distance(playerController.transform.position, crashCutscene.KillerWreckWorldPosition);
                    if (dist < 11.8f) break;
                }
                yield return null;
            }

            // A porta empenada da camionete range e cede — revelando o banco do motorista vazio iluminado pelas chamas!
            if (crashCutscene != null)
                yield return crashCutscene.TriggerWreckDoorCreak();

            ThinkNow("Não... não tem ninguém lá dentro.");
            AftermathHookCompleted = true;
            AftermathHookTriggered?.Invoke();

            yield return new WaitForSeconds(3.8f);
            Think("A avenida tá bloqueada ali na frente... o rastro de sangue entra na viela à direita.");

            ReleaseBeatRoutine();
        }

        // ------------------------------------------------------------------ Primeiro puzzle → Lenin emerge das chamas
        private void OnAlleyPowerCut()
        {
            if (leninEmergeCutscene == null || leninEmergeCutscene.HasPlayed || CurrentBeat != Act7Beat.SlumAlleyPower) return;
            StartCoroutine(LeninEmergeRoutine());
        }

        private IEnumerator LeninEmergeRoutine()
        {
            yield return new WaitForSeconds(1.1f);   // o clunk do disjuntor e o poste apagando antes do corte
            bool couldMove = playerController == null || playerController.CanMove;
            if (playerController != null) playerController.CanMove = false;
            Camera cam = playerController != null ? playerController.GetComponentInChildren<Camera>(true) : Camera.main;
            // a fala do quadro de luz não fica por cima da cutscene: some e volta depois, como lembrete da lanterna
            ThoughtSystem.Instance?.Interrupt(true);
            ThoughtSystem.Instance?.Hold();
            emergeCutscenePlaying = true;
            yield return leninEmergeCutscene.Play(cam, onRiseStart: () => StartLeninScore(0f));
            emergeCutscenePlaying = false;
            StartSuspenseMusic(4f);   // a trilha da cutscene acaba com ela; o suspense entra junto com o controle
            ThoughtSystem.Instance?.Release();
            if (playerController != null) playerController.CanMove = couldMove;
            ThinkNow("Esse barulho lá atrás... não. Não pode ser ele. Ele tá vivo... e tá vindo.");
            Think("A viela inteira ficou no breu... o isqueiro. Acende o isqueiro.");
        }

        /// <summary>Trilha do Lenin: do momento em que ele se ergue até o fim do ato (não é parada nas trocas de beat).</summary>
        private void StartLeninScore(float fadeIn)
        {
            if (leninScoreSource == null || leninScoreLoop == null) return;
            if (leninScoreSource.isPlaying && leninScoreSource.clip == leninScoreLoop) return;
            leninScoreSource.clip = leninScoreLoop;
            leninScoreSource.volume = fadeIn > 0f ? 0f : leninScoreVolume;
            leninScoreSource.Play();
            if (fadeIn > 0f) StartCoroutine(FadeAudioVolume(leninScoreSource, leninScoreVolume, fadeIn));
        }

        /// <summary>
        /// Suspense de exploração (2026-12-10): começa só quando a cutscene do Lenin se erguendo termina e a Clear volta a
        /// andar. A trilha da cutscene (leninScore) sai em fade nesse instante, então as duas nunca tocam juntas durante a cena.
        /// </summary>
        private void StartSuspenseMusic(float fadeIn)
        {
            if (leninScoreSource != null && leninScoreSource.isPlaying && leninScoreSource.clip == leninScoreLoop)
                StartCoroutine(FadeAndStop(leninScoreSource, 3f));
            if (suspenseSource == null || suspenseExploreLoop == null) return;
            if (suspenseSource.isPlaying && suspenseSource.clip == suspenseExploreLoop) return;
            suspenseSource.clip = suspenseExploreLoop;
            suspenseSource.volume = fadeIn > 0f ? 0f : suspenseExploreVolume;
            suspenseSource.Play();
            if (fadeIn > 0f) StartCoroutine(FadeAudioVolume(suspenseSource, suspenseExploreVolume, fadeIn));
        }

        // ------------------------------------------------------------------ Beat 5: Zona 1 — Viela Alagada e Cabo Energizado
        private IEnumerator BeatSlumAlleyPower()
        {
            PrepareFreeExploreState(alleySpawnPoint, teleportRadiusThreshold: 22f, phoneOnByDefault: false);
            if (stalkerController != null) stalkerController.DeactivateStalker();

            ThinkNow("Que lugar é esse... a água na viela tá dando faísca. Deve ter um quadro de luz nessa oficina do canto.");
            ReleaseBeatRoutine();
            yield break;
        }

        // ------------------------------------------------------------------ Beat 6: Zona 2 — Cortiço, Moradora e Porta de Aço (Lenin Ativo!)
        private IEnumerator BeatSlumCourtyardStalk()
        {
            PrepareFreeExploreState(courtyardSpawnPoint, teleportRadiusThreshold: 26f, phoneOnByDefault: true);
            if (breakerPanel != null) breakerPanel.ForceAlleyPowerCut();
            StartSuspenseMusic(1.5f);   // ele já se ergueu: suspense de exploração (a trilha da cutscene ficou na cutscene)

            SaveManager.SaveCheckpoint("act7-slum-courtyard", includePose: true);

            if (MicrophoneNoiseSensor.Instance != null)
                MicrophoneNoiseSensor.Instance.SetArmed(true);

            if (stalkerController != null)
                stalkerController.ActivateForZone2();

            ThinkNow("Ele entrou nesse pátio... consigo ouvir a respiração dele. Preciso achar uma saída sem chamar atenção.");
            ReleaseBeatRoutine();
            yield break;
        }

        // ------------------------------------------------------------------ Beat 7: Zona 3 — Depósito / Ferro-Velho e Portão 0413
        private IEnumerator BeatScrapyardGateEscape()
        {
            PrepareFreeExploreState(scrapyardSpawnPoint, teleportRadiusThreshold: 28f, phoneOnByDefault: true);
            if (breakerPanel != null) breakerPanel.ForceAlleyPowerCut();
            StartSuspenseMusic(1.5f);   // ele já se ergueu: suspense de exploração (a trilha da cutscene ficou na cutscene)
            if (barJammedShutter != null) barJammedShutter.ForceOpenInstant();

            SaveManager.SaveCheckpoint("act7-scrapyard", includePose: true);

            if (MicrophoneNoiseSensor.Instance != null)
                MicrophoneNoiseSensor.Instance.SetArmed(true);

            if (stalkerController != null)
                stalkerController.TransitionToZone3();

            ThinkNow("A delegacia tá logo depois daquela grade! Preciso religar esse portão e descobrir o código.");
            ReleaseBeatRoutine();
            yield break;
        }

        // ------------------------------------------------------------------ Beat 8: Chegada à Delegacia (Gancho para Desfecho Futuro)
        private IEnumerator BeatPrecinctArrival()
        {
            PrepareFreeExploreState(precinctSpawnPoint, teleportRadiusThreshold: 26f, phoneOnByDefault: false);
            if (breakerPanel != null) breakerPanel.ForceAlleyPowerCut();
            StartSuspenseMusic(1.5f);   // ele já se ergueu: suspense de exploração (a trilha da cutscene ficou na cutscene)
            if (barJammedShutter != null) barJammedShutter.ForceOpenInstant();
            if (scrapyardPowerBox != null) scrapyardPowerBox.ForcePoweredInstant();
            if (scrapyardKeypad != null) scrapyardKeypad.ForceUnlockedInstant();
            if (scrapyardGate != null) scrapyardGate.ForceOpenInstant();

            if (stalkerController != null)
                stalkerController.RetreatAtPrecinct(playerController != null ? playerController.transform : null);

            HasReachedPrecinct = true;
            SaveManager.SaveCheckpoint("act7-precinct-arrival", includePose: true);

            ThinkNow("Eu consegui... a delegacia... ele parou lá atrás no escuro.");
            PrecinctArrived?.Invoke();

            yield return new WaitForSeconds(4.5f);
            Think("4º DP... finalmente luz. Preciso entrar agora.");

            ReleaseBeatRoutine();
        }

        // ------------------------------------------------------------------ Beat 9: Interior da Delegacia (breve segurança)
        private IEnumerator BeatPrecinctLobby()
        {
            PrepareFreeExploreState(precinctInterior != null ? precinctInterior.LobbySpawnPoint : precinctSpawnPoint, teleportRadiusThreshold: 8f, phoneOnByDefault: false);
            if (stalkerController != null) stalkerController.DeactivateStalker();   // ele ficou lá fora, no escuro
            if (breakerPanel != null) breakerPanel.ForceAlleyPowerCut();
            if (precinctInterior != null)
            {
                precinctInterior.SetPower(true, instant: true);
                // 2026-12-11: a porta de aço começa FECHADA — a Clear abre com a interação. Fechar, só quando o policial pedir.
                var sd = precinctInterior.SecurityDoor;
                if (sd != null)
                {
                    if (!sd.IsOpen) sd.SetImmediate(0f);
                    sd.AllowOpen = true; sd.AllowClose = false;
                }
                else precinctInterior.SetSecurityDoorOpen01(1f);
            }
            if (flashlight != null) { flashlight.On = false; flashlight.Raise = 0f; }   // luz acesa: o celular desce

            // a trilha do Lenin morre e o coração desacelera: o único momento de alívio do ato
            if (leninScoreSource != null && leninScoreSource.isPlaying) StartCoroutine(FadeAndStop(leninScoreSource, 5f));
            if (suspenseSource != null && suspenseSource.isPlaying) StartCoroutine(FadeAndStop(suspenseSource, 5f));
            if (heartbeatSource != null && heartbeatSource.isPlaying) StartCoroutine(FadeAudioVolume(heartbeatSource, 0.12f, 6f));
            if (breathingSource != null && breathingSource.isPlaying) StartCoroutine(FadeAndStop(breathingSource, 6f));

            HasReachedPrecinct = true;
            SaveManager.SaveCheckpoint("act7-precinct-lobby", includePose: true);

            ThinkNow("Luz... luz de verdade. Gente. Acabou... eu acho.");
            yield return new WaitForSeconds(5f);
            Think("Tem um policial no balcão. Preciso contar tudo pra ele.");
            var copTalk = precinctInterior != null ? precinctInterior.GetComponentInChildren<Act7PrecinctCopTalk>(true) : null;
            if (copTalk != null)
            {
                copTalk.Talked -= OnCopTalked;
                copTalk.Talked += OnCopTalked;
                copTalk.Available = true;
            }
            ReleaseBeatRoutine();
        }

        private void OnCopTalked()
        {
            if (CurrentBeat == Act7Beat.PrecinctLobby) AdvanceToBeat(Act7Beat.PrecinctAmbush);
        }

        // ------------------------------------------------------------------ Beat 10: Emboscada no balcão (cutscene)
        private IEnumerator BeatPrecinctAmbush()
        {
            var ambush = precinctInterior != null ? precinctInterior.GetComponent<Act7PrecinctAmbush>() : null;
            if (ambush == null || playerController == null) { AdvanceToBeat(Act7Beat.PrecinctHunt); yield break; }
            var copTalk = precinctInterior.GetComponentInChildren<Act7PrecinctCopTalk>(true);
            if (copTalk != null) copTalk.Available = false;
            if (flashlight != null) { flashlight.On = false; flashlight.Raise = 0f; }
            precinctInterior.SetPower(true, instant: true);
            // a fala "fecha essa porta aí" pede a porta de aço aberta (pulo de beat/checkpoint: abre sem animação)
            var secDoor = precinctInterior.SecurityDoor;
            if (secDoor != null) { if (!secDoor.IsOpen) secDoor.SetImmediate(1f); secDoor.AllowClose = false; secDoor.AllowOpen = false; }
            else precinctInterior.SetSecurityDoorOpen01(1f);
            if (precinctInterior.LobbySpawnPoint != null && Vector3.Distance(playerController.transform.position, precinctInterior.CounterTalkPoint.position) > 6f)
            {
                var cc = playerController.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                playerController.transform.SetPositionAndRotation(precinctInterior.LobbySpawnPoint.position, precinctInterior.LobbySpawnPoint.rotation);
                if (cc != null) cc.enabled = true;
            }
            ThoughtSystem.Instance?.Interrupt();
            // o coração "calmo" do saguão (0,12) também cala na conversa; a caçada religa o seu
            if (heartbeatSource != null && heartbeatSource.isPlaying) StartCoroutine(FadeAndStop(heartbeatSource, 1.5f));
            yield return ambush.Play(playerController, stalkerController);
            AdvanceToBeat(Act7Beat.PrecinctHunt);
        }

        // ------------------------------------------------------------------ Beat 11: Caçada no escuro (esboço; fase C completa o combate)
        private IEnumerator BeatPrecinctHunt()
        {
            TheDelivery.Player.ProximityHeartbeat.ScriptedSilence = false;
            if (playerController != null) { playerController.CanMove = true; playerController.CanRun = true; }
            if (precinctInterior != null && precinctInterior.PowerOn) precinctInterior.SetPower(false, instant: true);
            EnsureFlashlight();
            if (flashlight != null) { flashlight.gameObject.SetActive(true); flashlight.Raise = 1f; flashlight.On = true; }
            if (suspenseSource != null && suspenseSource.isPlaying) StartCoroutine(FadeAndStop(suspenseSource, 1.5f));
            StartLeninScore(1.5f);
            StartLoop(heartbeatSource, heartbeatLoop, 0.62f, pitch: 0.95f);
            StartLoop(breathingSource, pantingLoop, 0.4f, pitch: 1f);
            SaveManager.SaveCheckpoint("act7-precinct-hunt", includePose: true);
            ThinkNow("Corre. CORRE!");
            yield return new WaitForSeconds(1.2f);
            if (stalkerController != null && precinctInterior != null && playerController != null)
                stalkerController.ActivateForPrecinctHunt(precinctInterior.HuntPatrolPoints, stalkerController.LeninRoot.transform.position,
                                                          playerController.transform.position, 2.1f);
            var pickup = precinctInterior != null ? precinctInterior.GetComponentInChildren<Act7WeaponPickup>(true) : null;
            if (pickup != null)
            {
                pickup.PickedUp -= OnGunPickedUp;
                pickup.PickedUp += OnGunPickedUp;
                pickup.Available = true;
            }
            yield return new WaitForSeconds(3f);
            Think("O agente... a arma dele caiu do lado do corpo. Preciso daquela arma.");
            ReleaseBeatRoutine();
        }

        // ------------------------------------------------------------------ Atalho de teste: começa junto ao agente morto (Seleção de Atos)
        private IEnumerator BeatPrecinctArmory()
        {
            PrepareFreeExploreState(precinctInterior != null ? precinctInterior.LobbySpawnPoint : precinctSpawnPoint, teleportRadiusThreshold: 8f, phoneOnByDefault: false);
            HasReachedPrecinct = true;
            if (breakerPanel != null) breakerPanel.ForceAlleyPowerCut();
            var pickup = precinctInterior != null ? precinctInterior.GetComponentInChildren<Act7WeaponPickup>(true) : null;
            if (pickup != null && pickup.Taken) pickup.ResetPickup();
            var ambush = precinctInterior != null ? precinctInterior.GetComponent<Act7PrecinctAmbush>() : null;
            if (ambush != null) ambush.SkipToAftermath();   // o agente caído e o revólver no chão ao lado da mão
            var copTalk = precinctInterior != null ? precinctInterior.GetComponentInChildren<Act7PrecinctCopTalk>(true) : null;
            if (copTalk != null) copTalk.Available = false;
            if (precinctInterior != null) precinctInterior.SetPower(false, instant: true);

            // a Clear perto do corpo, olhando o revólver no chão (do lado do saguão)
            if (playerController != null && precinctInterior != null && precinctInterior.GunPickupPoint != null)
            {
                Vector3 gunPos = precinctInterior.GunPickupPoint.position;
                Vector3 toLobby = new Vector3(50f - gunPos.x, 0f, 416.2f - gunPos.z).normalized;
                Vector3 stand = gunPos + toLobby * 1.5f;
                if (UnityEngine.AI.NavMesh.SamplePosition(stand, out var nh, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) stand = nh.position;
                Vector3 look = gunPos - stand; look.y = 0f;
                var cc = playerController.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                playerController.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(look.normalized, Vector3.up));
                if (cc != null) cc.enabled = true;
                Vector3 toGun = gunPos - (stand + Vector3.up * playerController.StandEyeHeight);
                float pitch = -Mathf.Atan2(toGun.y, new Vector2(toGun.x, toGun.z).magnitude) * Mathf.Rad2Deg;
                playerController.SyncCameraState(pitch, playerController.StandEyeHeight);
                if (playerController.CameraHolder != null) playerController.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            TheDelivery.Player.ProximityHeartbeat.ScriptedSilence = false;
            if (playerController != null) { playerController.CanMove = true; playerController.CanRun = true; }
            EnsureFlashlight();
            if (flashlight != null) { flashlight.gameObject.SetActive(true); flashlight.Raise = 1f; flashlight.On = true; }
            StartLeninScore(1.5f);
            StartLoop(heartbeatSource, heartbeatLoop, 0.62f, pitch: 0.95f);
            StartLoop(breathingSource, pantingLoop, 0.4f, pitch: 1f);

            // ele caçando do outro lado do prédio
            if (stalkerController != null && precinctInterior != null && playerController != null && precinctInterior.ReturnPoints != null && precinctInterior.ReturnPoints.Length > 0)
            {
                Transform far = precinctInterior.ReturnPoints[0];
                foreach (var p in precinctInterior.ReturnPoints)
                    if (p != null && (p.position - playerController.transform.position).sqrMagnitude > (far.position - playerController.transform.position).sqrMagnitude) far = p;
                stalkerController.ActivateForPrecinctHunt(precinctInterior.HuntPatrolPoints, far.position, null, 2.1f);
            }
            if (pickup != null)
            {
                pickup.PickedUp -= OnGunPickedUp;
                pickup.PickedUp += OnGunPickedUp;
                pickup.Available = true;
            }
            ThinkNow("A arma dele... tá ali no chão. Pega, Clear. Rápido, antes que ele volte.");
            yield return null;
            ReleaseBeatRoutine();
        }

        private void OnGunPickedUp()
        {
            if (CurrentBeat == Act7Beat.PrecinctHunt || CurrentBeat == Act7Beat.PrecinctArmory) AdvanceToBeat(Act7Beat.PrecinctShowdown);
        }

        // ------------------------------------------------------------------ Beat 12: Confronto com o revólver (5 acertos)
        private PlayerGun gun;
        private CreatureHealth leninHealth;

        private IEnumerator BeatPrecinctShowdown()
        {
            var pickup = precinctInterior != null ? precinctInterior.GetComponentInChildren<Act7WeaponPickup>(true) : null;
            if (pickup != null && !pickup.Taken) pickup.Take();   // pulo direto de beat (debug)
            if (playerController != null) { playerController.CanMove = true; playerController.CanRun = true; }
            if (precinctInterior != null && precinctInterior.PowerOn) precinctInterior.SetPower(false, instant: true);
            EnsureFlashlight();
            if (flashlight != null) { flashlight.gameObject.SetActive(true); flashlight.Raise = 1f; flashlight.On = true; flashlight.LeftHand = true; }

            if (gun == null && playerController != null && pickup != null)
            {
                gun = PlayerGun.Equip(playerController, pickup);
                gun.Fired += OnGunFired;
                gun.Fumbled += OnGunFumbled;
            }
            leninHealth = precinctInterior != null ? precinctInterior.GetComponent<CreatureHealth>() : null;
            if (leninHealth != null && stalkerController != null)
            {
                leninHealth.Arm(stalkerController, precinctInterior, playerController != null ? playerController.transform : null);
                leninHealth.Hit -= OnLeninHit; leninHealth.Hit += OnLeninHit;
                leninHealth.Fled -= OnLeninFled; leninHealth.Fled += OnLeninFled;
                leninHealth.Returned -= OnLeninReturned; leninHealth.Returned += OnLeninReturned;
                leninHealth.Died -= OnLeninDied; leninHealth.Died += OnLeninDied;
                if (stalkerController.LeninRoot != null && !stalkerController.LeninRoot.activeSelf && precinctInterior != null)
                    stalkerController.ActivateForPrecinctHunt(precinctInterior.HuntPatrolPoints, precinctInterior.ReturnPoints[0].position,
                                                              playerController != null ? playerController.transform.position : (Vector3?)null, 2.2f);
            }
            SaveManager.SaveCheckpoint("act7-precinct-gun", includePose: true);
            ThinkNow("Um trinta e oito... seis balas. As mãos não param de tremer.");
            yield return new WaitForSeconds(4.5f);
            Think("Segura firme. Mira no peito. Vem, desgraçado.");
            ReleaseBeatRoutine();
        }

        private void OnGunFired(Vector3 at)
        {
            // um tiro dentro da delegacia: ele ouve de qualquer canto
            if (stalkerController != null && (leninHealth == null || leninHealth.Vulnerable)) stalkerController.NotifyLoudNoise(at);
        }

        private void OnLeninHit(int hits, int max)
        {
            if (hits >= max) return;
            string[] lines =
            {
                "Acertei! Ele... ele sentiu. Fugiu.",
                "Mais um! Ele tá fugindo de novo...",
                "Ele não cai... por que ele não cai?",
                "Só mais um. Só mais um, Clear.",
            };
            ThinkNow(lines[Mathf.Clamp(hits - 1, 0, lines.Length - 1)]);
        }

        private void OnLeninFled() => Think("Sumiu no escuro... recarrega. Ele tá em algum lugar do prédio.");

        private void OnLeninReturned()
        {
            if (leninHealth != null && leninHealth.HitCount > 0) ThinkNow("Ouvi ele... em alguma sala. Tenho que ir atrás dele.");
            else ThinkNow("Ele voltou.");
        }

        private int fumbles;
        private void OnGunFumbled()
        {
            fumbles++;
            string[] lines = { "Não, não... caiu! Droga, minhas mãos...", "Calma... uma de cada vez. Respira.", "Merda!" };
            if (fumbles <= 2 || UnityEngine.Random.value < 0.4f) ThinkNow(lines[Mathf.Min(fumbles - 1, lines.Length - 1)]);
        }

        private void OnLeninDied()
        {
            if (CurrentBeat == Act7Beat.PrecinctShowdown) AdvanceToBeat(Act7Beat.ActEnd);
        }

        // ------------------------------------------------------------------ Beat 13: Fim do ato
        private IEnumerator BeatActEnd()
        {
            if (playerController != null) playerController.CanRun = false;
            if (leninScoreSource != null && leninScoreSource.isPlaying) StartCoroutine(FadeAndStop(leninScoreSource, 6f));
            if (suspenseSource != null && suspenseSource.isPlaying) StartCoroutine(FadeAndStop(suspenseSource, 6f));
            if (heartbeatSource != null && heartbeatSource.isPlaying) StartCoroutine(FadeAudioVolume(heartbeatSource, 0.15f, 7f));
            yield return new WaitForSeconds(3.5f);
            ThinkNow("Acabou... dessa vez acabou.");
            yield return new WaitForSeconds(4f);
            Think("Lá fora... sirenes. Alguém tá vindo.");
            if (precinctSirens != null) foreach (var s in precinctSirens) if (s != null) s.StartSiren(playAudio: true);
            yield return new WaitForSeconds(5f);
            if (playerController != null) playerController.CanMove = false;
            if (gun != null) { Destroy(gun); gun = null; }
            if (concussionFX != null) yield return concussionFX.FadeBlackout(1f, 4f);
            if (breathingSource != null && breathingSource.isPlaying) StartCoroutine(FadeAndStop(breathingSource, 3f));
            if (heartbeatSource != null && heartbeatSource.isPlaying) StartCoroutine(FadeAndStop(heartbeatSource, 3f));
            if (GameManager.Instance != null) SaveManager.CompleteAct(GameAct.ActFinal);
            yield return new WaitForSeconds(3f);
            ReleaseBeatRoutine();
            if (GameManager.Instance != null) GameManager.Instance.ReturnToMainMenu();
        }

        private IEnumerator BeatPrecinctPending(string what)
        {
            Debug.Log($"[Act7Director] beat {CurrentBeat}: {what} — ainda não implementado.");
            ReleaseBeatRoutine();
            yield break;
        }

        private void PrepareFreeExploreState(Transform zoneSpawn, float teleportRadiusThreshold, bool phoneOnByDefault)
        {
            if (rainController != null) rainController.SetRaining(true);
            StartLoop(cityBedSource, cityDistantBedLoop, 0.28f);

            if (crashCutscene != null)
                crashCutscene.ApplyPostCrashState(playerController);

            SetFirstPersonBodyVisible(true);

            if (concussionFX != null)
            {
                concussionFX.SetBlackout(0f);
                concussionFX.SetLids(0f);
                concussionFX.SetConcussionLevel(0f, muffle01: 0f);
                concussionFX.SetTinnitus(0f);
            }

            if (playerController != null)
            {
                if (PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden)
                    PlayerHiding.Instance.ForceRelease();

                if (zoneSpawn != null)
                {
                    float dist = Vector3.Distance(playerController.transform.position, zoneSpawn.position);
                    if (dist > teleportRadiusThreshold)
                    {
                        var cc = playerController.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        playerController.transform.SetParent(null, true);
                        playerController.transform.SetPositionAndRotation(zoneSpawn.position, zoneSpawn.rotation);
                        if (cc != null) cc.enabled = true;
                        float standEye = playerController.StandEyeHeight;
                        if (playerController.CameraHolder != null)
                        {
                            playerController.CameraHolder.localPosition = new Vector3(0f, standEye, 0f);
                            playerController.CameraHolder.localRotation = Quaternion.identity;
                        }
                        playerController.SyncCameraState(0f, standEye);
                    }
                }

                playerController.WalkSpeed = baseWalkSpeed;
                playerController.RunSpeed = baseRunSpeed;
                playerController.CanRun = true;
                playerController.CanMove = true;
            }

            EnsureFlashlight();
            if (flashlight != null)
            {
                flashlight.gameObject.SetActive(true);
                flashlight.Raise = 1f;
                flashlight.LowBattery = true;
                if (phoneOnByDefault)
                    flashlight.On = true;
            }
        }

        // ------------------------------------------------------------------ Helpers de Movimento Humano e Áudio

        private void PlaceClearLyingOnAsphalt()
        {
            if (playerController == null) return;
            SetFirstPersonBodyVisible(false);
            Transform pt = crashCutscene != null ? crashCutscene.WakeGroundPoint : null;
            Vector3 pos = pt != null ? pt.position : new Vector3(2.45f, 0.02f, 5.75f);
            Quaternion rot = pt != null ? pt.rotation : Quaternion.Euler(0f, -10f, 0f);

            var cc = playerController.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            playerController.CanMove = false;
            playerController.CanLookOverride = false;
            playerController.transform.SetParent(null, true);
            playerController.transform.SetPositionAndRotation(pos, rot);
            if (cc != null) cc.enabled = true;
        }

        private void PlaceClearStandingAtWakeSpot()
        {
            PlaceClearLyingOnAsphalt();
            if (playerController == null) return;

            float standEye = playerController.StandEyeHeight;
            Transform cam = playerController.CameraHolder;
            if (cam != null)
            {
                cam.localPosition = new Vector3(0f, standEye, 0f);
                Quaternion look = ComputeLocalLookAt(cam.localPosition, crashCutscene != null ? crashCutscene.BurningTruckFocusPoint : null, 0f);
                Vector3 euler = look.eulerAngles;
                float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
                float yaw = euler.y > 180f ? euler.y - 360f : euler.y;
                playerController.transform.rotation *= Quaternion.Euler(0f, yaw, 0f);
                cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                playerController.SyncCameraState(pitch, standEye);
            }
        }

        private Quaternion ComputeLocalLookAt(Vector3 localCamPos, Transform target, float rollDeg)
        {
            if (playerController == null || target == null)
                return Quaternion.Euler(3f, 0f, rollDeg);

            Vector3 worldCam = playerController.transform.TransformPoint(localCamPos);
            Vector3 worldDir = (target.position - worldCam).normalized;
            Vector3 localDir = playerController.transform.InverseTransformDirection(worldDir);
            if (localDir.sqrMagnitude < 0.0001f) localDir = Vector3.forward;
            return Quaternion.LookRotation(localDir, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);
        }

        /// <summary>Respiração ofegante, leve tremor orgânico e pulso suave de FOV enquanto Clear luta para se recompor.</summary>
        private IEnumerator AnimateGroundHeadBreath(
            Transform cam,
            Camera unityCam,
            Vector3 p0,
            Quaternion r0,
            Vector3 p1,
            Quaternion r1,
            float duration,
            float dizzyFovAmp)
        {
            if (cam == null) yield break;
            float dur = Mathf.Max(0.01f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                float breath = Mathf.Sin(Time.time * 2.5f);
                float tremor = (Mathf.PerlinNoise(Time.time * 4.5f, 3.7f) - 0.5f) * 0.9f;
                Vector3 pos = Vector3.Lerp(p0, p1, u) + new Vector3(tremor * 0.006f, breath * 0.007f, 0f);
                Quaternion rot = Quaternion.Slerp(r0, r1, u) * Quaternion.Euler(breath * 0.65f, tremor * 0.7f, breath * 1.15f);
                cam.localPosition = pos;
                cam.localRotation = rot;

                if (unityCam != null && dizzyFovAmp > 0.01f)
                    unityCam.fieldOfView = baseCameraFov + Mathf.Sin(Time.time * 1.9f) * dizzyFovAmp;

                yield return null;
            }
        }

        /// <summary>Movimento físico humano com impulso inicial (apoio da mão), balanço assimétrico de peso e leve cambaleio ao firmar.</summary>
        private IEnumerator MoveCameraEffortful(
            Transform cam,
            Camera unityCam,
            Vector3 p0,
            Quaternion r0,
            Vector3 p1,
            Quaternion r1,
            float duration,
            float dipAmount,
            float swayAmp,
            float fovDelta)
        {
            if (cam == null) yield break;
            float dur = Mathf.Max(0.01f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float rawU = Mathf.Clamp01(t / dur);
                // Curva de esforço: leve demora ao empurrar o chão, acelera no meio, pequena acomodação de equilíbrio no fim
                float u = Mathf.SmoothStep(0f, 1f, rawU);
                // Dip inicial para apoiar a mão + leve impulso extra ao esticar o joelho
                float dip = -Mathf.Sin(Mathf.Clamp01(rawU / 0.28f) * Mathf.PI) * dipAmount;
                float stepBump = Mathf.Sin(rawU * Mathf.PI * 2f) * 0.022f * (1f - rawU * 0.4f);
                float lateralShift = Mathf.Sin(rawU * Mathf.PI) * Mathf.Sin(rawU * Mathf.PI * 1.65f) * 0.065f;
                float rollSway = Mathf.Sin(rawU * Mathf.PI) * Mathf.Sin(rawU * Mathf.PI * 2.1f) * swayAmp;
                float pitchEffort = Mathf.Sin(rawU * Mathf.PI * 1.5f) * 3.8f * (1f - rawU * 0.5f);

                cam.localPosition = Vector3.Lerp(p0, p1, u) + new Vector3(lateralShift, dip + stepBump, 0f);
                cam.localRotation = Quaternion.Slerp(r0, r1, u) * Quaternion.Euler(pitchEffort, lateralShift * 28f, rollSway);

                if (unityCam != null)
                    unityCam.fieldOfView = baseCameraFov + Mathf.Sin(rawU * Mathf.PI) * fovDelta;

                yield return null;
            }
            cam.localPosition = p1;
            cam.localRotation = r1;
            if (unityCam != null) unityCam.fieldOfView = baseCameraFov;
        }

        /// <summary>
        /// O CELULAR MORRE (início do Ato 7): ela ergue o aparelho junto do rosto; a tela, trincada pela batida, acende aos
        /// trancos, engasga e apaga de vez. Ela insiste, desiste e o solta no chão (ele fica lá, no asfalto molhado).
        /// </summary>
        private IEnumerator PhoneDiesRoutine()
        {
            if (playerController == null || phoneModel == null) yield break;
            Camera cam = Camera.main != null ? Camera.main : playerController.GetComponentInChildren<Camera>(true);
            if (cam == null) yield break;
            bool couldMove = playerController.CanMove;
            playerController.CanMove = false;

            var phone = PhoneFlashlight.Create(cam, phoneModel, playerController, phoneToggleClip, null); dyingPhone = phone.gameObject;
            phone.On = false; phone.LowBattery = false; phone.Raise = 0f;
            Transform held = phone.transform.Find("HeldPhone");
            Renderer[] screens = held != null ? held.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            Light glow = held != null ? held.GetComponentInChildren<Light>(true) : null;
            var mpb = new MaterialPropertyBlock();
            System.Collections.Generic.List<GameObject> deadGlass = null;
            void Screen(float k)
            {
                foreach (var r in screens) { r.GetPropertyBlock(mpb); mpb.SetColor("_EmissionColor", new Color(0.55f, 0.62f, 0.75f) * k); r.SetPropertyBlock(mpb); }
                if (glow != null) glow.intensity = 0.25f * k;
                if (deadGlass != null) foreach (var g in deadGlass) if (g != null) g.SetActive(k < 0.1f);   // tela apagada = vidro preto
            }
            deadGlass = AddCrackOverlay(held);
            Screen(0f);
            var flickerSrc = phone.gameObject.AddComponent<AudioSource>();
            flickerSrc.playOnAwake = false; flickerSrc.spatialBlend = 0f; flickerSrc.volume = 0.45f;

            // ergue e traz para perto do rosto
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.1f);
                phone.Raise = k; phone.Inspect = Mathf.Clamp01((t - 0.35f) / 0.75f);
                yield return null;
            }
            phone.Raise = 1f; phone.Inspect = 1f;
            ThinkNow("O celular... por favor, liga.");
            yield return new WaitForSeconds(0.6f);

            // a tela trincada acende aos trancos e morre
            if (phoneToggleClip != null) flickerSrc.PlayOneShot(phoneToggleClip, 0.8f);
            float[] k1 = { 0.9f, 0f, 0.7f, 0.15f, 1f, 0f, 0.4f, 0f, 0.8f, 0.05f, 0f };
            float[] d1 = { 0.12f, 0.08f, 0.22f, 0.06f, 0.35f, 0.10f, 0.07f, 0.30f, 0.18f, 0.12f, 0.2f };
            for (int i = 0; i < k1.Length; i++)
            {
                Screen(k1[i]);
                if (k1[i] > 0.5f && phoneFlickerClips != null && phoneFlickerClips.Length > 0 && UnityEngine.Random.value > 0.4f)
                    flickerSrc.PlayOneShot(phoneFlickerClips[UnityEngine.Random.Range(0, phoneFlickerClips.Length)], 0.35f);
                yield return new WaitForSeconds(d1[i]);
            }
            Screen(0f);
            if (phoneDeadClip != null) flickerSrc.PlayOneShot(phoneDeadClip, 0.6f);
            yield return new WaitForSeconds(0.7f);
            if (phoneToggleClip != null) flickerSrc.PlayOneShot(phoneToggleClip, 0.6f);   // insiste no botão
            yield return new WaitForSeconds(0.45f);
            if (phoneToggleClip != null) flickerSrc.PlayOneShot(phoneToggleClip, 0.6f);
            yield return new WaitForSeconds(0.5f);
            ThinkNow("Não... morreu. A tela tá toda rachada.");
            yield return new WaitForSeconds(1.6f);

            // desce a mão e solta no asfalto
            Vector3 dropFrom = held != null ? held.position : cam.transform.position + cam.transform.forward * 0.3f;
            Quaternion dropRot = held != null ? held.rotation : Quaternion.identity;
            Vector3 scale = held != null && held.childCount > 0 ? held.GetChild(0).lossyScale : Vector3.one;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                phone.Inspect = 1f - t / 0.5f; phone.Raise = 1f - t / 0.5f;
                if (held != null) { dropFrom = held.position; dropRot = held.rotation; }
                yield return null;
            }
            Destroy(phone.gameObject); dyingPhone = null;
            var dropped = Instantiate(phoneModel, dropFrom, dropRot);
            dropped.name = "CelularQuebrado_NoChao";
            dropped.transform.localScale = scale;
            foreach (var c in dropped.GetComponentsInChildren<Collider>(true)) Destroy(c);
            var bc = dropped.AddComponent<BoxCollider>();
            var rb = dropped.AddComponent<Rigidbody>();
            rb.mass = 0.2f; rb.linearVelocity = cam.transform.forward * 0.6f + Vector3.down * 0.5f;
            rb.angularVelocity = new Vector3(3f, 1f, 2f);
            AddCrackOverlay(dropped.transform);
            StartCoroutine(FreezeWhenSettled(rb));

            yield return new WaitForSeconds(0.9f);
            ThinkNow("Sem celular... sem luz. Só o isqueiro no bolso.");
            playerController.CanMove = couldMove;
        }

        private GameObject dyingPhone;

        private static IEnumerator FreezeWhenSettled(Rigidbody rb)
        {
            yield return new WaitForSeconds(2.5f);
            if (rb != null) rb.isKinematic = true;
        }

        private static Texture2D crackTex;

        /// <summary>Película de trincas sobre a tela: estrela de rachaduras a partir de um ponto de impacto.</summary>
        private static System.Collections.Generic.List<GameObject> AddCrackOverlay(Transform phoneRoot)
        {
            var dead = new System.Collections.Generic.List<GameObject>();
            if (phoneRoot == null) return dead;
            var rs = phoneRoot.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return dead;
            // eixos do aparelho no espaço do primeiro renderer: o mais fino é a normal da tela
            var mf = rs[0].GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return dead;
            Bounds b = mf.sharedMesh.bounds;
            Vector3 s = b.size;
            int thin = s.x <= s.y && s.x <= s.z ? 0 : (s.y <= s.z ? 1 : 2);
            int lng = s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
            int wid = 3 - thin - lng;
            Vector3 Ax(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
            if (crackTex == null) crackTex = BuildCrackTexture();
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return dead;
            var black = new Material(sh);
            black.SetColor("_BaseColor", new Color(0.008f, 0.009f, 0.012f, 1f));
            var m = new Material(sh);
            m.SetTexture("_BaseMap", crackTex);
            m.SetColor("_BaseColor", new Color(0.75f, 0.78f, 0.82f, 0.85f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            foreach (float side in new[] { 1f, -1f })   // as duas faces (a tela fica num lado que depende do modelo)
            {
                Vector3 n = Ax(thin) * side;
                for (int layer = 0; layer < 2; layer++)   // 0 = vidro apagado (preto), 1 = trincas por cima
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(q.GetComponent<Collider>());
                    q.name = layer == 0 ? "TelaApagada" : "Trincas";
                    q.transform.SetParent(rs[0].transform, false);
                    q.transform.localPosition = b.center + n * (s[thin] * (0.5f + (layer == 0 ? 0.06f : 0.12f)));
                    q.transform.localRotation = Quaternion.LookRotation(-n, Ax(lng));
                    q.transform.localScale = new Vector3(s[wid] * 0.86f, s[lng] * 0.74f, 1f);
                    var r = q.GetComponent<Renderer>();
                    r.sharedMaterial = layer == 0 ? black : m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    q.layer = rs[0].gameObject.layer;
                    if (layer == 0) dead.Add(q);
                }
            }
            return dead;
        }

        private static Texture2D BuildCrackTexture()
        {
            const int N = 256;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            var rnd = new System.Random(413);
            Vector2 hit = new Vector2(N * 0.68f, N * 0.30f);
            void Plot(int x, int y, byte a)
            {
                if (x < 0 || y < 0 || x >= N || y >= N) return;
                int i = y * N + x; if (px[i].a < a) px[i] = new Color32(255, 255, 255, a);
            }
            for (int k = 0; k < 16; k++)   // raios a partir do impacto, tortos e bifurcando
            {
                float ang = (float)(rnd.NextDouble() * Mathf.PI * 2f);
                Vector2 p = hit; float len = 60f + (float)rnd.NextDouble() * 190f;
                for (float d = 0f; d < len; d += 1f)
                {
                    ang += ((float)rnd.NextDouble() - 0.5f) * 0.18f;
                    p += new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    byte a = (byte)Mathf.Lerp(230, 120, d / len);
                    Plot((int)p.x, (int)p.y, a); Plot((int)p.x + 1, (int)p.y, (byte)(a / 2));
                    if (rnd.NextDouble() < 0.012) { ang += ((float)rnd.NextDouble() - 0.5f) * 1.4f; }
                }
            }
            for (int ring = 1; ring <= 3; ring++)   // anéis concêntricos de estilhaço em volta do impacto
            {
                float r = ring * 13f;
                for (float a = 0; a < Mathf.PI * 2f; a += 0.02f)
                    if (Mathf.PerlinNoise(a * 3f, ring) > 0.45f)
                        Plot((int)(hit.x + Mathf.Cos(a) * r * (0.9f + 0.2f * Mathf.PerlinNoise(a, ring * 5f))), (int)(hit.y + Mathf.Sin(a) * r), 170);
            }
            t.SetPixels32(px); t.Apply();
            return t;
        }

        private IEnumerator SmoothRaisePhoneRoutine(float duration)
        {
            if (flashlight == null) yield break;
            yield return new WaitForSeconds(0.25f);
            float dur = Mathf.Max(0.05f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                if (flashlight == null) yield break;
                flashlight.Raise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                yield return null;
            }
            if (flashlight != null) flashlight.Raise = 1f;
            phoneRaiseRoutine = null;
        }

        private IEnumerator RecoverWalkSpeedRoutine(float duration)
        {
            if (playerController == null) yield break;
            playerController.CanRun = false;
            float startSpeed = baseWalkSpeed * 0.55f;
            playerController.WalkSpeed = startSpeed;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                playerController.WalkSpeed = Mathf.Lerp(startSpeed, baseWalkSpeed, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            playerController.WalkSpeed = baseWalkSpeed;
            playerController.CanRun = true;
            walkRecoveryRoutine = null;
        }

        private void SetFirstPersonBodyVisible(bool visible)
        {
            if (playerController == null) return;
            var body = playerController.GetComponentInChildren<FirstPersonBody>(true);
            if (body != null) body.gameObject.SetActive(visible);
        }

        private void EnsureFlashlight()
        {
            if (flashlight != null || playerController == null) return;
            Camera cam = Camera.main != null ? Camera.main : playerController.GetComponentInChildren<Camera>(true);
            if (cam == null) return;
            flashlight = Act7Lighter.Create(cam, lighterModel, playerController, lighterIgniteClip, lighterLoopClip, lighterOffClip);
            TheDelivery.Items.JourneyItems.Grant("lighter");   // começou depois da cena do bolso: o isqueiro já está com ela
            flashlight.SetOn(false, quiet: true);
            flashlight.Raise = 0f;
        }

        private AudioSource Make2DSource(string n, bool loop, bool bypassEffects = false)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.bypassListenerEffects = bypassEffects;
            return src;
        }

        private static void StartLoop(AudioSource src, AudioClip clip, float volume, float pitch = 1f)
        {
            if (src == null || clip == null) return;
            if (src.clip != clip) src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            if (!src.isPlaying) src.Play();
        }

        private static void StopSource(AudioSource src)
        {
            if (src != null && src.isPlaying) src.Stop();
        }

        private void PlayFoley(AudioClip clip, float volume)
        {
            if (foleySource == null || clip == null) return;
            foleySource.PlayOneShot(clip, volume);
        }

        private static IEnumerator FadeAudioVolume(AudioSource src, float targetVol, float duration)
        {
            if (src == null || !src.isPlaying) yield break;
            float from = src.volume;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (src == null) yield break;
                src.volume = Mathf.Lerp(from, targetVol, t / duration);
                yield return null;
            }
            if (src != null) src.volume = targetVol;
        }

        private static IEnumerator FadeAndStop(AudioSource src, float duration)
        {
            yield return FadeAudioVolume(src, 0f, duration);
            StopSource(src);
        }

        // ------------------------------------------------------------------ Perseguição × trilha de exploração (2026-12-10)
        // O mesmo ChaseMusic dos Atos 4/5 decide quando há perseguição (AntagonistAI em Chase/Attack). Aqui o diretor só
        // (1) bloqueia o chase durante cutscenes, para nunca cortar a música de uma cena, e (2) atenua a trilha de
        // exploração (suspense / trilha do Lenin) enquanto ele toca, devolvendo-a devagar quando o Lenin a perde.

        private bool ChaseMusicBlocked()
        {
            if (CurrentBeat < Act7Beat.SlumAlleyPower || CurrentBeat == Act7Beat.ActEnd) return true;   // direção, batida, despertar, desfecho (PrecinctArmory=14 é atalho e toca normal)
            if (emergeCutscenePlaying) return true;                                                       // Lenin se erguendo das chamas
            if (CurrentBeat == Act7Beat.PrecinctAmbush) return true;                                      // emboscada no balcão
            var ambush = precinctInterior != null ? precinctInterior.GetComponent<Act7PrecinctAmbush>() : null;
            return ambush != null && ambush.Playing;
        }

        private void LateUpdate()
        {
            bool engaged = chaseMusic != null && chaseMusic.Active;
            float target = engaged ? chaseBedDuck : 1f;
            float secs = engaged ? chaseDuckAttack : chaseDuckRelease;
            chaseDuck = Mathf.MoveTowards(chaseDuck, target, Time.deltaTime / Mathf.Max(0.01f, secs));
            suspenseDuck.Apply(suspenseSource, chaseDuck);
            scoreDuck.Apply(leninScoreSource, chaseDuck);
        }

        private void OnChaseStarted() => Debug.Log($"[Act7Director] perseguição ({CurrentBeat}): trilha de exploração atenua em {chaseDuckAttack:0.0}s");
        private void OnChaseLost() => Debug.Log($"[Act7Director] Lenin perdeu a Clear: trilha de exploração volta em {chaseDuckRelease:0.0}s");
        private void OnChaseEnded() => Debug.Log("[Act7Director] música de perseguição terminou");

        /// <summary>
        /// Multiplicador de volume por cima do que os fades/beat já escrevem na fonte: guarda o volume "de verdade" (o
        /// último que alguém além daqui escreveu) e aplica volume × atenuação. Assim os FadeAudioVolume dos beats seguem
        /// valendo, e a perseguição só abaixa/devolve por cima deles.
        /// </summary>
        private sealed class BedDuck
        {
            private float baseVol, applied = -1f;
            public void Apply(AudioSource src, float k)
            {
                if (src == null || !src.isPlaying) { applied = -1f; return; }
                if (applied < 0f || Mathf.Abs(src.volume - applied) > 1e-4f) baseVol = src.volume;
                applied = baseVol * k;
                src.volume = applied;
            }
        }

        private static void Think(string s) => ThoughtSystem.Instance?.Show(s);
        private static void ThinkNow(string s) => ThoughtSystem.Instance?.ShowImmediate(s);
    }
}
