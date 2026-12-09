using System.Collections;
using TheDelivery.Act5;
using TheDelivery.FX;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheDelivery.Act7
{
    /// <summary>
    /// COREOGRAFIA DETERMINÍSTICA CINEMATOGRÁFICA DE DIREÇÃO NOTURNA, EMBOSCADA NA ESQUINA E CAPOTAMENTO (Ato 7).
    ///
    /// Upgrades cinematográficos:
    /// - Limpadores de para-brisa rítmicos + película de chuva no vidro + vidro trincado no impacto.
    /// - Iluminação dinâmica de passagem: cada poste banha o painel, o volante e as mãos da Clear ao passar por baixo.
    /// - Suspensão viva na curva em S, micro-correções humanas no volante, mergulho de frenagem e golpe defensivo
    ///   de volante para a direita no último instante antes da colisão.
    /// - Feixes volumétricos e brilho ofuscante nos faróis altos da camionete invadindo a cabine pela janela esquerda.
    /// - Hit-stop determinístico sem mexer em <see cref="Time.timeScale"/> (evita dessincronia de áudio/DSP).
    /// </summary>
    public sealed class Act7CrashCutscene : MonoBehaviour
    {
        [Header("Carro da Clear (Tocus)")]
        [SerializeField] private Transform clearCarRoot;
        [SerializeField] private Transform clearSeat;
        [SerializeField] private MeshFilter clearCabin;
        [SerializeField] private Material steeringFinish;
        [SerializeField] private Transform clearLeftHand;
        [SerializeField] private Transform clearRightHand;
        [SerializeField] private Transform clearDoorHinge;
        [SerializeField] private Transform clearDoorLeaf;
        [SerializeField] private Transform clearDoorGlass;
        [SerializeField] private Renderer clearWindshield;
        [SerializeField] private Light clearDashLight;
        [SerializeField] private Light clearCabinWashLight;
        [SerializeField] private Light clearLeftImpactLight;
        [SerializeField] private Light clearHeadlightLeft;
        [SerializeField] private Light clearHeadlightRight;
        [SerializeField] private Renderer clearLensLeft;
        [SerializeField] private Renderer clearLensRight;
        [SerializeField] private FlickeringLight clearLeftFlicker;
        [SerializeField] private ParticleSystem clearHoodSteam;
        [SerializeField] private ParticleSystem clearGlassShatterBurst;
        [SerializeField] private ParticleSystem clearGlassHeroChunks;
        [SerializeField] private ParticleSystem clearImpactSparksBurst;
        [SerializeField] private ParticleSystem clearImpactDustBurst;
        [SerializeField] private GameObject clearSeatBeltModel;
        [SerializeField] private Transform clearWiperLeft;
        [SerializeField] private Transform clearWiperRight;
        [SerializeField] private GameObject clearRainGlassOverlay;
        [SerializeField] private GameObject clearCrackedGlassOverlay;
        [SerializeField] private GameObject clearDriverShatterOverlay;
        [SerializeField] private Transform[] clearFlyingDebris;

        [Header("Camionete do Killer (CarPickup)")]
        [SerializeField] private Transform killerTruckRoot;
        [SerializeField] private Light[] killerHighBeams;
        [SerializeField] private Renderer[] killerHeadlightLenses;
        [SerializeField] private GameObject[] killerVolumetricBeams;
        [SerializeField] private GameObject[] killerGlareFlares;
        [SerializeField] private Act7VehicleFireFX killerFireFX;
        [SerializeField] private ParticleSystem killerRolloverSparks;
        [SerializeField] private ParticleSystem killerRolloverSmokeTrail;
        [SerializeField] private ParticleSystem killerImpactFireball;
        [SerializeField] private Light killerIgnitionFlashLight;
        [SerializeField] private Transform killerCreakDoorPivot;

        [Header("Ambiente Dinâmico (Postes e Semáforo)")]
        [SerializeField] private Light[] streetLights;
        [SerializeField] private Light intersectionAmberBeacon;
        [SerializeField] private Renderer intersectionAmberLens;

        [Header("Cenário Pós-Colisão")]
        [Tooltip("Grupo de destroços, marcas de derrapagem, cacos de vidro no asfalto e rastro de sangue (ligado no blackout).")]
        [SerializeField] private GameObject postCrashDebrisGroup;
        [Tooltip("Ponto exato onde a Clear desperta caída no asfalto ao lado da porta aberta.")]
        [SerializeField] private Transform wakeGroundPoint;
        [Tooltip("Alvo de olhar heroico na camionete capotada em chamas.")]
        [SerializeField] private Transform burningTruckFocusPoint;
        [Tooltip("BoxCollider físico do Tocus pós-colisão (desligado durante cutscene para não travar a câmera).")]
        [SerializeField] private Collider clearCarCollider;
        [Tooltip("BoxCollider físico da camionete pós-colisão.")]
        [SerializeField] private Collider killerTruckCollider;

        [Header("Trajetória da Direção Noturna")]
        [SerializeField] private float approachStartZ = -152f;
        [SerializeField] private float approachEndZ = -18.5f;
        [SerializeField] private float impactZ = -1.2f;
        [SerializeField] private float laneCenterX = 1.65f;
        [SerializeField] private float cruiseSpeed = 10.6f;
        [SerializeField] private Vector2 freeLookYawLimits = new Vector2(-42f, 42f);
        [SerializeField] private Vector2 freeLookPitchLimits = new Vector2(-18f, 18f);
        [SerializeField] private float lookSensitivity = 0.085f;

        [Header("Poses Pós-Colisão")]
        [SerializeField] private Vector3 clearWreckPos = new Vector3(3.65f, 0.02f, 3.60f);
        [SerializeField] private Vector3 clearWreckEuler = new Vector3(1.5f, 72f, -3.5f);
        [SerializeField] private Vector3 killerWreckPos = new Vector3(0.60f, 1.32f, 19.20f);
        [SerializeField] private Vector3 killerWreckEuler = new Vector3(4.5f, 204f, 180f);

        [Header("Áudio da Colisão (ElevenLabs / Reais)")]
        [SerializeField] private AudioClip tireScreechApproachClip;
        [SerializeField] private AudioClip carCrashSideImpactClip;
        [SerializeField] private AudioClip carCrashHeavyChassisClip;
        [SerializeField] private AudioClip glassShatterInteriorClip;
        [SerializeField] private AudioClip metalSkidRolloverClip;
        [SerializeField] private AudioClip hornStuckClip;
        [SerializeField] private AudioClip doorCreakHookClip;

        public Transform WakeGroundPoint => wakeGroundPoint;
        public Transform BurningTruckFocusPoint => burningTruckFocusPoint;
        public Transform KillerTruckRoot => killerTruckRoot;
        public Vector3 KillerWreckWorldPosition => killerTruckRoot != null ? killerTruckRoot.position : killerWreckPos;

        private Transform steeringPivot;
        private Mesh stationaryCabin;
        private Mesh movableWheel;
        private SkinnedMeshRenderer leftSkin;
        private SkinnedMeshRenderer rightSkin;
        private DrivingArm leftArm;
        private DrivingArm rightArm;
        private DriverSeatBelt seatBelt;
        private Renderer[] clearAllWindows;

        private AudioSource clearOneShotSource;
        private AudioSource impactMasterSource;
        private AudioSource killer3DSource;

        private PlayerController seatedPlayer;
        private Camera seatedCam;
        private float savedNearClip = 0.08f;
        private float savedFov = 60f;
        private float lookYaw;
        private float lookPitch;
        private float targetLookYaw;
        private float targetLookPitch;
        private float poseTime;
        private float wiperTime;
        private bool wipersActive;
        private bool handsOnWheel = true;
        private Quaternion steeringRot = Quaternion.identity;
        private Quaternion wiperLeftRestRot;
        private Quaternion wiperRightRestRot;
        private bool wiperRestCaptured;
        private Vector3[] debrisStartLocalPos;
        private Vector3[] debrisVelWorld;
        private Vector3[] debrisSpinDeg;
        private bool debrisLaunched;

        private bool prepared;
        private bool doorCreaked;
        private Quaternion creakDoorClosedRot;
        private MaterialPropertyBlock amberLensProps;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            PrepareRig();
        }

        private void OnDestroy()
        {
            if (stationaryCabin != null) Destroy(stationaryCabin);
            if (movableWheel != null) Destroy(movableWheel);
            RestoreSeatedCameraClip();
        }

        private void Update()
        {
            UpdateIntersectionBeacon();
            if (wipersActive)
            {
                wiperTime += Time.deltaTime;
                ApplyWiperSweep(wiperTime);
            }
        }

        private void PrepareRig()
        {
            if (prepared) return;
            prepared = true;
            amberLensProps = new MaterialPropertyBlock();

            if (clearCarRoot != null)
            {
                if (clearCabin != null && steeringFinish != null)
                    steeringPivot = EscapeCar.SplitSteeringWheel(clearCarRoot, clearCabin, steeringFinish, out stationaryCabin, out movableWheel);

                if (clearLeftHand != null && clearRightHand != null)
                {
                    leftSkin = clearLeftHand.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    rightSkin = clearRightHand.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (leftSkin != null) leftArm = new DrivingArm(leftSkin.transform);
                    if (rightSkin != null) rightArm = new DrivingArm(rightSkin.transform);
                }

                if (clearDoorHinge != null && clearDoorLeaf != null)
                {
                    clearDoorLeaf.SetParent(clearDoorHinge, true);
                    if (clearDoorGlass != null) clearDoorGlass.SetParent(clearDoorHinge, true);
                }

                if (clearSeatBeltModel != null)
                {
                    var beltSrcGo = new GameObject("BeltSilent");
                    beltSrcGo.transform.SetParent(clearCarRoot, false);
                    var beltSrc = beltSrcGo.AddComponent<AudioSource>();
                    beltSrc.playOnAwake = false;
                    seatBelt = new DriverSeatBelt(clearSeatBeltModel, clearCarRoot, beltSrc, null, null);
                }

                clearAllWindows = System.Array.FindAll(clearCarRoot.GetComponentsInChildren<Renderer>(true), r => r.name.Contains("Win_"));

                if (!wiperRestCaptured)
                {
                    if (clearWiperLeft != null) wiperLeftRestRot = clearWiperLeft.localRotation;
                    if (clearWiperRight != null) wiperRightRestRot = clearWiperRight.localRotation;
                    wiperRestCaptured = true;
                }

                var cSrcGo = new GameObject("ClearCarCrashAudio");
                cSrcGo.transform.SetParent(clearCarRoot, false);
                clearOneShotSource = cSrcGo.AddComponent<AudioSource>();
                clearOneShotSource.playOnAwake = false;
                clearOneShotSource.spatialBlend = 0f;
                clearOneShotSource.dopplerLevel = 0f;

                // Canal dedicado em largura total (sem passa-baixa/Doppler!) para o impacto T-bone, vidro temperado e capotamento
                var mSrcGo = new GameObject("ImpactMasterAudio");
                mSrcGo.transform.SetParent(clearCarRoot, false);
                impactMasterSource = mSrcGo.AddComponent<AudioSource>();
                impactMasterSource.playOnAwake = false;
                impactMasterSource.spatialBlend = 0f;
                impactMasterSource.dopplerLevel = 0f;
                impactMasterSource.bypassListenerEffects = true;
            }

            if (killerTruckRoot != null)
            {
                var kSrcGo = new GameObject("KillerTruckAudio");
                kSrcGo.transform.SetParent(killerTruckRoot, false);
                killer3DSource = kSrcGo.AddComponent<AudioSource>();
                killer3DSource.playOnAwake = false;
                killer3DSource.spatialBlend = 0.55f;
                killer3DSource.rolloffMode = AudioRolloffMode.Logarithmic;
                killer3DSource.minDistance = 5f;
                killer3DSource.maxDistance = 58f;
                // Doppler desligado (0f): evita distorção sintética de pitch quando a camionete acelera/gira via script
                killer3DSource.dopplerLevel = 0f;
            }

            if (killerCreakDoorPivot != null)
                creakDoorClosedRot = killerCreakDoorPivot.localRotation;
        }

        // ------------------------------------------------------------------ Trajetória geométrica da rua

        /// <summary>Curva suave da rua noturna (em X em função de Z) — idêntica no runtime e no Act7SceneSetup!</summary>
        public static float SampleStreetCenterX(float z)
        {
            // Curva urbana suave antes de alinhar na reta da esquina do cruzamento (Z >= -42 m fica reto)
            if (z >= -42f) return 0f;
            float u = Mathf.Clamp01((-42f - z) / 140f);
            return 4.8f * Mathf.Sin(u * Mathf.PI) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 2.2f));
        }

        public static float SampleStreetSlopeDxDz(float z)
        {
            const float eps = 0.35f;
            return (SampleStreetCenterX(z + eps) - SampleStreetCenterX(z - eps)) / (2f * eps);
        }

        public Vector3 SampleClearDrivePosition(float z)
        {
            float cx = SampleStreetCenterX(z);
            float slope = SampleStreetSlopeDxDz(z);
            Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            return new Vector3(cx, 0.01f, z) + right * laneCenterX;
        }

        public Quaternion SampleClearDriveRotation(float z, out float curvature)
        {
            const float dz = 0.6f;
            float s0 = SampleStreetSlopeDxDz(z - dz);
            float s1 = SampleStreetSlopeDxDz(z + dz);
            float s = 0.5f * (s0 + s1);
            curvature = (s1 - s0) / (2f * dz);
            return Quaternion.LookRotation(new Vector3(s, 0f, 1f).normalized, Vector3.up);
        }

        // ------------------------------------------------------------------ Estados de Cena (Cutscene vs Pós-Colisão)

        /// <summary>Prepara o Tocus intacto, a Clear ao volante e a camionete oculta atrás do muro da esquina esquerda.</summary>
        public void PrepareForNightDrive(PlayerController pc, float startZ)
        {
            PrepareRig();
            doorCreaked = false;
            if (killerCreakDoorPivot != null)
            {
                killerCreakDoorPivot.localRotation = creakDoorClosedRot;
                killerCreakDoorPivot.gameObject.SetActive(false);
            }

            if (postCrashDebrisGroup != null) postCrashDebrisGroup.SetActive(false);
            if (clearCarCollider != null) clearCarCollider.enabled = false;
            if (killerTruckCollider != null) killerTruckCollider.enabled = false;
            if (clearHoodSteam != null) { clearHoodSteam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); clearHoodSteam.gameObject.SetActive(false); }
            if (killerFireFX != null) killerFireFX.SetBurning(false, immediate: true);

            // Restaura porta, vidro do motorista e sobreposições do para-brisa
            if (impactMasterSource != null) { impactMasterSource.Stop(); impactMasterSource.volume = 1f; }
            handsOnWheel = true;
            debrisLaunched = false;
            ResetFlyingDebris();
            if (clearDoorHinge != null) clearDoorHinge.localRotation = Quaternion.identity;
            if (clearDoorGlass != null) clearDoorGlass.gameObject.SetActive(true);
            if (clearRainGlassOverlay != null) clearRainGlassOverlay.SetActive(true);
            if (clearCrackedGlassOverlay != null) clearCrackedGlassOverlay.SetActive(false);
            if (clearDriverShatterOverlay != null) clearDriverShatterOverlay.SetActive(false);
            if (clearGlassHeroChunks != null) { clearGlassHeroChunks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); clearGlassHeroChunks.gameObject.SetActive(false); }
            if (clearImpactDustBurst != null) { clearImpactDustBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); clearImpactDustBurst.gameObject.SetActive(false); }
            if (killerRolloverSmokeTrail != null) { killerRolloverSmokeTrail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); killerRolloverSmokeTrail.gameObject.SetActive(false); }
            if (killerImpactFireball != null) { killerImpactFireball.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); killerImpactFireball.gameObject.SetActive(false); }
            if (killerIgnitionFlashLight != null) { killerIgnitionFlashLight.enabled = false; killerIgnitionFlashLight.intensity = 0f; }

            // Limpadores ligados na chuva noturna
            wiperTime = 0.15f;
            wipersActive = true;
            ApplyWiperSweep(wiperTime);

            // Faróis do Tocus firmes + luz do painel acesa + luz de impacto desligada
            if (clearLeftFlicker != null) clearLeftFlicker.enabled = false;
            SetHeadlight(clearHeadlightLeft, clearLensLeft, true, 880f);
            SetHeadlight(clearHeadlightRight, clearLensRight, true, 880f);
            if (clearDashLight != null) clearDashLight.enabled = true;
            if (clearCabinWashLight != null) { clearCabinWashLight.enabled = true; clearCabinWashLight.intensity = 0.04f; }
            if (clearLeftImpactLight != null) { clearLeftImpactLight.enabled = false; clearLeftImpactLight.intensity = 0f; }

            // Posiciona o Tocus na rua
            if (clearCarRoot != null)
            {
                Vector3 pos = SampleClearDrivePosition(startZ);
                Quaternion rot = SampleClearDriveRotation(startZ, out _);
                clearCarRoot.SetPositionAndRotation(pos, rot);
            }

            // Esconde a camionete do killer na rua transversal à esquerda (ponto cego atrás do muro)
            if (killerTruckRoot != null)
            {
                killerTruckRoot.SetPositionAndRotation(new Vector3(-26.5f, 0.01f, impactZ), Quaternion.Euler(0f, 90f, 0f));
                SetKillerHighBeams(false, 0f);
            }

            SeatClearInCar(pc);
        }

        /// <summary>Aplica o estado pós-colisão (chamado no blackout ou em pulos de debug para Beats 3 e 4).</summary>
        public void ApplyPostCrashState(PlayerController pc)
        {
            PrepareRig();
            wipersActive = false;
            UnseatClearFromCar(pc);

            if (postCrashDebrisGroup != null) postCrashDebrisGroup.SetActive(true);
            if (clearCarCollider != null) clearCarCollider.enabled = true;
            if (killerTruckCollider != null) killerTruckCollider.enabled = true;

            // Tocus enviesado contra o meio-fio direito, porta esquerda arrebentada, vidro estilhaçado, limpadores travados tortos
            if (clearCarRoot != null)
                clearCarRoot.SetPositionAndRotation(clearWreckPos, Quaternion.Euler(clearWreckEuler));
            if (clearDoorHinge != null)
                clearDoorHinge.localRotation = Quaternion.Euler(5f, 66f, -4f);
            if (clearDoorGlass != null)
                clearDoorGlass.gameObject.SetActive(false);
            if (clearRainGlassOverlay != null)
                clearRainGlassOverlay.SetActive(false);
            if (clearCrackedGlassOverlay != null)
                clearCrackedGlassOverlay.SetActive(false);
            if (clearDriverShatterOverlay != null)
                clearDriverShatterOverlay.SetActive(false);
            ResetFlyingDebris();
            if (killerRolloverSmokeTrail != null) { killerRolloverSmokeTrail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); killerRolloverSmokeTrail.gameObject.SetActive(false); }
            if (killerImpactFireball != null) { killerImpactFireball.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); killerImpactFireball.gameObject.SetActive(false); }
            if (killerIgnitionFlashLight != null) { killerIgnitionFlashLight.enabled = false; killerIgnitionFlashLight.intensity = 0f; }
            JamWipers();

            if (clearAllWindows != null)
            {
                foreach (var w in clearAllWindows)
                {
                    if (w == null) continue;
                    bool isDriverGlass = clearDoorGlass != null && (w.transform == clearDoorGlass || w.transform.IsChildOf(clearDoorGlass));
                    w.enabled = !isDriverGlass;
                }
            }

            // Farol direito apagado; farol esquerdo piscando em curto-circuito
            SetHeadlight(clearHeadlightRight, clearLensRight, false, 0f);
            SetHeadlight(clearHeadlightLeft, clearLensLeft, true, 480f);
            if (clearLeftFlicker != null) clearLeftFlicker.enabled = true;
            if (clearDashLight != null) clearDashLight.enabled = false;
            if (clearCabinWashLight != null) clearCabinWashLight.enabled = false;
            if (clearLeftImpactLight != null) clearLeftImpactLight.enabled = false;

            if (clearHoodSteam != null)
            {
                clearHoodSteam.gameObject.SetActive(true);
                clearHoodSteam.Clear(true);
                clearHoodSteam.Simulate(2.5f, true, true);
                clearHoodSteam.Play(true);
            }

            // Camionete do Lenin capotada, inclinada realisticamente sobre teto e capô esmagado em chamas
            if (killerTruckRoot != null)
            {
                killerTruckRoot.SetPositionAndRotation(killerWreckPos, Quaternion.Euler(killerWreckEuler));
                SetKillerHighBeams(false, 0f);
            }
            if (killerFireFX != null)
                killerFireFX.SetBurning(true, immediate: true, resetWheelSpin: true);

            if (killerCreakDoorPivot != null)
            {
                killerCreakDoorPivot.gameObject.SetActive(true);
                killerCreakDoorPivot.localRotation = doorCreaked ? creakDoorClosedRot * Quaternion.Euler(6f, 48f, 12f) : creakDoorClosedRot;
            }
        }

        // ------------------------------------------------------------------ Beat 1: Direção Noturna Controlada

        public IEnumerator PlayNightDrive(PlayerController pc, System.Action<float> onElapsedCallback = null)
        {
            PrepareForNightDrive(pc, approachStartZ);

            float z = approachStartZ;
            float elapsed = 0f;
            lookYaw = targetLookYaw = 0f;
            lookPitch = targetLookPitch = 0f;

            while (z < approachEndZ)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                // Leve desaceleração natural ao enxergar o semáforo amarelo piscante no cruzamento adiante
                float approachT = Mathf.InverseLerp(approachEndZ - 28f, approachEndZ, z);
                float speed = Mathf.Lerp(cruiseSpeed, cruiseSpeed * 0.85f, approachT);
                float decelPitch = Mathf.Lerp(0f, 0.75f, approachT);
                z += speed * dt;

                UpdateClearCarPose(z, dt, allowFreeLook: true, yawOverride: null, pitchOverride: null,
                    extraWheelDeg: 0f, extraBodyPitch: decelPitch, leftHandDefensive01: 0f,
                    shakeOffset: Vector3.zero, shakeEuler: Vector3.zero);
                UpdatePassingStreetlightWash();

                onElapsedCallback?.Invoke(elapsed);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ Beat 2: Emboscada na Esquina e Colisão Lateral Esquerda

        public IEnumerator PlaySideImpact(PlayerController pc, Act7ConcussionFX concussion, System.Action onCutMusic, System.Action onImpact = null)
        {
            if (seatedPlayer != pc)
                PrepareForNightDrive(pc, approachEndZ);

            float z = clearCarRoot != null ? Mathf.Min(clearCarRoot.position.z, approachEndZ) : approachEndZ;
            if (z < approachEndZ - 8f) z = approachEndZ;

            // Fase A (1,62 s): faróis altos e cones volumétricos da camionete varrem o cruzamento a partir do muro cego;
            // Clear percebe, corta a música, pisa fundo no freio e dá golpe de volante para a direita no desespero!
            float distToImpact = Mathf.Max(4f, impactZ - z);
            float leadDuration = 1.62f;
            float baseSpeed = distToImpact / leadDuration;
            float elapsed = 0f;
            bool screechPlayed = false;
            bool lookPulled = false;

            Vector3 killerStartPos = new Vector3(-26.5f, 0.01f, impactZ);
            // Porta esquerda do Tocus fica em x ≈ +0,75 m; pivô do CarPickup em -1,95 m enquadra grade, faróis e para-brisa pela janela sem atravessar a câmera!
            Vector3 killerImpactPos = new Vector3(-1.95f, 0.01f, impactZ);

            SetKillerHighBeams(true, 3400f);

            while (elapsed < leadDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / leadDuration);
                float timeLeft = leadDuration - elapsed;

                // Desaceleração brusca nos últimos 0,65 s (Clear cravando o pé no freio!)
                float brake01 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.08f, timeLeft));
                float speedMul = Mathf.Lerp(1.06f, 0.74f, brake01);
                z = Mathf.Min(impactZ, z + baseSpeed * speedMul * dt);

                // Camionete acelera brutalmente rompendo a esquina cega à esquerda
                if (killerTruckRoot != null)
                {
                    float ku = Mathf.Pow(u, 1.48f);
                    Vector3 kp = Vector3.Lerp(killerStartPos, killerImpactPos, ku);
                    float bounce = Mathf.Sin(elapsed * 25f) * 0.028f * ku;
                    killerTruckRoot.SetPositionAndRotation(kp + Vector3.up * bounce, Quaternion.Euler(-1.4f * ku, 90f, 0f));
                }

                if (!screechPlayed && timeLeft <= 1.45f)
                {
                    screechPlayed = true;
                    PlayKiller3D(tireScreechApproachClip, 0.96f);
                }

                // Clarão crescente dos faróis altos invadindo a cabine da Clear pela janela esquerda!
                // Desliga os cones volumétricos de perto (timeLeft <= 0,34 s) para nunca recortar polígonos na lente!
                if (timeLeft <= 0.34f && killerVolumetricBeams != null)
                {
                    for (int i = 0; i < killerVolumetricBeams.Length; i++)
                        if (killerVolumetricBeams[i] != null && killerVolumetricBeams[i].activeSelf)
                            killerVolumetricBeams[i].SetActive(false);
                }

                float glare01 = Mathf.Pow(Mathf.InverseLerp(0.95f, 0.0f, timeLeft), 1.55f);
                concussion?.SetHeadlightGlare(glare01);
                if (clearLeftImpactLight != null)
                {
                    clearLeftImpactLight.enabled = glare01 > 0.01f;
                    clearLeftImpactLight.color = new Color(1f, 0.95f, 0.84f);
                    clearLeftImpactLight.intensity = glare01 * 5.2f;
                }

                // T - 0,72 s: música corta seca, mouse trava, cabeça puxa para os faróis altos e Clear tenta jogar o volante p/ direita!
                float? forcedYaw = null;
                float? forcedPitch = null;
                float panicWheelDeg = 0f;
                float brakeDivePitch = 0f;
                float leftHandDefense = 0f;
                Vector3 tensionJitter = Vector3.zero;

                if (timeLeft <= 0.72f)
                {
                    if (!lookPulled)
                    {
                        lookPulled = true;
                        onCutMusic?.Invoke();
                    }
                    float pullU = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.06f, timeLeft));
                    forcedYaw = Mathf.Lerp(lookYaw, -76f, pullU);
                    forcedPitch = Mathf.Lerp(lookPitch, -3.5f, pullU);
                    panicWheelDeg = Mathf.SmoothStep(0f, 74f, Mathf.InverseLerp(0.62f, 0.04f, timeLeft));
                    brakeDivePitch = 3.2f * brake01;
                    leftHandDefense = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.0f, timeLeft));

                    if (seatedCam != null)
                        seatedCam.fieldOfView = Mathf.Lerp(savedFov, 45f, pullU);

                    // Leve tremor de adrenalina + freio ABS antes do choque
                    float absShake = brake01 * 0.011f;
                    tensionJitter = new Vector3(
                        (Mathf.PerlinNoise(elapsed * 44f, 1.1f) - 0.5f) * absShake,
                        (Mathf.PerlinNoise(3.3f, elapsed * 44f) - 0.5f) * absShake,
                        0f);
                }

                UpdateClearCarPose(z, dt, allowFreeLook: !lookPulled, yawOverride: forcedYaw, pitchOverride: forcedPitch,
                    extraWheelDeg: panicWheelDeg, extraBodyPitch: brakeDivePitch, leftHandDefensive01: leftHandDefense,
                    shakeOffset: tensionJitter, shakeEuler: Vector3.zero);
                UpdatePassingStreetlightWash();
                yield return null;
            }

            // ============ T = 0,00 s: IMPACTO T-BONE REALISTA E VISCERAL ============
            wipersActive = false;
            handsOnWheel = false;
            JamWipers();
            onImpact?.Invoke();
            // Corta eventual resto do chiado de pneu no instante exato da batida para abrir espaço limpo para a explosão metálica
            if (killer3DSource != null && killer3DSource.isPlaying) killer3DSource.Stop();
            if (impactMasterSource != null) impactMasterSource.volume = 1f;
            PlayImpactMaster(carCrashSideImpactClip, 0.86f);
            PlayImpactMaster(carCrashHeavyChassisClip, 0.72f);
            PlayImpactMaster(glassShatterInteriorClip, 0.64f);

            if (clearDoorGlass != null) clearDoorGlass.gameObject.SetActive(false);
            if (clearRainGlassOverlay != null) clearRainGlassOverlay.SetActive(false);
            if (clearCrackedGlassOverlay != null) clearCrackedGlassOverlay.SetActive(true);
            // Sem overlay cartunesco de teia na janela lateral (vidro lateral temperado estilhaça instantaneamente em micro-cristais!)
            if (clearDriverShatterOverlay != null) clearDriverShatterOverlay.SetActive(false);
            if (clearDoorHinge != null) clearDoorHinge.localRotation = Quaternion.Euler(3.0f, -10.5f, 6.5f);

            // Farol esquerdo estoura no choque; apenas o SpotLight direito (sem cone/flare duro) sobrevive varrendo a rua no giro!
            SetKillerHighBeams(false, 0f);
            if (killerHighBeams != null && killerHighBeams.Length > 1 && killerHighBeams[1] != null)
            {
                killerHighBeams[1].enabled = true;
                killerHighBeams[1].intensity = 2800f;
            }
            if (killerHeadlightLenses != null && killerHeadlightLenses.Length > 1 && killerHeadlightLenses[1] != null)
                killerHeadlightLenses[1].gameObject.SetActive(true);

            if (clearLeftImpactLight != null)
            {
                clearLeftImpactLight.enabled = true;
                clearLeftImpactLight.color = new Color(1f, 0.56f, 0.16f);
                clearLeftImpactLight.intensity = 10.5f;
            }

            // Dispara vidro temperado fino (380+ micro-estilhaços), fagulhas finas incandescentes, vapor/poeira e fumaça!
            TriggerPS(clearGlassShatterBurst);
            TriggerPS(clearGlassHeroChunks);
            TriggerPS(clearImpactSparksBurst);
            TriggerPS(clearImpactDustBurst);
            TriggerPS(killerRolloverSmokeTrail);

            if (concussion != null)
            {
                concussion.SetHeadlightGlare(0.28f);
                concussion.TriggerImpactFlash(0.42f, 0.02f, 0.09f);
                concussion.TriggerImpactOpticalShock(0.88f, 0.36f, -0.26f, 1.15f);
                // Sem abafamento (muffle = 0) durante a batida! O impacto e estilhaços soam em espectro total; o abafamento entra só no desmaio
                concussion.SetConcussionLevel(0.32f, 0.0f);
                // Reflexo humano real: pálpebras piscam fechando no susto quando o vidro estoura no rosto!
                concussion.AnimateLids(0f, 0.80f, 0.065f, heavyDrop: true);
            }

            // Inércia T-bone real: carro acelerado p/ direita (+X) -> cabeça da Clear chicoteia primeiro p/ ESQUERDA (-X) contra a janela!
            PoseSeatedHead(0.016f, allowFreeLook: false, yawOverride: -76f, pitchOverride: -2f,
                leftHandDefensive01: 1f, shakeOffset: new Vector3(-0.048f, -0.012f, -0.022f), shakeEuler: new Vector3(4f, -6f, -18f));

            // Hit-stop curto e seco de 45 ms (impacto brutal, sem sensação de congelamento artificial)
            yield return new WaitForSeconds(0.045f);

            // ============ T + 0,045 s → 1,22 s: RODOPIO RÁPIDO + CAPOTAMENTO PESADO RENTE AO ASFALTO + FAÍSCAS + IGNIÇÃO ============
            Vector3 clearHitPos = clearCarRoot != null ? clearCarRoot.position : SampleClearDrivePosition(impactZ);
            Quaternion clearHitRot = clearCarRoot != null ? clearCarRoot.rotation : Quaternion.identity;
            Quaternion clearSpinEndRot = Quaternion.Euler(clearWreckEuler);

            Vector3 killerHitPos = killerTruckRoot != null ? killerTruckRoot.position : killerImpactPos;
            Vector3 killerMidPos = new Vector3(1.95f, 0.01f, 8.8f);
            bool lidsReopened = false;
            bool rolloverSoundPlayed = false;
            bool roofScrapeStarted = false;
            bool fireballIgnited = false;

            const float spinDuration = 1.18f;
            for (float t = 0f; t < spinDuration; t += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                float u = Mathf.Clamp01(t / spinDuration);
                float easeOut = 1f - Mathf.Pow(1f - u, 2.3f);

                // Após o reflexo de 65 ms de olhos semicerrados no estilhaço, Clear reabre os olhos vendo a camionete capotar!
                if (!lidsReopened && t >= 0.055f)
                {
                    lidsReopened = true;
                    concussion?.AnimateLids(0.80f, 0.08f, 0.14f, heavyDrop: false);
                }

                // Som pesado de capotamento/raspagem metálica no asfalto entra limpo assim que a camionete gira para o teto
                if (!rolloverSoundPlayed && u >= 0.14f)
                {
                    rolloverSoundPlayed = true;
                    PlayImpactMaster(metalSkidRolloverClip, 0.84f);
                }

                // Luz quente de fagulhas na cabine decai rápido
                if (clearLeftImpactLight != null)
                {
                    float flk = Mathf.PerlinNoise(t * 48f, 4.7f);
                    clearLeftImpactLight.intensity = Mathf.Lerp(9.5f, 0f, Mathf.Pow(u, 0.58f)) * (0.45f + 0.55f * flk);
                }

                // 1. Tocus desliza rápido e pesado (+72°) tombando sobre a suspensão direita (-18°) até bater seco no meio-fio em u=0,78!
                if (clearCarRoot != null)
                {
                    float slideU = Mathf.Clamp01(u / 0.78f);
                    float slideEase = 1f - Mathf.Pow(1f - slideU, 2.0f);
                    Vector3 pos = Vector3.Lerp(clearHitPos, clearWreckPos, slideEase);

                    float impactHeaveY = u < 0.36f ? Mathf.Sin((u / 0.36f) * Mathf.PI) * 0.16f : 0f;
                    float curbJoltU = Mathf.InverseLerp(0.76f, 0.96f, u);
                    float curbBounceY = curbJoltU > 0f && curbJoltU < 1f ? Mathf.Sin(curbJoltU * Mathf.PI) * 0.11f : 0f;

                    float impactRoll = u < 0.44f ? -18f * Mathf.Sin((u / 0.44f) * Mathf.PI) : 0f;
                    float curbRoll = curbJoltU > 0f && curbJoltU < 1f ? 12f * Mathf.Sin(curbJoltU * Mathf.PI) : 0f;
                    float impactPitch = Mathf.Sin(u * Mathf.PI * 1.35f) * 6.0f * (1f - u * 0.65f);

                    Quaternion rot = Quaternion.Slerp(clearHitRot, clearSpinEndRot, slideEase)
                        * Quaternion.Euler(impactPitch, 0f, impactRoll + curbRoll);
                    clearCarRoot.SetPositionAndRotation(pos + Vector3.up * (impactHeaveY + curbBounceY), rot);
                }

                // 2. Camionete PESADA rente ao asfalto (airY <= 0,36 m — NUNCA flutua 1,5 m mostrando o fundo liso!):
                // desvia em diagonal, tomba de lado tropeçando no asfalto, raspa o teto numa chuva de fagulhas laranja e pega fogo!
                if (killerTruckRoot != null)
                {
                    Vector3 kp;
                    if (u < 0.40f)
                        kp = Vector3.Lerp(killerHitPos, killerMidPos, Mathf.Pow(u / 0.40f, 0.85f));
                    else
                        kp = Vector3.Lerp(killerMidPos, killerWreckPos, 1f - Mathf.Pow(1f - (u - 0.40f) / 0.60f, 1.80f));

                    // Peso real de 2 toneladas: pequeno salto baixo ao tombar de lado (max 0,36 m) + quique seco no teto!
                    float airY;
                    if (u < 0.48f)
                    {
                        float p = u / 0.48f;
                        airY = 4f * p * (1f - p) * 0.36f;
                    }
                    else if (u < 0.72f)
                    {
                        float b = (u - 0.48f) / 0.24f;
                        airY = 4f * b * (1f - b) * 0.12f;
                    }
                    else
                    {
                        airY = 0f;
                    }

                    kp.y = Mathf.Lerp(0.01f, killerWreckPos.y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.52f, u))) + airY;

                    // Giro pesado sobre a lateral até apoiar de teto no asfalto
                    float rollU = Mathf.Clamp01(Mathf.InverseLerp(0.08f, 0.58f, u));
                    float rollDeg = Mathf.Lerp(0f, killerWreckEuler.z, Mathf.SmoothStep(0f, 1f, rollU))
                                    + (u >= 0.48f && u < 0.74f ? Mathf.Sin(((u - 0.48f) / 0.26f) * Mathf.PI) * -9f : 0f);
                    float yawDeg = Mathf.Lerp(90f, killerWreckEuler.y, Mathf.SmoothStep(0f, 1f, u));
                    float pitchDeg = Mathf.Lerp(0f, killerWreckEuler.x, u) + (u < 0.48f ? Mathf.Sin((u / 0.48f) * Mathf.PI) * 10f : 0f);
                    killerTruckRoot.SetPositionAndRotation(kp, Quaternion.Euler(pitchDeg, yawDeg, rollDeg));

                    // Farol direito sobrevivente pisca e varre o asfalto/muros durante o tombamento lateral
                    if (!roofScrapeStarted && killerHighBeams != null && killerHighBeams.Length > 1 && killerHighBeams[1] != null)
                    {
                        float flicker = Mathf.PerlinNoise(t * 32f, 9.1f) > 0.22f ? 1f : 0.12f;
                        killerHighBeams[1].intensity = 2800f * flicker;
                    }

                    // u = 0,46: teto/capô raspa forte no asfalto -> apaga último farol + jorra chuva fina e contínua de fagulhas incandescentes!
                    if (!roofScrapeStarted && u >= 0.46f)
                    {
                        roofScrapeStarted = true;
                        SetKillerHighBeams(false, 0f);
                        TriggerPS(killerRolloverSparks);
                    }

                    // u = 0,56: ignição do incêndio no motor esmagado enquanto desliza de cabeça para baixo!
                    if (!fireballIgnited && u >= 0.56f)
                    {
                        fireballIgnited = true;
                        TriggerPS(killerImpactFireball);
                        if (killerFireFX != null)
                            killerFireFX.SetBurning(true, immediate: false, resetWheelSpin: true);
                    }
                }

                // Clarão laranja dinâmico do atrito de metal e ignição iluminando os prédios e o asfalto molhado!
                if (killerIgnitionFlashLight != null && roofScrapeStarted)
                {
                    float peak = fireballIgnited
                        ? Mathf.Lerp(62f, 22f, Mathf.InverseLerp(0.56f, 1.0f, u))
                        : 26f;
                    float flicker = 0.70f + 0.30f * Mathf.PerlinNoise(t * 42f, 2.7f);
                    killerIgnitionFlashLight.enabled = true;
                    killerIgnitionFlashLight.intensity = peak * flicker;
                }

                // 3. Chicote físico real: cabeça jogada à esquerda (-X/-18°), rebote violento do cinto à direita (+X/+20°), e pancada no meio-fio!
                float decay = Mathf.Exp(-1.55f * u);
                float freq = 46f;
                float whiplashX = u < 0.26f
                    ? Mathf.Lerp(-0.048f, 0.058f, Mathf.SmoothStep(0f, 1f, u / 0.26f))
                    : Mathf.Lerp(0.058f, 0f, Mathf.Clamp01((u - 0.26f) / 0.36f));
                float curbSpike = (u > 0.74f && u < 0.94f) ? Mathf.Sin(((u - 0.74f) / 0.20f) * Mathf.PI) : 0f;

                Vector3 shakePos = new Vector3(
                    whiplashX + (Mathf.PerlinNoise(t * freq, 1.3f) - 0.5f) * (0.044f * decay + 0.042f * curbSpike),
                    0.018f * decay + curbSpike * 0.032f + (Mathf.PerlinNoise(2.7f, t * freq) - 0.5f) * (0.036f * decay + 0.030f * curbSpike),
                    -0.028f * decay + (Mathf.PerlinNoise(t * freq, 7.1f) - 0.5f) * (0.032f * decay));

                float whipSlump = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.74f, 1.0f, u));
                float whiplashRoll = u < 0.26f
                    ? Mathf.Lerp(-18f, 22f, Mathf.SmoothStep(0f, 1f, u / 0.26f))
                    : Mathf.Lerp(22f, 0f, Mathf.Clamp01((u - 0.26f) / 0.36f));

                Vector3 shakeRot = new Vector3(
                    (Mathf.PerlinNoise(t * 36f, 11.4f) - 0.5f) * (18f * decay + 18f * curbSpike) + 18f * whipSlump,
                    (Mathf.PerlinNoise(15.2f, t * 36f) - 0.5f) * (20f * decay + 14f * curbSpike),
                    whiplashRoll + curbSpike * -16f + 40f * whipSlump);

                if (seatedCam != null)
                    seatedCam.fieldOfView = Mathf.Lerp(45f, savedFov + 6f, easeOut);

                // Acompanha a camionete tombando, soltando fagulhas e pegando fogo na avenida (-76° → -54° → -38°)
                float trackYaw = u < 0.42f
                    ? Mathf.Lerp(-76f, -54f, Mathf.SmoothStep(0f, 1f, u / 0.42f))
                    : Mathf.Lerp(-54f, -38f, Mathf.SmoothStep(0f, 1f, (u - 0.42f) / 0.58f));

                if (concussion != null)
                    concussion.SetHeadlightGlare(Mathf.Lerp(0.28f, 0f, Mathf.Clamp01(u * 3.0f)));

                PoseSeatedHead(dt, allowFreeLook: false, yawOverride: trackYaw, pitchOverride: Mathf.Lerp(-2f, 12f, whipSlump),
                    leftHandDefensive01: Mathf.Lerp(1f, 0.20f, u), shakeOffset: shakePos, shakeEuler: shakeRot);

                if (concussion != null)
                {
                    // Abafamento entra só na perda de consciência final (u >= 0,72), preservando o impacto e capotamento 100% nítidos!
                    float lateMuffle = Mathf.SmoothStep(0f, 0.92f, Mathf.InverseLerp(0.72f, 1.0f, u));
                    concussion.SetConcussionLevel(Mathf.Lerp(0.32f, 0.96f, u), lateMuffle);
                }

                yield return null;
            }

            // ============ T + 1,22 s: CORTE SECO PARA O PRETO ============
            if (clearLeftImpactLight != null) clearLeftImpactLight.enabled = false;
            if (clearDriverShatterOverlay != null) clearDriverShatterOverlay.SetActive(false);
            if (killerIgnitionFlashLight != null) { killerIgnitionFlashLight.enabled = false; killerIgnitionFlashLight.intensity = 0f; }
            if (concussion != null)
            {
                concussion.SetHeadlightGlare(0f);
                concussion.SetLids(0f);
                concussion.SetBlackout(1f);
                concussion.SetConcussionLevel(1f, 0.96f);
            }
            if (seatedCam != null)
                seatedCam.fieldOfView = savedFov;

            // Mergulha rapidamente a cauda do impacto ao cortar para o escuro (deixando o zumbido e o coração tomarem conta)
            if (impactMasterSource != null && impactMasterSource.isPlaying)
                StartCoroutine(FadeOutImpactMasterRoutine(0.60f));

            // Buzina travada ecoando abafada durante o apagão
            PlayClearAudio(hornStuckClip, 0.58f);
        }

        private IEnumerator FadeOutImpactMasterRoutine(float duration)
        {
            if (impactMasterSource == null) yield break;
            float startVol = impactMasterSource.volume;
            float dur = Mathf.Max(0.05f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                if (impactMasterSource == null) yield break;
                float u = Mathf.Clamp01(t / dur);
                impactMasterSource.volume = startVol * Mathf.Pow(1f - u, 2.2f);
                yield return null;
            }
            if (impactMasterSource != null)
            {
                impactMasterSource.Stop();
                impactMasterSource.volume = 1f;
            }
        }

        // ------------------------------------------------------------------ Beat 4: Gancho da Porta Rangendo (Cabine Vazia)

        public Coroutine TriggerWreckDoorCreak()
        {
            return StartCoroutine(DoorCreakRoutine());
        }

        private IEnumerator DoorCreakRoutine()
        {
            if (doorCreaked) yield break;
            doorCreaked = true;

            PlayKiller3D(doorCreakHookClip, 0.96f);
            if (killerRolloverSparks != null)
            {
                killerRolloverSparks.gameObject.SetActive(true);
                killerRolloverSparks.Play(true);
            }

            if (killerCreakDoorPivot == null) yield break;

            Quaternion startRot = creakDoorClosedRot;
            Quaternion midRot = creakDoorClosedRot * Quaternion.Euler(2f, 22f, 5f);
            Quaternion endRot = creakDoorClosedRot * Quaternion.Euler(6f, 52f, 12f);

            // Abre travando em dois estágios com estalo metálico — revela claramente o banco vazio sob a luz das chamas
            for (float t = 0f; t < 1.05f; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / 1.05f);
                float shudder = Mathf.Sin(t * 38f) * 1.4f * (1f - u);
                killerCreakDoorPivot.localRotation = Quaternion.Slerp(startRot, midRot, u) * Quaternion.Euler(0f, shudder, 0f);
                yield return null;
            }
            yield return new WaitForSeconds(0.24f);
            for (float t = 0f; t < 1.30f; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / 1.30f);
                float shudder = Mathf.Sin(t * 28f) * 1.6f * (1f - u);
                killerCreakDoorPivot.localRotation = Quaternion.Slerp(midRot, endRot, u) * Quaternion.Euler(0f, shudder, 0f);
                yield return null;
            }
            killerCreakDoorPivot.localRotation = endRot;
        }

        // ------------------------------------------------------------------ Limpadores, Luzes de Passagem e Semáforo

        private void ApplyWiperSweep(float t)
        {
            if (clearWiperLeft == null && clearWiperRight == null) return;
            const float cycle = 1.48f;
            float phase = Mathf.Repeat(t, cycle) / cycle;
            // Repouso (0..0.38) -> varre subindo rápido (0.38..0.66) -> retorna suavemente (0.66..1.0)
            float sweep01;
            if (phase < 0.38f)
                sweep01 = 0f;
            else if (phase < 0.66f)
                sweep01 = Mathf.SmoothStep(0f, 1f, (phase - 0.38f) / 0.28f);
            else
                sweep01 = 1f - Mathf.SmoothStep(0f, 1f, (phase - 0.66f) / 0.34f);

            float angle = sweep01 * 72f;
            if (clearWiperLeft != null)
                clearWiperLeft.localRotation = wiperLeftRestRot * Quaternion.Euler(0f, 0f, angle);
            if (clearWiperRight != null)
                clearWiperRight.localRotation = wiperRightRestRot * Quaternion.Euler(0f, 0f, angle * 0.94f);
        }

        private void JamWipers()
        {
            if (clearWiperLeft != null)
                clearWiperLeft.localRotation = wiperLeftRestRot * Quaternion.Euler(0f, 0f, 44f);
            if (clearWiperRight != null)
                clearWiperRight.localRotation = wiperRightRestRot * Quaternion.Euler(0f, 0f, 26f);
        }

        private void UpdatePassingStreetlightWash()
        {
            if (clearCabinWashLight == null || clearCarRoot == null || streetLights == null || streetLights.Length == 0)
                return;

            Vector3 carPos = clearCarRoot.position;
            float bestWeight = 0f;
            Color bestColor = new Color(1f, 0.80f, 0.52f);

            for (int i = 0; i < streetLights.Length; i++)
            {
                var l = streetLights[i];
                if (l == null || !l.enabled || l.intensity < 1f) continue;
                Vector3 lp = l.transform.position;
                float dx = lp.x - carPos.x;
                float dz = lp.z - carPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq > 324f) continue; // > 18 m
                float d = Mathf.Sqrt(dSq);
                float w = Mathf.Pow(Mathf.Clamp01(1f - d / 18f), 1.85f) * Mathf.Clamp01(l.intensity / 115f);
                if (w > bestWeight)
                {
                    bestWeight = w;
                    bestColor = l.color;
                }
            }

            clearCabinWashLight.enabled = true;
            clearCabinWashLight.color = bestColor;
            clearCabinWashLight.intensity = 0.035f + bestWeight * 1.45f;
        }

        private void UpdateIntersectionBeacon()
        {
            if (intersectionAmberBeacon == null && intersectionAmberLens == null) return;
            // Semáforo intermitente amarelo das 4h da manhã (pulso suave ~1,15 Hz)
            float wave = Mathf.Sin(Time.time * 4.2f);
            float on01 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.15f, 0.35f, wave));

            if (intersectionAmberBeacon != null)
                intersectionAmberBeacon.intensity = Mathf.Lerp(2f, 68f, on01);

            if (intersectionAmberLens != null && amberLensProps != null)
            {
                intersectionAmberLens.GetPropertyBlock(amberLensProps);
                amberLensProps.SetColor(EmissionColorId, new Color(1f, 0.58f, 0.06f) * Mathf.Lerp(0.15f, 6.5f, on01));
                intersectionAmberLens.SetPropertyBlock(amberLensProps);
            }
        }

        // ------------------------------------------------------------------ Pose da Clear ao Volante

        private void SeatClearInCar(PlayerController pc)
        {
            if (pc == null || clearCarRoot == null || clearSeat == null) return;
            seatedPlayer = pc;

            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.CanMove = false;
            pc.CanLookOverride = false;
            var body = pc.GetComponentInChildren<FirstPersonBody>(true);
            if (body != null) body.gameObject.SetActive(false);

            pc.transform.SetParent(clearCarRoot, true);
            pc.transform.localRotation = Quaternion.identity;
            pc.transform.position = clearSeat.position - clearCarRoot.up * pc.StandEyeHeight;

            var head = pc.CameraHolder;
            head.localPosition = new Vector3(0f, pc.StandEyeHeight, 0f);
            head.localRotation = Quaternion.identity;

            var cam = head.GetComponentInChildren<Camera>(true);
            if (cam != null)
            {
                if (seatedCam != cam)
                {
                    savedNearClip = cam.nearClipPlane;
                    savedFov = cam.fieldOfView;
                }
                seatedCam = cam;
                cam.nearClipPlane = Mathf.Min(savedNearClip, 0.04f);
                cam.fieldOfView = savedFov;
            }

            if (clearAllWindows != null)
                foreach (var w in clearAllWindows) if (w != null) w.enabled = false;

            if (clearLeftHand != null && clearRightHand != null && leftSkin != null && rightSkin != null)
            {
                clearLeftHand.gameObject.SetActive(true);
                clearRightHand.gameObject.SetActive(true);
                leftSkin.SetBlendShapeWeight(EscapeCar.WheelGripShape, 100f);
                rightSkin.SetBlendShapeWeight(EscapeCar.WheelGripShape, 100f);
                leftSkin.SetBlendShapeWeight(EscapeCar.WireReleaseShape, 0f);
                rightSkin.SetBlendShapeWeight(EscapeCar.WireReleaseShape, 0f);
            }

            seatBelt?.SeatDriver();
            PoseSeatedHead(0f, allowFreeLook: false, yawOverride: 0f, pitchOverride: 0f, leftHandDefensive01: 0f,
                shakeOffset: Vector3.zero, shakeEuler: Vector3.zero);
        }

        public void UnseatClearFromCar(PlayerController pc)
        {
            if (clearLeftHand != null) clearLeftHand.gameObject.SetActive(false);
            if (clearRightHand != null) clearRightHand.gameObject.SetActive(false);
            seatBelt?.UnseatDriver();
            RestoreSeatedCameraClip();

            if (pc == null) return;
            if (pc.transform.parent == clearCarRoot)
                pc.transform.SetParent(null, true);
            var body = pc.GetComponentInChildren<FirstPersonBody>(true);
            if (body != null) body.gameObject.SetActive(true);
            seatedPlayer = null;
        }

        private void RestoreSeatedCameraClip()
        {
            if (seatedCam == null) return;
            seatedCam.nearClipPlane = savedNearClip;
            seatedCam.fieldOfView = savedFov;
            seatedCam = null;
        }

        private void UpdateClearCarPose(
            float z,
            float dt,
            bool allowFreeLook,
            float? yawOverride,
            float? pitchOverride,
            float extraWheelDeg,
            float extraBodyPitch,
            float leftHandDefensive01,
            Vector3 shakeOffset,
            Vector3 shakeEuler)
        {
            if (clearCarRoot == null) return;
            Vector3 pos = SampleClearDrivePosition(z);
            Quaternion rot = SampleClearDriveRotation(z, out float curvature);

            // Micro-trepidação realista do asfalto molhado + inclinação suave de suspensão na curva e na frenagem
            float roadBump = Mathf.Sin(z * 1.45f) * 0.0085f + Mathf.Sin(z * 3.9f) * 0.0042f;
            float bodyRoll = Mathf.Clamp(-curvature * 55f - extraWheelDeg * 0.04f, -3.5f, 3.5f);
            Quaternion suspRot = rot * Quaternion.Euler(extraBodyPitch, 0f, bodyRoll);
            clearCarRoot.SetPositionAndRotation(pos + Vector3.up * roadBump, suspRot);

            // Volante acompanha a curva + micro-correções humanas sutis + golpe defensivo antes do choque
            const float wheelbase = 2.6f, steeringRatio = 7.8f;
            float microSteer = (Mathf.PerlinNoise(poseTime * 0.85f, 2.3f) - 0.5f) * 6.5f;
            float wheelDeg = Mathf.Clamp(Mathf.Atan(wheelbase * curvature) * Mathf.Rad2Deg * steeringRatio + microSteer + extraWheelDeg, -78f, 78f);
            steeringRot = Quaternion.AngleAxis(-wheelDeg, EscapeCar.ColumnAxis);
            if (steeringPivot != null)
                steeringPivot.localRotation = steeringRot;

            // Leve inércia lateral da cabeça nas curvas
            Vector3 inertiaOffset = new Vector3(Mathf.Clamp(-curvature * 0.9f, -0.025f, 0.025f), 0f, 0f);
            PoseSeatedHead(dt, allowFreeLook, yawOverride, pitchOverride, leftHandDefensive01, shakeOffset + inertiaOffset, shakeEuler);
        }

        private void PoseSeatedHead(
            float dt,
            bool allowFreeLook,
            float? yawOverride,
            float? pitchOverride,
            float leftHandDefensive01,
            Vector3 shakeOffset,
            Vector3 shakeEuler)
        {
            if (seatedPlayer == null || clearCarRoot == null || clearSeat == null) return;

            if (allowFreeLook && Time.timeScale > 0f && !TheDelivery.UI.PauseMenu.IsPaused)
            {
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    targetLookYaw = Mathf.Clamp(targetLookYaw + d.x * lookSensitivity, freeLookYawLimits.x, freeLookYawLimits.y);
                    targetLookPitch = Mathf.Clamp(targetLookPitch - d.y * lookSensitivity, freeLookPitchLimits.x, freeLookPitchLimits.y);
                }
                var pad = Gamepad.current;
                if (pad != null)
                {
                    Vector2 r = pad.rightStick.ReadValue();
                    targetLookYaw = Mathf.Clamp(targetLookYaw + r.x * 110f * dt, freeLookYawLimits.x, freeLookYawLimits.y);
                    targetLookPitch = Mathf.Clamp(targetLookPitch - r.y * 80f * dt, freeLookPitchLimits.x, freeLookPitchLimits.y);
                }
                float smooth = 1f - Mathf.Exp(-11f * dt);
                lookYaw = Mathf.Lerp(lookYaw, targetLookYaw, smooth);
                lookPitch = Mathf.Lerp(lookPitch, targetLookPitch, smooth);
            }
            else
            {
                if (yawOverride.HasValue)
                {
                    lookYaw = yawOverride.Value;
                    targetLookYaw = lookYaw;
                }
                if (pitchOverride.HasValue)
                {
                    lookPitch = pitchOverride.Value;
                    targetLookPitch = lookPitch;
                }
                else
                {
                    lookPitch = Mathf.Lerp(lookPitch, 0f, Mathf.Clamp01(dt * 8f));
                }
            }

            seatedPlayer.transform.SetPositionAndRotation(
                clearSeat.position - clearCarRoot.up * seatedPlayer.StandEyeHeight,
                clearCarRoot.rotation);

            poseTime += dt;
            float breath = Mathf.Sin(poseTime * 1.85f);
            float microSway = (Mathf.PerlinNoise(poseTime * 1.2f, 9.4f) - 0.5f) * 0.42f;
            Vector3 localEye = clearSeat.localPosition + new Vector3(0f, 0.0035f * breath, 0.075f) + shakeOffset;

            Transform head = seatedPlayer.CameraHolder;
            head.SetPositionAndRotation(
                clearCarRoot.TransformPoint(localEye),
                clearCarRoot.rotation
                * Quaternion.Euler(0f, lookYaw, 0f)
                * Quaternion.Euler(8.2f - 0.20f * breath + lookPitch, 0f, microSway)
                * Quaternion.Euler(shakeEuler));

            if (steeringPivot != null && clearLeftHand != null && clearRightHand != null && leftArm != null && rightArm != null)
            {
                Vector3 tangent = new Vector3(0f, 0.92f, 0.39f);
                Vector3 leftGripPos = EscapeCar.WheelCentre + steeringRot * (EscapeCar.LeftGrip - EscapeCar.WheelCentre);
                Vector3 rightGripPos = EscapeCar.WheelCentre + steeringRot * (EscapeCar.RightGrip - EscapeCar.WheelCentre);
                // No último instante antes do impacto, a mão esquerda se ergue defensivamente; no choque, ambas soltam o volante!
                Vector3 defensivePos = leftGripPos + new Vector3(-0.08f, 0.14f, -0.05f);
                Vector3 looseL = handsOnWheel ? Vector3.zero : new Vector3(0.08f, -0.14f, -0.18f);
                Vector3 looseR = handsOnWheel ? Vector3.zero : new Vector3(0.11f, -0.13f, -0.16f);
                clearLeftHand.localPosition = Vector3.Lerp(leftGripPos, defensivePos, leftHandDefensive01) + looseL;
                clearRightHand.localPosition = rightGripPos + looseR;

                clearLeftHand.localRotation = steeringRot
                    * Quaternion.AngleAxis(0.35f * breath + leftHandDefensive01 * 28f, tangent)
                    * EscapeCar.WheelRotation(-1f);
                clearRightHand.localRotation = steeringRot
                    * Quaternion.AngleAxis(-0.25f * breath, tangent)
                    * EscapeCar.WheelRotation(1f);

                Quaternion undoTurn = clearCarRoot.rotation * Quaternion.Inverse(steeringRot) * Quaternion.Inverse(clearCarRoot.rotation);
                leftArm.Pose(undoTurn, steeringPivot.position);
                rightArm.Pose(undoTurn, steeringPivot.position);
            }
        }

        // ------------------------------------------------------------------ Helpers de Luz e Áudio

        private static void SetHeadlight(Light lamp, Renderer lens, bool on, float intensity)
        {
            if (lamp != null)
            {
                lamp.enabled = on;
                if (on) lamp.intensity = intensity;
            }
            if (lens != null)
            {
                var props = new MaterialPropertyBlock();
                lens.GetPropertyBlock(props);
                props.SetColor(EmissionColorId, on && lamp != null ? lamp.color * 3.8f : Color.black);
                lens.SetPropertyBlock(props);
            }
        }

        private static void TriggerPS(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.gameObject.SetActive(true);
            ps.Clear(true);
            ps.Play(true);
        }

        private void ResetFlyingDebris()
        {
            if (clearFlyingDebris == null || clearFlyingDebris.Length == 0) return;
            if (debrisStartLocalPos == null || debrisStartLocalPos.Length != clearFlyingDebris.Length)
            {
                debrisStartLocalPos = new Vector3[clearFlyingDebris.Length];
                for (int i = 0; i < clearFlyingDebris.Length; i++)
                    if (clearFlyingDebris[i] != null) debrisStartLocalPos[i] = clearFlyingDebris[i].localPosition;
            }
            for (int i = 0; i < clearFlyingDebris.Length; i++)
            {
                var d = clearFlyingDebris[i];
                if (d == null) continue;
                d.SetParent(clearCarRoot, false);
                d.localPosition = debrisStartLocalPos[i];
                d.localRotation = Quaternion.identity;
                d.gameObject.SetActive(false);
            }
            debrisLaunched = false;
        }

        private void LaunchFlyingDebris()
        {
            if (clearFlyingDebris == null || clearFlyingDebris.Length == 0 || clearCarRoot == null) return;
            ResetFlyingDebris();
            debrisVelWorld = new Vector3[clearFlyingDebris.Length];
            debrisSpinDeg = new Vector3[clearFlyingDebris.Length];
            // Trajetórias balísticas cortando diante da janela esquerda e do capô do Tocus no instante do choque!
            Vector3[] localVels =
            {
                new Vector3(1.8f, 3.2f, 5.4f),
                new Vector3(-1.2f, 4.1f, 7.2f),
                new Vector3(0.6f, 2.8f, 4.5f),
                new Vector3(-0.4f, 5.0f, 8.6f),
                new Vector3(2.4f, 2.2f, 3.8f),
                new Vector3(-1.8f, 3.6f, 6.4f),
            };
            Vector3[] spins =
            {
                new Vector3(540f, 380f, -620f),
                new Vector3(-420f, 710f, 290f),
                new Vector3(680f, -310f, 480f),
                new Vector3(-580f, -490f, 640f),
                new Vector3(390f, 620f, -510f),
                new Vector3(-720f, 260f, -410f),
            };
            for (int i = 0; i < clearFlyingDebris.Length; i++)
            {
                var d = clearFlyingDebris[i];
                if (d == null) continue;
                d.gameObject.SetActive(true);
                d.SetParent(null, true); // solta no espaço do mundo para voar independente do rodopio do Tocus!
                debrisVelWorld[i] = clearCarRoot.TransformDirection(localVels[i % localVels.Length]);
                debrisSpinDeg[i] = spins[i % spins.Length];
            }
            debrisLaunched = true;
        }

        private void UpdateFlyingDebris(float dt)
        {
            if (!debrisLaunched || clearFlyingDebris == null || debrisVelWorld == null) return;
            for (int i = 0; i < clearFlyingDebris.Length; i++)
            {
                var d = clearFlyingDebris[i];
                if (d == null || !d.gameObject.activeSelf) continue;
                debrisVelWorld[i] += Vector3.down * (9.8f * dt);
                Vector3 nextPos = d.position + debrisVelWorld[i] * dt;
                if (nextPos.y < 0.04f)
                {
                    nextPos.y = 0.04f;
                    debrisVelWorld[i].y = Mathf.Abs(debrisVelWorld[i].y) * 0.35f;
                    debrisVelWorld[i].x *= 0.72f;
                    debrisVelWorld[i].z *= 0.72f;
                }
                d.position = nextPos;
                d.Rotate(debrisSpinDeg[i] * dt, Space.Self);
            }
        }

        private void SetKillerHeadlightIndex(int idx, bool on, float intensity)
        {
            if (killerHighBeams != null && idx >= 0 && idx < killerHighBeams.Length && killerHighBeams[idx] != null)
            {
                killerHighBeams[idx].enabled = on;
                if (on) killerHighBeams[idx].intensity = intensity;
            }
            if (killerVolumetricBeams != null && idx >= 0 && idx < killerVolumetricBeams.Length && killerVolumetricBeams[idx] != null)
                killerVolumetricBeams[idx].SetActive(on);
            if (killerGlareFlares != null && idx >= 0 && idx < killerGlareFlares.Length && killerGlareFlares[idx] != null)
                killerGlareFlares[idx].SetActive(on);
            if (killerHeadlightLenses != null && idx >= 0 && idx < killerHeadlightLenses.Length && killerHeadlightLenses[idx] != null)
            {
                var r = killerHeadlightLenses[idx];
                r.gameObject.SetActive(on);
                var props = new MaterialPropertyBlock();
                r.GetPropertyBlock(props);
                props.SetColor(EmissionColorId, on ? new Color(1f, 0.96f, 0.86f) * 14f : Color.black);
                r.SetPropertyBlock(props);
            }
        }

        private void SetKillerHighBeams(bool on, float intensity)
        {
            if (killerHighBeams != null)
            {
                foreach (var l in killerHighBeams)
                {
                    if (l == null) continue;
                    l.enabled = on;
                    if (on) l.intensity = intensity;
                }
            }
            if (killerVolumetricBeams != null)
            {
                foreach (var v in killerVolumetricBeams)
                    if (v != null) v.SetActive(on);
            }
            if (killerGlareFlares != null)
            {
                foreach (var f in killerGlareFlares)
                    if (f != null) f.SetActive(on);
            }
            if (killerHeadlightLenses != null)
            {
                var props = new MaterialPropertyBlock();
                Color col = on ? new Color(1f, 0.96f, 0.86f) * 14f : Color.black;
                foreach (var r in killerHeadlightLenses)
                {
                    if (r == null) continue;
                    r.gameObject.SetActive(on);
                    r.GetPropertyBlock(props);
                    props.SetColor(EmissionColorId, col);
                    r.SetPropertyBlock(props);
                }
            }
        }

        private void PlayImpactMaster(AudioClip clip, float volume)
        {
            if (impactMasterSource == null || clip == null) return;
            impactMasterSource.PlayOneShot(clip, volume);
        }

        private void PlayClearAudio(AudioClip clip, float volume)
        {
            if (clearOneShotSource == null || clip == null) return;
            clearOneShotSource.PlayOneShot(clip, volume);
        }

        private void PlayKiller3D(AudioClip clip, float volume)
        {
            if (killer3DSource == null || clip == null) return;
            killer3DSource.PlayOneShot(clip, volume);
        }
    }
}
