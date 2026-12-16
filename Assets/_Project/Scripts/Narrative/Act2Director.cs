using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Player;
using static TheDelivery.Narrative.DirectorUtility;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// Beats da sequência do Ato 2 (recepção do prédio). A ordem do enum é a ordem
    /// cronológica da experiência. Pular para um beat via <c>startBeat</c>/teclas
    /// de debug, no mesmo espírito do <see cref="Act1Director"/>/<see cref="Act4Director"/>.
    /// </summary>
    public enum Act2Beat
    {
        None = 0,
        Arrival = 1,            // Beat 1: Clear chega no prédio (anda livre)
        ReceptionistAbsent = 2, // Beat 2: estranha o balcão vazio (a semente)
        Investigation = 3,      // Beat 3: explora; o gate é a porta da sala de produtos
        JanitorScare = 4,       // Beat 4: o zelador "desliza" para a vista ao abrir a porta (falso susto)
        JanitorDialogue = 5,    // Beat 5: conversa automática com o zelador (red herring)
        GoToElevator = 6        // Beat 6: elevador liberado -> transição para o apartamento
    }

    /// <summary>
    /// "Maestro" do Ato 2. Conduz a cena da recepção beat a beat por coroutines
    /// sequenciais — cada beat é uma coroutine isolada e o avanço é explícito via
    /// <see cref="BeatDirector{TBeat}.AdvanceToBeat"/>, espelhando o <see cref="Act1Director"/>. Não
    /// desenha UI: dispara pensamentos pelo <see cref="ThoughtSystem"/>, a conversa
    /// pelo <see cref="DialogueSystem"/>, comanda o susto scriptado do zelador e lê o
    /// gate da porta (<see cref="ProductsRoomDoor"/>). A transição final delega ao
    /// <see cref="GameManager"/>.
    ///
    /// Diferente do Ato 1, NÃO há despertar: a Clear chega andando. O director apenas
    /// GARANTE o estado inicial livre do player (ver <see cref="EnsurePlayerFree"/>),
    /// evitando herdar estado travado de outra cena.
    ///
    /// Expansão: para um beat novo, implemente <c>BeatXxx()</c>, encadeie
    /// <see cref="BeatDirector{TBeat}.AdvanceToBeat"/> ao final e registre o case no switch.
    /// </summary>
    public sealed class Act2Director : BeatDirector<Act2Beat>
    {
        [Header("Referências")]
        [Tooltip("PlayerController travado/liberado ao longo dos beats.")]
        [SerializeField] private PlayerController playerController;
        [Tooltip("PlayerInteraction do player (garantido habilitado no início).")]
        [SerializeField] private PlayerInteraction playerInteraction;
        [Tooltip("UI \"Pressione Espaço para levantar\" (se a cena herdar uma). Garantido desativado no início. Opcional.")]
        [SerializeField] private GameObject standUpPrompt;

        [Header("Áudio")]
        [Tooltip("AudioSource 2D para os sons scriptados (susto, elevador). Auto-criado se vazio. NÃO marque \"Play On Awake\".")]
        [SerializeField] private AudioSource audioSource;

        [Header("Beat 1 - Chegada")]
        [Tooltip("Pensamento inicial situando a chegada da Clear no prédio.")]
        [SerializeField] private ThoughtData arrivalThought;

        [Header("Beat 2 - Porteiro ausente (a semente)")]
        [Tooltip("Ponto perto do balcão; ao entrar nesta zona, dispara o estranhamento.")]
        [FormerlySerializedAs("porteiroAusenteZone")]
        [SerializeField] private Transform receptionistAbsentZone;
        [Tooltip("Raio (m) da zona do balcão.")]
        [FormerlySerializedAs("porteiroZoneRadius")]
        [SerializeField] private float receptionistZoneRadius = 2f;
        [Tooltip("GATILHO CONFIÁVEL (2026-11-30): o estranhamento do balcão também dispara quando a Clear chega a este raio " +
                 "(m) da porta do depósito — quem vai direto à porta não fica com ela trancada para sempre.")]
        [SerializeField] private float productsDoorTriggerRadius = 3f;
        [Tooltip("Rede de segurança (s): se ela não passar pelo balcão nem pela porta, o estranhamento dispara depois deste tempo na recepção.")]
        [SerializeField] private float receptionistFallbackSeconds = 25f;
        [Tooltip("Pensamento de estranhamento: o balcão está vazio.")]
        [FormerlySerializedAs("porteiroThought")]
        [SerializeField] private ThoughtData receptionistThought;
        /// <summary>
        /// A2-02 (2026-11-23): quando a Clear chega no balcão, o telefone dele toca UMA vez — e ninguém
        /// atende. O pensamento ("cadê ele?") espera o toque terminar. Som 3D no balcão.
        /// </summary>
        [Tooltip("Toque único do telefone do balcão quando a Clear chega (ninguém atende).")]
        [SerializeField] private AudioClip deskPhoneSound;
        [Tooltip("De onde o telefone toca (o balcão).")]
        [SerializeField] private Transform deskPhonePoint;
        [Range(0f, 1f)] [SerializeField] private float deskPhoneVolume = 0.42f; // mais baixo que o susto: é estranheza, não susto
        [Tooltip("Espera (s) entre o toque começar e o pensamento aparecer.")]
        [SerializeField] private float deskPhoneThoughtDelay = 2.6f;

        [Header("Beat 3 - Porta da sala (gate)")]
        [Tooltip("A porta interativa da sala de produtos. Armada no beat Investigation; ao abrir, dispara o susto.")]
        [FormerlySerializedAs("salaDoor")]
        [SerializeField] private ProductsRoomDoor productsRoomDoor;

        [Header("Beat 4 - Susto do zelador")]
        [Tooltip("Transform do zelador (placeholder). Parado na sala; desliza lateralmente para aparecer no susto.")]
        [FormerlySerializedAs("zeladorTransform")]
        [SerializeField] private Transform janitorTransform;
        [Tooltip("Som do susto (sting).")]
        [FormerlySerializedAs("somDoSusto")]
        [SerializeField] private AudioClip scareSound;
        [Tooltip("Duração (s) do deslize lateral do zelador.")]
        [SerializeField] private float slideDuration = 0.3f;
        [Tooltip("Distância (m) do deslize lateral, no eixo do próprio zelador (transform.right). Negativo desliza para o outro lado.")]
        [SerializeField] private float slideDistance = 1.5f;
        [Tooltip("Tempo (s) com o player travado durante o susto (deslize + folga).")]
        [SerializeField] private float scareFreezeDuration = 0.8f;
        /// <summary>
        /// A2-04/A2-06 (2026-11-23): antes do susto o zelador está TRABALHANDO atrás da porta (esfregão e
        /// balde, um emissor em loop) — é a pista sonora que faz o jogador querer abrir a sala. No susto o
        /// trabalho para, o balde tomba (o sting é diegético: assusta e se explica sozinho) e a sola dele
        /// chia no piso molhado ao deslizar para a vista.
        /// </summary>
        [Tooltip("O som do zelador trabalhando (emissor em loop). Desligado no susto.")]
        [SerializeField] private GameObject janitorWorkSound;
        [Tooltip("A sola dele chiando no piso ao deslizar para a vista.")]
        [SerializeField] private AudioClip janitorSlideSound;
        [Range(0f, 1f)] [SerializeField] private float janitorSlideVolume = 0.75f;
        [Tooltip("Volume do balde tombando (o som 3D, diegético).")]
        [Range(0f, 1f)] [SerializeField] private float scareVolume = 0.8f;
        /// <summary>
        /// 2026-11-23 (v3, "será o som base de jumpscare do jogo inteiro"): toca por <see cref="JumpscareAudio"/>,
        /// que abaixa todo o resto do jogo no instante do golpe. O clipe é o próprio <c>JumpscareHit</c> (sem variação da cena).
        /// 2026-11-23 ("o jumpscare deve ser mais forte e impactante"): o GOLPE 2D, no ouvido do jogador —
        /// estalo, sub-grave caindo, cluster grave, cordas raspando e salão — com o balde tombando 0,3 s depois,
        /// tudo masterizado num arquivo só (separados, golpe e balde somavam no mixer e clipavam). Com ele, o
        /// <see cref="scareSound"/> (o balde sozinho, 3D) fica de reserva. Antes do golpe, o silêncio: o
        /// esfregão para no instante em que a porta range (ele ouviu).
        /// </summary>
        [Tooltip("O susto-base do jogo (JumpscareHit, 2D, na cabeça do jogador). Vazio = toca só o balde (scareSound).")]
        [SerializeField] private AudioClip scareHitSound;
        [Range(0f, 1f)] [SerializeField] private float scareHitVolume = 1f;
        [Tooltip("Fade (s) do trabalho do zelador quando a porta começa a ranger.")]
        [SerializeField] private float janitorFreezeFade = 0.12f;

        [Header("Beat 5 - Diálogo do zelador")]
        [Tooltip("A conversa com o zelador (evasivo/estranho — red herring).")]
        [FormerlySerializedAs("zeladorDialogue")]
        [SerializeField] private DialogueData janitorDialogue;

        [Header("Beat 6 - Elevador")]
        [Tooltip("Ponto do elevador; ao entrar nesta zona (já liberado), dispara a transição.")]
        [FormerlySerializedAs("elevadorZone")]
        [SerializeField] private Transform elevatorZone;
        [Tooltip("Raio (m) da zona do elevador.")]
        [FormerlySerializedAs("elevadorRadius")]
        [SerializeField] private float elevatorRadius = 1.5f;
        [Tooltip("Som da porta do elevador fechando.")]
        [FormerlySerializedAs("somElevador")]
        [SerializeField] private AudioClip elevatorSound;
        [Tooltip("Atraso (s) após o som do elevador antes de trocar de cena.")]
        [FormerlySerializedAs("elevadorDelay")]
        [SerializeField] private float elevatorDelay = 1.5f;
        /// <summary>
        /// A2-07 (2026-11-23): o elevador em SEQUÊNCIA — botão, o sino da cabine chegando, as portas
        /// abrindo, fechando, e o motor subindo, que continua por cima do escurecimento (sobrevive à troca
        /// de cena). Com estes vazios, cai no som único antigo (<see cref="elevatorSound"/>).
        /// </summary>
        [Tooltip("Clique do botão de chamar.")]
        [SerializeField] private AudioClip elevatorButtonSound;
        [Tooltip("Sino da cabine chegando.")]
        [SerializeField] private AudioClip elevatorDingSound;
        [Tooltip("Portas abrindo.")]
        [SerializeField] private AudioClip elevatorDoorsOpenSound;
        [Tooltip("Portas fechando (baque no fim).")]
        [SerializeField] private AudioClip elevatorDoorsCloseSound;
        [Tooltip("Motor subindo — atravessa a troca de cena.")]
        [SerializeField] private AudioClip elevatorRideSound;
        [Tooltip("De onde o elevador soa (a porta do elevador).")]
        [SerializeField] private Transform elevatorSoundPoint;

        [Header("Debug")]
        [Tooltip("Beat inicial. Use para pular beats ao testar.")]
        [SerializeField] private Act2Beat startBeat = Act2Beat.Arrival;
        [Tooltip("Habilita teclas numéricas (1-6) para saltar entre beats.")]
        [SerializeField] private bool debugMode = false;

        // CharacterController do player — garantido habilitado no início (a cena
        // anterior pode tê-lo desabilitado em alguma cutscene).
        private CharacterController characterController;

        // Set pelo callback OnProductsRoomDoorOpened quando o player abre a porta da sala.
        // O beat Investigation espera por ele para avançar ao susto.
        private bool productsRoomDoorOpened;

        private void Start()
        {
            if (!HasRequiredReferences())
                return;

            characterController = playerController.GetComponent<CharacterController>();

            EnsureAudioSource();

            if (standUpPrompt != null)
                standUpPrompt.SetActive(false);

            AdvanceToBeat(startBeat);
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (debugMode)
                HandleDebugKeys();
#endif
        }

        /// <summary>Referências realmente obrigatórias; o resto é null-checked no uso.</summary>
        private bool HasRequiredReferences()
        {
            bool ok = true;

            if (playerController == null)
            {
                Debug.LogError("[Act2Director] playerController não atribuído no Inspector.", this);
                ok = false;
            }

            return ok;
        }

        /// <summary>
        /// Garante um AudioSource 2D utilizável para os sons scriptados (susto,
        /// elevador). Reaproveita um já presente no GameObject ou cria na hora —
        /// 2D (sempre audível), sem Play On Awake e sem loop. Espelha o
        /// <c>EnsureAudioSource</c> do <see cref="Act4Director"/>.
        /// </summary>
        private void EnsureAudioSource() =>
            audioSource = DirectorUtility.EnsureNarrativeAudioSource(this, audioSource);

        // --- Avanço de beats ----------------------------------------------

        /// <summary>A coroutine de cada beat (ver <see cref="BeatDirector{TBeat}"/>).</summary>
        protected override IEnumerator CreateBeatRoutine(Act2Beat beat) => beat switch
        {
            Act2Beat.Arrival            => BeatArrival(),
            Act2Beat.ReceptionistAbsent => BeatReceptionistAbsent(),
            Act2Beat.Investigation      => BeatInvestigation(),
            Act2Beat.JanitorScare       => BeatJanitorScare(),
            Act2Beat.JanitorDialogue    => BeatJanitorDialogue(),
            Act2Beat.GoToElevator       => BeatGoToElevator(),
            _ => null,
        };

        // --- BEAT 1: Arrival ----------------------------------------------

        /// <summary>
        /// Chegada: garante o estado livre do player (sem herdar travas de outra
        /// cena), dispara o pensamento de chegada e segue direto para o
        /// <see cref="Act2Beat.ReceptionistAbsent"/>, que monitora a aproximação do
        /// balcão. O player anda à vontade o tempo todo.
        /// </summary>
        private IEnumerator BeatArrival()
        {
            EnsurePlayerFree();

            ShowThought(arrivalThought);

            // Sem trava: a semente do estranhamento é plantada no próximo beat,
            // que vigia a zona do balcão enquanto o player explora.
            yield return null;
            AdvanceToBeat(Act2Beat.ReceptionistAbsent);
        }

        // --- BEAT 2: ReceptionistAbsent --------------------------------------

        /// <summary>
        /// A semente: quando o player se aproxima do balcão (entra na
        /// <see cref="receptionistAbsentZone"/>), dispara o estranhamento — o balcão
        /// está vazio. NÃO trava o player; apenas planta a inquietação e avança para
        /// a investigação (cujo gate real é a porta da sala).
        /// </summary>
        private IEnumerator BeatReceptionistAbsent()
        {
            EnsurePlayerFree();

            if (receptionistAbsentZone != null)
            {
                // Qualquer um dos três: perto do balcão, perto da porta do depósito, ou tempo esgotado.
                float waited = 0f;
                string why = null;
                while (why == null)
                {
                    waited += Time.deltaTime;
                    if (PlayerInZone(receptionistAbsentZone, receptionistZoneRadius)) why = "balcão";
                    else if (productsRoomDoor != null && PlayerInZone(productsRoomDoor.transform, productsDoorTriggerRadius)) why = "porta do depósito";
                    else if (receptionistFallbackSeconds > 0f && waited >= receptionistFallbackSeconds) why = "tempo";
                    if (why == null) yield return null;
                }
                Debug.Log($"[Act2Director] Estranhamento do balcão disparado ({why}).", this);
            }
            else
                Debug.LogWarning("[Act2Director] receptionistAbsentZone não atribuída; pulando o estranhamento do balcão.", this);

            // A2-02: o telefone do balcão toca UMA vez, ninguém atende — e só então ela estranha.
            if (deskPhoneSound != null)
            {
                Vector3 at = deskPhonePoint != null ? deskPhonePoint.position : receptionistAbsentZone != null ? receptionistAbsentZone.position : transform.position;
                DirectorUtility.PlayAt(deskPhoneSound, at, deskPhoneVolume, 1f, 1.2f, 16f);
                yield return new WaitForSeconds(Mathf.Max(0f, deskPhoneThoughtDelay));
            }

            ShowThought(receptionistThought);

            AdvanceToBeat(Act2Beat.Investigation);
        }

        // --- BEAT 3: Investigation ----------------------------------------

        /// <summary>
        /// Investigação: o player explora livremente. O GATE é a porta da sala de
        /// produtos — armada aqui (<see cref="ProductsRoomDoor.Arm"/>), só agora
        /// aceita interação. Ao ser aberta, ela chama <see cref="OnProductsRoomDoorOpened"/>,
        /// que liga <see cref="productsRoomDoorOpened"/>; este beat aguarda esse flag e avança
        /// para o susto.
        /// </summary>
        private IEnumerator BeatInvestigation()
        {
            EnsurePlayerFree();

            productsRoomDoorOpened = false;
            JumpscareAudio.Preload(scareHitSound); // o susto carregado ANTES da porta: sem atraso no golpe
            if (productsRoomDoor != null)
            {
                productsRoomDoor.OpeningStarted -= OnProductsRoomDoorOpening;
                productsRoomDoor.OpeningStarted += OnProductsRoomDoorOpening;
                productsRoomDoor.Arm(OnProductsRoomDoorOpened);
                yield return new WaitUntil(() => productsRoomDoorOpened);
            }
            else
            {
                Debug.LogWarning("[Act2Director] productsRoomDoor não atribuída; sem gate para o susto. Avançando direto.", this);
            }

            AdvanceToBeat(Act2Beat.JanitorScare);
        }

        /// <summary>
        /// Callback da <see cref="ProductsRoomDoor"/> ao ser aberta (tecla de
        /// interação). Só tem efeito durante a investigação; liga o flag que o
        /// <see cref="BeatInvestigation"/> aguarda.
        /// </summary>
        private void OnProductsRoomDoorOpened()
        {
            productsRoomDoorOpened = true;
        }

        /// <summary>A porta começou a ranger: o zelador lá dentro para de esfregar (ouviu). O silêncio
        /// até o susto é o que faz o golpe bater.</summary>
        private void OnProductsRoomDoorOpening()
        {
            if (productsRoomDoor != null) productsRoomDoor.OpeningStarted -= OnProductsRoomDoorOpening;
            if (janitorWorkSound == null) return;
            var emitter = janitorWorkSound.GetComponent<AmbientSoundEmitter>();
            if (emitter != null) emitter.FadeOutAndStop(janitorFreezeFade);
            else janitorWorkSound.SetActive(false);
        }

        // --- BEAT 4: JanitorScare -----------------------------------------

        /// <summary>
        /// O falso susto: ao abrir a porta, o zelador (placeholder, parado na sala)
        /// DESLIZA lateralmente para entrar em vista com um sting de som; o player fica
        /// travado para "encarar". Ao fim do deslize ele PERMANECE na posição visível,
        /// encarando o player — revela-se "só" o zelador. Sem avanço à câmera nem recuo.
        /// Movimento scriptado direto (sem NavMesh).
        /// </summary>
        private IEnumerator BeatJanitorScare()
        {
            // Trava o player para o instante de tensão (encarar o susto). Sem mexer
            // na câmera dele — quem se move é o zelador, então não há "snap" ao soltar.
            playerController.CanMove = false;
            playerController.CanLookOverride = false;
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            // A2-04/06: o trabalho para, o balde tomba (sting diegético, forte mesmo de longe) e a sola chia.
            if (janitorWorkSound != null) janitorWorkSound.SetActive(false);
            Vector3 janitorAt = janitorTransform != null ? janitorTransform.position + Vector3.up : transform.position;
            if (janitorSlideSound != null)
            {
                DirectorUtility.PlayAt(janitorSlideSound, janitorAt, janitorSlideVolume, 1f, 1.2f, 12f);
                if (scareHitSound != null)
                    JumpscareAudio.Play(scareHitSound, scareHitVolume); // o susto-base do jogo: golpe 2D + todo o resto abaixado (o balde já vem nele)
                else
                    DirectorUtility.PlayAt(scareSound, janitorAt, scareVolume, 0.6f, 3f, 24f); // reserva: só o balde, vindo de lá
            }
            else
            {
                PlaySound(scareSound);
            }

            if (janitorTransform != null)
                yield return SlideRoutine();
            else
                Debug.LogWarning("[Act2Director] janitorTransform não atribuído; pulando o deslize do susto.", this);

            // Folga do susto, se sobrar tempo além do deslize, para a tensão assentar
            // antes da conversa começar.
            float slide = Mathf.Max(0f, slideDuration);
            float remaining = Mathf.Max(0f, scareFreezeDuration - slide);
            if (remaining > 0f)
                yield return new WaitForSeconds(remaining);

            AdvanceToBeat(Act2Beat.JanitorDialogue);
        }

        /// <summary>
        /// O deslize: o zelador desliza lateralmente (eixo do próprio zelador,
        /// <c>transform.right</c> × <see cref="slideDistance"/>) da posição original
        /// até entrar em vista do player e PERMANECE lá, virando-se para encarar o
        /// player (pose de conversa). Suave (SmoothStep), em world direto, sem NavMesh.
        /// </summary>
        private IEnumerator SlideRoutine()
        {
            Vector3 origin = janitorTransform.position;
            // Alvo lateral, no plano (mantém a altura original).
            Vector3 target = origin + janitorTransform.right * slideDistance;
            target.y = origin.y;

            float dur = Mathf.Max(0.0001f, slideDuration);

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                janitorTransform.position = Vector3.Lerp(origin, target, t);
                yield return null;
            }
            janitorTransform.position = target;

            // Permanece na posição visível e encara o player para a conversa.
            FaceTowards(janitorTransform, playerController.transform.position);
        }

        // --- BEAT 5: JanitorDialogue --------------------------------------

        /// <summary>
        /// Logo após o susto, a conversa começa AUTOMATICAMENTE. O player segue
        /// travado para movimento (encara o zelador), mas pode OLHAR
        /// (<see cref="PlayerController.CanLookOverride"/>). Ao fim do diálogo, libera
        /// o player e avança para o elevador (agora liberado).
        /// </summary>
        private IEnumerator BeatJanitorDialogue()
        {
            playerController.CanMove = false;
            playerController.CanLookOverride = true; // pode olhar, não andar.

            // Conversa PRESENCIAL: close no rosto do zelador + texto digitado.
            if (DialogueSystem.Instance != null && janitorDialogue != null && janitorTransform != null)
                DialogueSystem.Instance.ShowFaceToFace(janitorDialogue, janitorTransform, -5f); // levemente de baixo: estranho, não amigo
            else
                ShowDialogue(janitorDialogue);
            yield return null;
            yield return new WaitUntil(() => DialogueSystem.Instance == null || !DialogueSystem.Instance.IsShowing);

            // Libera o player: o elevador só agora passa a funcionar (gate no Beat 6).
            playerController.CanLookOverride = false;
            playerController.CanMove = true;
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = true;

            AdvanceToBeat(Act2Beat.GoToElevator);
        }

        // --- BEAT 6: GoToElevator -----------------------------------------

        /// <summary>
        /// Elevador LIBERADO (só após o diálogo). O gate é implícito: a
        /// <see cref="elevatorZone"/> só é monitorada neste beat — antes dele,
        /// entrar no elevador não faz nada. Ao entrar na zona, toca o som da porta,
        /// espera um instante e delega a troca de cena ao <see cref="GameManager"/>
        /// (persistente) — a coroutine roda NELE para sobreviver ao unload desta cena.
        /// </summary>
        private IEnumerator BeatGoToElevator()
        {
            EnsurePlayerFree();

            if (elevatorZone != null)
                yield return new WaitUntil(() => PlayerInZone(elevatorZone, elevatorRadius));
            else
                Debug.LogWarning("[Act2Director] elevatorZone não atribuída; transição não será disparada.", this);

            if (elevatorDingSound != null && elevatorRideSound != null)
            {
                // A2-07: ela para na frente do elevador e a sequência inteira acontece — botão, o sino da
                // cabine chegando, portas abrindo e fechando, e o motor subindo, que continua por cima do
                // escurecimento da troca de cena.
                playerController.CanMove = false;
                Vector3 at = elevatorSoundPoint != null ? elevatorSoundPoint.position : elevatorZone != null ? elevatorZone.position : transform.position;
                DirectorUtility.PlayAt(elevatorButtonSound, at, 0.7f, 1f, 1f, 10f);
                yield return new WaitForSeconds(1.3f);
                DirectorUtility.PlayAt(elevatorDingSound, at, 0.8f, 0.85f, 1.5f, 20f);
                yield return new WaitForSeconds(0.7f);
                DirectorUtility.PlayAt(elevatorDoorsOpenSound, at, 0.8f, 1f, 1.5f, 15f);
                yield return new WaitForSeconds(2.2f);
                DirectorUtility.PlayAt(elevatorDoorsCloseSound, at, 0.85f, 0.7f, 1.5f, 15f);
                yield return new WaitForSeconds(1.6f);
                DirectorUtility.PlayAcrossSceneChange(elevatorRideSound, 0.75f);
                yield return new WaitForSeconds(0.6f);
            }
            else
            {
                // A porta do elevador fecha; pequeno respiro antes da troca.
                PlaySound(elevatorSound);
                yield return new WaitForSeconds(Mathf.Max(0f, elevatorDelay));
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToAct(GameAct.Act3, GameScene.Apartment);
            }
            else
            {
                Debug.LogError("[Act2Director] GameManager.Instance nulo; impossível transicionar para o apartamento.", this);
            }

            ReleaseBeatRoutine();
        }

        // --- Helpers -------------------------------------------------------

        /// <summary>
        /// Garante o estado inicial LIVRE do player: pode andar e olhar, sem trava de
        /// olhar herdada, CharacterController habilitado, interação ligada e o
        /// standUpPrompt (se houver) escondido. Chamado no início dos beats em que o
        /// player deve estar livre — assim pular direto para um beat (debug) ou chegar
        /// de outra cena nunca deixa o player travado.
        /// </summary>
        private void EnsurePlayerFree() =>
            DirectorUtility.ReleasePlayer(playerController, characterController, playerInteraction, standUpPrompt);

        // ShowThought/ShowDialogue/FaceTowards vêm de DirectorUtility (using static).

        /// <summary>Toca um clip 2D via PlayOneShot, se source e clip existirem.</summary>
        private void PlaySound(AudioClip clip)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }

        /// <summary>True se o player está dentro do raio (XZ) da zona.</summary>
        private bool PlayerInZone(Transform zone, float radius) =>
            DirectorUtility.IsWithinRadiusXZ(playerController.transform.position, zone.position, radius);

#if UNITY_EDITOR
        // Visualiza as zonas-chave no Editor para facilitar o setup.
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            if (receptionistAbsentZone != null)
                Gizmos.DrawWireSphere(receptionistAbsentZone.position, receptionistZoneRadius);

            Gizmos.color = Color.red;
            if (janitorTransform != null)
                Gizmos.DrawWireSphere(janitorTransform.position, 0.3f);

            Gizmos.color = Color.cyan;
            if (elevatorZone != null)
                Gizmos.DrawWireSphere(elevatorZone.position, elevatorRadius);
        }
#endif
    }
}
