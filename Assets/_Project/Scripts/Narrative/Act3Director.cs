using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.AI;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Items;
using TheDelivery.Player;
using static TheDelivery.Narrative.DirectorUtility;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// Beats da sequência do Ato 3 (corredor + apartamento — a escalada). A ordem do
    /// enum é a ordem cronológica da experiência. Pular para um beat via
    /// <c>startBeat</c>/teclas de debug, no mesmo espírito do <see cref="Act1Director"/>/
    /// <see cref="Act2Director"/>/<see cref="Act4Director"/>.
    /// </summary>
    public enum Act3Beat
    {
        None = 0,
        CorridorMeeting = 1, // Beat 1: corredor + o entregador sinistro que cruza com a Clear
        EnterApartment = 2,  // Beat 2: Clear chega na porta e entra no apartamento
        HungerAndOrder = 3,  // Beat 3: fome -> decide pedir um lanche -> espera a entrega
        Delivery = 4,        // Beat 4: a entrega (campainha, o entregador, algo errado)
        Phenomena = 5,       // Beat 5: a escalada (sequência fixa de fenômenos)
        EatAndSleep = 6      // Beat 6: come, deita, fade -> handoff pro Ato 4
    }

    /// <summary>
    /// "Maestro" do Ato 3. Conduz a cena do apartamento (corredor -> dentro) beat a
    /// beat por coroutines sequenciais — cada beat é uma coroutine isolada e o avanço
    /// é explícito via <see cref="BeatDirector{TBeat}.AdvanceToBeat"/>, espelhando o <see cref="Act2Director"/>.
    /// Não desenha UI: dispara pensamentos pelo <see cref="ThoughtSystem"/>, a conversa
    /// pelo <see cref="DialogueSystem"/>, comanda a aparição scriptada do entregador
    /// (sem NavMesh) e os fenômenos da escalada.
    ///
    /// COEXISTÊNCIA NA MESMA CENA: o Ato 3 e o Ato 4 compartilham a cena do apartamento;
    /// os dois diretores vivem juntos. Cada um só roda se o <see cref="GameManager"/>
    /// indicar SEU ato — este só inicia no <see cref="Start"/> se
    /// <c>GameManager.CurrentAct == GameAct.Act3</c> (ou <see cref="autoStartForDebug"/>);
    /// senão fica inerte. Ao fim do Ato 3 (Clear dorme), faz o HANDOFF: marca o ato como
    /// Act4 e ACIONA o <see cref="Act4Director"/> (<see cref="Act4Director.BeginAct4"/>),
    /// sem trocar de cena — só passa o controle.
    ///
    /// Expansão: para um beat novo, implemente <c>BeatXxx()</c>, encadeie
    /// <see cref="BeatDirector{TBeat}.AdvanceToBeat"/> ao final e registre o case no switch.
    /// </summary>
    public sealed class Act3Director : BeatDirector<Act3Beat>
    {
        [Header("Referências")]
        [Tooltip("PlayerController travado/liberado ao longo dos beats.")]
        [SerializeField] private PlayerController playerController;
        [Tooltip("PlayerInteraction do player (garantido habilitado nos beats livres).")]
        [SerializeField] private PlayerInteraction playerInteraction;
        [Tooltip("Inventário do player. O entregador ENTREGA a sacolinha de comida nele no Beat 4 (deliveryFoodItem). Opcional só em testes isolados.")]
        [SerializeField] private PlayerInventory playerInventory;
        [Tooltip("UI \"Pressione Espaço para levantar\" (se a cena herdar uma). Garantido desativado no início. Opcional.")]
        [SerializeField] private GameObject standUpPrompt;
        [Tooltip("Act4Director da MESMA cena. No handoff (Clear dorme), recebe BeginAct4(). Opcional só em testes isolados do Ato 3.")]
        [SerializeField] private Act4Director act4Director;
        [Tooltip("Overlay preto fullscreen (CanvasGroup). Usado no fade ao dormir (Beat 6). Idealmente o MESMO que o Act4Director usa, para continuidade no despertar. alpha=1 = preto total.")]
        [SerializeField] private CanvasGroup blackScreen;

        [Header("Áudio")]
        [Tooltip("AudioSource 2D para os sons scriptados (campainha, batidas, telefone). Auto-criado se vazio. NÃO marque \"Play On Awake\".")]
        [SerializeField] private AudioSource audioSource;

        [Header("Beat 1 - Corredor")]
        [Tooltip("Ponto de saída do elevador (vinda do Ato 2). O player é posicionado aqui ao iniciar o Ato 3.")]
        [FormerlySerializedAs("elevadorSaidaPoint")]
        [SerializeField] private Transform elevatorExitPoint;
        [Tooltip("Pensamento de REAÇÃO ao entregador (\"Esse cara... eu nunca vi por aqui\"), disparado DEPOIS do encontro no corredor — não no spawn, pois a Clear ainda não o teria visto. Opcional.")]
        [SerializeField] private ThoughtData corridorMeetingThought;
        [Tooltip("Zona no corredor onde o entregador cruza com a Clear. Ao entrar, dispara a aparição.")]
        [FormerlySerializedAs("entregadorCruzaPoint")]
        [SerializeField] private Transform deliverymanCrossPoint;
        [Tooltip("Raio (m) da zona do encontro no corredor.")]
        [FormerlySerializedAs("entregadorCruzaRadius")]
        [SerializeField] private float deliverymanCrossRadius = 2f;
        [Tooltip("Modelo do antagonista (o \"entregador\"). Começa INATIVO; é ativado/posicionado no encontro.")]
        [FormerlySerializedAs("entregador")]
        [SerializeField] private GameObject deliveryman;
        [Tooltip("Onde o entregador aparece para o encontro do corredor. Se vazio, usa o deliverymanCrossPoint.")]
        [FormerlySerializedAs("entregadorCruzaSpawn")]
        [SerializeField] private Transform deliverymanCrossSpawn;
        [Tooltip("Ponto para onde o entregador caminha e some após o \"boa noite\" (cruza o corredor). FALLBACK: só é usado se o deliverymanExitPath estiver vazio. Em corredor em L, prefira o path (este ponto sozinho faz linha reta e atravessa parede). Opcional.")]
        [FormerlySerializedAs("entregadorExitPoint")]
        [SerializeField] private Transform deliverymanExitPoint;
        [Tooltip("Caminho de SAÍDA do entregador: waypoints percorridos EM ORDEM, andando naturalmente pelo corredor (contornando as paredes) até sumir perto do elevador. Coloque um ponto em cada \"quina\" do L. Se vazio, cai no deliverymanExitPoint (linha reta).")]
        [FormerlySerializedAs("entregadorExitPath")]
        [SerializeField] private Transform[] deliverymanExitPath;
        [Tooltip("Velocidade (m/s) da caminhada scriptada do entregador (sem NavMesh).")]
        [FormerlySerializedAs("entregadorWalkSpeed")]
        [SerializeField] private float deliverymanWalkSpeed = 1.4f;
        [Tooltip("Nome do parâmetro FLOAT de velocidade no Animator do entregador — dispara a animação Walking durante a travessia scriptada (a FSM fica desligada no Ato 3, então o Director seta este param à mão). Deve casar com o controller do Antagonist (normalmente \"Speed\").")]
        [FormerlySerializedAs("entregadorSpeedParam")]
        [SerializeField] private string deliverymanSpeedParam = "Speed";
        [Tooltip("Nome do parâmetro BOOL de perseguição no Animator do entregador. Fica FALSE no Ato 3 — o entregador só CAMINHA, nunca persegue.")]
        [FormerlySerializedAs("entregadorChasingParam")]
        [SerializeField] private string deliverymanChasingParam = "IsChasing";
        /// <summary>
        /// Animator que TOCA a animação do entregador. IMPORTANTE: o entregador é um objeto COMPOSTO —
        /// a raiz é um modelo e o Animator que anima o corpo está num FILHO. Atribua AQUI exatamente o
        /// MESMO Animator usado no Ato 4 (campo shadowAnimator do Act4Director). Se ficar vazio, tenta
        /// achar sozinho (GetComponentInChildren), mas pode pegar o Animator errado da raiz.
        /// </summary>
        [Tooltip("Animator que TOCA a animação do entregador.")]
        [FormerlySerializedAs("entregadorAnimator")]
        [SerializeField] private Animator deliverymanAnimator;
        [Tooltip("Som (sting) tocado no INSTANTE em que a câmera VIRA para travar no entregador — o susto/baque do encontro. Opcional.")]
        [FormerlySerializedAs("entregadorRevealSound")]
        [SerializeField] private AudioClip deliverymanRevealSound;
        [Tooltip("Toca o reveal como o susto-base do jogo (JumpscareAudio: 2D, abaixa todo o resto), igual ao do zelador no Ato 2.")]
        [SerializeField] private bool revealAsJumpscare = true;
        [Tooltip("Passos do entregador (corredor e entrega). Ficam mudos na cutscene da sacada (o chamado de longe).")]
        [SerializeField] private CreatureFootsteps deliverymanFootsteps;
        private bool deliverymanStepsMuted;
        [Tooltip("Som sinistro do \"boa noite\" (placeholder/sting). Opcional se o diálogo já tiver áudio.")]
        [FormerlySerializedAs("boaNoiteSound")]
        [SerializeField] private AudioClip goodNightSound;
        [Tooltip("Diálogo do \"boa noite\" sinistro do entregador.")]
        [FormerlySerializedAs("boaNoiteSinistroDialogue")]
        [SerializeField] private DialogueData sinisterGoodNightDialogue;
        [Tooltip("Foco de câmera: altura (m) acima da base do entregador que a câmera encara (mira no tronco/cabeça). ~1.5.")]
        [FormerlySerializedAs("entregadorLookHeight")]
        [SerializeField] private float deliverymanLookHeight = 1.5f;
        [Tooltip("Foco de câmera: velocidade (graus/s) com que a câmera gira para travar no entregador e segui-lo. Maior = vira mais rápido/seco; menor = mais lento/inquietante.")]
        [SerializeField] private float cameraFocusTurnSpeed = 270f;
        [Tooltip("Ponto (coordenada) para onde a Clear caminha após o diálogo, saindo da frente do entregador. Calibre a posição na cena. Se vazio, ela não se desloca.")]
        [SerializeField] private Transform playerStepAsidePoint;
        [Tooltip("Velocidade (m/s) com que a Clear caminha até o playerStepAsidePoint. ~2.0.")]
        [SerializeField] private float playerStepAsideSpeed = 2f;

        [Header("Beat 2 - Entrada")]
        [Tooltip("Zona da porta de entrada do apartamento. Ao entrar (dentro do apê), o beat avança.")]
        [SerializeField] private Transform apartmentDoorZone;
        [Tooltip("Raio (m) da zona da porta de entrada.")]
        [SerializeField] private float apartmentDoorRadius = 2f;
        [Tooltip("Pensamento ao entrar no apartamento. Opcional.")]
        [SerializeField] private ThoughtData enterApartmentThought;

        [Header("Beat 3 - Fome")]
        [Tooltip("Pensamento inicial de fome (logo ao começar o beat), que direciona a Clear à cozinha. Ex.: \"Que dia longo. Só quero comer alguma coisa e dormir.\"")]
        [SerializeField] private ThoughtData hungerThought;
        [Tooltip("Zona (coordenada) da GELADEIRA. Crie um objeto vazio na cena, posicione-o na frente da geladeira e atribua aqui. O pensamento da geladeira só dispara quando a Clear entra nesta zona.")]
        [SerializeField] private Transform fridgeZone;
        [Tooltip("Raio (m) da zona da geladeira.")]
        [SerializeField] private float fridgeRadius = 1.5f;
        [Tooltip("Porta da geladeira (FridgeDoor). O pensamento da geladeira vazia e o de pedir comida saem quando a Clear " +
                 "ABRE a porta (2026-11-30), não ao se aproximar. Vazio = procura a FridgeDoor mais perto da fridgeZone; " +
                 "sem nenhuma, volta ao gatilho por proximidade.")]
        [SerializeField] private FridgeDoor fridgeDoor;
        [Tooltip("Pensamento ao chegar perto da geladeira (ex.: \"Tô faminta. A geladeira tá vazia.\"). SÓ dispara quando a Clear entra na fridgeZone.")]
        [SerializeField] private ThoughtData fridgeThought;
        [Tooltip("Pensamento decisório: pedir um lanche (Thought_Act3-4). DEPOIS dele a Clear precisa ir até o celular e interagir para fazer o pedido.")]
        [SerializeField] private ThoughtData orderThought;
        [Tooltip("Celular na mesa do quarto (precisa do componente DeadPhone — o MESMO objeto usado no Ato 4 Beat 4). Após o orderThought, fica interativo: a Clear vai até ele e interage (F) para PEDIR o lanche. Se vazio, o pedido é pulado (fallback).")]
        [SerializeField] private GameObject phoneObject;
        [Tooltip("Overlay (Canvas) com a imagem do celular, mostrado enquanto a Clear faz o pedido. Reutilize o MESMO 'DeadPhoneOverlay' do Ato 4 Beat 4. Opcional.")]
        [SerializeField] private GameObject orderPhoneOverlay;
        [Tooltip("Tempo (s) que o overlay do celular fica na tela enquanto a Clear \"faz o pedido\", antes de fechar.")]
        [SerializeField] private float phoneOrderLookDuration = 1.5f;
        [Tooltip("Passagem de tempo (s) esperando a entrega chegar (após fazer o pedido).")]
        [SerializeField] private float waitForDeliveryDelay = 4f;

        [Header("Beat 4 - Entrega")]
        [Tooltip("Som da campainha/batida anunciando a entrega (tocado quando o entregador CHEGA à porta).")]
        [FormerlySerializedAs("campainhaSound")]
        [SerializeField] private AudioClip doorbellSound;
        [Tooltip("Onde o entregador APARECE para a entrega (saindo do elevador). Se vazio, usa o elevatorExitPoint.")]
        [FormerlySerializedAs("entregadorDeliverySpawn")]
        [SerializeField] private Transform deliverymanDeliverySpawn;
        [Tooltip("Caminho que o entregador percorre do elevador ATÉ a porta (waypoints em ordem, atravessando o corredor naturalmente). Coloque um ponto em cada quina. O ponto FINAL na porta é o deliverymanDoorPoint.")]
        [FormerlySerializedAs("entregadorDeliveryPath")]
        [SerializeField] private Transform[] deliverymanDeliveryPath;
        [Tooltip("Onde o entregador para, na porta, para entregar o lanche (fim do trajeto). Se vazio, usa o apartmentDoorZone.")]
        [FormerlySerializedAs("entregadorDoorPoint")]
        [SerializeField] private Transform deliverymanDoorPoint;
        [Tooltip("Velocidade (graus/s) com que o entregador gira no próprio eixo (dar meia-volta) antes de ir embora pelo mesmo caminho. ~180.")]
        [FormerlySerializedAs("entregadorTurnSpeed")]
        [SerializeField] private float deliverymanTurnSpeed = 180f;
        [Tooltip("Diálogo curto do entregador na entrega (algo ainda errado nele).")]
        [FormerlySerializedAs("entregadorDialogue")]
        [SerializeField] private DialogueData deliverymanDialogue;
        [Tooltip("A sacolinha de comida que o entregador ENTREGA ao protagonista ao fim do diálogo (vai pro PlayerInventory). Crie via Assets > Create > The Delivery > Item. Se vazio, a entrega não dá comida (warning).")]
        [SerializeField] private ItemData deliveryFoodItem;
        [Tooltip("Pensamento que manda a Clear levar a comida pra cozinha (após receber a entrega). Opcional.")]
        [SerializeField] private ThoughtData placeFoodThought;
        [Tooltip("Ponto na BANCADA da cozinha (objeto vazio com CounterDropPoint + collider) onde a Clear DEIXA a comida (F). O roteiro o arma após a entrega. Se vazio, o passo de deixar a comida é pulado (warning).")]
        [SerializeField] private CounterDropPoint counterDropPoint;
        [Tooltip("Pensamento antes de DESEMBALAR a comida na bancada (ex.: \"Deixa eu ver o que pedi...\"). Opcional.")]
        [SerializeField] private ThoughtData unwrapFoodThought;
        [Tooltip("Objeto da comida REVELADA (o \"outro objeto\" sob a embalagem). Comece-o INATIVO na cena, no lugar sobre a bancada. Ao DESEMBALAR, a embalagem (placedVisual da bancada) some e este aparece durante o fade preto — e passa a ser o que a Clear pega no Beat 6. Se vazio, o passo de desembalar é PULADO.")]
        [SerializeField] private GameObject unwrappedFoodVisual;
        [Tooltip("Item da comida DESEMBRULHADA que a Clear PEGA e COME no Beat 6 (define o modelo na MÃO via heldPrefab). Crie um ItemData separado do deliveryFoodItem (sacola) apontando pro modelo da comida sem embalagem. Se vazio, cai de volta no deliveryFoodItem (a sacola fica na mão).")]
        [SerializeField] private ItemData unwrappedFoodItem;
        [Tooltip("Duração (s) de cada metade do fade preto ao desembalar (entra no preto, troca a embalagem pela comida, volta). Ex.: 0.6 = ~1.2s no total.")]
        [SerializeField] private float unwrapFadeDuration = 0.6f;
        [Tooltip("A porta do apartamento (componente Door). Na entrega, o diálogo só começa quando a Clear ABRIR esta porta, e o auto-fechar é suspenso (a porta só fecha por interação) até a entrega terminar. Opcional.")]
        [SerializeField] private Door apartmentDoor;

        [Header("Sons dos momentos (todos opcionais)")]
        [Tooltip("Beat 1: chegada do elevador no andar (sininho e portas), tocados juntos no início do ato.")]
        [SerializeField] private AudioClip[] elevatorArrivalSounds;
        [Tooltip("Beat 2: molho de chaves e trinco quando a Clear chega à porta do apartamento (ainda fechada).")]
        [SerializeField] private AudioClip apartmentKeysSound;
        [Tooltip("Distância (m) da porta do apartamento em que as chaves soam.")]
        [SerializeField] private float apartmentKeysRange = 2.2f;
        [Tooltip("Beat 3: toques na tela do celular e o aviso de pedido confirmado, ao abrir o overlay do pedido.")]
        [SerializeField] private AudioClip phoneOrderSound;
        [Tooltip("Saco de papel da comida: ao receber do entregador, ao deixar na bancada e ao pegar de volta.")]
        [SerializeField] private AudioClip foodBagSound;
        [Tooltip("Beat 6: uma mordida por subida da comida à boca (sorteada).")]
        [SerializeField] private AudioClip[] eatBiteSounds;
        [Tooltip("Beat 6: lençol ao deitar, antes do pensamento de dormir.")]
        [SerializeField] private AudioClip bedSheetsSound;

        [Header("Beat 5 - Fenômenos (sequência fixa)")]
        [Tooltip("Tempo de EXPLORAÇÃO livre (s) entre a entrega (Beat 4) e o início da escalada. A Clear anda livre pelo apartamento por este tempo antes do 1º fenômeno. Ex.: 180 = 3 minutos.")]
        [SerializeField] private float explorationDelay = 180f;
        [Tooltip("1. Campainha tocando repetido; Clear atende e não há ninguém.")]
        [FormerlySerializedAs("campainhaRepetidaSound")]
        [SerializeField] private AudioClip repeatedDoorbellSound;
        [Tooltip("Pensamento ao atender e não ver ninguém. Opcional.")]
        [SerializeField] private ThoughtData ringNobodyThought;
        [Tooltip("2. Batidas insistentes na porta.")]
        [FormerlySerializedAs("batidasSound")]
        [SerializeField] private AudioClip knockingSound;
        [Tooltip("3. Toque do telefone, em LOOP, até a Clear atender. Ao atender, silêncio/respiração.")]
        [FormerlySerializedAs("telefoneSound")]
        [SerializeField] private AudioClip phoneRingSound;
        /// <summary>
        /// Telefone fixo que TOCA na ligação muda (precisa do componente Landline — o MESMO objeto que
        /// o Ato 4 usa). A Clear precisa ir até ele e ATENDER (F) para a escalada seguir. Se vazio, a
        /// ligação muda só toca o som uma vez e dispara o pensamento, sem exigir atender (fallback). É
        /// um telefone DIFERENTE do celular do Beat 3.
        /// </summary>
        [Tooltip("Telefone fixo que TOCA na ligação muda (precisa do componente Landline — o MESMO objeto que o Ato 4 usa).")]
        [SerializeField] private GameObject ringingPhoneObject;
        [Tooltip("Pensamento da ligação muda (Thought_Act3-6, \"Alô? ...tem alguém aí?\"). SÓ dispara DEPOIS de a Clear atender o telefone. Opcional.")]
        [SerializeField] private ThoughtData phoneSilenceThought;
        [Tooltip("Do outro lado da ligação muda: ninguém fala, só a respiração lenta pelo fone. Toca ao atender. Opcional.")]
        [SerializeField] private AudioClip silentCallBreathSound;
        [Tooltip("4. Luzes do apartamento que PISCAM e VOLTAM (não morrem — diferente do Ato 4).")]
        [SerializeField] private Light[] apartmentLights;
        [Tooltip("Número de piscadas erráticas antes de a luz reacender.")]
        [SerializeField] private int flickerCount = 6;
        [Tooltip("Intervalo mínimo (s) entre estados do piscar errático.")]
        [SerializeField] private float flickerMinInterval = 0.04f;
        [Tooltip("Intervalo máximo (s) entre estados do piscar errático.")]
        [SerializeField] private float flickerMaxInterval = 0.18f;
        [Tooltip("Som do baque ao piscar/reacender. Opcional.")]
        [SerializeField] private AudioClip flickerSound;
        [Tooltip("Estalo/zumbido de cada piscada (sorteado; nem toda piscada soa). Opcional.")]
        [SerializeField] private AudioClip[] flickerStepSounds;
        [Tooltip("5. Voz grossa do vizinho ao abrir a porta (isolamento). Opcional se usar diálogo.")]
        [FormerlySerializedAs("vizinhoVozSound")]
        [SerializeField] private AudioClip neighborVoiceSound;
        [Tooltip("Diálogo do vizinho grosso (na porta aberta). Opcional se usar só o áudio.")]
        [FormerlySerializedAs("vizinhoDialogue")]
        [SerializeField] private DialogueData neighborDialogue;
        [Tooltip("Zona da porta do vizinho (NeighborDoor_01) no corredor. Clear precisa chegar aqui.")]
        [FormerlySerializedAs("vizinhoPortaZone")]
        [SerializeField] private Transform neighborDoorZone;
        [Tooltip("Raio (m) da zona da porta do vizinho.")]
        [FormerlySerializedAs("vizinhoRadius")]
        [SerializeField] private float neighborRadius = 2f;
        [Tooltip("Porta do vizinho (componente Door, com Player Can Open = FALSE). O jogador só BATE (F) — ele NÃO abre. Após a batida, o roteiro a ABRE (o vizinho) e, ao fim do diálogo, a FECHA. Se vazia, o encontro roda só com voz + diálogo (sem porta).")]
        [FormerlySerializedAs("vizinhoDoor")]
        [SerializeField] private Door neighborDoor;
        [Tooltip("Tempo (s) entre o jogador BATER e o vizinho ABRIR a porta.")]
        [SerializeField] private float knockToAnswerDelay = 1f;
        [Tooltip("Modelo do vizinho. Começa INATIVO; é ativado quando a porta abre e desativado quando ele se retira. Se vazio, o encontro é só voz + porta (sem mostrar ninguém). Opcional.")]
        [FormerlySerializedAs("vizinho")]
        [SerializeField] private GameObject neighbor;
        [Tooltip("Onde o vizinho aparece ao abrir a porta (no vão). Se vazio, usa a posição atual do modelo na cena. Opcional.")]
        [FormerlySerializedAs("vizinhoSpawn")]
        [SerializeField] private Transform neighborSpawn;
        [Tooltip("Animator do vizinho (o do próprio 'neighbor' ou de um filho dele). Ao FIM do diálogo, recebe o trigger 'Closing' para o vizinho fazer a animação de encerrar/fechar. Se vazio, tenta achar no próprio vizinho (GetComponentInChildren). Opcional.")]
        [FormerlySerializedAs("vizinhoAnimator")]
        [SerializeField] private Animator neighborAnimator;
        [Tooltip("Nome do parâmetro TRIGGER no Animator do vizinho que dispara a animação 'Closing' quando o diálogo acaba. Deve casar com o Neighbor.controller.")]
        [FormerlySerializedAs("vizinhoClosingTrigger")]
        [SerializeField] private string neighborClosingTrigger = "Closing";
        [Tooltip("Nome do ESTADO 'Closing' no Animator do vizinho. O roteiro usa este nome para AGUARDAR a animação terminar antes de fechar a porta (espera automática pela duração real do clipe, quando neighborClosingDuration = 0). Deve casar com o estado no Neighbor.controller.")]
        [FormerlySerializedAs("vizinhoClosingState")]
        [SerializeField] private string neighborClosingState = "Closing";
        [Tooltip("Tempo (s) que o roteiro AGUARDA a animação 'Closing' do vizinho tocar antes de fechar a porta. 0 (recomendado) = espera AUTOMÁTICA pela state neighborClosingState até a fração neighborClosingDoorCue. >0 = espera fixa este tempo (override manual).")]
        [FormerlySerializedAs("vizinhoClosingDuration")]
        [SerializeField] private float neighborClosingDuration = 0f;
        [Tooltip("Fração (0..1) da animação 'Closing' em que a PORTA COMEÇA a fechar — a porta deve começar a fechar UM POUCO ANTES do fim da animação, para o fechamento sobrepor o gesto. Ex.: 0.8 = a porta começa aos 80% da animação. Só vale na espera automática (neighborClosingDuration = 0).")]
        [Range(0f, 1f)]
        [FormerlySerializedAs("vizinhoClosingDoorCue")]
        [SerializeField] private float neighborClosingDoorCue = 0.8f;
        [Tooltip("Pensamento que direciona Clear ao vizinho. Opcional.")]
        [SerializeField] private ThoughtData goToNeighborThought;
        [Tooltip("Pensamento de isolamento após a resposta grossa do vizinho. Opcional.")]
        [SerializeField] private ThoughtData isolationThought;
        [Tooltip("Intervalo MÍNIMO (s) entre cada fenômeno da escalada. Cada gap é sorteado entre min e max, dando imprevisibilidade ao terror.")]
        [SerializeField] private float phenomenaGapMin = 2f;
        [Tooltip("Intervalo MÁXIMO (s) entre cada fenômeno da escalada. Cada gap é sorteado entre min e max.")]
        [SerializeField] private float phenomenaGapMax = 6f;

        [Header("Beat 6 - Comer e Dormir")]
        [Tooltip("Pensamento disparado IMEDIATAMENTE ao pegar a comida na bancada (Thought_Act3-9). Opcional.")]
        [SerializeField] private ThoughtData takeFoodThought;
        [Tooltip("Pensamento disparado logo em seguida ao Thought_Act3-9, após pegar a comida (Thought_Act3-9.1). Opcional.")]
        [SerializeField] private ThoughtData foodTakenThought;
        [Tooltip("Zona da SACADA (objeto vazio). A Clear vai até aqui, com a comida em mãos, para comer. Se vazia, come sem esperar a sacada (warning).")]
        [SerializeField] private Transform balconyPoint;
        [Tooltip("Raio (m) da zona da sacada.")]
        [SerializeField] private float balconyRadius = 1.5f;
        [Tooltip("Pensamento ao comer no sofá (sentada, vendo TV), exausta/perturbada. Opcional.")]
        [SerializeField] private ThoughtData eatThought;
        [Tooltip("Onde o ENTREGADOR aparece, de longe, encarando a Clear enquanto ela come na sacada. Posicione bem visível da sacada, à distância. Se vazio, o susto da sacada é pulado (só o pensamento).")]
        [FormerlySerializedAs("entregadorBalconyPoint")]
        [SerializeField] private Transform deliverymanBalconyPoint;
        /// <summary>
        /// Zona de REVELAÇÃO (objeto vazio 'DeliverymanBalconyRevealZone') no caminho para a sacada, UM
        /// POUCO ANTES dela. Ao a Clear entrar aqui, o entregador JÁ é posicionado no
        /// deliverymanBalconyPoint e ativado — assim ele já ESTÁ lá, parado encarando, quando ela chega
        /// e olha (não 'pipoca' no momento). Se vazia, revela ao entrar num raio maior da própria
        /// sacada (fallback).
        /// </summary>
        [Tooltip("Zona de REVELAÇÃO (objeto vazio 'DeliverymanBalconyRevealZone') no caminho para a sacada, UM POUCO ANTES dela.")]
        [FormerlySerializedAs("entregadorBalconyRevealZone")]
        [SerializeField] private Transform deliverymanBalconyRevealZone;
        [Tooltip("Raio (m) da zona de revelação do entregador da sacada.")]
        [FormerlySerializedAs("entregadorBalconyRevealRadius")]
        [SerializeField] private float deliverymanBalconyRevealRadius = 2f;
        [Tooltip("Caminho de SAÍDA do entregador da sacada: ao FIM do foco, ele CAMINHA (Walking) por estes waypoints EM ORDEM e SÓ ENTÃO some — em vez de simplesmente apagar. Coloque um ponto em cada quina até um lugar fora de vista. Se vazio, cai no deliverymanBalconyExitPoint.")]
        [FormerlySerializedAs("entregadorBalconyExitPath")]
        [SerializeField] private Transform[] deliverymanBalconyExitPath;
        [Tooltip("Ponto único de SAÍDA do entregador da sacada (FALLBACK do deliverymanBalconyExitPath). Ao fim do foco, ele caminha até aqui em linha reta e some. Se ambos vazios, ele some sem caminhar (comportamento antigo, com warning).")]
        [FormerlySerializedAs("entregadorBalconyExitPoint")]
        [SerializeField] private Transform deliverymanBalconyExitPoint;
        /// <summary>
        /// Luminária da CALÇADA em cima do entregador (visto da sacada). Depois que ele encara a Clear
        /// (fim do pensamento), esta luz PISCA até APAGAR por completo; só então ele sai andando. Usa
        /// os mesmos flickerCount/flickerMinInterval/flickerMaxInterval/flickerSound do Beat 5. Se
        /// vazia, o passo do flicker é pulado. Opcional.
        /// </summary>
        [Tooltip("Luminária da CALÇADA em cima do entregador (visto da sacada).")]
        [SerializeField] private Light balconyLampLight;
        [Tooltip("Som (sting) no instante em que a câmera trava no entregador visto da sacada. Opcional.")]
        [FormerlySerializedAs("balconyEntregadorSound")]
        [SerializeField] private AudioClip balconyDeliverymanSound;
        [Tooltip("Pensamento ao ver o entregador encarando de longe (susto da sacada). Opcional.")]
        [FormerlySerializedAs("balconyEntregadorThought")]
        [SerializeField] private ThoughtData balconyDeliverymanThought;
        [Tooltip("Voz do antagonista CHAMANDO a Clear ('Clear... Clear...') — toca em LOOP a partir de quando ela pega a comida na bancada, para GUIÁ-LA até a sacada, e PARA quando ela chega e encara o entregador. Opcional.")]
        [FormerlySerializedAs("entregadorCallingClip")]
        [SerializeField] private AudioClip deliverymanCallingClip;
        [Tooltip("AudioSource DEDICADO (marque Loop opcional; ideal 3D/Spatial Blend=1, posicionado NA SACADA/fora) para a voz do antagonista chamando — assim o som vem da direção da sacada e guia o jogador. Se vazio, usa o audioSource 2D compartilhado (sem direção). Opcional.")]
        [FormerlySerializedAs("entregadorCallingSource")]
        [SerializeField] private AudioSource deliverymanCallingSource;

        [Header("Beat 6 - Sofá e TV (comer)")]
        [Tooltip("O SOFÁ (SittableChair, modo exploração livre) onde a Clear senta pra comer vendo TV, DEPOIS do susto da sacada. Ao sentar (F) a TV liga sozinha e o jogador pode COMER apertando F. Se vazio, come sem sentar (fallback).")]
        [SerializeField] private SittableChair sofaChair;
        [Tooltip("A TV da sala (TVScreen). LIGA SOZINHA quando a Clear senta no sofá; o 'ir dormir' só é liberado quando o VÍDEO desta TV TERMINA — deixe o VideoPlayer com Loop DESLIGADO (senão nunca acaba). Se vazia, o passo da TV é pulado (vai dormir logo após comer).")]
        [SerializeField] private TVScreen livingRoomTV;
        [Tooltip("Pensamento que guia a Clear ao sofá, logo após o susto da sacada (ex.: 'preciso me distrair... vou comer vendo um pouco de TV'). Opcional.")]
        [SerializeField] private ThoughtData goToSofaThought;
        [Tooltip("Pensamento pedindo para SENTAR no sofá (o jogador mira o sofá e aperta F). O fluxo espera a Clear sentar. Opcional.")]
        [SerializeField] private ThoughtData sitOnSofaThought;
        [Tooltip("Pensamento sentada, avisando que ela pode COMER (aperte F para comer). É a 'opção de comer': o fluxo espera o jogador apertar F. Opcional (sem ele, ainda espera o F).")]
        [SerializeField] private ThoughtData eatPromptThought;
        [Tooltip("Pensamento após o VÍDEO DA TV TERMINAR, guiando a Clear a ir DORMIR (ela levanta do sofá sozinha e o jogador anda até a cama). Opcional.")]
        [SerializeField] private ThoughtData goToBedThought;
        [Tooltip("Quantas 'mordidas' (a comida na mão sobe e desce) ao apertar F para comer no sofá, dando a impressão de que a Clear está comendo. 0 = sem animação (a comida some na hora).")]
        [SerializeField] private int eatBiteCount = 3;
        [Tooltip("Altura (m) que a comida sobe na mão a cada mordida.")]
        [SerializeField] private float eatBiteHeight = 0.08f;
        [Tooltip("Duração (s) de cada meia-mordida (só subir, ou só descer).")]
        [SerializeField] private float eatBiteDuration = 0.18f;
        [Tooltip("Pausa (s) depois de cada mordida, mastigando, antes de baixar a comida (para ver a mordida no lanche).")]
        [SerializeField] private float eatBitePause = 0.6f;

        [Header("Beat 6 - Dormir (handoff)")]
        [Tooltip("Zona da cama. Clear caminha até aqui para deitar.")]
        [SerializeField] private Transform bedPoint;
        [Tooltip("Raio (m) da zona da cama.")]
        [SerializeField] private float bedRadius = 1.5f;
        [Tooltip("Pensamento ao deitar/dormir.")]
        [SerializeField] private ThoughtData sleepThought;
        [Tooltip("Duração (s) do fade para preto ao dormir, antes do handoff pro Ato 4.")]
        [SerializeField] private float sleepFadeDuration = 2f;

        [Header("Debug")]
        [Tooltip("Beat inicial. Use para pular beats ao testar.")]
        [SerializeField] private Act3Beat startBeat = Act3Beat.CorridorMeeting;
        [Tooltip("Habilita teclas numéricas (1-6) para saltar entre beats.")]
        [SerializeField] private bool debugMode = false;
        [Tooltip("Permite iniciar o Ato 3 sozinho mesmo sem CurrentAct==Act3 (testar o Ato 3 isolado dando Play na cena). No fluxo real, deixe FALSE — o Ato 3 começa porque o GameManager o indica.")]
        [SerializeField] private bool autoStartForDebug = false;

        // Foco forçado da câmera num alvo (entregador). Roda em paralelo ao beat,
        // então é parada explicitamente (StopCameraFocus) ao fim do encontro e em
        // qualquer troca de beat (debug), evitando a câmera "presa" seguindo o alvo.
        private Coroutine cameraFocusRoutine;
        // Passo lateral único do player para sair da frente do entregador. Roda em
        // paralelo à caminhada dele; parada nas trocas de beat para o player não
        // continuar deslizando num salto de debug.
        private Coroutine stepAsideRoutine;
        // CharacterController do player — desabilitado pontualmente para teleportes
        // (a física resiste a setar position direto) e garantido habilitado nos beats livres.
        private CharacterController characterController;

        // Ligação muda (Beat 5): o telefone fixo toca em loop até ser atendido. phoneAnswered
        // é setado por OnPhoneAnswered (callback do Landline); a coroutine do beat aguarda
        // essa flag. activePhone guarda o telefone armado para desarmá-lo/parar o toque em
        // qualquer troca de beat (inclusive salto de debug no meio da ligação). É o MESMO
        // componente Landline que o Ato 4 usa (cena compartilhada), armado por callback.
        private bool phoneAnswered;
        private Landline activePhone;

        // Bancada (CounterDropPoint): foodPlaced é setado por OnFoodPlaced ao DEIXAR a
        // comida (Beat 4); foodTaken por OnFoodTaken ao PEGÁ-la de volta (Beat 6). Cada
        // coroutine aguarda sua flag. activeDropPoint guarda o ponto armado para desarmá-lo
        // em qualquer troca de beat (salto de debug).
        private bool foodPlaced;
        private bool foodTaken;
        // Item que a Clear PEGA e COME no Beat 6: a comida DESEMBRULHADA (unwrappedFoodItem),
        // se atribuída; senão cai de volta na sacola entregue (deliveryFoodItem). Mantém o
        // PEGAR e o comer (Remove) sempre no mesmo item, para não sobrar visual na mão.
        private ItemData FoodToEatItem => unwrappedFoodItem != null ? unwrappedFoodItem : deliveryFoodItem;
        // foodUnwrapped é setado por OnFoodUnwrapped ao DESEMBALAR a comida na bancada (F),
        // após deixá-la lá (Beat 4). A coroutine do desembalar aguarda essa flag.
        private bool foodUnwrapped;
        private CounterDropPoint activeDropPoint;

        // Vizinho (Beat 5, fenômeno 5): neighborKnocked é setado por OnNeighborKnocked
        // (callback do evento Knocked da porta do vizinho, em modo "só bater"). A coroutine
        // do encontro aguarda essa flag — o JOGADOR bate (F), e só então o vizinho abre.
        private bool neighborKnocked;

        // Pedido pelo celular (Beat 3): phoneOrdered é setado por OnPhoneOrdered (callback
        // do DeadPhone); a coroutine do beat aguarda essa flag. activeOrderPhone guarda o
        // celular armado para desarmá-lo em qualquer troca de beat (salto de debug).
        private bool phoneOrdered;
        private DeadPhone activeOrderPhone;

        private void Start()
        {
            ProximityHeartbeat.Track(deliveryman);
            if (!HasRequiredReferences())
                return;

            characterController = playerController.GetComponent<CharacterController>();

            EnsureAudioSource();

            if (standUpPrompt != null)
                standUpPrompt.SetActive(false);

            // O entregador começa fora de cena; é ativado nos beats que o usam.
            if (deliveryman != null)
                deliveryman.SetActive(false);

            // O vizinho só aparece quando abre a porta (fenômeno 5); começa inativo.
            if (neighbor != null)
                neighbor.SetActive(false);

            // COEXISTÊNCIA: só roda se for a vez do Ato 3 (ou em teste isolado). Senão
            // fica inerte — o Act4Director (mesma cena) cuida do Ato 4 quando for a vez.
            bool isAct3 = GameManager.Instance != null && GameManager.Instance.CurrentAct == GameAct.Act3;
            Debug.Log($"[Act3Director] Start. CurrentAct={GameManager.Instance?.CurrentAct}, isAct3={isAct3}, autoStart={autoStartForDebug}", this);
            if (isAct3 || (autoStartForDebug && DebugAutoStartAllowed))
            {
                // A cena do apartamento é COMPARTILHADA com o Ato 4, cujo despertar
                // começa no escuro: por isso o blackScreen (o MESMO CanvasGroup que o
                // Act4Director usa) é autorado OPACO (alpha=1) na cena. No fluxo do Ato 3
                // ninguém o limpa — e o Ato 3 rodaria por baixo de uma tela preta. Então,
                // ao assumir, limpamos o overlay para revelar a cena (o fade da troca de
                // cena é do GameManager; este é o overlay específico da cena).
                if (blackScreen != null)
                {
                    blackScreen.alpha = 0f;
                    blackScreen.blocksRaycasts = false;
                }
                else
                {
                    Debug.LogWarning("[Act3Director] blackScreen não atribuído; se a cena tiver um overlay preto autorado opaco (p/ o Ato 4), o Ato 3 pode começar na tela preta.", this);
                }

                // A TV da sala NUNCA fica disponível ao jogador (não liga com [F]) — ela é
                // puramente cinematográfica: só o roteiro a comanda (acende sozinha ao sentar
                // no sofá no Beat 6). Não impede o controle por roteiro (TurnOn/TurnOff
                // continuam). Ver EatOnSofaWatchingTV.
                if (livingRoomTV != null)
                    livingRoomTV.PlayerCanToggle = false;

                // startBeat == None (valor 0, default do enum serializado) não tem rotina:
                // o Ato 3 assumiria a cena mas não rodaria beat nenhum (player parado na
                // posição padrão, parecendo o Ato 4). Cai pro 1º beat real nesse caso.
                Act3Beat beat = startBeat == Act3Beat.None ? Act3Beat.CorridorMeeting : startBeat;
                Debug.Log($"[Act3Director] Assumindo o Ato 3 (beat {beat}).", this);
                AdvanceToBeat(beat);
            }
            else
                Debug.Log("[Act3Director] Inerte: CurrentAct não é Act3 e autoStartForDebug=false. Aguardando ser a vez do Ato 3.", this);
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
                Debug.LogError("[Act3Director] playerController não atribuído no Inspector.", this);
                ok = false;
            }

            return ok;
        }

        /// <summary>
        /// Garante um AudioSource 2D utilizável para os sons scriptados. Reaproveita um
        /// já presente no GameObject ou cria na hora — 2D (sempre audível), sem Play On
        /// Awake e sem loop. Espelha o <c>EnsureAudioSource</c> dos outros diretores.
        /// </summary>
        private void EnsureAudioSource() =>
            audioSource = DirectorUtility.EnsureNarrativeAudioSource(this, audioSource);

        // --- Avanço de beats ----------------------------------------------

        /// <summary>A coroutine de cada beat (ver <see cref="BeatDirector{TBeat}"/>).</summary>
        protected override IEnumerator CreateBeatRoutine(Act3Beat beat) => beat switch
        {
            Act3Beat.CorridorMeeting => BeatCorridorMeeting(),
            Act3Beat.EnterApartment  => BeatEnterApartment(),
            Act3Beat.HungerAndOrder  => BeatHungerAndOrder(),
            Act3Beat.Delivery        => BeatDelivery(),
            Act3Beat.Phenomena       => BeatPhenomena(),
            Act3Beat.EatAndSleep     => BeatEatAndSleep(),
            _ => null,
        };

        /// <summary>O que roda em paralelo aos beats e precisa morrer em qualquer troca.</summary>
        protected override void OnBeatExit(Act3Beat beat)
        {
            // Se um foco de câmera estava ativo (ex.: salto de debug no meio do encontro),
            // encerra-o para não deixar a câmera presa seguindo o entregador.
            StopCameraFocus();

            // Se o telefone estava tocando (ligação muda do Beat 5), para o toque e desarma
            // — para o som/prompt não vazarem ao trocar de beat (inclusive salto de debug).
            StopPhoneRinging();

            // Se o pedido pelo celular (Beat 3) estava pendente, desarma e fecha o overlay
            // — para o prompt/imagem do celular não vazarem ao trocar de beat.
            StopOrderPhone();

            // Se a bancada (Beat 4) estava armada, desarma — para o prompt não vazar.
            StopDropPoint();

            // Se a voz do antagonista chamando (Beat 6) estava tocando, para — para não
            // vazar num salto de beat/debug.
            StopDeliverymanCalling();

            // Se estávamos aguardando a batida na porta do vizinho (Beat 5), cancela a
            // inscrição no evento (sem isso, um salto de debug deixaria o handler preso).
            // O -= é no-op se não estávamos inscritos.
            if (neighborDoor != null)
                neighborDoor.Knocked -= OnNeighborKnocked;

            // Idem para o passo lateral em andamento (não deixar o player deslizando).
            if (stepAsideRoutine != null)
            {
                StopCoroutine(stepAsideRoutine);
                stepAsideRoutine = null;
            }
        }

        // --- BEAT 1: CorridorMeeting --------------------------------------

        /// <summary>
        /// Corredor: a Clear surge no <see cref="elevatorExitPoint"/> (vinda do Ato 2)
        /// e anda livre rumo ao apartamento. Ao entrar na <see cref="deliverymanCrossPoint"/>,
        /// o ENTREGADOR (modelo do antagonista) aparece scriptado e cruza com ela, dando
        /// um "boa noite" sinistro. Após o encontro, segue para a porta (Beat 2).
        /// </summary>
        private IEnumerator BeatCorridorMeeting()
        {
            EnsurePlayerFree();

            // Garante o ponto de partida (importante no início real e ao pular pra cá).
            if (elevatorExitPoint != null)
                PlacePlayerAt(elevatorExitPoint);

            if (deliveryman != null)
                deliveryman.SetActive(false);
            deliverymanStepsMuted = false;
            if (revealAsJumpscare)
                JumpscareAudio.Preload(deliverymanRevealSound); // carregado antes: sem atraso no golpe

            // Acabou de sair do elevador: o sininho e as portas (continuidade com o Ato 2).
            if (elevatorArrivalSounds != null)
                foreach (var c in elevatorArrivalSounds)
                    PlaySound(c);

            // Anda livre até a zona do encontro.
            if (deliverymanCrossPoint != null)
                yield return new WaitUntil(() => PlayerInZone(deliverymanCrossPoint, deliverymanCrossRadius));
            else
                Debug.LogWarning("[Act3Director] deliverymanCrossPoint não atribuído; pulando o encontro do corredor.", this);

            // Aparição scriptada do entregador (sem NavMesh): aparece, encara a Clear,
            // dá o "boa noite" sinistro e cruza/some.
            yield return DeliverymanEncounterRoutine();

            // SÓ AGORA o pensamento: ele REAGE ao entregador ("Esse cara... eu nunca vi
            // por aqui"), então tem de vir DEPOIS do encontro — no spawn não faria sentido,
            // pois a Clear ainda não o tinha visto.
            ShowThought(corridorMeetingThought);

            AdvanceToBeat(Act3Beat.EnterApartment);
        }

        /// <summary>
        /// O encontro scriptado do corredor: posiciona e ativa o entregador e TRAVA a
        /// câmera da Clear nele (foco forçado, <see cref="StartCameraFocus"/>) — sem olhar
        /// livre. Toca o "boa noite", roda o diálogo e, ao fim, o entregador percorre o
        /// caminho de saída (<see cref="WalkDeliverymanExit"/>) com a câmera SEGUINDO-O até
        /// ele sumir. Só então o foco é encerrado e o controle livre devolvido.
        /// </summary>
        private IEnumerator DeliverymanEncounterRoutine()
        {
            if (deliveryman == null)
            {
                Debug.LogWarning("[Act3Director] entregador não atribuído; pulando a aparição do corredor.", this);
                yield break;
            }

            Transform spawn = deliverymanCrossSpawn != null ? deliverymanCrossSpawn : deliverymanCrossPoint;
            ActivateDeliverymanAt(spawn);

            // Foco forçado: a câmera trava no entregador e o SEGUE da aparição até a saída.
            // StartCameraFocus já trava movimento E olhar do player (o PlayerController solta
            // a câmera e o Director a dirige).
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            // Sting no INSTANTE em que a câmera vira para travar no entregador (o susto) — o mesmo golpe do zelador.
            if (revealAsJumpscare && deliverymanRevealSound != null)
                JumpscareAudio.Play(deliverymanRevealSound);
            else
                PlaySound(deliverymanRevealSound);
            StartCameraFocus(deliveryman.transform);

            PlaySound(goodNightSound);

            yield return ShowDialogueAndWait(sinisterGoodNightDialogue);

            // Ao começar a ida do entregador, a Clear SAI DA FRENTE: caminha até o
            // playerStepAsidePoint (coordenada calibrada na cena). Depois fica lá — o
            // entregador passa sem esbarrar e sem "empurrar" a Clear. Roda em PARALELO à
            // caminhada e ao foco de câmera.
            if (stepAsideRoutine != null)
                StopCoroutine(stepAsideRoutine);
            stepAsideRoutine = StartCoroutine(
                MovePlayerTo(playerStepAsidePoint, playerStepAsideSpeed));

            // Cruza o corredor e some: segue o caminho de saída (waypoints), andando
            // naturalmente pelo corredor até o elevador e contornando as paredes. A câmera
            // continua acompanhando o entregador durante todo o trajeto.
            yield return WalkDeliverymanExit();

            if (stepAsideRoutine != null)
            {
                StopCoroutine(stepAsideRoutine);
                stepAsideRoutine = null;
            }

            // Encerra o foco (reinjeta o estado da câmera, sem snap) e some com o entregador.
            StopCameraFocus();
            DeactivateDeliveryman();

            // Devolve o controle livre.
            EnsurePlayerFree();
        }

        // --- BEAT 2: EnterApartment ---------------------------------------

        /// <summary>
        /// Clear chega na porta de entrada (que já tem lógica própria) e entra. O
        /// director apenas aguarda ela alcançar a <see cref="apartmentDoorZone"/>
        /// (dentro do apê) e dispara o pensamento de entrada, seguindo para a fome.
        /// </summary>
        private IEnumerator BeatEnterApartment()
        {
            EnsurePlayerFree();

            // Chegando à porta ainda fechada: procura as chaves e destranca.
            if (apartmentKeysSound != null && apartmentDoor != null && !apartmentDoor.IsOpen)
            {
                yield return new WaitUntil(() => apartmentDoor.IsOpen ||
                    Vector3.Distance(playerController.transform.position, apartmentDoor.transform.position) < apartmentKeysRange);
                if (!apartmentDoor.IsOpen)
                    PlaySound(apartmentKeysSound);
            }

            if (apartmentDoorZone != null)
                yield return new WaitUntil(() => PlayerInZone(apartmentDoorZone, apartmentDoorRadius));
            else
                Debug.LogWarning("[Act3Director] apartmentDoorZone não atribuída; avançando direto.", this);

            ShowThought(enterApartmentThought);

            AdvanceToBeat(Act3Beat.HungerAndOrder);
        }

        // --- BEAT 3: HungerAndOrder ---------------------------------------

        /// <summary>
        /// Fome: a Clear pensa que está com fome (direciona à cozinha) e anda LIVRE até a
        /// geladeira. O pensamento da geladeira vazia (<see cref="fridgeThought"/>) só
        /// dispara quando ela chega na <see cref="fridgeZone"/> — ela precisa CHEGAR PERTO
        /// da geladeira. Aí decide pedir um lanche (<see cref="orderThought"/>) e precisa ir
        /// até o CELULAR (mesa do quarto) e interagir para fazer o pedido
        /// (<see cref="OrderOnPhone"/>). Depois, uma pequena passagem de tempo enquanto a
        /// entrega "chega". Avança para a entrega.
        /// </summary>
        private IEnumerator BeatHungerAndOrder()
        {
            EnsurePlayerFree();

            // Fome inicial: dá o objetivo (procurar comida na cozinha).
            yield return ShowThoughtAndWait(hungerThought);

            // O pensamento da geladeira vazia (e, em seguida, o de pedir comida) SÓ dispara quando a Clear
            // ABRE a geladeira (2026-11-30) — antes bastava chegar perto, e o "vou pedir" vinha sem ela olhar dentro.
            FridgeDoor door = ResolveFridgeDoor();
            if (door != null && !door.IsOpen)
            {
                yield return new WaitUntil(() => !door.IsClosed);   // começou a abrir (o jogador apertou F)
                yield return new WaitForSeconds(0.45f);              // a porta abre e ela vê o vazio
            }
            else if (fridgeZone != null)
                yield return new WaitUntil(() => PlayerInZone(fridgeZone, fridgeRadius));
            else
                Debug.LogWarning("[Act3Director] sem FridgeDoor nem fridgeZone; disparando o pensamento da geladeira direto.", this);

            yield return ShowThoughtAndWait(fridgeThought);

            // Decide pedir um lanche.
            yield return ShowThoughtAndWait(orderThought);

            // A Clear vai até o celular (mesa do quarto) e interage (F) para PEDIR — o
            // overlay com a imagem do celular aparece enquanto ela faz o pedido.
            yield return OrderOnPhone();

            // Espera a entrega chegar (passagem de tempo).
            yield return new WaitForSeconds(Mathf.Max(0f, waitForDeliveryDelay));

            AdvanceToBeat(Act3Beat.Delivery);
        }

        /// <summary>
        /// O pedido pelo celular: arma o <see cref="phoneObject"/> (componente
        /// <see cref="DeadPhone"/> — o MESMO celular do Ato 4) e espera a Clear ir até a
        /// mesa e interagir (F). A interação chama <see cref="OnPhoneOrdered"/> (callback),
        /// que seta <see cref="phoneOrdered"/>. Ao usar, trava o player, mostra o overlay
        /// com a imagem do celular (<see cref="orderPhoneOverlay"/>, reaproveitado do Ato 4)
        /// por <see cref="phoneOrderLookDuration"/> segundos — "fazendo o pedido" — e devolve
        /// o controle. FALLBACK: sem phoneObject/DeadPhone, pula o pedido (não trava o beat).
        /// </summary>
        private IEnumerator OrderOnPhone()
        {
            DeadPhone phone = null;
            if (phoneObject != null)
            {
                phone = FindInSelfOrChildren<DeadPhone>(phoneObject);
                if (phone == null)
                    Debug.LogError("[Act3Director] phoneObject sem componente DeadPhone; sem celular para pedir.", this);
            }

            if (phone == null)
            {
                Debug.LogWarning("[Act3Director] phoneObject/DeadPhone ausente; pulando o pedido pelo celular.", this);
                yield break;
            }

            // Arma o celular: a partir daqui a Clear vai até a mesa e interage (F).
            phoneOrdered = false;
            activeOrderPhone = phone;
            phone.Arm(OnPhoneOrdered);

            yield return new WaitUntil(() => phoneOrdered);

            // Pegou o celular: trava e mostra o overlay (imagem do celular) enquanto pede.
            playerController.CanMove = false;
            playerController.CanLookOverride = false;
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            if (orderPhoneOverlay != null)
                orderPhoneOverlay.SetActive(true);

            // Com a cutscene da tela (tela inicial -> app The Delivery -> lanche -> pagar), espera ela
            // terminar; os toques e o "pagamento aprovado" saem dela. Sem ela, o overlay fica parado.
            var cutscene = orderPhoneOverlay != null ? orderPhoneOverlay.GetComponent<TheDelivery.UI.PhoneOrderCutscene>() : null;
            if (cutscene != null)
            {
                yield return cutscene.Play();
            }
            else
            {
                PlaySound(phoneOrderSound);
                yield return new WaitForSeconds(Mathf.Max(0f, phoneOrderLookDuration));
            }

            // Pedido feito: fecha o overlay e devolve o controle livre.
            if (orderPhoneOverlay != null)
                orderPhoneOverlay.SetActive(false);

            // Já consumido; limpa a referência para o cleanup de troca de beat não desarmar à toa.
            activeOrderPhone = null;

            EnsurePlayerFree();
        }

        /// <summary>
        /// Chamado pelo <see cref="DeadPhone"/> quando a Clear usa o celular (F) para pedir
        /// o lanche no Beat 3. Libera o beat (a coroutine aguarda <see cref="phoneOrdered"/>).
        /// </summary>
        private void OnPhoneOrdered()
        {
            phoneOrdered = true;
        }

        /// <summary>
        /// Desarma o celular do pedido (Beat 3) e fecha o overlay, se ainda ativos. Null-safe
        /// e idempotente — chamado em toda troca de beat para o prompt/overlay não vazarem num
        /// salto de debug no meio do pedido.
        /// </summary>
        private void StopOrderPhone()
        {
            if (activeOrderPhone != null)
            {
                activeOrderPhone.Disarm();
                activeOrderPhone = null;
            }

            if (orderPhoneOverlay != null)
                orderPhoneOverlay.SetActive(false);
        }

        // --- BEAT 4: Delivery ---------------------------------------------

        /// <summary>
        /// A entrega: o ENTREGADOR VEM DO ELEVADOR e atravessa o corredor (não aparece do
        /// nada na porta) — surge no <see cref="deliverymanDeliverySpawn"/> e caminha pelo
        /// <see cref="deliverymanDeliveryPath"/> até a porta (<see cref="deliverymanDoorPoint"/>).
        /// Lá toca a campainha; a Clear atende; ele entrega o lanche (diálogo curto, algo
        /// ainda errado nele) e some — a Clear "pega o lanche e fecha a porta". Avança para os
        /// fenômenos. O entregador é o mesmo prop scriptado dos demais beats (FSM/agente off).
        /// </summary>
        private IEnumerator BeatDelivery()
        {
            EnsurePlayerFree();

            // O entregador surge no elevador e atravessa o corredor até a porta, andando
            // naturalmente (sem teleportar para a porta). Encara a direção do movimento.
            deliverymanStepsMuted = false;
            if (deliveryman != null)
            {
                Transform spawn = deliverymanDeliverySpawn != null ? deliverymanDeliverySpawn : elevatorExitPoint;
                ActivateDeliverymanAt(spawn, facePlayer: false);

                yield return WalkDeliverymanThrough(deliverymanDeliveryPath);

                // Para na porta e encara a Clear.
                Transform doorPoint = deliverymanDoorPoint != null ? deliverymanDoorPoint : apartmentDoorZone;
                if (doorPoint != null)
                    yield return WalkDeliverymanTo(doorPoint.position);
                FaceTowards(deliveryman.transform, playerController.transform.position);
            }

            // Chegou: toca a campainha anunciando a entrega.
            PlaySound(doorbellSound);

            // Durante a entrega a porta NÃO fecha sozinha: só fecha se o jogador interagir.
            if (apartmentDoor != null)
                apartmentDoor.AutoCloseBehind = false;

            // O diálogo SÓ começa quando a Clear ABRIR a porta para o entregador.
            if (apartmentDoor != null)
                yield return new WaitUntil(() => apartmentDoor.IsOpen);
            else if (apartmentDoorZone != null)
                yield return new WaitUntil(() => PlayerInZone(apartmentDoorZone, apartmentDoorRadius));
            else
                Debug.LogWarning("[Act3Director] apartmentDoor/apartmentDoorZone não atribuídos; entregando sem esperar a porta.", this);

            // Trava para a entrega (encara, pode olhar).
            playerController.CanMove = false;
            playerController.CanLookOverride = true;
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            // RE-ENCARA a Clear AGORA: o FaceTowards da chegada à porta virou o entregador
            // para onde ela ESTAVA enquanto ainda caminhava até a porta. Ao esperar ela
            // abrir a porta, a Clear se deslocou — deixando o entregador em diagonal, sem
            // encará-la. Com o player já travado na posição final, re-encara para o diálogo
            // acontecer de frente.
            if (deliveryman != null)
                FaceTowards(deliveryman.transform, playerController.transform.position);

            // na altura dos olhos: a cabeça dele pende um pouco e a regra de cabeça baixa filmava de baixo
            yield return ShowDialogueAndWait(deliverymanDialogue, deliveryman != null ? deliveryman.transform : null, 0f, false);

            // O entregador ENTREGA a sacolinha de comida na mão do protagonista — vai pro
            // inventário (e aparece na mão, se o item tiver HeldPrefab e houver handAnchor).
            // 2026-12-17: ele ESTENDE a sacola e a Clear a pega (F); a sacola vai para a vitrine de item novo
            yield return OfferDeliveryFood();
            GiveDeliveryFood();
            PlaySound(foodBagSound);

            // A Clear pega o lanche e volta a se mover.
            EnsurePlayerFree();

            // Entrega concluída: a porta volta ao comportamento padrão (fechar ao atravessar).
            if (apartmentDoor != null)
                apartmentDoor.AutoCloseBehind = true;

            // O entregador gira no próprio eixo (meia-volta) e vai embora pelo MESMO
            // caminho (invertido), de volta ao elevador. Só então some (entra no elevador).
            yield return DeliverymanLeaveDelivery();
            DeactivateDeliveryman();

            // A Clear leva a comida pra cozinha e a deixa na bancada (interagindo com o
            // ponto vazio). Só depois disso a escalada (Beat 5) começa.
            yield return PlaceFoodOnCounter();

            AdvanceToBeat(Act3Beat.Phenomena);
        }

        /// <summary>
        /// Saída da entrega: o entregador GIRA no próprio eixo (meia-volta suave, em vez de
        /// "snap") para encarar o caminho de volta, e então refaz o trajeto de chegada
        /// INVERTIDO — pela porta, pelos waypoints na ordem reversa, até o spawn (elevador).
        /// Não desativa o entregador (quem chama faz isso ao final). Null-safe.
        /// </summary>
        private IEnumerator DeliverymanLeaveDelivery()
        {
            if (deliveryman == null)
                yield break;

            // Caminho de volta = trajeto de chegada invertido, terminando no spawn (elevador).
            List<Transform> back = new List<Transform>();
            if (deliverymanDeliveryPath != null)
                for (int i = deliverymanDeliveryPath.Length - 1; i >= 0; i--)
                    if (deliverymanDeliveryPath[i] != null)
                        back.Add(deliverymanDeliveryPath[i]);

            Transform spawn = deliverymanDeliverySpawn != null ? deliverymanDeliverySpawn : elevatorExitPoint;
            if (spawn != null)
                back.Add(spawn);

            if (back.Count == 0)
            {
                Debug.LogWarning("[Act3Director] sem caminho de volta da entrega; o entregador some sem ir embora.", this);
                yield break;
            }

            // Gira no eixo para encarar o primeiro ponto do retorno (dar meia-volta).
            yield return RotateDeliverymanToward(back[0].position);

            // Vai embora pelo mesmo caminho, invertido — travessia contínua (Walking
            // ativo do início ao fim do retorno, sem piscar Idle entre os waypoints).
            yield return WalkDeliverymanThrough(back.ToArray());
        }

        /// <summary>
        /// Gira o entregador no PRÓPRIO EIXO (yaw) até encarar <paramref name="worldTarget"/>,
        /// suavemente a <see cref="deliverymanTurnSpeed"/> graus/s. Diferente do FaceTowards
        /// (instantâneo) usado dentro de cada trecho de caminhada. Null-safe.
        /// </summary>
        private IEnumerator RotateDeliverymanToward(Vector3 worldTarget)
        {
            if (deliveryman == null)
                yield break;

            Transform t = deliveryman.transform;
            Vector3 dir = worldTarget - t.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f)
                yield break;

            Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
            float speed = Mathf.Max(1f, deliverymanTurnSpeed);
            while (Quaternion.Angle(t.rotation, target) > 0.5f)
            {
                t.rotation = Quaternion.RotateTowards(t.rotation, target, speed * Time.deltaTime);
                yield return null;
            }
            t.rotation = target;
        }

        /// <summary>
        /// A entrega do item: o entregador passa a <see cref="deliveryFoodItem"/> (a
        /// sacolinha) ao protagonista, adicionando-a ao <see cref="playerInventory"/>.
        /// Null-safe e idempotente (o inventário ignora item repetido); avisa no Console se
        /// faltar referência, sem travar a entrega.
        /// </summary>
        /// <summary>
        /// A sacola estendida entre os dois (cópia do HeldPrefab do item, na altura do peito, ~0,55 m à frente da
        /// Clear): espera ela apertar F, mostra a vitrine e some (o inventário põe a sacola na mão em seguida).
        /// </summary>
        private IEnumerator OfferDeliveryFood()
        {
            if (deliveryFoodItem == null || deliveryFoodItem.HeldPrefab == null || playerController == null) yield break;
            Camera cam = Camera.main;
            Transform eye = cam != null ? cam.transform : playerController.transform;
            Vector3 fwd = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            if (deliveryman != null)
            {
                Vector3 toHim = Vector3.ProjectOnPlane(deliveryman.transform.position - eye.position, Vector3.up);
                if (toHim.sqrMagnitude > 0.01f) fwd = toHim.normalized;
            }
            var bag = Instantiate(deliveryFoodItem.HeldPrefab);
            bag.name = "OfferedFoodBag";
            bag.transform.SetPositionAndRotation(eye.position + fwd * 0.55f + Vector3.down * 0.42f, Quaternion.LookRotation(-fwd, Vector3.up));
            bool took = false;
            TheDelivery.Interaction.ScriptedItemPrompt.On(bag, "Pegar a sacola", () => took = true, 0.3f);
            // a entrega trava a interação durante o diálogo: libera só para pegar a sacola (ela ainda pode olhar)
            bool lookWas = playerController.CanLookOverride;
            playerController.CanLookOverride = true;
            bool interWas = playerInteraction == null || playerInteraction.InteractionEnabled;
            if (playerInteraction != null) playerInteraction.InteractionEnabled = true;
            while (!took && bag != null) yield return null;
            if (bag != null)
            {
                yield return TheDelivery.Items.JourneyItems.PickAndWait(TheDelivery.Items.JourneyItems.IdFor(deliveryFoodItem) ?? "food_bag", bag, deliveryFoodItem.DisplayName);
                Destroy(bag);
            }
            if (playerInteraction != null) playerInteraction.InteractionEnabled = interWas;
            playerController.CanLookOverride = lookWas;
        }

        private void GiveDeliveryFood()
        {
            if (deliveryFoodItem == null)
            {
                Debug.LogWarning("[Act3Director] deliveryFoodItem não atribuído; a entrega não deu comida ao player.", this);
                return;
            }

            if (playerInventory == null)
            {
                Debug.LogWarning("[Act3Director] playerInventory não atribuído; o entregador não pôde entregar a comida.", this);
                return;
            }

            playerInventory.Add(deliveryFoodItem);
        }

        /// <summary>
        /// Após a entrega, a Clear pensa em levar a comida pra cozinha
        /// (<see cref="placeFoodThought"/>) e vai até a BANCADA: o roteiro arma o
        /// <see cref="counterDropPoint"/> (objeto vazio) e espera ela interagir (F) para
        /// DEIXAR a comida lá — o <see cref="CounterDropPoint"/> remove o item do inventário,
        /// revela o visual pousado e chama <see cref="OnFoodPlaced"/>. FALLBACK: sem
        /// counterDropPoint, ou se a Clear não estiver com a comida, pula o passo (warning),
        /// para não travar o ato.
        /// </summary>
        private IEnumerator PlaceFoodOnCounter()
        {
            // Pensamento: levar a comida pra cozinha.
            yield return ShowThoughtAndWait(placeFoodThought);

            if (counterDropPoint == null)
            {
                Debug.LogWarning("[Act3Director] counterDropPoint não atribuído; pulando o deixar a comida na bancada.", this);
                yield break;
            }

            // Sem a comida em mãos (config faltando ou salto de debug), não há o que deixar.
            if (playerInventory == null || deliveryFoodItem == null || !playerInventory.Contains(deliveryFoodItem))
            {
                Debug.LogWarning("[Act3Director] a Clear não está com a comida; pulando o deixar na bancada.", this);
                yield break;
            }

            // Arma a bancada: a Clear vai até lá e interage (F) para deixar a comida.
            foodPlaced = false;
            activeDropPoint = counterDropPoint;
            counterDropPoint.Arm(deliveryFoodItem, OnFoodPlaced, "Deixar a comida na bancada");

            yield return new WaitUntil(() => foodPlaced);
            PlaySound(foodBagSound);

            // Já consumido; limpa a referência para o cleanup de troca de beat não desarmar à toa.
            activeDropPoint = null;

            // Em seguida: DESEMBALAR a comida na bancada (revela o outro objeto, com fade preto).
            yield return UnwrapFoodOnCounter();
        }

        /// <summary>
        /// Callback do <see cref="CounterDropPoint"/> quando a Clear deixa a comida na
        /// bancada (F) no Beat 4. Libera o beat (a coroutine aguarda <see cref="foodPlaced"/>).
        /// </summary>
        private void OnFoodPlaced()
        {
            foodPlaced = true;
        }

        /// <summary>
        /// Após deixar a sacola na bancada, a Clear pode DESEMBALAR a comida: o roteiro arma o
        /// mesmo <see cref="counterDropPoint"/> em modo AÇÃO (prompt "Desembalar") e espera o F.
        /// Ao desembalar, a tela FADE para preto; NO ESCURO a embalagem (o placedVisual da
        /// bancada) é trocada pelo <see cref="unwrappedFoodVisual"/> (a comida revelada, "o
        /// outro objeto") via <see cref="CounterDropPoint.SwapPlacedVisual"/>; então a tela
        /// VOLTA ao normal (fade de volta). A comida revelada passa a ser o visual pousado, então
        /// no Beat 6 é ELA que a Clear pega. FALLBACK: sem <see cref="unwrappedFoodVisual"/> (ou
        /// sem counterDropPoint), pula o passo — a sacola fica na bancada.
        /// </summary>
        private IEnumerator UnwrapFoodOnCounter()
        {
            if (counterDropPoint == null || unwrappedFoodVisual == null)
                yield break; // nada a revelar; segue com a sacola na bancada.

            // Pensamento opcional antes de desembalar.
            if (unwrapFoodThought != null)
                yield return ShowThoughtAndWait(unwrapFoodThought);

            // Arma a bancada em modo AÇÃO: F só dispara o callback (sem mexer no inventário).
            foodUnwrapped = false;
            activeDropPoint = counterDropPoint;
            counterDropPoint.ArmAction(OnFoodUnwrapped, "Desembalar");

            yield return new WaitUntil(() => foodUnwrapped);
            activeDropPoint = null;

            // Trava o player durante o fade (não anda no escuro).
            playerController.CanMove = false;
            playerController.CanLookOverride = true;
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            // Fade para preto -> troca embalagem pela comida (invisível) -> volta ao normal.
            if (blackScreen != null)
                blackScreen.blocksRaycasts = true;
            yield return FadeBlackScreen(0f, 1f, unwrapFadeDuration);
            counterDropPoint.SwapPlacedVisual(unwrappedFoodVisual);
            yield return FadeBlackScreen(1f, 0f, unwrapFadeDuration);
            if (blackScreen != null)
                blackScreen.blocksRaycasts = false;

            EnsurePlayerFree();
        }

        /// <summary>
        /// Callback do <see cref="CounterDropPoint"/> quando a Clear desembala a comida na
        /// bancada (F). Libera a coroutine (que aguarda <see cref="foodUnwrapped"/>).
        /// </summary>
        private void OnFoodUnwrapped()
        {
            foodUnwrapped = true;
        }

        /// <summary>
        /// Início do Beat 6: a Clear pensa em pegar a comida (<see cref="takeFoodThought"/>),
        /// vai até a BANCADA e o roteiro arma o <see cref="counterDropPoint"/> em modo PEGAR
        /// (<see cref="CounterDropPoint.ArmPickup"/>): ao interagir (F), a comida volta pro
        /// inventário, o visual pousado some e <see cref="OnFoodTaken"/> libera o passo.
        /// FALLBACK: sem counterDropPoint, pula (warning) — para não travar o ato.
        /// </summary>
        private IEnumerator TakeFoodFromCounter()
        {
            if (counterDropPoint == null)
            {
                Debug.LogWarning("[Act3Director] counterDropPoint não atribuído; pulando o pegar a comida na bancada.", this);
                yield break;
            }

            // Arma a bancada em modo PEGAR: a Clear vai até lá e interage (F) para recolher.
            foodTaken = false;
            activeDropPoint = counterDropPoint;
            counterDropPoint.ArmPickup(FoodToEatItem, OnFoodTaken, "Pegar a comida");

            yield return new WaitUntil(() => foodTaken);
            PlaySound(foodBagSound);

            // Já consumido; limpa a referência para o cleanup de troca de beat não desarmar à toa.
            activeDropPoint = null;

            // Imediatamente ao pegar a comida (Thought_Act3-9).
            yield return ShowThoughtAndWait(takeFoodThought);

            // Logo em seguida (Thought_Act3-9.1).
            yield return ShowThoughtAndWait(foodTakenThought);
        }

        /// <summary>
        /// Callback do <see cref="CounterDropPoint"/> quando a Clear pega a comida na bancada
        /// (F) no Beat 6. Libera o passo (a coroutine aguarda <see cref="foodTaken"/>).
        /// </summary>
        private void OnFoodTaken()
        {
            foodTaken = true;
        }

        /// <summary>
        /// Desarma o ponto da bancada, se ainda ativo. Null-safe e idempotente — chamado em
        /// toda troca de beat para o prompt não vazar num salto de debug no meio do passo.
        /// </summary>
        private void StopDropPoint()
        {
            if (activeDropPoint != null)
            {
                activeDropPoint.Disarm();
                activeDropPoint = null;
            }
        }

        // --- BEAT 5: Phenomena --------------------------------------------

        /// <summary>
        /// A escalada — SEQUÊNCIA FIXA, com um intervalo SORTEADO (entre
        /// <see cref="phenomenaGapMin"/> e <see cref="phenomenaGapMax"/>) entre cada
        /// fenômeno: 1) campainha repetida (atende, ninguém); 2) batidas insistentes;
        /// 3) ligação muda (telefone, silêncio/respiração); 4) luz pisca e VOLTA
        /// (<see cref="FlickerAndRestoreLights"/>); 5) vizinho grosso (Clear vai à porta
        /// do vizinho e leva uma resposta grossa — o isolamento). Avança para dormir.
        /// </summary>
        private IEnumerator BeatPhenomena()
        {
            EnsurePlayerFree();

            // GAP de exploração: depois da entrega, a Clear fica livre explorando o
            // apartamento por um tempo (ex.: 3 min) antes de a escalada começar. Mantém o
            // player livre (EnsurePlayerFree acima); só atrasa o 1º fenômeno.
            yield return new WaitForSeconds(Mathf.Max(0f, explorationDelay));

            // 1. Campainha repetida: SÓ toca com a porta FECHADA e INSISTE (loop) até a
            // Clear ABRIR a porta. Só então o pensamento de "ninguém" dispara.
            yield return RingDoorbellUntilOpened();
            yield return ShowThoughtAndWait(ringNobodyThought);
            yield return PhenomenaGap();

            // 2. Batidas insistentes na porta: SÓ tocam com a porta FECHADA (são batidas
            // NA porta). Espera a Clear fechar a porta (ela a abriu na campainha).
            if (apartmentDoor != null)
                yield return new WaitUntil(() => apartmentDoor.IsClosed);
            PlaySound(knockingSound);
            yield return PhenomenaGap();

            // 3. Ligação muda: o telefone TOCA (em loop) e a Clear precisa ATENDER (F)
            // para a escalada seguir. Só DEPOIS de atender vem o pensamento (silêncio).
            // Ao ATENDER, a movimentação TRAVA (o olhar segue livre, para a atmosfera do
            // silêncio com o fone no ouvido) e só DESTRAVA quando o pensamento de silêncio
            // (phoneSilenceThought) termina.
            yield return RingPhoneUntilAnswered();
            PlaySound(silentCallBreathSound); // do outro lado: só respiração
            playerController.CanMove = false;
            playerController.CanLookOverride = true;
            yield return ShowThoughtAndWait(phoneSilenceThought);
            EnsurePlayerFree();
            yield return PhenomenaGap();

            // 4. Luz pisca e VOLTA (diferente do Ato 4, onde morre permanente).
            yield return FlickerAndRestoreLights();
            yield return PhenomenaGap();

            // 5. Vizinho grosso: a Clear vai até a porta do vizinho, BATE, ele ABRE, dá uma
            // resposta grossa e, ao fim, se RETIRA e a porta FECHA — selando o isolamento.
            yield return ShowThoughtAndWait(goToNeighborThought);
            if (neighborDoorZone != null)
                yield return new WaitUntil(() => PlayerInZone(neighborDoorZone, neighborRadius));
            else
                Debug.LogWarning("[Act3Director] neighborDoorZone não atribuída; pulando a ida ao vizinho.", this);

            yield return NeighborEncounter();
            yield return ShowThoughtAndWait(isolationThought);

            AdvanceToBeat(Act3Beat.EatAndSleep);
        }

        /// <summary>
        /// Espera um intervalo SORTEADO entre <see cref="phenomenaGapMin"/> e
        /// <see cref="phenomenaGapMax"/> (cada gap é diferente, dando imprevisibilidade à
        /// escalada). Robusto se min &gt; max (ordena os limites) e clampeado em 0.
        /// </summary>
        private IEnumerator PhenomenaGap()
        {
            float lo = Mathf.Max(0f, Mathf.Min(phenomenaGapMin, phenomenaGapMax));
            float hi = Mathf.Max(0f, Mathf.Max(phenomenaGapMin, phenomenaGapMax));
            yield return new WaitForSeconds(Random.Range(lo, hi));
        }

        /// <summary>
        /// Fenômeno 1 (campainha repetida): a campainha SÓ toca com a <see cref="apartmentDoor"/>
        /// FECHADA — espera a porta fechar e então toca em LOOP (insistente). A coroutine só
        /// retorna quando a Clear ABRE a porta (vê o corredor vazio); aí o toque para e o
        /// pensamento de "ninguém" (chamador) dispara. FALLBACK: sem apartmentDoor, toca uma
        /// vez (PlayOneShot) sem exigir fechar/abrir, para não travar a escalada.
        /// </summary>
        private IEnumerator RingDoorbellUntilOpened()
        {
            if (apartmentDoor == null)
            {
                Debug.LogWarning("[Act3Director] apartmentDoor não atribuída; a campainha repetida toca uma vez sem exigir porta fechada/aberta.", this);
                PlaySound(repeatedDoorbellSound);
                yield break;
            }

            // A campainha só toca com a porta FECHADA.
            yield return new WaitUntil(() => apartmentDoor.IsClosed);

            // Toca em loop (insiste) até a Clear ABRIR a porta.
            StartLoopingSound(repeatedDoorbellSound);
            yield return new WaitUntil(() => apartmentDoor.IsOpen);

            // Abriu: silêncio (não havia ninguém). Para o toque.
            StopLoopingSound();
        }

        /// <summary>
        /// A ligação muda: o <see cref="ringingPhoneObject"/> (componente <see cref="Landline"/> —
        /// o MESMO telefone fixo que o Ato 4 usa) TOCA em loop e fica interativo; a coroutine
        /// só retorna quando a Clear ATENDE (F) — o <see cref="Landline"/> invoca o callback
        /// <see cref="OnPhoneAnswered"/>, que seta <see cref="phoneAnswered"/>. Ao atender,
        /// para o toque e desarma o telefone. FALLBACK: sem ringingPhoneObject/Landline,
        /// toca o som uma vez e segue (sem exigir atender), para não travar a escalada.
        /// </summary>
        private IEnumerator RingPhoneUntilAnswered()
        {
            Landline phone = null;
            if (ringingPhoneObject != null)
            {
                phone = FindInSelfOrChildren<Landline>(ringingPhoneObject);
                if (phone == null)
                    Debug.LogError("[Act3Director] ringingPhoneObject sem componente Landline; o telefone não ficará interativo.", this);
            }

            if (phone == null)
            {
                Debug.LogWarning("[Act3Director] ringingPhoneObject/Landline ausente; a ligação muda toca uma vez sem exigir atender.", this);
                PlaySound(phoneRingSound);
                yield break;
            }

            // Toca em loop (o telefone insiste até ser atendido) e arma a interação com o
            // prompt do contexto ("Atender o telefone").
            phoneAnswered = false;
            activePhone = phone;
            StartPhoneRinging();
            phone.Arm(OnPhoneAnswered, "Atender o telefone");

            // Espera a Clear ir até o telefone e atender (F) -> OnPhoneAnswered().
            yield return new WaitUntil(() => phoneAnswered);

            // Atendido: silêncio. Para o toque e desarma.
            StopPhoneRinging();
        }

        /// <summary>
        /// Callback invocado pelo <see cref="Landline"/> quando a Clear atende o telefone (F)
        /// na ligação muda do Beat 5. Libera a sequência de fenômenos (a coroutine aguarda
        /// <see cref="phoneAnswered"/>). Idempotente: setar de novo não causa efeito.
        /// </summary>
        private void OnPhoneAnswered()
        {
            phoneAnswered = true;
        }

        /// <summary>
        /// Toca um clip em LOOP no <see cref="audioSource"/> (2D), até <see cref="StopLoopingSound"/>.
        /// Diferente do <see cref="PlaySound"/> (PlayOneShot, uma vez): aqui o som INSISTE
        /// (telefone tocando, campainha repetida) até ser interrompido. Null-safe.
        /// </summary>
        private void StartLoopingSound(AudioClip clip)
        {
            if (audioSource == null || clip == null)
                return;

            audioSource.loop = true;
            audioSource.clip = clip;
            audioSource.Play();
        }

        /// <summary>
        /// Para o som em loop e devolve o <see cref="audioSource"/> ao estado padrão (sem
        /// loop, sem clip, para os PlayOneShot seguintes). Null-safe e idempotente.
        /// </summary>
        private void StopLoopingSound()
        {
            if (audioSource == null)
                return;

            audioSource.Stop();
            audioSource.loop = false;
            audioSource.clip = null;
        }

        /// <summary>Inicia o toque do telefone (ligação muda) em loop. Ver <see cref="StartLoopingSound"/>.</summary>
        private void StartPhoneRinging() => StartLoopingSound(phoneRingSound);

        /// <summary>
        /// Para o toque do telefone e DESARMA o telefone ativo (some o prompt). Null-safe e
        /// idempotente — chamado ao atender E em toda troca de beat (evita toque/prompt
        /// vazarem num salto de debug).
        /// </summary>
        private void StopPhoneRinging()
        {
            StopLoopingSound();

            if (activePhone != null)
            {
                activePhone.Disarm();
                activePhone = null;
            }
        }

        /// <summary>
        /// Inicia a voz do antagonista CHAMANDO a Clear ("Clear... Clear...") em LOOP, para
        /// guiá-la até a sacada no Beat 6. Usa o <see cref="deliverymanCallingSource"/> dedicado
        /// (3D, na direção da sacada) se atribuído — o som vem de fora e guia; senão cai no
        /// <see cref="StartLoopingSound"/> (audioSource 2D compartilhado). Null-safe: sem clip,
        /// no-op.
        /// </summary>
        private void StartDeliverymanCalling()
        {
            if (deliverymanCallingSource != null)
            {
                // O clip pode vir do Director (deliverymanCallingClip) OU já estar configurado
                // na própria AudioSource do poste — assim dá pra deixar o clip só no componente.
                if (deliverymanCallingClip != null)
                    deliverymanCallingSource.clip = deliverymanCallingClip;
                if (deliverymanCallingSource.clip == null)
                    return;

                deliverymanCallingSource.loop = true;
                deliverymanCallingSource.Play();
                return;
            }

            // Sem fonte dedicada: fallback no audioSource 2D compartilhado (exige o clip).
            if (deliverymanCallingClip == null)
                return;
            StartLoopingSound(deliverymanCallingClip);
        }

        /// <summary>
        /// Para a voz do antagonista chamando. Null-safe e idempotente — chamado ao chegar na
        /// sacada E em toda troca de beat (anti-vazamento em salto de debug).
        /// </summary>
        private void StopDeliverymanCalling()
        {
            if (deliverymanCallingSource != null)
                deliverymanCallingSource.Stop();
            else
                StopLoopingSound();
        }

        /// <summary>
        /// As <see cref="apartmentLights"/> piscam erraticamente — a cada passo, cada
        /// luz recebe um estado aleatório (on/off) e o intervalo até o próximo passo
        /// varia entre <see cref="flickerMinInterval"/> e <see cref="flickerMaxInterval"/>,
        /// dando um piscar orgânico/irregular — e depois VOLTAM (reacendem). Adaptado do
        /// <c>FlickerAndKillLights</c> do <see cref="Act4Director"/>, mas AQUI a luz NÃO
        /// morre: ao fim, restaura o estado original de cada luz (tipicamente acesa).
        /// Seguro com o array vazio/nulo.
        /// </summary>
        private IEnumerator FlickerAndRestoreLights()
        {
            if (apartmentLights == null || apartmentLights.Length == 0)
                yield break;

            // Guarda o estado original para restaurar depois (a luz VOLTA ao que era).
            bool[] original = new bool[apartmentLights.Length];
            for (int i = 0; i < apartmentLights.Length; i++)
                original[i] = apartmentLights[i] != null && apartmentLights[i].enabled;

            // Piscar errático: cada luz pisca de forma independente a cada passo.
            for (int i = 0; i < flickerCount; i++)
            {
                foreach (Light l in apartmentLights)
                {
                    if (l != null)
                        l.enabled = Random.value > 0.5f;
                }
                // o relé estalando e a lâmpada zumbindo a cada piscada (nem toda: soa errático, não um tique)
                if (flickerStepSounds != null && flickerStepSounds.Length > 0 && audioSource != null && Random.value < 0.65f)
                    audioSource.PlayOneShot(flickerStepSounds[Random.Range(0, flickerStepSounds.Length)], Random.Range(0.55f, 0.9f));
                yield return new WaitForSeconds(Random.Range(flickerMinInterval, flickerMaxInterval));
            }

            // Reacende: restaura o estado original de cada luz.
            for (int i = 0; i < apartmentLights.Length; i++)
            {
                if (apartmentLights[i] != null)
                    apartmentLights[i].enabled = original[i];
            }

            // Baque do reacender, no instante exato.
            PlaySound(flickerSound);
        }

        /// <summary>
        /// Fenômeno 5 (o vizinho grosso): a Clear, já na porta do vizinho, BATE — o JOGADOR
        /// interage (F) com a <see cref="neighborDoor"/>, que está em modo "só bater"
        /// (Door.playerCanOpen=false): ela NÃO abre, só toca a batida e dispara Knocked.
        /// Após <see cref="knockToAnswerDelay"/>s o <see cref="neighbor"/> é posicionado
        /// ATRÁS da porta (ainda fechada) e ativado — para o jogador nunca o ver "spawnar" —
        /// e só então o VIZINHO abre a porta (por roteiro, Door.Open()), revelando-o no vão.
        /// Só com a porta ABERTA vem a resposta grossa (<see cref="neighborVoiceSound"/> +
        /// <see cref="neighborDialogue"/>). Ao fim, o vizinho FECHA a porta e, só com ela
        /// COMPLETAMENTE fechada (já o escondendo), é desativado — o isolamento. Tudo
        /// null-safe: sem porta/modelo, faz só o diálogo (fallback no estilo do resto do ato).
        /// </summary>
        private IEnumerator NeighborEncounter()
        {
            // A Clear precisa BATER na porta (interação F = bater; ela NÃO abre — só o
            // vizinho abre). Espera o evento Knocked da Door (disparado quando o jogador
            // interage com ela em modo "só bater", playerCanOpen=false).
            if (neighborDoor != null)
            {
                neighborKnocked = false;
                neighborDoor.Knocked += OnNeighborKnocked;
                yield return new WaitUntil(() => neighborKnocked);
                neighborDoor.Knocked -= OnNeighborKnocked;
            }
            else
            {
                Debug.LogWarning("[Act3Director] neighborDoor não atribuída; sem porta para o jogador bater nem para o vizinho abrir.", this);
            }

            // Bateu: aguarda um instante antes de o vizinho atender.
            yield return new WaitForSeconds(Mathf.Max(0f, knockToAnswerDelay));

            // O vizinho já está ATRÁS da porta (fechada) ANTES de ela abrir — assim o
            // jogador nunca o vê "spawnar"; quando a porta abre, ele já está lá.
            if (neighbor != null)
            {
                if (neighborSpawn != null)
                    neighbor.transform.position = neighborSpawn.position;
                neighbor.SetActive(true);
                FaceTowards(neighbor.transform, playerController.transform.position);
            }

            // Só então o VIZINHO abre a porta (por roteiro), revelando-o no vão.
            if (neighborDoor != null)
            {
                neighborDoor.Open();
                yield return new WaitUntil(() => neighborDoor.IsOpen);
            }

            // Trava a movimentação para a Clear ENCARAR o vizinho durante a fala (o olhar
            // segue livre); destrava ao fim do diálogo.
            playerController.CanMove = false;
            playerController.CanLookOverride = true;
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            // A resposta grossa — SÓ depois de a porta abrir.
            PlaySound(neighborVoiceSound);
            yield return ShowDialogueAndWait(neighborDialogue, neighbor != null ? neighbor.transform : null, -6f); // hostil: de baixo

            // Diálogo encerrado: devolve o controle livre.
            EnsurePlayerFree();

            // O vizinho dispara a animação "Closing" (encerra a interação e se retira) e o
            // roteiro AGUARDA a animação tocar por completo ANTES de fechar a porta — senão a
            // porta fecharia no meio do gesto (era o bug: a folha fechava antes do fim).
            yield return PlayNeighborClosing();

            // O vizinho FECHA a porta e a deixa fechar COMPLETAMENTE antes de sumir — assim
            // a folha fechada já o esconde quando ele é desativado e o jogador não o vê
            // "desaparecer" (espelha o spawn atrás da porta). Selando o isolamento.
            if (neighborDoor != null)
            {
                neighborDoor.Close();
                yield return new WaitUntil(() => neighborDoor.IsClosed);
            }

            if (neighbor != null)
                neighbor.SetActive(false);
        }

        /// <summary>
        /// Callback do evento <see cref="Door.Knocked"/> da porta do vizinho: o jogador
        /// BATEU (F). Libera o encontro (a coroutine aguarda <see cref="neighborKnocked"/>).
        /// </summary>
        private void OnNeighborKnocked()
        {
            neighborKnocked = true;
        }

        /// <summary>
        /// Dispara a animação "Closing" do vizinho ao fim do diálogo — o trigger
        /// <see cref="neighborClosingTrigger"/> no Animator do vizinho (campo
        /// <see cref="neighborAnimator"/>, ou o primeiro Animator achado no próprio
        /// <see cref="neighbor"/>) — e AGUARDA a animação tocar por completo, para a porta só
        /// fechar depois do gesto. A espera é AUTOMÁTICA (segue a state
        /// <see cref="neighborClosingState"/> até o fim) quando <see cref="neighborClosingDuration"/>
        /// é 0; caso contrário espera esse tempo fixo. Null-safe: sem Animator/trigger, apenas
        /// avisa e segue, sem travar o encontro.
        /// </summary>
        private IEnumerator PlayNeighborClosing()
        {
            if (string.IsNullOrEmpty(neighborClosingTrigger))
                yield break;

            Animator anim = neighborAnimator;
            if (anim == null && neighbor != null)
                anim = neighbor.GetComponentInChildren<Animator>();

            if (anim == null)
            {
                Debug.LogWarning("[Act3Director] neighborAnimator ausente (e nenhum Animator no vizinho); sem animação 'Closing'.", this);
                yield break;
            }

            anim.SetTrigger(neighborClosingTrigger);

            // 2026-12-21: com o NeighborDoorCloser, ELE fecha a porta com as mãos durante o clipe (a folha segue a mão)
            // e só devolve quando ela está fechada — o neighborDoor.Close() seguinte vira no-op.
            var closer = anim.GetComponent<TheDelivery.Characters.NeighborDoorCloser>();
            if (closer != null && closer.isActiveAndEnabled && !TheDelivery.Characters.NeighborDoorCloser.Bypass)
            {
                yield return closer.Run();
                yield break;
            }

            // Override manual: espera fixa.
            if (neighborClosingDuration > 0f)
            {
                yield return new WaitForSeconds(neighborClosingDuration);
                yield break;
            }

            // Espera AUTOMÁTICA: acompanha a state Closing até ela tocar por completo.
            if (string.IsNullOrEmpty(neighborClosingState))
                yield break;

            // 1) Espera o Animator ENTRAR na state Closing (transição do trigger), com um
            //    timeout de segurança para nunca travar o ato se o nome não casar.
            float enterTimeout = 1.5f;
            while (enterTimeout > 0f && !anim.GetCurrentAnimatorStateInfo(0).IsName(neighborClosingState))
            {
                enterTimeout -= Time.deltaTime;
                yield return null;
            }

            // 2) Deixa a state tocar até neighborClosingDoorCue (fração do clipe) — a porta
            //    COMEÇA a fechar um pouco ANTES do fim, sobrepondo o gesto (não espera 100%).
            //    Sai também se, por algum motivo, sair da state.
            float cue = Mathf.Clamp01(neighborClosingDoorCue);
            while (anim.GetCurrentAnimatorStateInfo(0).IsName(neighborClosingState)
                   && anim.GetCurrentAnimatorStateInfo(0).normalizedTime < cue)
            {
                yield return null;
            }
        }

        // --- BEAT 6: EatAndSleep (handoff pro Ato 4) ----------------------

        /// <summary>
        /// A Clear come (exausta/perturbada), caminha até a cama, deita e a tela some
        /// (fade para preto). HANDOFF: marca o ato como Act4 no <see cref="GameManager"/>
        /// e ACIONA o <see cref="Act4Director"/> (<see cref="Act4Director.BeginAct4"/>),
        /// que assume o despertar. Como é a MESMA cena, NÃO troca de cena — só passa o
        /// controle. O fade fica no preto: o Beat 1 do Ato 4 (Awakening) já começa com a
        /// tela preta, então a continuidade é direta (idealmente o mesmo blackScreen).
        /// </summary>
        private IEnumerator BeatEatAndSleep()
        {
            EnsurePlayerFree();

            // 1. Vai até a cozinha e PEGA a comida de volta na bancada (a que deixou no
            // Beat 4). Volta pro inventário (e pra mão, se tiver HeldPrefab).
            yield return TakeFoodFromCounter();

            // Com a comida em mãos, a voz do antagonista começa a CHAMAR de fora
            // ("Clear... Clear...") — em LOOP, para GUIAR a Clear até a sacada. Insiste até
            // ela chegar e encará-lo.
            StartDeliverymanCalling();

            // 2. A caminho da sacada: UM POUCO ANTES de chegar, o entregador JÁ é revelado
            // (posicionado no ponto de longe, parado encarando) — assim ele já ESTÁ lá quando
            // a Clear chega e olha, em vez de "pipocar" no momento do foco.
            yield return RevealBalconyDeliveryman();

            // Vai até a SACADA (ainda com a comida em mãos) para VER o entregador de longe.
            if (balconyPoint != null)
                yield return new WaitUntil(() => PlayerInZone(balconyPoint, balconyRadius));
            else
                Debug.LogWarning("[Act3Director] balconyPoint não atribuído; seguindo sem esperar a sacada.", this);

            // Chegou à sacada e vai encará-lo: a voz PARA.
            StopDeliverymanCalling();

            // 3. Susto da sacada: o entregador aparece de longe encarando a Clear; a câmera
            // TRAVA nele, com som e pensamento. (Ela ainda NÃO comeu — só VIU o vulto.)
            yield return BalconyDeliverymanSighting();

            // 4. Depois do susto, ela vai ao SOFÁ comer vendo TV (para se distrair). É SÓ aqui
            // que a comida é consumida — ver EatOnSofaWatchingTV.
            yield return EatOnSofaWatchingTV();

            // 5. Vai até a cama.
            if (bedPoint != null)
                yield return new WaitUntil(() => PlayerInZone(bedPoint, bedRadius));
            else
                Debug.LogWarning("[Act3Director] bedPoint não atribuído; dormindo sem esperar a cama.", this);

            // Deita: trava o player e dispara o pensamento de dormir.
            playerController.CanMove = false;
            playerController.CanLookOverride = false;
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            PlaySound(bedSheetsSound);
            yield return ShowThoughtAndWait(sleepThought);

            // Fade para preto (deita -> apaga). Deixa no preto para o despertar do Ato 4.
            yield return FadeBlackScreen(0f, 1f, sleepFadeDuration);
            if (blackScreen != null)
                blackScreen.blocksRaycasts = true;

            // HANDOFF: passa o controle ao Act4Director (mesma cena, sem trocar de cena).
            if (GameManager.Instance != null)
                GameManager.Instance.SetAct(GameAct.Act4);
            else
                Debug.LogWarning("[Act3Director] GameManager.Instance nulo no handoff; o ato não foi marcado como Act4.", this);

            if (act4Director != null)
                act4Director.BeginAct4();
            else
                Debug.LogError("[Act3Director] act4Director não atribuído; o Ato 4 não será acionado no handoff.", this);

            ReleaseBeatRoutine();
        }

        /// <summary>
        /// Depois do susto da sacada, a Clear vai ao SOFÁ comer vendo TV (tenta se distrair) —
        /// guiado por pensamentos. Fluxo: guia ao sofá → SENTAR (F) → ao sentar a TV LIGA
        /// SOZINHA (o Director comanda <see cref="TVScreen.TurnOn"/>) → o jogador tem a OPÇÃO
        /// de comer apertando F (lido cru via <see cref="PlayerInteraction.InteractPressedThisFrame"/>,
        /// já que sentada a interação com o mundo é desligada pelo sofá) → consome a comida
        /// (<see cref="FoodToEatItem"/>, some da mão) + <see cref="eatThought"/> → fica vendo
        /// TV até o VÍDEO TERMINAR (<see cref="TVScreen.IsVideoPlaying"/>) → só então
        /// <see cref="goToBedThought"/>, LEVANTA (forçado) e segue à cama.
        ///
        /// GOTCHA da tecla: sentada, o F normalmente LEVANTA (SittableChair.standWithInteractKey).
        /// Por isso, ao sentar, travamos <see cref="SittableChair.CanStandUp"/> = false, para o
        /// F virar a tecla de COMER; o Director levanta a Clear na força depois (o
        /// <see cref="SittableChair.StandUp"/> direto ignora o CanStandUp). FALLBACKS null-safe:
        /// sem <see cref="sofaChair"/> come em pé; sem <see cref="livingRoomTV"/> pula a TV e vai
        /// dormir logo após comer.
        /// </summary>
        private IEnumerator EatOnSofaWatchingTV()
        {
            EnsurePlayerFree();

            // Guia a Clear até o sofá (só narrativo).
            yield return ShowThoughtAndWait(goToSofaThought);

            // 1. SENTAR no sofá com F. Espera a transição de sentar terminar (IsSeated) e então
            // TRAVA o levantar por F — assim o F fica livre para COMER (ver gotcha no doc).
            if (sofaChair != null)
            {
                yield return ShowThoughtAndWait(sitOnSofaThought);
                yield return new WaitUntil(() => sofaChair.IsSeated);
                sofaChair.CanStandUp = false;
            }
            else
            {
                Debug.LogWarning("[Act3Director] sofaChair não atribuído; a Clear come sem sentar.", this);
            }

            // 2. Ao sentar, a TV LIGA SOZINHA (o Director comanda). Espera o vídeo REALMENTE
            // começar (Play prepara de forma assíncrona) antes de, mais tarde, esperar ele
            // TERMINAR — senão o "acabou" dispararia já no primeiro frame. Timeout de segurança.
            if (livingRoomTV != null)
            {
                // Garante o vídeo desde o INÍCIO: se ela já estava ligada (ex.: salto de
                // debug no meio do beat), reinicia — TurnOff zera a posição do vídeo —
                // para o "esperar o vídeo terminar" ser determinístico a partir daqui.
                if (livingRoomTV.IsOn)
                    livingRoomTV.TurnOff();
                livingRoomTV.TurnOn();

                float startWait = 0f;
                while (!livingRoomTV.IsVideoPlaying && startWait < 2f)
                {
                    startWait += Time.deltaTime;
                    yield return null;
                }
            }

            // 3. OPÇÃO de comer: sentada, o jogador aperta F para comer. Lê o F cru (a interação
            // com o mundo está desligada no sofá).
            yield return ShowThoughtAndWait(eatPromptThought);
            if (playerInteraction != null)
                yield return new WaitUntil(() => playerInteraction.InteractPressedThisFrame());

            // Anima a comida na mão (sobe/desce, como se a Clear estivesse comendo) e SÓ ENTÃO
            // a consome (some da mão). Depois, o pensamento ao comer.
            yield return EatFoodAnimation();
            yield return ShowThoughtAndWait(eatThought);

            // 4. Fica vendo TV até o VÍDEO TERMINAR; a TV então DESLIGA sozinha e só depois
            // ela pensa em dormir.
            if (livingRoomTV != null)
            {
                // Espera o FIM do programa (loopPointReached), não "parou de tocar": pausado no menu
                // ou preparando, IsVideoPlaying fica false e encerrava a TV antes da hora. Rede de
                // segurança em tempo de JOGO (não corre na pausa): duração do vídeo + 5 s.
                float limit = livingRoomTV.VideoLength > 0f ? livingRoomTV.VideoLength + 5f : 60f;
                float watched = 0f;
                while (!livingRoomTV.VideoFinished && watched < limit)
                {
                    watched += Time.deltaTime;
                    yield return null;
                }
                if (!livingRoomTV.VideoFinished)
                    Debug.LogWarning("[Act3Director] O vídeo da TV não sinalizou o fim no tempo esperado; seguindo.", this);
                livingRoomTV.TurnOff();
            }
            yield return ShowThoughtAndWait(goToBedThought);

            // 5. LEVANTA do sofá (forçado, transição suave — StandUp direto ignora o CanStandUp
            // que travamos) e devolve o controle. Restaura o CanStandUp por higiene.
            if (sofaChair != null)
            {
                if (sofaChair.IsSeated)
                {
                    sofaChair.StandUp();
                    yield return new WaitUntil(() => !sofaChair.IsSeated);
                }
                sofaChair.CanStandUp = true;
            }
            EnsurePlayerFree();
        }

        /// <summary>
        /// Anima a comida na MÃO (o <see cref="PlayerInventory.GetHeldVisual"/> do
        /// <see cref="FoodToEatItem"/>) subindo e descendo <see cref="eatBiteCount"/> vezes —
        /// dá a impressão de que a Clear está comendo (levar à boca e voltar) — e SÓ ENTÃO
        /// consome o item (<see cref="PlayerInventory.Remove"/>, que some com o visual).
        /// FALLBACKS: sem visual na mão (ou <see cref="eatBiteCount"/> ≤ 0) apenas consome,
        /// sem animação; tudo null-safe.
        /// </summary>
        private IEnumerator EatFoodAnimation()
        {
            if (playerInventory == null || FoodToEatItem == null)
                yield break;

            GameObject held = playerInventory.GetHeldVisual(FoodToEatItem);
            Transform t = held != null ? held.transform : null;
            FoodBiteStages bites = held != null ? held.GetComponentInChildren<FoodBiteStages>(true) : null;

            if (t != null && eatBiteCount > 0)
            {
                Vector3 basePos = t.localPosition;         // rest (0,0,0 no handAnchor)
                Vector3 upPos = basePos + Vector3.up * eatBiteHeight; // levada à boca

                for (int i = 0; i < eatBiteCount; i++)
                {
                    yield return LerpLocalPosition(t, basePos, upPos, eatBiteDuration);
                    if (eatBiteSounds != null && eatBiteSounds.Length > 0)
                        PlaySound(eatBiteSounds[Random.Range(0, eatBiteSounds.Length)]);
                    // A mordida aparece no lanche (inteiro -> 1ª -> 2ª -> 3ª), se o modelo tiver os estágios.
                    if (bites != null)
                        bites.Advance();
                    yield return LerpLocalPosition(t, upPos, basePos, eatBiteDuration);
                    // mastigando, com o lanche de volta à frente: dá para ver a mordida
                    if (eatBitePause > 0f)
                        yield return new WaitForSeconds(eatBitePause);
                }
            }

            // Comeu: consome o item (some da mão). Remove o MESMO item que o Beat 6 pegou na
            // bancada (FoodToEatItem), senão o visual da mão sobraria.
            playerInventory.Remove(FoodToEatItem);
        }

        /// <summary>
        /// Interpola a <c>localPosition</c> de um Transform de <paramref name="from"/> a
        /// <paramref name="to"/> com SmoothStep, garantindo o destino exato ao fim. Null-safe
        /// (aborta se o Transform for destruído no meio, ex.: item removido).
        /// </summary>
        private IEnumerator LerpLocalPosition(Transform t, Vector3 from, Vector3 to, float duration)
        {
            if (t == null)
                yield break;

            if (duration <= 0f)
            {
                t.localPosition = to;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                if (t == null)
                    yield break;
                t.localPosition = Vector3.Lerp(from, to, k);
                yield return null;
            }

            if (t != null)
                t.localPosition = to;
        }

        /// <summary>
        /// Revela o entregador da sacada ANTES de a Clear chegar: espera ela entrar na
        /// <see cref="deliverymanBalconyRevealZone"/> (um pouco antes da sacada) e então o
        /// posiciona no <see cref="deliverymanBalconyPoint"/>, ativado e encarando — parado,
        /// esperando. Assim ele já ESTÁ lá quando ela olha, sem "pipocar" no momento do foco.
        /// FALLBACK sem zona: revela ao entrar num raio maior da própria sacada. Null-safe:
        /// sem entregador/ponto, não faz nada (o sighting cai no fallback só-pensamento).
        /// </summary>
        private IEnumerator RevealBalconyDeliveryman()
        {
            if (deliveryman == null || deliverymanBalconyPoint == null)
                yield break;

            // Na sacada ele é a cutscene do chamado, lá embaixo na rua: SEM passos (pedido de 2026-11-23).
            deliverymanStepsMuted = true;
            if (deliverymanFootsteps != null)
                deliverymanFootsteps.enabled = false;

            // Zona de gatilho: a de revelação, ou (fallback) um raio maior da sacada, para
            // ainda revelar "um pouco antes" de a Clear entrar na zona apertada de comer.
            Transform zone = deliverymanBalconyRevealZone != null ? deliverymanBalconyRevealZone : balconyPoint;
            float radius = deliverymanBalconyRevealZone != null ? deliverymanBalconyRevealRadius : balconyRadius * 2.5f;

            if (zone != null)
                yield return new WaitUntil(() => PlayerInZone(zone, radius));

            // Posiciona e ativa de longe, encarando a Clear — parado, esperando ser visto.
            ActivateDeliverymanAt(deliverymanBalconyPoint);
        }

        /// <summary>
        /// O susto da sacada (Beat 6): o ENTREGADOR já foi revelado de longe
        /// (<see cref="RevealBalconyDeliveryman"/>) e está parado no
        /// <see cref="deliverymanBalconyPoint"/> encarando a Clear. A câmera TRAVA nele
        /// (<see cref="StartCameraFocus"/> — trava movimento e olhar, o Director dirige a
        /// câmera), toca o <see cref="balconyDeliverymanSound"/> e dispara o
        /// <see cref="balconyDeliverymanThought"/>. Ao FIM do foco, em vez de simplesmente
        /// sumir, ele CAMINHA (Walking) até o ponto de saída
        /// (<see cref="WalkDeliverymanBalconyExit"/>, câmera seguindo-o) e SÓ ENTÃO some.
        /// FALLBACK: sem entregador/ponto, mostra só o pensamento (sem trava de câmera).
        /// </summary>
        private IEnumerator BalconyDeliverymanSighting()
        {
            if (deliveryman == null || deliverymanBalconyPoint == null)
            {
                Debug.LogWarning("[Act3Director] entregador/deliverymanBalconyPoint ausente; susto da sacada sem trava de câmera.", this);
                yield return ShowThoughtAndWait(balconyDeliverymanThought);
                yield break;
            }

            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            // O entregador já foi revelado (RevealBalconyDeliveryman) e está de longe
            // encarando. Se, por algum motivo (salto de debug / sem zona), ele não estiver
            // ativo, ativa agora como fallback; senão só o re-encara antes do foco.
            if (!deliveryman.activeSelf)
                ActivateDeliverymanAt(deliverymanBalconyPoint);
            else
                FaceTowards(deliveryman.transform, playerController.transform.position);

            // Sting no instante em que a câmera trava nele, e foco forçado seguindo-o.
            PlaySound(balconyDeliverymanSound);
            StartCameraFocus(deliveryman.transform);

            // Pensamento enquanto a câmera está travada no entregador.
            yield return ShowThoughtAndWait(balconyDeliverymanThought);

            // A luminária da calçada em cima dele PISCA até APAGAR de vez — ele fica no
            // escuro. Só depois disso ele sai andando.
            yield return FlickerBalconyLampOff();

            // Fim do momento: em vez de apagar, ele dá meia-volta e CAMINHA para longe (a
            // câmera continua seguindo-o) até o ponto de saída, e SÓ ENTÃO some.
            // A câmera o segue só ENQUANTO ela consegue vê-lo: quando ele some atrás do prédio, o foco
            // se solta e o controle volta (2026-11-30) — antes ela ficava "olhando através" da parede.
            Coroutine sightWatch = StartCoroutine(ReleaseFocusWhenOutOfSight(deliveryman.transform));
            yield return WalkDeliverymanBalconyExit();
            if (sightWatch != null) StopCoroutine(sightWatch);

            // Solta a câmera (sem snap), some com o entregador e devolve o controle livre.
            StopCameraFocus();
            DeactivateDeliveryman();
            EnsurePlayerFree();
        }

        /// <summary>
        /// Saída do entregador da sacada: ao fim do foco, ele gira no próprio eixo para
        /// encarar a saída e CAMINHA (Walking) pelo <see cref="deliverymanBalconyExitPath"/>
        /// (waypoints em ordem) — ou pelo <see cref="deliverymanBalconyExitPoint"/> em linha
        /// reta (fallback) — até um lugar fora de vista, onde é escondido/desativado por quem
        /// chama. A câmera (foco ainda ativo) o segue durante o trajeto. Sem path nem ponto,
        /// ele apenas some (comportamento antigo), com aviso.
        /// </summary>
        /// <summary>A FridgeDoor configurada, ou a mais perto da <see cref="fridgeZone"/> (até 3 m).</summary>
        private FridgeDoor ResolveFridgeDoor()
        {
            if (fridgeDoor != null) return fridgeDoor;
            if (fridgeZone == null) return null;
            FridgeDoor best = null; float bestD = 3f;
            foreach (var d in FindObjectsByType<FridgeDoor>(FindObjectsSortMode.None))
            {
                float dist = Vector3.Distance(d.transform.position, fridgeZone.position);
                if (dist < bestD) { bestD = dist; best = d; }
            }
            return best;
        }

        /// <summary>Tempo (s) que o entregador precisa ficar fora da linha de visão para a câmera soltar.</summary>
        private const float OutOfSightRelease = 0.2f;

        /// <summary>
        /// Enquanto o foco de câmera está ativo, testa a linha de visão câmera → tronco do entregador (ignora os
        /// colisores dele e da Clear). Escondido atrás de algo por <see cref="OutOfSightRelease"/> s, solta o foco e
        /// devolve o controle — ele termina a caminhada fora de vista.
        /// </summary>
        private IEnumerator ReleaseFocusWhenOutOfSight(Transform target)
        {
            Transform cam = playerController.CameraHolder;
            float hidden = 0f;
            yield return new WaitForSeconds(0.5f);   // deixa a meia-volta começar
            while (cameraFocusRoutine != null && target != null && target.gameObject.activeInHierarchy && cam != null)
            {
                Vector3 to = target.position + Vector3.up * deliverymanLookHeight;
                hidden = HasLineOfSight(cam.position, to, target) ? 0f : hidden + Time.deltaTime;
                if (hidden >= OutOfSightRelease)
                {
                    Debug.Log("[Act3Director] Entregador saiu da linha de visão: câmera solta.", this);
                    StopCameraFocus();
                    EnsurePlayerFree();
                    yield break;
                }
                yield return null;
            }
        }

        private bool HasLineOfSight(Vector3 from, Vector3 to, Transform target)
        {
            Vector3 dir = to - from; float len = dir.magnitude;
            if (len < 0.01f) return true;
            foreach (var h in Physics.RaycastAll(from, dir / len, len - 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (h.transform.IsChildOf(target) || h.transform.IsChildOf(playerController.transform)) continue;
                return false;
            }
            return true;
        }

        private IEnumerator WalkDeliverymanBalconyExit()
        {
            if (deliveryman == null)
                yield break;

            List<Transform> path = new List<Transform>();
            if (deliverymanBalconyExitPath != null)
                foreach (Transform wp in deliverymanBalconyExitPath)
                    if (wp != null)
                        path.Add(wp);
            if (path.Count == 0 && deliverymanBalconyExitPoint != null)
                path.Add(deliverymanBalconyExitPoint);

            if (path.Count == 0)
            {
                Debug.LogWarning("[Act3Director] sem deliverymanBalconyExitPath/Point; o entregador some sem caminhar na sacada.", this);
                yield break;
            }

            // Meia-volta suave para encarar a saída e caminhada contínua até sumir.
            yield return RotateDeliverymanToward(path[0].position);
            yield return WalkDeliverymanThrough(path.ToArray());
        }

        /// <summary>
        /// A luminária da calçada (<see cref="balconyLampLight"/>) em cima do entregador visto
        /// da sacada PISCA erraticamente e depois APAGA de vez — o antagonista fica no escuro
        /// antes de sair andando. Mesmo estilo/params de piscar do
        /// <see cref="FlickerAndRestoreLights"/> (Beat 5), mas aqui a luz MORRE (não volta).
        /// Null-safe: sem lâmpada, é um no-op (o susto segue direto para a saída).
        /// </summary>
        private IEnumerator FlickerBalconyLampOff()
        {
            if (balconyLampLight == null)
                yield break;

            // Piscar errático: on/off aleatório a cada passo, intervalo variável.
            for (int i = 0; i < flickerCount; i++)
            {
                balconyLampLight.enabled = Random.value > 0.5f;
                yield return new WaitForSeconds(Random.Range(flickerMinInterval, flickerMaxInterval));
            }

            // Apaga por completo (a luz não volta) e dá o baque no instante do apagão.
            balconyLampLight.enabled = false;
            PlaySound(flickerSound);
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

        /// <summary>
        /// Teleporta o player para um ponto, desabilitando o CharacterController durante
        /// o set (a física resiste a setar position direto) e reabilitando logo após.
        /// Mantém só o yaw do ponto (corpo em pé). Null-safe.
        /// </summary>
        private void PlacePlayerAt(Transform point)
        {
            if (point == null)
                return;

            if (characterController != null)
                characterController.enabled = false;

            Transform body = playerController.transform;
            float yaw = point.rotation.eulerAngles.y;
            body.SetPositionAndRotation(point.position, Quaternion.Euler(0f, yaw, 0f));

            // Religa a física: o corredor é gameplay livre logo em seguida.
            if (characterController != null)
                characterController.enabled = true;
        }

        /// <summary>
        /// Caminha o entregador em linha reta (sem NavMesh) até um alvo no plano,
        /// encarando a direção do movimento. Para quando chega perto do alvo.
        /// </summary>
        private IEnumerator WalkDeliverymanTo(Vector3 worldTarget)
        {
            SetDeliverymanWalking(true);
            yield return StepDeliverymanTo(worldTarget);
            SetDeliverymanWalking(false);
        }

        /// <summary>
        /// Deslocamento CRU de um trecho (sem ligar/desligar a animação de andar), para
        /// os movers acima poderem manter o Walking ATIVO entre waypoints consecutivos
        /// (sem piscar Idle nas quinas). Caminha em linha reta até o alvo no plano,
        /// encarando a direção do movimento; para ao chegar perto.
        /// </summary>
        private IEnumerator StepDeliverymanTo(Vector3 worldTarget)
        {
            if (deliveryman == null)
                yield break;

            Transform t = deliveryman.transform;
            Vector3 target = new Vector3(worldTarget.x, t.position.y, worldTarget.z);
            FaceTowards(t, target);

            float speed = Mathf.Max(0.01f, deliverymanWalkSpeed);
            while ((t.position - target).sqrMagnitude > 0.05f * 0.05f)
            {
                t.position = Vector3.MoveTowards(t.position, target, speed * Time.deltaTime);
                yield return null;
            }
            t.position = target;
        }

        /// <summary>
        /// Saída do entregador pelo corredor: percorre <see cref="deliverymanExitPath"/> EM
        /// ORDEM, um trecho reto por waypoint (<see cref="WalkDeliverymanTo"/> já encara a
        /// direção a cada trecho, então ele "dobra" a esquina do L naturalmente). Os
        /// waypoints seguem o corredor, evitando que ele atravesse parede — o que acontecia
        /// com o ponto único em linha reta. Sem path, usa o <see cref="deliverymanExitPoint"/>
        /// (linha reta, fallback); sem nenhum dos dois, ele apenas some.
        /// </summary>
        private IEnumerator WalkDeliverymanExit()
        {
            if (deliverymanExitPath != null && deliverymanExitPath.Length > 0)
            {
                yield return WalkDeliverymanThrough(deliverymanExitPath);
            }
            else if (deliverymanExitPoint != null)
            {
                yield return WalkDeliverymanTo(deliverymanExitPoint.position);
            }
            else
            {
                Debug.LogWarning("[Act3Director] sem deliverymanExitPath nem deliverymanExitPoint; o entregador some sem caminhar.", this);
            }
        }

        /// <summary>
        /// Caminha o entregador pelos waypoints de <paramref name="path"/> EM ORDEM, um
        /// trecho reto por ponto (<see cref="WalkDeliverymanTo"/> já o vira para a direção de
        /// cada trecho). Null-safe; ignora entradas nulas e arrays vazios.
        /// </summary>
        private IEnumerator WalkDeliverymanThrough(Transform[] path)
        {
            if (path == null)
                yield break;

            // Anima uma vez para o trajeto inteiro: Walking fica ativo do 1º ao último
            // waypoint (StepDeliverymanTo não mexe na animação), sem piscar Idle nas quinas.
            SetDeliverymanWalking(true);
            foreach (Transform wp in path)
            {
                if (wp != null)
                    yield return StepDeliverymanTo(wp.position);
            }
            SetDeliverymanWalking(false);
        }

        /// <summary>
        /// Liga/desliga a animação de CAMINHAR do entregador durante a travessia scriptada
        /// do Ato 3. No Ato 3 a FSM (<see cref="AntagonistAI"/>) está DESLIGADA — ela é
        /// quem normalmente dirige o Animator (param Speed) —, então o Director seta o
        /// param à mão: <see cref="deliverymanWalkSpeed"/> dispara o estado Walking, 0 volta
        /// para Idle. Mantém o param de perseguição em false (o entregador só caminha).
        ///
        /// NÃO impacta o Ato 4: escreve só os params Speed/IsChasing (que o
        /// <c>AntagonistAI.UpdateAnimator</c> reescreve todo frame quando a FSM reassume no
        /// Ato 4) e NÃO toca em applyRootMotion nem em qualquer outro estado persistente do
        /// Animator.
        ///
        /// Usa o <see cref="deliverymanAnimator"/> ATRIBUÍDO (o do filho que anima o corpo —
        /// o MESMO do shadowAnimator do Ato 4). O entregador é um objeto COMPOSTO: a raiz
        /// tem outro Animator (sem o controller de locomoção), então buscar pela raiz pegava
        /// o Animator errado (sintoma: "desliza sem animar"). Sem o campo atribuído, cai num
        /// fallback por <c>GetComponentInChildren</c>; no-op sem Animator.
        /// </summary>
        private void SetDeliverymanWalking(bool walking)
        {
            if (deliveryman == null)
                return;

            // Preferir o Animator ATRIBUÍDO (o do FILHO que anima o corpo — mesmo do
            // shadowAnimator do Ato 4). Fallback só se vazio: GetComponentInChildren
            // (NÃO GetComponent, que pegaria o Animator da RAIZ, sem o controller certo).
            if (deliverymanAnimator == null)
            {
                deliverymanAnimator = deliveryman.GetComponentInChildren<Animator>();
                if (deliverymanAnimator == null)
                {
                    Debug.LogWarning("[Act3Director] Animator do entregador não encontrado; a animação Walking não vai tocar. Atribua 'deliverymanAnimator' (o MESMO do shadowAnimator do Ato 4).", this);
                    return;
                }
            }

            if (walking && deliverymanAnimator.runtimeAnimatorController == null)
                Debug.LogWarning("[Act3Director] O Animator do entregador está SEM Controller — o param Speed não dispara nenhuma animação. Verifique se é o Animator do FILHO (modelo do antagonista), não o da raiz.", this);

            deliverymanAnimator.SetFloat(deliverymanSpeedParam, walking ? Mathf.Max(0.01f, deliverymanWalkSpeed) : 0f);
            deliverymanAnimator.SetBool(deliverymanChasingParam, false);
        }

        /// <summary>
        /// Ativa o entregador como PROP scriptado num ponto, encarando o player. O
        /// entregador é o MESMO objeto do Antagonist do Ato 4 (FSM + NavMeshAgent); aqui
        /// ele é movido só por <c>transform.position</c>, então a FSM e o NavMeshAgent são
        /// DESLIGADOS antes de ativar (<see cref="SetDeliverymanBrainEnabled"/>) — senão eles
        /// assumiriam o transform e o levariam a patrulhar/caçar, fazendo o entregador
        /// "sumir" do corredor (sintoma de não renderizar onde deveria). Posiciona ANTES de
        /// ativar (com o agente já off, o transform manda) e encara a Clear. Null-safe.
        /// </summary>
        private void ActivateDeliverymanAt(Transform point, bool facePlayer = true)
        {
            if (deliveryman == null)
                return;

            SetDeliverymanBrainEnabled(false);

            if (point != null)
                deliveryman.transform.position = point.position;
            else
                Debug.LogWarning("[Act3Director] ponto de aparição do entregador nulo; ativando na posição atual.", this);

            deliveryman.SetActive(true);
            if (deliverymanFootsteps != null)
                deliverymanFootsteps.enabled = !deliverymanStepsMuted;   // o OnEnable zera a posição: o teleporte não vira passo

            // Por padrão encara a Clear (aparição parada). Quando vai CAMINHAR em seguida
            // (ex.: vindo do elevador na entrega), facePlayer=false: o WalkDeliverymanTo já
            // o vira para a direção do trajeto a cada trecho.
            if (facePlayer)
                FaceTowards(deliveryman.transform, playerController.transform.position);

            Debug.Log($"[Act3Director] Entregador ativado em {(point != null ? point.name : "posição atual")} (pos={deliveryman.transform.position}).", this);
        }

        /// <summary>
        /// Esconde o entregador e RELIGA sua FSM/NavMeshAgent, devolvendo o objeto à
        /// condição que o Ato 4 espera — é o MESMO Antagonist, e o Ato 4 roda na MESMA cena
        /// (handoff sem reload), reativando-o como caçador. Sem religar aqui, o Antagonist
        /// chegaria ao Ato 4 com a FSM/agente desligados. Null-safe.
        /// </summary>
        private void DeactivateDeliveryman()
        {
            if (deliveryman == null)
                return;

            deliveryman.SetActive(false);
            SetDeliverymanBrainEnabled(true);
        }

        /// <summary>
        /// Liga/desliga os componentes de IA e o NavMeshAgent do entregador. Desligados,
        /// ele é um prop 100% controlado por transform (uso do Ato 3); ligados, volta a ser
        /// o Antagonist da FSM (uso do Ato 4). Como é feito ANTES do <c>SetActive(true)</c>,
        /// os componentes desligados nem rodam <c>OnEnable/Start</c> enquanto ele é prop.
        /// Tudo null-safe: se o entregador for um prop simples (sem esses componentes), os
        /// <c>GetComponent</c> retornam null e nada acontece.
        /// </summary>
        private void SetDeliverymanBrainEnabled(bool on)
        {
            if (deliveryman == null)
                return;

            NavMeshAgent agent = deliveryman.GetComponent<NavMeshAgent>();
            if (agent != null)
                agent.enabled = on;

            AntagonistAI ai = deliveryman.GetComponent<AntagonistAI>();
            if (ai != null)
                ai.enabled = on;

            PatrolBehavior patrol = deliveryman.GetComponent<PatrolBehavior>();
            if (patrol != null)
                patrol.enabled = on;

            AIVision vision = deliveryman.GetComponent<AIVision>();
            if (vision != null)
                vision.enabled = on;

            AIHearing hearing = deliveryman.GetComponent<AIHearing>();
            if (hearing != null)
                hearing.enabled = on;
        }

        // --- Foco de câmera no entregador ---------------------------------

        /// <summary>
        /// Inicia o foco FORÇADO da câmera num alvo. Trava movimento E olhar
        /// (<c>CanMove=false</c> + <c>CanLookOverride=false</c>): nesse estado o
        /// <see cref="PlayerController"/> não toca na câmera, então o Director a dirige a
        /// cada frame via <see cref="CameraFocusRoutine"/> — apontando para o alvo e
        /// seguindo-o se ele se mover. Cancela um foco anterior.
        /// </summary>
        private void StartCameraFocus(Transform target)
        {
            playerController.CanMove = false;
            playerController.CanLookOverride = false;

            if (cameraFocusRoutine != null)
                StopCoroutine(cameraFocusRoutine);
            cameraFocusRoutine = StartCoroutine(CameraFocusRoutine(target));
        }

        /// <summary>
        /// Encerra o foco de câmera (se ativo) e reinjeta o estado ATUAL da câmera no
        /// PlayerController (<see cref="PlayerController.SyncCameraState"/>), para que, ao
        /// devolver o controle (EnsurePlayerFree), ele retome do pitch/altura atuais sem
        /// "snap". No-op se nenhum foco estava ativo. Chamado também em toda troca de beat.
        /// </summary>
        private void StopCameraFocus()
        {
            if (cameraFocusRoutine == null)
                return;

            StopCoroutine(cameraFocusRoutine);
            cameraFocusRoutine = null;

            Transform cam = playerController.CameraHolder;
            if (cam != null)
            {
                float pitch = Mathf.DeltaAngle(0f, cam.localEulerAngles.x);
                playerController.SyncCameraState(pitch, cam.localPosition.y);
            }
        }

        /// <summary>
        /// Mantém a câmera apontada para o alvo a cada frame: gira suavemente até travar
        /// nele (giro inicial) e depois o segue enquanto ele anda. O YAW vai no CORPO e o
        /// PITCH na câmera (mesma convenção do <see cref="PlayerController"/>: pitch &gt; 0
        /// olha para baixo). A altura encarada é o alvo + <see cref="deliverymanLookHeight"/>
        /// (tronco/cabeça). Roda até ser parada por <see cref="StopCameraFocus"/>.
        /// </summary>
        private IEnumerator CameraFocusRoutine(Transform target)
        {
            Transform cam = playerController.CameraHolder;
            Transform body = playerController.transform;
            if (cam == null || target == null)
                yield break;

            while (true)
            {
                Vector3 focus = target.position + Vector3.up * deliverymanLookHeight;
                Vector3 dir = focus - cam.position;
                if (dir.sqrMagnitude > 1e-6f)
                {
                    float step = Mathf.Max(0f, cameraFocusTurnSpeed) * Time.deltaTime;

                    // Yaw (horizontal): gira o corpo até encarar a direção do alvo.
                    float desiredYaw = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z), Vector3.up).eulerAngles.y;
                    body.rotation = Quaternion.RotateTowards(
                        body.rotation, Quaternion.Euler(0f, desiredYaw, 0f), step);

                    // Pitch (vertical): gira só a câmera. pitch>0 = olhar para baixo.
                    float horiz = new Vector2(dir.x, dir.z).magnitude;
                    float desiredPitch = -Mathf.Atan2(dir.y, horiz) * Mathf.Rad2Deg;
                    float currentPitch = Mathf.DeltaAngle(0f, cam.localEulerAngles.x);
                    float newPitch = Mathf.MoveTowardsAngle(currentPitch, desiredPitch, step);
                    cam.localRotation = Quaternion.Euler(newPitch, 0f, 0f);
                }
                yield return null;
            }
        }

        /// <summary>
        /// Caminha o player até <paramref name="point"/> (só no plano XZ) a
        /// <paramref name="speed"/> m/s, via <c>CharacterController.Move</c>, parando ao
        /// chegar perto. Funciona com o movimento travado (<c>CanMove=false</c>): a gravidade
        /// segue pelo PlayerController; aqui só somamos o deslocamento horizontal (que respeita
        /// paredes). Null-safe — sem ponto, o player não se desloca.
        /// </summary>
        private IEnumerator MovePlayerTo(Transform point, float speed)
        {
            if (characterController == null)
                yield break;
            if (point == null)
            {
                Debug.LogWarning("[Act3Director] playerStepAsidePoint não atribuído; a Clear não sai da frente do entregador.", this);
                yield break;
            }

            speed = Mathf.Max(0.01f, speed);
            while (true)
            {
                Vector3 pos = playerController.transform.position;
                Vector3 target = new Vector3(point.position.x, pos.y, point.position.z);
                Vector3 delta = target - pos;
                float dist = delta.magnitude;
                if (dist <= 0.05f)
                    break;

                float stepDist = Mathf.Min(dist, speed * Time.deltaTime);
                characterController.Move(delta / dist * stepDist);
                yield return null;
            }
        }

        /// <summary>
        /// Dispara um pensamento e ESPERA ele sumir completamente da tela. Se o
        /// pensamento for nulo, retorna na hora (não trava o beat).
        /// </summary>
        private IEnumerator ShowThoughtAndWait(ThoughtData thought)
        {
            if (thought == null)
                yield break;

            ShowThought(thought);
            yield return null; // garante que o runner do ThoughtSystem iniciou.
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);
        }

        /// <summary>
        /// Dispara um diálogo e ESPERA ele terminar. Se o diálogo for nulo, retorna na
        /// hora (não trava o beat).
        /// </summary>
        private IEnumerator ShowDialogueAndWait(DialogueData dialogue, Transform faceToFace = null, float shotAngle = 0f, bool allowTilt = true)
        {
            if (dialogue == null || DialogueSystem.Instance == null)
                yield break;

            // Com interlocutor ao lado (porta do apartamento/vizinho): close no rosto dele.
            if (faceToFace != null)
                DialogueSystem.Instance.ShowFaceToFace(dialogue, faceToFace, shotAngle, allowTilt);
            else
                DialogueSystem.Instance.Show(dialogue);
            yield return null; // garante que o runner do DialogueSystem iniciou.
            yield return new WaitUntil(() => DialogueSystem.Instance == null || !DialogueSystem.Instance.IsShowing);
        }

        /// <summary>Toca um clip 2D via PlayOneShot, se source e clip existirem.</summary>
        private void PlaySound(AudioClip clip)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }

        /// <summary>
        /// Interpola o alpha da tela preta de <paramref name="from"/> até
        /// <paramref name="to"/> ao longo de <paramref name="duration"/> segundos,
        /// garantindo o alpha final exato. Null-safe (sem blackScreen, apenas sai).
        /// </summary>
        private IEnumerator FadeBlackScreen(float from, float to, float duration)
        {
            if (blackScreen == null)
            {
                Debug.LogWarning("[Act3Director] blackScreen não atribuído; pulando o fade ao dormir.", this);
                yield break;
            }

            if (duration <= 0f)
            {
                blackScreen.alpha = to;
                yield break;
            }

            float elapsed = 0f;
            blackScreen.alpha = from;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                blackScreen.alpha = Mathf.Lerp(from, to, elapsed / duration);
                yield return null;
            }
            blackScreen.alpha = to;
        }

        // ShowThought/FaceTowards vêm de DirectorUtility (using static).

        /// <summary>True se o player está dentro do raio (XZ) da zona.</summary>
        private bool PlayerInZone(Transform zone, float radius) =>
            DirectorUtility.IsWithinRadiusXZ(playerController.transform.position, zone.position, radius);

#if UNITY_EDITOR
        // Visualiza as zonas-chave no Editor para facilitar o setup.
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            if (deliverymanCrossPoint != null)
                Gizmos.DrawWireSphere(deliverymanCrossPoint.position, deliverymanCrossRadius);

            Gizmos.color = Color.green;
            if (apartmentDoorZone != null)
                Gizmos.DrawWireSphere(apartmentDoorZone.position, apartmentDoorRadius);

            Gizmos.color = Color.red;
            if (fridgeZone != null)
                Gizmos.DrawWireSphere(fridgeZone.position, fridgeRadius);

            Gizmos.color = Color.magenta;
            if (neighborDoorZone != null)
                Gizmos.DrawWireSphere(neighborDoorZone.position, neighborRadius);

            Gizmos.color = Color.yellow;
            if (bedPoint != null)
                Gizmos.DrawWireSphere(bedPoint.position, bedRadius);

            if (elevatorExitPoint != null)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawWireCube(elevatorExitPoint.position, Vector3.one * 0.3f);
            }
            // Caminho de saída do entregador: polilinha laranja partindo do spawn,
            // passando por cada waypoint (esquinas do L). Fallback no ponto único.
            Gizmos.color = new Color(1f, 0.5f, 0f); // laranja
            Transform exitStart = deliverymanCrossSpawn != null ? deliverymanCrossSpawn : deliverymanCrossPoint;
            if (deliverymanExitPath != null && deliverymanExitPath.Length > 0)
            {
                Vector3 prev = exitStart != null ? exitStart.position : deliverymanExitPath[0].position;
                foreach (Transform wp in deliverymanExitPath)
                {
                    if (wp == null)
                        continue;
                    Gizmos.DrawLine(prev, wp.position);
                    Gizmos.DrawWireSphere(wp.position, 0.25f);
                    prev = wp.position;
                }
            }
            else if (deliverymanExitPoint != null && exitStart != null)
            {
                Gizmos.DrawLine(exitStart.position, deliverymanExitPoint.position);
            }
        }
#endif
    }
}
