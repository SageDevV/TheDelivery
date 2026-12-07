using System.Collections.Generic;
using TheDelivery.AI;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.Act6
{
    /// <summary>
    /// Motosserra do Lenin no Ato 6 (Beat Vila).
    /// Controla a pose de DUAS MÃOS com IK analítico nos dois braços (mão direita na empunhadura traseira
    /// com gatilho e mão esquerda na alça tubular superior) nos estados Idle, Walking e Running/Chase,
    /// vibração local do motor, sincronização da layer JumpScare e os 3 áudios 3D ElevenLabs.
    /// </summary>
    public sealed class Act6LeninChainsaw : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private AntagonistAI ai;
        [SerializeField] private Animator animator;
        [Tooltip("Raiz visual da motosserra (filha do Lenin para manter escala 1:1 sem distorção do rig).")]
        [SerializeField] private Transform chainsawRoot;
        [Tooltip("Sub-objeto com a malha da motosserra (recebe vibração local do motor).")]
        [SerializeField] private Transform vibrationTarget;

        [Header("Pontos de pegada na motosserra (espaço local de chainsawRoot, já na escala 0,86)")]
        [Tooltip("Empunhadura traseira (gatilho) — mão direita.")]
        [SerializeField] private Vector3 rearGripLocal = new Vector3(0.008f, -0.006f, 0.032f);
        [Tooltip("Alça tubular frontal/superior (curva superior-esquerda) — mão esquerda.")]
        [SerializeField] private Vector3 frontGripLocal = new Vector3(-0.058f, 0.148f, 0.212f);

        [Header("Posturas de duas mãos (em relação ao peito/Spine2)")]
        [Tooltip("Idle: motosserra baixa cruzada à frente do tronco, sabre inclinado para baixo.")]
        [SerializeField] private Vector3 idleChestOffset = new Vector3(0.155f, -0.260f, 0.165f);
        [SerializeField] private Vector3 idleEuler = new Vector3(25f, -36f, 6f);

        [Tooltip("Walking (Patrulha / Busca): motosserra mais pronta e nivelada acompanhando o passo.")]
        [SerializeField] private Vector3 walkChestOffset = new Vector3(0.155f, -0.210f, 0.185f);
        [SerializeField] private Vector3 walkEuler = new Vector3(14f, -28f, 4f);

        [Tooltip("Running (Perseguição / Ataque): motosserra erguida na altura do peito, avançando para frente.")]
        [SerializeField] private Vector3 runChestOffset = new Vector3(0.145f, -0.140f, 0.210f);
        [SerializeField] private Vector3 runEuler = new Vector3(2f, -18f, -3f);

        [Header("Áudio 3D (ElevenLabs — sem sintetizador)")]
        [Tooltip("Loop contínuo de motosserra ligada em marcha lenta (Patrol/Suspicious/Search).")]
        [SerializeField] private AudioClip idleLoop;
        [Tooltip("Loop contínuo de motosserra acelerada em alta rotação (Chase/Attack).")]
        [SerializeField] private AudioClip revLoop;
        [Tooltip("Rajada curta de acelerador ao avistar a Clear ou intimidar durante a busca.")]
        [SerializeField] private AudioClip revBurst;
        [Range(0f, 1f)] [SerializeField] private float idleVolume = 1.0f;
        [Range(0f, 1f)] [SerializeField] private float revVolume = 1.0f;
        [Range(0f, 1.5f)] [SerializeField] private float burstVolume = 1.25f;
        [SerializeField] private float minAudioDistance = 8.5f;
        [SerializeField] private float maxAudioDistance = 68f;

        private struct ArmRig
        {
            public Transform shoulder, upperArm, lowerArm, hand;
            public Transform thumb1, thumb2, thumb3;
            public Transform index1, index2, index3;
            public Transform middle1, middle2, middle3;
            public bool Valid => upperArm != null && lowerArm != null && hand != null;
        }

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int ChasingHash = Animator.StringToHash("IsChasing");

        private NavMeshAgent agent;
        private Transform chest;
        private ArmRig rightArm, leftArm;
        private AudioSource idleSrc, revSrc, burstSrc;
        private AntagonistAI.AIState lastState = AntagonistAI.AIState.Patrol;
        private float walkBlend, runBlend, nextRevHint, burstBoost;
        private float posePhase;
        private int lastBodyLayer = -1;
        private Renderer bodySampleRenderer;
        private Renderer[] sawRenderers;

        /// <summary>Quando true, mantém a motosserra completamente silenciosa (ex.: aparição relâmpago antes da caçada).</summary>
        public bool SilentMode { get; set; }

        /// <summary>Dispara um arranque dramático da motosserra (ex.: emboscada após pegar o galão).</summary>
        public void TriggerDramaticRev(float strength = 1.25f)
        {
            SilentMode = false;
            TriggerBurst(strength);
        }

        private void Awake()
        {
            if (ai == null) ai = GetComponent<AntagonistAI>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            agent = GetComponent<NavMeshAgent>();
            ResolveBones();
            SetupAudio();
            if (chainsawRoot != null) sawRenderers = chainsawRoot.GetComponentsInChildren<Renderer>(true);
            if (animator != null) bodySampleRenderer = animator.GetComponentInChildren<Renderer>(true);
            nextRevHint = Time.time + Random.Range(7f, 14f);
        }

        private void OnEnable()
        {
            ResolveBones();
            lastState = ai != null ? ai.CurrentState : AntagonistAI.AIState.Patrol;
        }

        private void OnDisable()
        {
            if (idleSrc != null && idleSrc.isPlaying) idleSrc.Stop();
            if (revSrc != null && revSrc.isPlaying) revSrc.Stop();
            if (burstSrc != null && burstSrc.isPlaying) burstSrc.Stop();
        }

        private void ResolveBones()
        {
            if (animator == null) return;
            if (animator.isHuman)
            {
                chest = animator.GetBoneTransform(HumanBodyBones.UpperChest)
                    ?? animator.GetBoneTransform(HumanBodyBones.Chest)
                    ?? animator.GetBoneTransform(HumanBodyBones.Spine);

                rightArm = new ArmRig
                {
                    shoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder),
                    upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                    lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                    hand = animator.GetBoneTransform(HumanBodyBones.RightHand),
                    thumb1 = animator.GetBoneTransform(HumanBodyBones.RightThumbProximal),
                    thumb2 = animator.GetBoneTransform(HumanBodyBones.RightThumbIntermediate),
                    thumb3 = animator.GetBoneTransform(HumanBodyBones.RightThumbDistal),
                    index1 = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal),
                    index2 = animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate),
                    index3 = animator.GetBoneTransform(HumanBodyBones.RightIndexDistal),
                    middle1 = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
                    middle2 = animator.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate),
                    middle3 = animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal),
                };

                leftArm = new ArmRig
                {
                    shoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder),
                    upperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                    lowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                    hand = animator.GetBoneTransform(HumanBodyBones.LeftHand),
                    thumb1 = animator.GetBoneTransform(HumanBodyBones.LeftThumbProximal),
                    thumb2 = animator.GetBoneTransform(HumanBodyBones.LeftThumbIntermediate),
                    thumb3 = animator.GetBoneTransform(HumanBodyBones.LeftThumbDistal),
                    index1 = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal),
                    index2 = animator.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate),
                    index3 = animator.GetBoneTransform(HumanBodyBones.LeftIndexDistal),
                    middle1 = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
                    middle2 = animator.GetBoneTransform(HumanBodyBones.LeftMiddleIntermediate),
                    middle3 = animator.GetBoneTransform(HumanBodyBones.LeftMiddleDistal),
                };
            }
        }

        private void SetupAudio()
        {
            Transform audioHost = chainsawRoot != null ? chainsawRoot : transform;
            idleSrc = Create3DSource(audioHost, "ChainsawIdleAudio", idleLoop, true);
            revSrc = Create3DSource(audioHost, "ChainsawRevAudio", revLoop, true);
            burstSrc = Create3DSource(audioHost, "ChainsawBurstAudio", null, false);
        }

        private AudioSource Create3DSource(Transform host, string goName, AudioClip clip, bool loop)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(host, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0.92f;
            src.rolloffMode = AudioRolloffMode.Custom;
            src.minDistance = minAudioDistance;
            src.maxDistance = maxAudioDistance;
            // Curva de atenuação mais forte para atravessar a tempestade da vila e zerar limpo fora do raio
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(minAudioDistance, 1f),
                new Keyframe(minAudioDistance * 2.2f, 0.68f),
                new Keyframe(maxAudioDistance * 0.55f, 0.38f),
                new Keyframe(maxAudioDistance * 0.82f, 0.14f),
                new Keyframe(maxAudioDistance, 0f)));
            src.dopplerLevel = 0.25f;
            src.spread = 45f;
            src.volume = loop ? 0f : 1f;
            src.priority = 32;
            return src;
        }

        private void LateUpdate()
        {
            bool activeHunt = ai != null && ai.enabled;
            AntagonistAI.AIState state = ai != null ? ai.CurrentState : AntagonistAI.AIState.Patrol;
            bool animChasing = animator != null && animator.isActiveAndEnabled && animator.GetBool(ChasingHash);
            bool running = (activeHunt && (state == AntagonistAI.AIState.Chase || state == AntagonistAI.AIState.Attack)) || animChasing;

            float planarSpeed = 0f;
            if (agent != null && agent.enabled)
                planarSpeed = new Vector2(agent.velocity.x, agent.velocity.z).magnitude;
            if (animator != null && animator.isActiveAndEnabled)
                planarSpeed = Mathf.Max(planarSpeed, animator.GetFloat(SpeedHash));
            bool walking = !running && planarSpeed > 0.12f;

            if (activeHunt && state != lastState)
            {
                if (state == AntagonistAI.AIState.Chase || state == AntagonistAI.AIState.Attack)
                    TriggerBurst(1f);
                else if (state == AntagonistAI.AIState.Suspicious)
                    TriggerBurst(0.75f);
                lastState = state;
            }

            // Rajadas intimidadoras ocasionais durante busca/patrulha na vila
            if (activeHunt && !running && Time.time >= nextRevHint)
            {
                nextRevHint = Time.time + Random.Range(9f, 18f);
                if (state == AntagonistAI.AIState.Search || state == AntagonistAI.AIState.Suspicious || Random.value < 0.45f)
                    TriggerBurst(0.65f);
            }

            float dt = Time.deltaTime;
            runBlend = Mathf.MoveTowards(runBlend, running ? 1f : 0f, dt * 4.2f);
            walkBlend = Mathf.MoveTowards(walkBlend, walking ? 1f : 0f, dt * 4.5f);
            burstBoost = Mathf.MoveTowards(burstBoost, 0f, dt * 1.4f);

            float swayFreq = Mathf.Lerp(Mathf.Lerp(2.1f, 5.2f, walkBlend), 9.4f, runBlend);
            posePhase += dt * swayFreq;

            // Só sobrescreve os ossos dos braços quando o Animator reescreve a pose a cada quadro
            // (quando KillerCaptureShot congela o Animator, mantém a última pose sem acumular rotação).
            if (animator != null && animator.enabled)
                ApplyTwoHandedPose(walkBlend, runBlend, posePhase, activeHunt);

            UpdateAudio(activeHunt, running, dt);
            SyncRenderLayer();
        }

        /// <summary>Aplica a pose completa de duas mãos (útil também para prévia/inspeção no Editor).</summary>
        public void ApplyPoseForPreview(float walkW, float runW, float phase = 0f)
        {
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            ResolveBones();
            ApplyTwoHandedPose(Mathf.Clamp01(walkW), Mathf.Clamp01(runW), phase, false);
            var sack = GetComponent<Act6LeninHeadSack>();
            if (sack != null) sack.SyncToHead();
        }

        private void ApplyTwoHandedPose(float walkW, float runW, float phase, bool vibrate)
        {
            if (chainsawRoot == null) return;

            // 1. Calcula posição e orientação da motosserra no espaço do tronco superior (Spine2 / peito)
            Vector3 baseOff = Vector3.Lerp(Vector3.Lerp(idleChestOffset, walkChestOffset, walkW), runChestOffset, runW);
            Vector3 baseEuler = Vector3.Lerp(Vector3.Lerp(idleEuler, walkEuler, walkW), runEuler, runW);

            // Movimento orgânico: respiração no Idle, balanço de passada no Walking, avanço agressivo no Running
            float bobY = Mathf.Sin(phase) * Mathf.Lerp(Mathf.Lerp(0.008f, 0.018f, walkW), 0.026f, runW);
            float swayX = Mathf.Cos(phase * 0.5f) * Mathf.Lerp(Mathf.Lerp(0.006f, 0.016f, walkW), 0.022f, runW);
            float pitchBob = Mathf.Sin(phase) * Mathf.Lerp(Mathf.Lerp(1.2f, 2.6f, walkW), 4.0f, runW);
            float rollSway = Mathf.Cos(phase * 0.5f) * Mathf.Lerp(Mathf.Lerp(1.0f, 2.2f, walkW), 3.6f, runW);

            // Origem no peito (mantendo orientação yaw do corpo + leve acompanhamento da inclinação frontal do tronco)
            Vector3 torsoOrigin = chest != null ? chest.position : transform.position + Vector3.up * 1.38f;
            Quaternion torsoYaw = transform.rotation;
            if (chest != null)
            {
                // Inclinação natural do tronco (ex.: correr inclinado para frente) sem herdar guinada brusca de ombros
                Vector3 spineUp = Vector3.ProjectOnPlane(chest.up, transform.right).normalized;
                if (spineUp.sqrMagnitude > 0.25f)
                {
                    float tilt = Vector3.SignedAngle(transform.up, spineUp, transform.right);
                    tilt = Mathf.Clamp(tilt, -18f, 28f) * 0.45f;
                    torsoYaw = transform.rotation * Quaternion.Euler(tilt, 0f, 0f);
                }
            }

            Vector3 sawPos = torsoOrigin + torsoYaw * (baseOff + new Vector3(swayX, bobY, 0f));
            Quaternion sawRot = torsoYaw * Quaternion.Euler(baseEuler.x + pitchBob, baseEuler.y, baseEuler.z + rollSway);
            chainsawRoot.SetPositionAndRotation(sawPos, sawRot);

            // 2. Pontos exatos das duas pegadas no mundo
            Vector3 rightGripWorld = chainsawRoot.TransformPoint(rearGripLocal);
            Vector3 leftGripWorld = chainsawRoot.TransformPoint(frontGripLocal);

            // 3. Direções anatômicas das mãos em cada empunhadura (em coordenadas do mundo)
            // Mão direita (empunhadura traseira): palma pressionada para a esquerda/baixo contra o cabo, dedos abraçando o gatilho vermelho
            Vector3 rFingerDir = sawRot * new Vector3(-0.22f, -0.14f, 0.965f).normalized;
            Vector3 rPalmIn = sawRot * new Vector3(-0.90f, -0.42f, -0.08f).normalized;
            Vector3 rWristTarget = rightGripWorld - rFingerDir * 0.034f - rPalmIn * 0.012f;

            // Mão esquerda (alça tubular superior): palma pressionada para baixo sobre a barra preta, punho recuado ~6,2 cm para a palma centrar no tubo (atrás do protetor)
            Vector3 lFingerDir = sawRot * new Vector3(0.36f, -0.08f, 0.928f).normalized;
            Vector3 lPalmIn = sawRot * new Vector3(0.16f, -0.97f, -0.16f).normalized;
            Vector3 lWristTarget = leftGripWorld - lFingerDir * 0.062f - lPalmIn * 0.018f;

            // 4. Traz levemente as clavículas para frente/baixo para aliviar o alcance e dar peso ao porte da motosserra
            PullClavicleToward(rightArm, rWristTarget, 0.42f);
            PullClavicleToward(leftArm, lWristTarget, 0.52f);

            // 5. IK analítico de 2 ossos nos DOIS braços (cotovelos apontando para fora e para baixo, sem dobrar para dentro)
            Vector3 rPole = torsoYaw * new Vector3(0.76f, -0.58f, -0.30f).normalized;
            Vector3 lPole = torsoYaw * new Vector3(-0.78f, -0.54f, -0.24f).normalized;

            SolveArmIK(rightArm, rWristTarget, rPole, rFingerDir, rPalmIn, isLeft: false);
            SolveArmIK(leftArm, lWristTarget, lPole, lFingerDir, lPalmIn, isLeft: true);

            // 6. Vibração fina do motor só na malha visual (mantém as mãos estáveis nas empunhaduras)
            if (vibrationTarget != null)
            {
                if (vibrate)
                {
                    float amp = Mathf.Lerp(0.0020f, 0.0052f, Mathf.Max(runW, burstBoost));
                    vibrationTarget.localPosition = new Vector3(
                        Random.Range(-amp, amp),
                        Random.Range(-amp, amp),
                        Random.Range(-amp * 0.6f, amp * 0.6f));
                }
                else
                {
                    vibrationTarget.localPosition = Vector3.zero;
                }
            }
        }

        private static void PullClavicleToward(ArmRig arm, Vector3 wristTarget, float weight)
        {
            if (arm.shoulder == null || arm.upperArm == null) return;
            Vector3 cur = arm.upperArm.position - arm.shoulder.position;
            Vector3 toTarget = wristTarget - arm.shoulder.position;
            if (cur.sqrMagnitude < 1e-6f || toTarget.sqrMagnitude < 1e-6f) return;

            Quaternion full = Quaternion.FromToRotation(cur.normalized, toTarget.normalized);
            Quaternion partial = Quaternion.Slerp(Quaternion.identity, full, weight);
            arm.shoulder.rotation = partial * arm.shoulder.rotation;
        }

        private static void SolveArmIK(ArmRig arm, Vector3 wristTarget, Vector3 poleDir,
            Vector3 targetFingerDir, Vector3 targetPalmIn, bool isLeft)
        {
            if (!arm.Valid) return;

            Vector3 s = arm.upperArm.position;
            Vector3 e = arm.lowerArm.position;
            Vector3 w = arm.hand.position;

            float lenA = Vector3.Distance(s, e);
            float lenB = Vector3.Distance(e, w);
            if (lenA < 1e-4f || lenB < 1e-4f) return;

            Vector3 toTarget = wristTarget - s;
            float dist = toTarget.magnitude;
            if (dist < 1e-4f) return;

            float minD = Mathf.Abs(lenA - lenB) + 0.01f;
            float maxD = (lenA + lenB) * 0.996f;
            float clampedD = Mathf.Clamp(dist, minD, maxD);
            Vector3 dir = toTarget / dist;

            // Lei dos cossenos para posição exata do cotovelo no plano (dir, poleDir)
            float along = (lenA * lenA - lenB * lenB + clampedD * clampedD) / (2f * clampedD);
            float height = Mathf.Sqrt(Mathf.Max(0f, lenA * lenA - along * along));

            Vector3 bend = Vector3.ProjectOnPlane(poleDir, dir);
            if (bend.sqrMagnitude < 1e-5f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();

            Vector3 targetElbow = s + dir * along + bend * height;
            Vector3 targetHandPos = s + dir * clampedD;

            // Gira o braço superior para levar o cotovelo exatamente até targetElbow
            arm.upperArm.rotation = Quaternion.FromToRotation((e - s).normalized, (targetElbow - s).normalized) * arm.upperArm.rotation;

            // Gira o antebraço para levar o punho exatamente até targetHandPos
            Vector3 curFore = arm.hand.position - arm.lowerArm.position;
            Vector3 wantFore = targetHandPos - arm.lowerArm.position;
            if (curFore.sqrMagnitude > 1e-6f && wantFore.sqrMagnitude > 1e-6f)
                arm.lowerArm.rotation = Quaternion.FromToRotation(curFore.normalized, wantFore.normalized) * arm.lowerArm.rotation;

            // Distribui ~78% da pronação/supinação no ANTEBRAÇO ao longo do próprio eixo (elimina torção/estrangulamento na manga do punho!)
            if (arm.middle1 != null)
            {
                Vector3 foreAxis = (arm.hand.position - arm.lowerArm.position).normalized;
                if (foreAxis.sqrMagnitude > 1e-4f && TryGetHandPalmBasis(arm, isLeft, out _, out Vector3 prePalm))
                {
                    Vector3 curRoll = Vector3.ProjectOnPlane(prePalm, foreAxis);
                    Vector3 wantRoll = Vector3.ProjectOnPlane(targetPalmIn, foreAxis);
                    if (curRoll.sqrMagnitude > 1e-4f && wantRoll.sqrMagnitude > 1e-4f)
                    {
                        float twist = Vector3.SignedAngle(curRoll.normalized, wantRoll.normalized, foreAxis);
                        arm.lowerArm.rotation = Quaternion.AngleAxis(twist * 0.78f, foreAxis) * arm.lowerArm.rotation;
                    }
                }
            }

            // Alinha a palma da mão com a empunhadura usando os próprios ossos da mão (independente dos eixos locais do rig)
            AlignHandAndCurlFingers(arm, targetFingerDir, targetPalmIn, isLeft);
        }

        private static bool TryGetHandPalmBasis(ArmRig arm, bool isLeft, out Vector3 fingerDir, out Vector3 palmIn)
        {
            fingerDir = Vector3.zero;
            palmIn = Vector3.zero;
            if (arm.hand == null || arm.middle1 == null) return false;

            fingerDir = (arm.middle1.position - arm.hand.position).normalized;
            Vector3 refSide = arm.thumb1 != null
                ? (arm.thumb1.position - arm.middle1.position)
                : (arm.index1 != null ? (arm.index1.position - arm.middle1.position) : arm.hand.up);
            refSide = Vector3.ProjectOnPlane(refSide, fingerDir);
            if (refSide.sqrMagnitude < 1e-6f) return false;
            refSide.Normalize();

            // No Unity (coordenadas de mão esquerda), na T-pose do Mixamo:
            // LeftHand: fingerDir ≈ -X, thumbSide ≈ +Z -> Cross(refSide, fingerDir) = -Y (palma para baixo!)
            // RightHand: fingerDir ≈ +X, thumbSide ≈ +Z -> Cross(fingerDir, refSide) = -Y (palma para baixo!)
            palmIn = isLeft
                ? Vector3.Cross(refSide, fingerDir).normalized
                : Vector3.Cross(fingerDir, refSide).normalized;
            return true;
        }

        private static void AlignHandAndCurlFingers(ArmRig arm, Vector3 targetFingerDir, Vector3 targetPalmIn, bool isLeft)
        {
            if (!TryGetHandPalmBasis(arm, isLeft, out Vector3 curFinger, out Vector3 curPalmIn)) return;

            Vector3 wantPalm = Vector3.ProjectOnPlane(targetPalmIn, targetFingerDir);
            if (wantPalm.sqrMagnitude < 1e-6f) return;
            wantPalm.Normalize();

            Quaternion curBasis = Quaternion.LookRotation(curFinger, curPalmIn);
            Quaternion wantBasis = Quaternion.LookRotation(targetFingerDir.normalized, wantPalm);
            arm.hand.rotation = wantBasis * Quaternion.Inverse(curBasis) * arm.hand.rotation;

            // Fecha firmemente os dedos em direção à palma abraçando o cabo/tubo
            Vector3 curlAxis = Vector3.Cross(targetFingerDir.normalized, wantPalm).normalized;
            CurlChain(arm.index1, arm.index2, arm.index3, curlAxis, isLeft ? 74f : 78f, 72f, 52f);
            CurlChain(arm.middle1, arm.middle2, arm.middle3, curlAxis, 82f, 76f, 56f);

            // Polegar envolvendo o lado oposto da empunhadura
            if (arm.thumb1 != null)
            {
                Vector3 thumbAxis = Vector3.Cross(wantPalm, targetFingerDir.normalized).normalized;
                float sign = isLeft ? 1f : -1f;
                arm.thumb1.rotation = Quaternion.AngleAxis(sign * 38f, thumbAxis) * arm.thumb1.rotation;
                if (arm.thumb2 != null)
                    arm.thumb2.rotation = Quaternion.AngleAxis(sign * 30f, thumbAxis) * arm.thumb2.rotation;
                if (arm.thumb3 != null)
                    arm.thumb3.rotation = Quaternion.AngleAxis(sign * 24f, thumbAxis) * arm.thumb3.rotation;
            }
        }

        private static void CurlChain(Transform b1, Transform b2, Transform b3, Vector3 worldAxis, float a1, float a2, float a3)
        {
            if (b1 != null) b1.rotation = Quaternion.AngleAxis(a1, worldAxis) * b1.rotation;
            if (b2 != null) b2.rotation = Quaternion.AngleAxis(a2, worldAxis) * b2.rotation;
            if (b3 != null) b3.rotation = Quaternion.AngleAxis(a3, worldAxis) * b3.rotation;
        }

        private void TriggerBurst(float strength)
        {
            burstBoost = Mathf.Max(burstBoost, strength);
            if (burstSrc != null && revBurst != null)
            {
                burstSrc.volume = 1f;
                burstSrc.pitch = Random.Range(0.95f, 1.07f);
                burstSrc.PlayOneShot(revBurst, burstVolume * Mathf.Clamp(strength, 0.75f, 1.2f));
            }
        }

        private void UpdateAudio(bool activeHunt, bool aggressive, float dt)
        {
            if (!activeHunt || SilentMode)
            {
                FadeSource(idleSrc, 0f, dt * 4f);
                FadeSource(revSrc, 0f, dt * 4f);
                return;
            }

            float motorJitter = (Mathf.PerlinNoise(Time.time * 4.5f, 1.7f) - 0.5f) * 0.06f;

            if (idleSrc != null && idleSrc.clip != null)
            {
                // Mantém o grave do motor de 2 tempos sob o rugido da perseguição para mais peso e presença
                float targetIdle = (revSrc != null && revSrc.clip != null)
                    ? idleVolume * Mathf.Lerp(1f, 0.42f, runBlend)
                    : Mathf.Lerp(idleVolume, revVolume, runBlend);
                FadeSource(idleSrc, targetIdle, dt * 4f);
                idleSrc.pitch = Mathf.Lerp(0.96f, 1.22f, Mathf.Max(runBlend * 0.7f, burstBoost * 0.5f)) + motorJitter;
            }

            if (revSrc != null && revSrc.clip != null)
            {
                float targetRev = revVolume * Mathf.Clamp01(runBlend + burstBoost * 0.55f);
                FadeSource(revSrc, targetRev, dt * 5f);
                revSrc.pitch = 1.0f + motorJitter * 1.3f + (aggressive ? 0.04f : 0f);
            }
        }

        private static void FadeSource(AudioSource src, float targetVol, float step)
        {
            if (src == null || src.clip == null) return;
            src.volume = Mathf.MoveTowards(src.volume, targetVol, step);
            if (src.volume > 0.004f && !src.isPlaying) src.Play();
            else if (src.volume <= 0.004f && src.isPlaying) src.Stop();
        }

        private void SyncRenderLayer()
        {
            if (bodySampleRenderer == null || sawRenderers == null) return;
            int layer = bodySampleRenderer.gameObject.layer;
            if (layer == lastBodyLayer) return;
            lastBodyLayer = layer;
            foreach (var r in sawRenderers)
                if (r != null) r.gameObject.layer = layer;
        }
    }
}
