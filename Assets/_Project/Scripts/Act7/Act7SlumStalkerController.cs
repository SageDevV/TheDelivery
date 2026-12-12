using TheDelivery.AI;
using TheDelivery.FX;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Orquestra o Lenin como caçador ativo nas Zonas 2 e 3 do Ato 7 (Cortiço e Depósito/Ferro-Velho)
    /// e garante o recuo seguro na entrada iluminada da Delegacia (Beat 8).
    ///
    /// Reutiliza integralmente os sistemas reais do projeto (<see cref="AntagonistAI"/>,
    /// <see cref="PatrolBehavior"/>, <see cref="AIVision"/>, <see cref="AIHearing"/>,
    /// <see cref="KillerCapture"/>, <see cref="HideSpotPullOut"/> e <see cref="ProximityHeartbeat"/>).
    /// </summary>
    public sealed class Act7SlumStalkerController : MonoBehaviour
    {
        [Header("Referência do Lenin")]
        [SerializeField] private GameObject leninRoot;
        [SerializeField] private AntagonistAI antagonistAI;
        [SerializeField] private PatrolBehavior patrolBehavior;
        [SerializeField] private NavMeshAgent navAgent;
        [SerializeField] private KillerCapture killerCapture;
        [SerializeField] private AudioSource injuredBreathSource;
        [SerializeField] private AudioClip injuredBreathLoop;
        [SerializeField] private ChaseMusic chaseMusic;

        [Header("Rotas e Pontos de Spawn")]
        [SerializeField] private Transform zone2SpawnPoint;
        [SerializeField] private Transform[] zone2PatrolPoints;
        [SerializeField] private Transform zone3SpawnPoint;
        [SerializeField] private Transform[] zone3PatrolPoints;
        [SerializeField] private Transform precinctShadowStandPoint;

        [Header("Velocidades (Lenin ferido do capotamento)")]
        [SerializeField] private float injuredPatrolSpeed = 1.65f;

        private bool activeInWorld;
        private Act7KillerDread dread;
        private bool retreatedAtPrecinct;

        private void Awake()
        {
            if (leninRoot != null)
            {
                if (antagonistAI == null) antagonistAI = leninRoot.GetComponent<AntagonistAI>();
                if (patrolBehavior == null) patrolBehavior = leninRoot.GetComponent<PatrolBehavior>();
                if (navAgent == null) navAgent = leninRoot.GetComponent<NavMeshAgent>();
                if (killerCapture == null) killerCapture = leninRoot.GetComponent<KillerCapture>();
                dread = leninRoot.GetComponent<Act7KillerDread>();
            }
            DeactivateStalker();
        }

        /// <summary>Desliga completamente o Lenin (Beats 1–5: direção, impacto, despertar e viela inicial).</summary>
        public void DeactivateStalker()
        {
            activeInWorld = false;
            retreatedAtPrecinct = false;

            if (injuredBreathSource != null && injuredBreathSource.isPlaying)
                injuredBreathSource.Stop();

            if (antagonistAI != null)
                antagonistAI.SuspendForDirector();

            if (leninRoot != null)
                leninRoot.SetActive(false);
        }

        /// <summary>Ativa o Lenin em patrulha real no Cortiço (Zona 2 — Beat 6).</summary>
        public void ActivateForZone2()
        {
            if (leninRoot == null) return;
            retreatedAtPrecinct = false;
            activeInWorld = true;

            leninRoot.SetActive(true);
            if (killerCapture != null) killerCapture.enabled = true;

            WarpOnNavMesh(zone2SpawnPoint != null ? zone2SpawnPoint.position : leninRoot.transform.position);

            if (patrolBehavior != null && zone2PatrolPoints != null && zone2PatrolPoints.Length > 0)
                patrolBehavior.SetPatrolPoints(zone2PatrolPoints, injuredPatrolSpeed, restartFromStart: true);

            if (antagonistAI != null)
                antagonistAI.ResumeFromDirector();

            StartInjuredBreath();
            if (dread != null) dread.Suppressed = false;
        }

        /// <summary>Move o Lenin para a caçada no Depósito / Ferro-Velho (Zona 3 — Beat 7).</summary>
        public void TransitionToZone3()
        {
            if (leninRoot == null) return;
            retreatedAtPrecinct = false;
            activeInWorld = true;

            leninRoot.SetActive(true);
            if (killerCapture != null) killerCapture.enabled = true;

            WarpOnNavMesh(zone3SpawnPoint != null ? zone3SpawnPoint.position : leninRoot.transform.position);

            if (patrolBehavior != null && zone3PatrolPoints != null && zone3PatrolPoints.Length > 0)
                patrolBehavior.SetPatrolPoints(zone3PatrolPoints, injuredPatrolSpeed, restartFromStart: true);

            if (antagonistAI != null)
                antagonistAI.ResumeFromDirector();

            StartInjuredBreath();
            if (dread != null) dread.Suppressed = false;
        }

        /// <summary>Alerta o Lenin sobre um ruído alto de puzzle (ex.: alavancada na porta de aço).</summary>
        public void NotifyLoudNoise(Vector3 worldPos)
        {
            if (!activeInWorld || retreatedAtPrecinct || antagonistAI == null)
                return;
            if (antagonistAI.CurrentState == AntagonistAI.AIState.Attack ||
                antagonistAI.CurrentState == AntagonistAI.AIState.Chase)
                return;

            Vector3 target = SampleNearestNavMesh(worldPos, 5f);
            antagonistAI.InvestigateFromDirector(target);
        }

        /// <summary>Clímax do portão elétrico abrindo: garante Lenin na Zona 3 e o manda direto para o portão!</summary>
        public void TriggerGateClimaxChase(Vector3 gatePos)
        {
            if (retreatedAtPrecinct || leninRoot == null)
                return;

            if (!activeInWorld || !leninRoot.activeSelf)
                TransitionToZone3();

            // Se ele estiver longe demais (> 48 m), reposiciona discretamente no pátio para manter o suspense real
            if (Vector3.Distance(leninRoot.transform.position, gatePos) > 48f && zone3SpawnPoint != null)
                WarpOnNavMesh(zone3SpawnPoint.position);

            if (antagonistAI != null && antagonistAI.CurrentState != AntagonistAI.AIState.Attack)
            {
                Vector3 target = SampleNearestNavMesh(gatePos - Vector3.forward * 2.5f, 6f);
                antagonistAI.InvestigateFromDirector(target);
            }
        }

        /// <summary>
        /// Chegada à Delegacia (Beat 8): interrompe a caçada no limite da luz forte da delegacia,
        /// mantendo o Lenin parado nas sombras encarando Clear à distância (gancho de suspense!).
        /// </summary>
        public void RetreatAtPrecinct(Transform lookAtPlayer)
        {
            retreatedAtPrecinct = true;
            if (dread != null) dread.Suppressed = true;   // na luz da Delegacia o escuro dele perde
            if (leninRoot == null) return;

            if (antagonistAI != null)
                antagonistAI.SuspendForDirector();

            if (killerCapture != null)
                killerCapture.enabled = false;

            if (navAgent != null && navAgent.isOnNavMesh)
            {
                navAgent.isStopped = true;
                navAgent.ResetPath();
            }

            if (precinctShadowStandPoint != null && leninRoot.activeSelf)
            {
                WarpOnNavMesh(precinctShadowStandPoint.position);
                if (lookAtPlayer != null)
                {
                    Vector3 toPlayer = lookAtPlayer.position - leninRoot.transform.position;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.01f)
                        leninRoot.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                }
            }

            if (injuredBreathSource != null && injuredBreathSource.isPlaying)
                injuredBreathSource.volume = 0.22f;
        }

        // ------------------------------------------------------------------ Delegacia (Beats 10–12)

        public GameObject LeninRoot => leninRoot;
        public Animator BodyAnimator => leninRoot != null ? leninRoot.GetComponentInChildren<Animator>(true) : null;
        public AntagonistAI AI => antagonistAI;
        public KillerCapture Capture => killerCapture;

        /// <summary>Tira o Lenin da IA e o põe parado num ponto para uma cutscene (sem NavMesh brigando com o transform).</summary>
        public void StageForCutscene(Vector3 pos, Quaternion rot, bool visible)
        {
            activeInWorld = false;
            retreatedAtPrecinct = false;
            if (leninRoot == null) return;
            leninRoot.SetActive(true);
            if (antagonistAI != null) antagonistAI.SuspendForDirector();
            if (killerCapture != null) killerCapture.enabled = false;
            if (navAgent != null) navAgent.enabled = false;
            leninRoot.transform.SetPositionAndRotation(pos, rot);
            foreach (var r in leninRoot.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            if (dread != null) dread.Suppressed = !visible;
            StartInjuredBreath();
            if (injuredBreathSource != null) injuredBreathSource.volume = visible ? 0.78f : 0f;
        }

        /// <summary>Cutscene da Delegacia: sem o pavor (filtro de ruído/drone/crepitar) e sem a respiração dele,
        /// mesmo visível — a cena tem o próprio drone.</summary>
        public void SetCutsceneSilence(bool on)
        {
            if (dread != null) dread.HardOff = on;
            if (on && injuredBreathSource != null) injuredBreathSource.volume = 0f;
        }

        public void SetVisible(bool visible)
        {
            if (leninRoot == null) return;
            foreach (var r in leninRoot.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            if (dread != null) dread.Suppressed = !visible;
            if (injuredBreathSource != null) injuredBreathSource.volume = visible ? 0.78f : 0f;
        }

        /// <summary>Caçada dentro da delegacia: patrulha os pontos do interior; com <paramref name="huntPlayer"/> já sai investigando a Clear.</summary>
        public void ActivateForPrecinctHunt(Transform[] patrolPoints, Vector3 from, Vector3? investigate, float speed)
        {
            if (leninRoot == null) return;
            retreatedAtPrecinct = false;
            activeInWorld = true;
            leninRoot.SetActive(true);
            SetVisible(true);
            if (navAgent != null) navAgent.enabled = true;
            WarpOnNavMesh(from);
            if (killerCapture != null) killerCapture.enabled = true;
            if (patrolBehavior != null && patrolPoints != null && patrolPoints.Length > 0)
                patrolBehavior.SetPatrolPoints(patrolPoints, speed, restartFromStart: true);
            if (antagonistAI != null)
            {
                antagonistAI.ResumeFromDirector();
                if (investigate.HasValue) antagonistAI.InvestigateFromDirector(SampleNearestNavMesh(investigate.Value, 4f));
            }
            StartInjuredBreath();
        }

        private void StartInjuredBreath()
        {
            if (injuredBreathSource == null || injuredBreathLoop == null)
                return;
            injuredBreathSource.clip = injuredBreathLoop;
            injuredBreathSource.loop = true;
            injuredBreathSource.spatialBlend = 1f;
            injuredBreathSource.volume = 0.78f;
            if (!injuredBreathSource.isPlaying)
                injuredBreathSource.Play();
        }

        private void WarpOnNavMesh(Vector3 desired)
        {
            Vector3 pos = SampleNearestNavMesh(desired, 8f);
            if (navAgent != null && navAgent.enabled)
            {
                navAgent.Warp(pos);
                navAgent.isStopped = false;
            }
            else if (leninRoot != null)
            {
                leninRoot.transform.position = pos;
            }
        }

        private static Vector3 SampleNearestNavMesh(Vector3 pos, float radius)
        {
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, radius, NavMesh.AllAreas))
                return hit.position;
            return pos;
        }
    }
}
