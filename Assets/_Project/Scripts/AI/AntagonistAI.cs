using UnityEngine;
using UnityEngine.AI;
using TheDelivery.Player;

namespace TheDelivery.AI
{
    /// <summary>
    /// Máquina de estados do Antagonist. Orquestra os sensores (<see cref="AIVision"/>
    /// e <see cref="AIHearing"/>) e a <see cref="PatrolBehavior"/> para transformar
    /// "o que os sensores percebem" em "o que o antagonista faz". Conduz o
    /// <see cref="NavMeshAgent"/> diretamente e delega a patrulha ao
    /// <see cref="PatrolBehavior"/>, pausando-o quando assume o controle.
    ///
    /// Fluxo dos estados:
    /// <list type="bullet">
    /// <item><b>Patrol</b> — comportamento padrão (PatrolBehavior ativo).</item>
    /// <item><b>Suspicious</b> — ouviu algo: vai até a fonte do som e dá uma olhada.</item>
    /// <item><b>Search</b> — perdeu o player: procura por pontos próximos à última
    /// posição conhecida antes de desistir.</item>
    /// <item><b>Chase</b> — está vendo o player: persegue em tempo real.</item>
    /// <item><b>Attack</b> — alcançou o player: trava o movimento (game over placeholder).</item>
    /// </list>
    ///
    /// Visão tem prioridade sobre audição. A FSM apenas CONSOME as properties dos
    /// sensores — não os modifica. Se o player se esconde sendo visto, o
    /// <see cref="PlayerHiding"/> avisa via <see cref="OnPlayerHidWhileSeen"/> e o
    /// esconderijo fica comprometido (caça direta ao spot). A cena de morte real
    /// fica para etapas futuras.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(PatrolBehavior))]
    [RequireComponent(typeof(AIVision))]
    [RequireComponent(typeof(AIHearing))]
    public sealed class AntagonistAI : MonoBehaviour
    {
        public enum AIState
        {
            Patrol,      // patrulhando normalmente
            Suspicious,  // ouviu algo, vai investigar o local
            Search,      // perdeu o player, procura nas redondezas
            Chase,       // vê o player, persegue diretamente
            Attack       // alcançou o player (game over placeholder)
        }

        private const string PlayerTag = "Player";

        [Header("References")]
        [Tooltip("NavMeshAgent do antagonista. Se vazio, busca via GetComponent no Start.")]
        [SerializeField] private NavMeshAgent agent;
        [Tooltip("PatrolBehavior do antagonista. Se vazio, busca via GetComponent no Start.")]
        [SerializeField] private PatrolBehavior patrol;
        [Tooltip("Sensor de visão. Se vazio, busca via GetComponent no Start.")]
        [SerializeField] private AIVision vision;
        [Tooltip("Sensor de audição. Se vazio, busca via GetComponent no Start.")]
        [SerializeField] private AIHearing hearing;
        [Tooltip("PlayerController travado quando o antagonista alcança o player. Se vazio, busca pela tag 'Player' no Start.")]
        [SerializeField] private PlayerController playerController;

        [Header("Speeds")]
        [Tooltip("Velocidade ao patrulhar (m/s). Deve casar com o patrolSpeed do PatrolBehavior.")]
        [SerializeField] private float patrolSpeed = 2f;
        [Tooltip("Velocidade ao investigar (Suspicious) ou procurar (Search).")]
        [SerializeField] private float suspiciousSpeed = 2.5f;
        [Tooltip("Velocidade ao perseguir (Chase). Maior que a patrulha, mas o player correndo escapa.")]
        [SerializeField] private float chaseSpeed = 3.5f;

        /// <summary>Velocidade de perseguição; um diretor pode afinar por ato (Ato 5: 3,8 m/s).</summary>
        public float ChaseSpeed { get => chaseSpeed; set => chaseSpeed = Mathf.Max(0.1f, value); }

        [Header("Timings")]
        [Tooltip("Tempo parado olhando em volta ao chegar na fonte do som (Suspicious).")]
        [SerializeField] private float investigationLookTime = 3f;
        [Tooltip("Duração total da busca antes de voltar a patrulhar (Search).")]
        [SerializeField] private float searchDuration = 8f;
        [Tooltip("Tempo que o antagonista continua indo à última posição após perder o player de vista (Chase).")]
        [SerializeField] private float chaseMemory = 4f;

        [Header("Distances")]
        [Tooltip("Folga somada à stoppingDistance para considerar que chegou ao destino.")]
        [SerializeField] private float arrivalThreshold = 0.5f;
        [Tooltip("Distância em que o antagonista alcança o player e parte para o ataque.")]
        [SerializeField] private float attackRange = 1.5f;
        [Tooltip("Raio ao redor da última posição conhecida onde a busca sorteia pontos.")]
        [SerializeField] private float searchRadius = 4f;

        [Header("Animation")]
        [Tooltip("Animator do modelo visual riggado. Se vazio, busca via GetComponentInChildren no Start. " +
                 "Pode ficar nulo (ex.: prefab ainda com cubo placeholder) — nesse caso a FSM ignora a animação.")]
        [SerializeField] private Animator animator;
        [Tooltip("Nome do parâmetro float de velocidade no AnimatorController (Idle/Walking/Running).")]
        [SerializeField] private string speedParam = "Speed";
        [Tooltip("Nome do parâmetro bool de perseguição no AnimatorController (true só no estado Chase).")]
        [SerializeField] private string chasingParam = "IsChasing";
        [Tooltip("Nome da layer mascarada (Avatar Mask de corpo superior) que toca o Sneak só do tronco " +
                 "pra cima. Acionada por peso via código ao parar num ponto de patrulha; as pernas seguem " +
                 "vindo da Base Layer (Idle). Existe só no AntagonistFSM.")]
        [SerializeField] private string sneakLayerName = "UpperBody";
        [Tooltip("Nome do estado de espreita dentro da layer mascarada. Usado para tocá-lo do início e " +
                 "detectar quando termina.")]
        [SerializeField] private string sneakStateName = "Sneak";
        [Tooltip("Tempo (s) de fade do peso da layer de Sneak ao entrar/sair, pra não dar 'pop' no tronco.")]
        [SerializeField] private float sneakBlendTime = 0.2f;

        [Header("Microfone (barulho no esconderijo)")]
        [Tooltip("Distância máxima (m, no plano) em que o killer ouve o barulho crítico do microfone. " +
                 "0 = ouve de qualquer lugar (o apartamento é pequeno e silencioso).")]
        [Min(0f)]
        [SerializeField] private float micHearingRadius = 0f;

        [Header("Debug")]
        [Tooltip("Loga as transições de estado no Console.")]
        [SerializeField] private bool showStateInConsole = true;

        /// <summary>Estado atual da FSM (útil para depuração e para outros sistemas).</summary>
        public AIState CurrentState { get; private set; } = AIState.Patrol;

        /// <summary>
        /// O antagonista alcançou o player (estado Attack). O parâmetro é o esconderijo de
        /// onde ele vai ser arrancado, ou null se foi pego a céu aberto.
        /// </summary>
        public event System.Action<HideSpot> PlayerCaught;

        /// <summary>Esconderijo do último Attack (null = pego fora de esconderijo).</summary>
        public HideSpot CaughtHideSpot { get; private set; }

        private float stateTimer;          // cronômetro do estado atual (Suspicious/Search)
        private float chaseLostTimer;       // tempo desde que perdeu o player de vista (Chase)
        private bool reachedTarget;         // já chegou ao destino do estado atual?
        private Vector3 investigationPoint; // ponto de investigação / centro da busca
        private Vector3 lastSetDestination; // último destino enviado ao agent (evita SetDestination redundante)

        // Esconderijo comprometido: o antagonista viu o player entrar, então SABE onde
        // ele está e vai tirá-lo de lá — ignorando a proteção normal de IsHidden.
        private HideSpot compromisedHideSpot;
        private bool huntingCompromisedSpot;

        // Limiar mínimo de deslocamento do alvo para reemitir SetDestination (otimização).
        private const float DestinationRefreshThreshold = 0.5f;
        // Velocidade de "varredura" ao olhar em volta no estado Suspicious (graus/s).
        private const float LookAroundSpeed = 60f;

        // Hashes dos parâmetros do Animator (resolvidos no Start a partir dos nomes acima).
        private int speedHash;
        private int chasingHash;

        // Borda de subida do "parado em ponto de patrulha": dispara o Sneak uma única vez por parada.
        private bool wasWaitingAtPoint;

        // Espreita (Sneak) na layer mascarada de corpo superior.
        private int sneakLayerIndex = -1;       // índice da layer UpperBody (-1 = controller sem ela)
        private bool sneaking;                   // o Sneak está tocando (peso subindo/no ar)
        private bool sneakStarted;               // o Play já surtiu efeito (normalizedTime resetou)
        private float sneakLayerWeight;          // peso atual da layer (lerpado pra suavizar)
        private Quaternion lockedSneakRotation;  // orientação congelada enquanto a layer influencia

        // Componentes no Awake (roda no SetActive(true)): o diretor pode ativar o antagonista e
        // chamar ResumeFromDirector no MESMO quadro, antes do Start (salto de debug ao Beat 7).
        private void Awake()
        {
            ProximityHeartbeat.Track(gameObject);
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (patrol == null) patrol = GetComponent<PatrolBehavior>();
            if (vision == null) vision = GetComponent<AIVision>();
            if (hearing == null) hearing = GetComponent<AIHearing>();
            if (animator == null) animator = GetComponentInChildren<Animator>();

            speedHash = Animator.StringToHash(speedParam);
            chasingHash = Animator.StringToHash(chasingParam);
            if (animator != null)
                sneakLayerIndex = animator.GetLayerIndex(sneakLayerName);
        }

        private void Start()
        {

            // Referência serializada primeiro; a busca por tag é só o fallback para a
            // cena em que o campo ficou vazio (mesmo padrão do PlayerHiding).
            if (playerController == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag(PlayerTag);
                if (player != null)
                    playerController = player.GetComponent<PlayerController>();
            }

            // Inicia patrulhando. O PatrolBehavior inicia a própria rotina no Start dele;
            // aqui só garantimos a velocidade e o estado inicial — a menos que o diretor já
            // tenha posto a FSM em outro estado antes deste Start (salto de debug).
            if (CurrentState == AIState.Patrol)
                agent.speed = patrolSpeed;
        }

        // Só ouve o microfone com a FSM LIGADA: suspensa pelo diretor (enabled=false), quem
        // decide é o diretor (ver Act4Director.OnMicCriticalNoise).
        private void OnEnable() => MicrophoneNoiseSensor.CriticalNoiseDetected += OnMicCriticalNoise;
        private void OnDisable() => MicrophoneNoiseSensor.CriticalNoiseDetected -= OnMicCriticalNoise;

        private void OnMicCriticalNoise(HideSpot spot, Vector3 origin)
        {
            if (micHearingRadius > 0f && HorizontalDistance(transform.position, origin) > micHearingRadius)
            {
                if (showStateInConsole)
                    Debug.Log("[AntagonistAI] Barulho do esconderijo longe demais — não ouviu.", this);
                return;
            }

            OnPlayerHeardWhileHiding(spot);
        }

        private void Update()
        {
            switch (CurrentState)
            {
                case AIState.Patrol:
                    HandlePatrol();
                    break;
                case AIState.Suspicious:
                    HandleSuspicious();
                    break;
                case AIState.Search:
                    HandleSearch();
                    break;
                case AIState.Chase:
                     HandleChase();
                    break;
                case AIState.Attack:
                    HandleAttack();
                    break;
            }

            UpdateAnimator();
        }

        /// <summary>
        /// Traduz o estado da FSM para os parâmetros do Animator (Idle/Walking/Running):
        /// <c>Speed</c> recebe a velocidade horizontal do agente (separa parado de andando)
        /// e <c>IsChasing</c> fica true só no <see cref="AIState.Chase"/> (dispara o Running,
        /// usado no Ato 4). No-op se não houver Animator — a prefab pode estar com o cubo
        /// placeholder, sem rig.
        /// </summary>
        private void UpdateAnimator()
        {
            if (animator == null)
                return;

            Vector3 planarVelocity = agent.velocity;
            planarVelocity.y = 0f;
            animator.SetFloat(speedHash, planarVelocity.magnitude);
            animator.SetBool(chasingHash, CurrentState == AIState.Chase);

            // Espreita (Sneak): tocada numa layer mascarada de CORPO SUPERIOR, então só o tronco
            // pra cima é afetado — as pernas continuam vindo da Base Layer (Idle), plantadas.
            // Dispara UMA vez na borda de subida de IsWaitingAtPoint e só em Patrol — paradas de
            // outros estados (Suspicious/Attack) não acionam o Sneak.
            bool waitingAtPoint = CurrentState == AIState.Patrol
                && patrol != null
                && patrol.IsWaitingAtPoint;

            if (waitingAtPoint && !wasWaitingAtPoint)
                BeginSneak();

            wasWaitingAtPoint = waitingAtPoint;

            UpdateSneak();
        }

        // --- Espreita (Sneak) na layer de corpo superior ------------------

        /// <summary>
        /// Inicia o Sneak ao parar num ponto de patrulha: toca o clipe do início na layer
        /// mascarada e trava a rotação do antagonista (desliga <c>updateRotation</c> e guarda
        /// a orientação atual, reforçada no <see cref="LateUpdate"/>) para ele não girar durante
        /// a espreita. No-op se o controller não tiver a layer.
        /// </summary>
        private void BeginSneak()
        {
            if (sneakLayerIndex < 0)
                return;

            sneaking = true;
            sneakStarted = false;
            lockedSneakRotation = transform.rotation;
            if (agent != null)
                agent.updateRotation = false;

            // Toca o Sneak do frame 0 (a layer pode estar com o clipe em loop ao fundo, peso 0).
            animator.Play(sneakStateName, sneakLayerIndex, 0f);
        }

        /// <summary>
        /// Mantém o Sneak: faz o peso da layer subir/descer suavemente, encerra quando o clipe
        /// toca uma vez (normalizedTime &gt;= 1) e corta na hora se a FSM deixar a patrulha
        /// (ex.: virou Chase). Enquanto a layer influencia (peso &gt; 0), a rotação fica travada;
        /// ao zerar, devolve o <c>updateRotation</c> ao agente.
        /// </summary>
        private void UpdateSneak()
        {
            if (sneakLayerIndex < 0)
                return;

            // Saiu da patrulha: corta o Sneak imediatamente para não atrasar a perseguição.
            if (sneaking && CurrentState != AIState.Patrol)
            {
                sneaking = false;
                sneakLayerWeight = 0f;
            }

            // Detecta o fim do clipe — mas só DEPOIS que o animator.Play surte efeito. O Play é
            // aplicado no próximo passo de avaliação do Animator, então no mesmo frame o
            // normalizedTime ainda é o "velho" (o clipe roda em loop ao fundo com peso 0 e já está
            // >= 1). Espera o tempo resetar pra perto de 0 (sneakStarted) antes de checar o fim,
            // senão o Sneak encerraria na hora e só o Idle da base apareceria.
            if (sneaking)
            {
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(sneakLayerIndex);
                if (info.IsName(sneakStateName))
                {
                    if (!sneakStarted)
                    {
                        if (info.normalizedTime < 0.5f)
                            sneakStarted = true;
                    }
                    else if (info.normalizedTime >= 1f)
                    {
                        sneaking = false;
                    }
                }
            }

            float target = sneaking ? 1f : 0f;
            float step = sneakBlendTime <= 0f ? 1f : Time.deltaTime / sneakBlendTime;
            sneakLayerWeight = Mathf.MoveTowards(sneakLayerWeight, target, step);
            animator.SetLayerWeight(sneakLayerIndex, sneakLayerWeight);

            // Devolve a rotação ao agente assim que a layer deixa de influenciar.
            if (sneakLayerWeight <= 0f && agent != null && !agent.updateRotation)
                agent.updateRotation = true;
        }

        private void LateUpdate()
        {
            // Congela a orientação enquanto o Sneak influencia, mesmo contra velocidade residual.
            if (sneakLayerWeight > 0f)
                transform.rotation = lockedSneakRotation;
        }

        // --- Handlers ------------------------------------------------------

        private void HandlePatrol()
        {
            if (vision.CanSeePlayer)
            {
                TransitionTo(AIState.Chase);
                return;
            }

            if (hearing.CanHearPlayer)
            {
                investigationPoint = hearing.LastHeardPosition;
                TransitionTo(AIState.Suspicious);
            }
        }

        private void HandleSuspicious()
        {
            // Visão sempre tem prioridade.
            if (vision.CanSeePlayer)
            {
                TransitionTo(AIState.Chase);
                return;
            }

            // Ouviu de novo: reorienta a investigação para a nova posição.
            if (hearing.CanHearPlayer)
            {
                investigationPoint = hearing.LastHeardPosition;
                SetDestination(investigationPoint, force: true);
                reachedTarget = false;
                stateTimer = 0f;
                return;
            }

            if (!reachedTarget)
            {
                if (HasReachedDestination())
                    reachedTarget = true;
                return;
            }

            // Chegou: varre o ambiente girando devagar por um tempo, depois procura.
            transform.Rotate(0f, LookAroundSpeed * Time.deltaTime, 0f);
            stateTimer += Time.deltaTime;
            if (stateTimer >= investigationLookTime)
                TransitionTo(AIState.Search);
        }

        private void HandleSearch()
        {
            if (vision.CanSeePlayer)
            {
                TransitionTo(AIState.Chase);
                return;
            }

            stateTimer += Time.deltaTime;
            if (stateTimer >= searchDuration)
            {
                TransitionTo(AIState.Patrol);
                return;
            }

            // Ao chegar no ponto atual, sorteia o próximo ponto próximo à última posição.
            if (HasReachedDestination())
                SetDestination(GetRandomSearchPoint(), force: true);
        }

        private void HandleChase()
        {
            // Esconderijo comprometido tem prioridade: ele viu o player entrar e vai
            // direto ao spot, ignorando que CanSeePlayer agora é false (IsHidden bloqueia).
            if (huntingCompromisedSpot)
            {
                HandleCompromisedHunt();
                return;
            }

            // Checagem de ataque PRIMEIRO, independente do cone de visão. Se o player
            // está dentro do attackRange (mesmo colado/ultrapassado, fora do cone),
            // o ataque dispara. A proteção !hidden mantém o esconderijo furtivo seguro.
            if (vision.PlayerTransform != null)
            {
                bool hidden = PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden;
                if (!hidden && HorizontalDistance(transform.position, vision.PlayerTransform.position) <= attackRange)
                {
                    TransitionTo(AIState.Attack);
                    return;
                }
            }

            if (vision.CanSeePlayer)
            {
                chaseLostTimer = 0f;

                if (vision.PlayerTransform != null)
                {
                    Vector3 playerPos = vision.PlayerTransform.position;
                    SetDestination(playerPos, force: true);
                }
                return;
            }

            // Perdeu de vista: continua indo à última posição conhecida por um tempo.
            chaseLostTimer += Time.deltaTime;
            SetDestination(vision.LastKnownPlayerPosition, force: true);

            if (chaseLostTimer >= chaseMemory)
            {
                investigationPoint = vision.LastKnownPlayerPosition;
                TransitionTo(AIState.Search);
            }
        }

        /// <summary>
        /// Caça a um esconderijo comprometido: vai direto à posição do hide spot e,
        /// ao alcançá-la, captura o player mesmo escondido (ele foi visto entrando).
        /// Se o player sair do esconderijo antes de ser alcançado, a caça é cancelada
        /// e o Chase normal volta a decidir o comportamento.
        /// </summary>
        private void HandleCompromisedHunt()
        {
            // O player saiu do spot (ou o spot sumiu): a "certeza" acabou, volta ao normal.
            bool stillHidingHere = compromisedHideSpot != null
                && PlayerHiding.Instance != null
                && PlayerHiding.Instance.IsHidden
                && PlayerHiding.Instance.CurrentHideSpot == compromisedHideSpot;

            if (!stillHidingHere)
            {
                huntingCompromisedSpot = false;
                compromisedHideSpot = null;
                chaseLostTimer = 0f; // dá fôlego ao Chase normal antes de cair em Search
                return;
            }

            // Vai até a FRENTE do esconderijo (onde dá para abrir e puxar), não para dentro dele.
            Vector3 spotPos = GetCompromisedSpotPosition();
            Vector3 extraction = compromisedHideSpot.GetExtractionPosition();
            SetDestination(extraction, force: false);

            if (HorizontalDistance(transform.position, spotPos) <= attackRange ||
                HorizontalDistance(transform.position, extraction) <= agent.stoppingDistance + arrivalThreshold)
                TransitionTo(AIState.Attack);
        }

        private void HandleAttack()
        {
            // Estado terminal por enquanto: nada a processar.
        }

        // --- Transições ----------------------------------------------------

        /// <summary>
        /// Troca de estado fazendo o setup de entrada do novo estado (velocidade,
        /// pausa/retoma a patrulha, reset de timers e destino inicial).
        /// </summary>
        private void TransitionTo(AIState newState)
        {
            if (showStateInConsole)
                Debug.Log($"[AntagonistAI] {CurrentState} -> {newState}", this);

            CurrentState = newState;
            stateTimer = 0f;
            reachedTarget = false;

            switch (newState)
            {
                case AIState.Patrol:
                    agent.speed = patrolSpeed;
                    ResumeAgent();
                    patrol.ResumePatrol();
                    break;

                case AIState.Suspicious:
                    TakeOverAgent(suspiciousSpeed);
                    SetDestination(investigationPoint, force: true);
                    break;

                case AIState.Search:
                    TakeOverAgent(suspiciousSpeed);
                    // Começa indo ao centro (última posição conhecida); depois sorteia pontos.
                    SetDestination(investigationPoint, force: true);
                    break;

                case AIState.Chase:
                    TakeOverAgent(chaseSpeed);
                    chaseLostTimer = 0f;
                    if (vision.PlayerTransform != null)
                        SetDestination(vision.PlayerTransform.position, force: true);
                    break;

                case AIState.Attack:
                    // Guarda o spot ANTES de limpar: quem trata a captura precisa saber de onde arrancar.
                    HideSpot caughtSpot = huntingCompromisedSpot ? compromisedHideSpot : null;
                    huntingCompromisedSpot = false;
                    compromisedHideSpot = null;
                    patrol.PausePatrol();
                    StopAgent();
                    if (playerController != null)
                        playerController.CanMove = false;
                    Debug.Log(caughtSpot != null
                        ? $"[AntagonistAI] GAME OVER - arrancou o player do esconderijo {caughtSpot.name}."
                        : "[AntagonistAI] GAME OVER - o antagonista alcançou o player.", this);
                    OnPlayerCaught(caughtSpot);
                    break;
            }
        }

        /// <summary>
        /// Captura do player. Repassa via <see cref="PlayerCaught"/>: o
        /// <see cref="HideSpotPullOut"/> encena o "abrir e puxar" quando há esconderijo, e o
        /// diretor do ato decide o que vem depois (reinício do beat).
        /// </summary>
        public void OnPlayerCaught(HideSpot fromHideSpot)
        {
            CaughtHideSpot = fromHideSpot;
            PlayerCaught?.Invoke(fromHideSpot);
        }

        /// <summary>
        /// O player fez barulho crítico no microfone estando escondido em <paramref name="spot"/>:
        /// o antagonista interrompe o que estiver fazendo (patrulha, busca), vai direto ao
        /// esconderijo e o abre — mesma caçada do "esconderijo comprometido".
        /// </summary>
        public void OnPlayerHeardWhileHiding(HideSpot spot)
        {
            if (spot == null || CurrentState == AIState.Attack)
                return;

            if (showStateInConsole)
                Debug.Log($"[AntagonistAI] OUVIU o player no esconderijo {spot.name} — indo abrir.", this);

            OnPlayerHidWhileSeen(spot);
        }

        /// <summary>
        /// Chamado pelo <see cref="PlayerHiding"/> quando o player se esconde ENQUANTO
        /// o antagonista o estava vendo. O esconderijo fica "comprometido": o antagonista
        /// sabe exatamente onde o player está e vai tirá-lo de lá, ignorando IsHidden.
        /// </summary>
        public void OnPlayerHidWhileSeen(HideSpot spot)
        {
            if (spot == null)
                return;

            compromisedHideSpot = spot;
            huntingCompromisedSpot = true;
            investigationPoint = GetCompromisedSpotPosition();
            TransitionTo(AIState.Chase);
        }

        // --- Controle do agente --------------------------------------------

        /// <summary>Assume o controle do NavMeshAgent: pausa a patrulha, libera o movimento e ajusta a velocidade.</summary>
        private void TakeOverAgent(float speed)
        {
            patrol.PausePatrol();
            ResumeAgent();
            agent.speed = speed;
        }

        private void ResumeAgent()
        {
            if (agent.isOnNavMesh)
                agent.isStopped = false;
        }

        private void StopAgent()
        {
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
        }

        /// <summary>
        /// Suspende a FSM para que um sistema externo (ex.: o Act4Director) assuma o
        /// controle direto do NavMeshAgent — usado no "respiro enganoso" do Beat 4,
        /// em que o Director conduz o antagonista para fora de cena. Pausa a patrulha
        /// (senão o <see cref="PatrolBehavior"/> continuaria emitindo SetDestination e
        /// disputaria o agente) e desliga o Update da FSM. O NavMeshAgent permanece
        /// ATIVO: quem assume deve fazer <c>agent.isStopped = false</c> e SetDestination.
        /// Reabilite com <c>enabled = true</c> quando a FSM precisar voltar (clímax).
        /// </summary>
        public void SuspendForDirector()
        {
            // Encerra um Sneak em andamento e devolve a rotação ao agente antes do Director assumir.
            sneaking = false;
            sneakLayerWeight = 0f;
            if (sneakLayerIndex >= 0 && animator != null)
                animator.SetLayerWeight(sneakLayerIndex, 0f);
            if (agent != null)
                agent.updateRotation = true;

            if (patrol != null)
                patrol.PausePatrol();
            enabled = false;
        }

        /// <summary>
        /// Reverte <see cref="SuspendForDirector"/> e devolve o controle à FSM —
        /// usado no clímax (Beat 7), quando o antagonista volta à cena e precisa
        /// voltar a caçar. Reabilita o Update (que <c>SuspendForDirector</c> havia
        /// desligado com <c>enabled = false</c>) e reentra em <see cref="AIState.Patrol"/>
        /// via <see cref="TransitionTo"/>, que rearma o agente (ResumeAgent), a
        /// velocidade e a patrulha. A partir daí o Update escala sozinho para
        /// Suspicious/Chase assim que os sensores perceberem o player. Necessário
        /// porque, após <c>SetActive(false)→SetActive(true)</c>, nem o <c>Start</c>
        /// roda de novo nem o <c>enabled</c> volta a true sozinho.
        /// </summary>
        public void ResumeFromDirector()
        {
            enabled = true;
            TransitionTo(AIState.Patrol);
        }

        /// <summary>Volta à FSM já desconfiado, indo investigar <paramref name="point"/> (ex.: um barulho forte que o
        /// diretor sabe que ele ouviu de longe, como um gerador ligando no Ato 5).</summary>
        public void InvestigateFromDirector(Vector3 point)
        {
            enabled = true;
            if (patrol != null) patrol.PausePatrol();
            investigationPoint = point;
            TransitionTo(AIState.Suspicious);
        }

        /// <summary>Volta à FSM já perseguindo o player (sabe onde ela está), na velocidade dada. Usado pelo Ato 7
        /// quando a Clear não sai do lugar de onde atirou: ele vem direto, por fora da vista dela.</summary>
        public void ChaseFromDirector(float speed)
        {
            enabled = true;
            if (patrol != null) patrol.PausePatrol();
            if (vision != null && vision.PlayerTransform != null) investigationPoint = vision.PlayerTransform.position;
            TransitionTo(AIState.Chase);
            if (agent != null) agent.speed = Mathf.Max(agent.speed, speed);
        }

        /// <summary>
        /// Define o destino do agente evitando chamadas redundantes: quando
        /// <paramref name="force"/> é false, só reemite se o alvo se moveu além de
        /// <see cref="DestinationRefreshThreshold"/> desde o último SetDestination.
        /// </summary>
        private void SetDestination(Vector3 worldPosition, bool force)
        {
            if (!agent.isOnNavMesh)
                return;

            if (!force &&
                (worldPosition - lastSetDestination).sqrMagnitude <
                    DestinationRefreshThreshold * DestinationRefreshThreshold)
            {
                return;
            }

            lastSetDestination = worldPosition;
            agent.SetDestination(worldPosition);
        }

        private bool HasReachedDestination()
        {
            if (!agent.isOnNavMesh || agent.pathPending)
                return false;
            return agent.remainingDistance <= agent.stoppingDistance + arrivalThreshold;
        }

        /// <summary>Distância no plano horizontal (XZ), ignorando diferença de altura.</summary>
        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>Posição mundial do esconderijo comprometido (fallback no próprio transform).</summary>
        private Vector3 GetCompromisedSpotPosition()
        {
            if (compromisedHideSpot == null)
                return transform.position;

            Transform hide = compromisedHideSpot.GetHidePosition();
            return hide != null ? hide.position : compromisedHideSpot.transform.position;
        }

        /// <summary>Sorteia um ponto válido no NavMesh dentro de <see cref="searchRadius"/> do centro de busca.</summary>
        private Vector3 GetRandomSearchPoint()
        {
            Vector2 offset = Random.insideUnitCircle * searchRadius;
            Vector3 candidate = investigationPoint + new Vector3(offset.x, 0f, offset.y);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, searchRadius, NavMesh.AllAreas))
                return hit.position;

            return investigationPoint;
        }

        private void OnDrawGizmos()
        {
            if (!Application.isPlaying)
                return;

            Color stateColor = CurrentState switch
            {
                AIState.Chase => Color.red,
                AIState.Attack => Color.magenta,
                AIState.Search => new Color(1f, 0.5f, 0f), // laranja
                AIState.Suspicious => Color.yellow,
                _ => Color.green
            };

            Gizmos.color = stateColor;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 2.2f, 0.25f);

            if (CurrentState == AIState.Suspicious || CurrentState == AIState.Search)
            {
                Gizmos.DrawWireSphere(investigationPoint, 0.2f);
                if (CurrentState == AIState.Search)
                    Gizmos.DrawWireSphere(investigationPoint, searchRadius);
            }
        }
    }
}
