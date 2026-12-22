using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Player;
using TheDelivery.UI;
using static TheDelivery.Narrative.DirectorUtility;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// Beats da sequência do Ato 4 (clímax). A ordem do enum é a ordem
    /// cronológica da experiência. Os beats 3-9 ainda não estão implementados —
    /// existem aqui para travar o contrato do enum e permitir pular para eles
    /// via <c>startBeat</c> conforme forem ganhando corpo nas próximas semanas.
    /// </summary>
    public enum Act4Beat
    {
        None = 0,
        Awakening = 1,     // Beat 1: acorda com som
        Investigation = 2, // Beat 2: investiga o apartamento
        Discovery = 3,     // Beat 3: descobre que ele está dentro
        DeadPhone = 4,     // Beat 4: celular morto
        RunToLandline = 5, // Beat 5: corre pro fixo
        TheCall = 6,       // Beat 6: a ligação
        FinalHiding = 7,   // Beat 7: esconde no banheiro
        Death = 8,         // Beat 8: a morte
        Epilogue = 9       // Beat 9: epílogo
    }

    /// <summary>
    /// "Maestro" do Ato 4. Conduz a sequência narrativa beat a beat por meio de
    /// coroutines sequenciais — cada beat é uma coroutine isolada
    /// (<see cref="BeatAwakening"/>, <see cref="BeatInvestigation"/>, ...) e o
    /// avanço é explícito via <see cref="BeatDirector{TBeat}.AdvanceToBeat"/>. Não desenha UI nem
    /// gerencia o antagonista diretamente; coordena referências atribuídas no
    /// Inspector (player, tela preta, áudio placeholder) e dispara pensamentos
    /// pelo <see cref="ThoughtSystem"/>.
    ///
    /// Expansão: para adicionar um beat futuro, implemente a coroutine
    /// <c>BeatXxx()</c> correspondente, encadeie <see cref="BeatDirector{TBeat}.AdvanceToBeat"/> ao
    /// final dela e registre o case no switch de <see cref="BeatDirector{TBeat}.AdvanceToBeat"/>.
    /// </summary>
    public sealed class Act4Director : BeatDirector<Act4Beat>
    {
        [Header("References")]
        [Tooltip("PlayerController travado/liberado ao longo dos beats.")]
        [SerializeField] private PlayerController playerController;
        [Tooltip("Overlay preto fullscreen (CanvasGroup). alpha=1 = tela preta. Pode reusar o da cutscene de abertura.")]
        [SerializeField] private CanvasGroup blackScreen;
        [Tooltip("AudioSource para sons scriptados (placeholder por enquanto). NÃO marque \"Play On Awake\".")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("AudioSource 2D dedicado a one-shots (ex.: o 'baque' das luzes). Volume FIXO, independente do fade do audioSource principal — assim um PlayOneShot não sai com o volume escalado por um fade em andamento. Auto-criado se vazio. NÃO marque \"Play On Awake\".")]
        [SerializeField] private AudioSource sfxAudioSource;

        [Header("Clima")]
        [Tooltip("Chuva da caçada: chove o Ato 4 INTEIRO (do despertar até a troca para a Escape). Vazio = procura na cena.")]
        [SerializeField] private RainController rain;

        [Header("Audio Fade")]
        [Tooltip("Duração (s) do fade in dos sons tocados com fade.")]
        [SerializeField] private float audioFadeInDuration = 0.4f;
        [Tooltip("Duração (s) do fade out dos sons tocados com fade.")]
        [SerializeField] private float audioFadeOutDuration = 0.6f;
        [Tooltip("Volume alvo (pico) dos sons tocados com fade.")]
        [SerializeField] private float audioTargetVolume = 1f;

        [Header("Beat 1 - Awakening")]
        [Tooltip("Som de passos abafados na cozinha (placeholder, opcional).")]
        [SerializeField] private AudioClip footstepsSound;
        [Tooltip("Pensamento ao abrir os olhos: \"O que foi isso?\"")]
        [SerializeField] private ThoughtData awakeningThought;
        [Tooltip("Tempo no preto antes do som de passos.")]
        [SerializeField] private float blackScreenDuration = 2f;
        [Tooltip("Duração do fade da tela preta para visível (abrir os olhos).")]
        [SerializeField] private float fadeInDuration = 2f;

        [Header("Beat 1 - Wake Up (deitado → em pé)")]
        [Tooltip("Empty na cama: posição (XZ + Y dos pés) e yaw do corpo ao acordar. Mantenha o Empty em pé (sem inclinar) — quem 'deita' é só a câmera.")]
        [SerializeField] private Transform bedPosition;
        [Tooltip("Pitch da câmera deitada, olhando para o teto. Negativo = para cima (convenção do PlayerController).")]
        [SerializeField] private float lyingCameraPitch = -80f;
        [Tooltip("Altura local da câmera deitada (altura do travesseiro).")]
        [SerializeField] private float lyingCameraHeight = 0.5f;
        [Tooltip("Altura local da câmera em pé ao fim da transição. Ideal ~ standEyeHeight do PlayerController.")]
        [SerializeField] private float standingCameraHeight = 1.45f;
        /// <summary>Altura dos olhos em pé: a do PlayerController (fonte única); o campo só vale sem player.</summary>
        private float StandingEye => playerController != null ? playerController.StandEyeHeight : standingCameraHeight;
        [Tooltip("UI \"Pressione Espaço para levantar\". Ativado após o pensamento, escondido ao apertar Espaço.")]
        [SerializeField] private GameObject standUpPrompt;

        [Header("Beat 1 - Stand Up Waypoints")]
        [Tooltip("Câmera sentada na cama, olhando pra frente (fim da fase 1 - sentar).")]
        [SerializeField] private Transform standUpWaypointSit;
        [Tooltip("Câmera sentada na borda, corpo virado pro lado livre (fim da fase 2 - virar).")]
        [SerializeField] private Transform standUpWaypointEdge;
        [Tooltip("Câmera de pé, no chão ao lado da cama (fim da fase 3 - levantar). Posição mundial dos OLHOS em pé.")]
        [SerializeField] private Transform standUpWaypointStand;
        [Tooltip("Duração (s) da fase 1: deitado → sentado.")]
        [SerializeField] private float phaseSitDuration = 1.5f;
        [Tooltip("Duração (s) da fase 2: sentado → borda (virar o corpo).")]
        [SerializeField] private float phaseTurnDuration = 1.5f;
        [Tooltip("Duração (s) da fase 3: borda → de pé no chão.")]
        [SerializeField] private float phaseStandDuration = 1.5f;

        [Header("Beat 2 - Investigation")]
        [Tooltip("Ponto de referência do corredor.")]
        [SerializeField] private Transform hallwayZone;
        [Tooltip("Ponto de referência da sala/cozinha.")]
        [SerializeField] private Transform kitchenZone;
        [Tooltip("Raio (m) em torno do ponto que conta como \"entrou na zona\".")]
        [SerializeField] private float zoneTriggerRadius = 2f;
        [Tooltip("Pensamento ao chegar no corredor: \"Tem alguém aí?\"")]
        [SerializeField] private ThoughtData investigationThought1;
        [Tooltip("Pensamento ao chegar na cozinha: \"Eu tranquei a porta. Eu sei que tranquei.\"")]
        [SerializeField] private ThoughtData investigationThought2;
        [Tooltip("Espera após o segundo pensamento antes de avançar para o Beat 3.")]
        [SerializeField] private float investigationThought2Hold = 3f;

        [Header("Beat 3 - Cutscene do vulto")]
        [Tooltip("Ponto que o player deve encarar ao virar (direção do corredor/vulto). O corpo gira até olhar pra cá.")]
        [SerializeField] private Transform lookAtCorridorTarget;
        [Tooltip("Duração da virada suave de 180° (s).")]
        [SerializeField] private float turnToCorridorDuration = 1f;

        [Header("Beat 3 - Discovery")]
        [Tooltip("Objeto do 'vulto' que cruza o corredor (pode ser uma cápsula/silhueta simples, separada do Antagonist real).")]
        [SerializeField] private GameObject shadowFigure;
        [Tooltip("Ponto inicial do vulto (uma ponta do corredor).")]
        [SerializeField] private Transform shadowStartPoint;
        [Tooltip("Ponto final do vulto (outra ponta do corredor).")]
        [SerializeField] private Transform shadowEndPoint;
        [Tooltip("Velocidade da caminhada do vulto (m/s, lenta).")]
        [SerializeField] private float shadowWalkSpeed = 1.2f;
        [Tooltip("Animator do vulto (modelo do antagonista). Se vazio, busca no shadowFigure. Recebe o parâmetro de velocidade para tocar a animação Walking enquanto cruza o corredor. O vulto é movido por MoveTowards, então o root motion é desligado para não duplicar a translação.")]
        [SerializeField] private Animator shadowAnimator;
        [Tooltip("Nome do parâmetro float de velocidade no Animator do vulto (deve casar com o controller — ver AntagonistAI/locomotion).")]
        [SerializeField] private string shadowSpeedParam = "Speed";
        [Tooltip("Nome do parâmetro bool de perseguição no Animator do vulto. Fica FALSE: o vulto só caminha (Walking), não persegue.")]
        [SerializeField] private string shadowChasingParam = "IsChasing";
        [Tooltip("Som/sting de tensão quando o vulto cruza (placeholder).")]
        [SerializeField] private AudioClip tensionStingSound;
        [Tooltip("Toca o sting de tensão UMA vez, cheio desde o primeiro quadro, sem loop nem fade-in (2026-12-22, pedido " +
                 "do usuário: o sting virou o A2 do pesadelo, violinos dissonantes sobre grave). É um golpe de 4 s que " +
                 "cobre a travessia de 3,3 s inteira: em loop ele atacaria de novo a cada 4 s, e o fade-in apagaria o " +
                 "ataque dos violinos. O fade-out no fim da travessia continua. Desligado = loop com fade-in, como antes.")]
        [SerializeField] private bool tensionStingOneShot = false;
        [Tooltip("Susto quando o vulto (o killer) aparece no corredor (2026-11-25, pedido do usuário). O mesmo golpe do jogo (JumpscareHit), via JumpscareAudio, que abaixa o resto. Vazio = sem susto.")]
        [SerializeField] private AudioClip shadowJumpscareSound;

        [Tooltip("Zona onde o vulto estava — player precisa chegar aqui pra disparar a virada.")]
        [SerializeField] private Transform discoveryTriggerZone;
        [Tooltip("Raio (m) específico da zona de descoberta. Menor que o das outras zonas para exigir que o player chegue bem perto do ponto antes da virada.")]
        [SerializeField] private float discoveryTriggerRadius = 0.5f;
        [Tooltip("Som alto que ecoa no ponto de virada (placeholder).")]
        [SerializeField] private AudioClip loudEchoSound;
        [Tooltip("Prompt de instrução 'Esconda-se' (UI). Some quando o player se esconde.")]
        [SerializeField] private GameObject hidePrompt;

        [Tooltip("O GameObject do Antagonist real (FSM da Fase 2). Começa desativado, é ativado no ponto de virada.")]
        [SerializeField] private GameObject antagonist;
        [SerializeField] private AudioClip captureAttackLoop, captureImpact;
        [Tooltip("Posição distante onde o antagonista é ativado (dá tempo de reagir).")]
        [SerializeField] private Transform antagonistActivationPoint;

        [Header("Beat 4 - Dead Phone")]
        [Tooltip("Segundos de caçada antes do celular poder ser lembrado.")]
        [SerializeField] private float deadPhoneDelay = 30f;
        [Tooltip("De quanto em quanto tempo (s) a condição de gatilho do Beat 4 é reavaliada.")]
        [SerializeField] private float deadPhoneCheckInterval = 0.25f;
        [Tooltip("Pensamento que lembra do celular: \"O celular.\"")]
        [SerializeField] private ThoughtData phoneReminderThought;
        [Tooltip("Objeto interativo do celular na mesa de cabeceira (precisa do componente DeadPhone).")]
        [SerializeField] private GameObject phoneObject;
        [Tooltip("Overlay UI do celular com tela morta (imagem fullscreen ou parcial).")]
        [SerializeField] private GameObject deadPhoneOverlay;
        [Tooltip("Cutscene da tela do celular (o mesmo aparelho do pedido no Ato 3): ela toca a tela, aperta o botão lateral e só aparece a bateria vazia. Vazio = o overlay estático antigo.")]
        [SerializeField] private TheDelivery.UI.PhoneOrderCutscene batteryCutscene;

        [Header("Beat 1 - Estado da casa ao acordar")]
        [Tooltip("Interruptores que ficam ACESOS quando ela acorda (só a sala). Os outros de roomSwitches são desligados, sem clique.")]
        [SerializeField] private LightSwitch[] lightsOnAtWake;
        [Tooltip("Ambientes que NÃO existem de madrugada (ex.: a cidade ao longe, com buzina). Desligados no início do Ato 4.")]
        [SerializeField] private GameObject[] ambienceOffInAct4;
        [Tooltip("Tempo (s) \"olhando\" o celular antes do pensamento de desespero.")]
        [SerializeField] private float deadPhoneLookDuration = 0.8f;
        [Tooltip("Farfalhar da roupa quando ela GUARDA o celular morto no bolso (2026-11-30).")]
        [SerializeField] private AudioClip pocketPhoneSound;
        [Tooltip("Corpo sendo ARRASTADO no preto depois da porrada (o sequestro): começa no apartamento e termina já no " +
                 "navio — atravessa a troca de cena (TransitionAudio). ElevenLabs, 2026-11-30.")]
        [SerializeField] private AudioClip kidnapDragSound;
        [Tooltip("Atraso (s) do arrasto depois que o olho fecha (preto total).")]
        [SerializeField] private float kidnapDragDelay = 0.8f;
        [Range(0f, 1f)] [SerializeField] private float kidnapDragVolume = 0.85f;
        [Tooltip("Pensamento de desespero ao ver o celular morto.")]
        [SerializeField] private ThoughtData deadPhoneThought;

        [Header("Beat 4 - Saída do antagonista (respiro)")]
        [Tooltip("Ponto na porta da frente para onde o antagonista caminha ao ir embora.")]
        [SerializeField] private Transform frontDoorPoint;
        [Tooltip("Velocidade do antagonista ao ir embora (caminhada).")]
        [SerializeField] private float leaveWalkSpeed = 2f;
        [Tooltip("Distância para considerar que chegou à porta.")]
        [SerializeField] private float doorArrivalThreshold = 0.5f;
        [Tooltip("Pausa de respiro após o antagonista sumir, antes do lembrete do celular.")]
        [FormerlySerializedAs("respiroDuration")]
        [SerializeField] private float breatherDuration = 3f;

        [Header("Beat 5 - Run To Landline")]
        [Tooltip("Pensamento que aponta pro fixo: \"O telefone fixo. Na sala.\"")]
        [SerializeField] private ThoughtData landlineReminderThought;
        [Tooltip("Objeto do telefone fixo (precisa do componente Landline).")]
        [SerializeField] private GameObject landlineObject;
        [Tooltip("Zona ao redor do fixo: ao entrar, dispara a pontada de tensão.")]
        [SerializeField] private Transform landlineApproachZone;
        [Tooltip("Raio da zona de aproximação do fixo.")]
        [SerializeField] private float landlineApproachRadius = 3f;
        [Tooltip("Som distante do antagonista (passos/batida) ao se aproximar do fixo.")]
        [SerializeField] private AudioClip distantAntagonistSound;

        [Header("Beat 5 - Som 3D da porta")]
        [Tooltip("AudioSource 3D posicionado na porta da frente. Toca o som distante do antagonista vindo daquela direção. Configurar: spatialBlend = 1 (3D), Play On Awake OFF, Max Distance suficiente para alcançar a sala.")]
        [SerializeField] private AudioSource doorAudioSource;

        [Header("Beat 6 - The Call")]
        [Tooltip("ThoughtData multi-linha com o diálogo da ligação (falas da atendente e do protagonista).")]
        [SerializeField] private ThoughtData callDialogueThought;
        [Tooltip("Som da linha caindo / tom de ocupado (placeholder).")]
        [SerializeField] private AudioClip deadLineSound;
        [Tooltip("Pausa de silêncio após a linha cair, antes de avançar pro Beat 7.")]
        [SerializeField] private float deadLineSilence = 2f;
        [Tooltip("Discagem + tom de chamando, no fone, antes do diálogo. Vazio = o diálogo começa direto.")]
        [SerializeField] private AudioClip phoneDialSound;
        [Tooltip("Voz da atendente abafada no fone, em loop baixo durante o diálogo. Vazio = só legenda.")]
        [SerializeField] private AudioClip operatorMurmurSound;
        [Range(0f, 1f)] [SerializeField] private float phoneLineVolume = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float operatorMurmurVolume = 0.3f;
        [Tooltip("Toques na tela do celular morto (sem resposta). Um é sorteado a cada toque.")]
        [SerializeField] private AudioClip[] deadPhoneTapSounds;
        private AudioSource phoneLineSource;

        [Header("Beat 6 - Luzes piscando")]
        [Tooltip("Luzes dos cômodos que piscam e apagam após o telefonema. NÃO incluir as luzes do luar (que ficam acesas).")]
        [SerializeField] private Light[] roomLights;
        [Tooltip("Número de piscadas erráticas antes de apagar de vez.")]
        [SerializeField] private int flickerCount = 6;
        [Tooltip("Intervalo mínimo (s) entre estados do piscar errático.")]
        [SerializeField] private float flickerMinInterval = 0.04f;
        [Tooltip("Intervalo máximo (s) entre estados do piscar errático.")]
        [SerializeField] private float flickerMaxInterval = 0.18f;
        [Tooltip("Som tocado no instante em que as luzes terminam de piscar e apagam de vez.")]
        [SerializeField] private AudioClip lightsOutSound;
        [Tooltip("Interruptores dos cômodos (LightSwitch). Na queda de energia, todos ficam SEM energia (Powered=false): o player pode até clicá-los, mas as luzes não voltam. Opcional; vazio = sem interruptores na cena.")]
        [SerializeField] private LightSwitch[] roomSwitches;

        [Header("Beat 7 - Final Hiding")]
        [Tooltip("Pensamento que direciona ao banheiro.")]
        [SerializeField] private ThoughtData hideInBathroomThought;
        [Tooltip("Pensamento que incentiva o box se o player se esconde em outro lugar.")]
        [SerializeField] private ThoughtData wrongHideSpotThought;
        [Tooltip("HideSpot do box do banheiro (HideSpot_ShowerBox).")]
        [SerializeField] private HideSpot showerBoxSpot;
        [Tooltip("Folga fixa (s) após as luzes apagarem, antes da FSM voltar a caçar.")]
        [SerializeField] private float graceBeforeHunt = 5f;
        [Tooltip("Tempo (s) escondido em spot errado antes do pensamento incentivar o box.")]
        [SerializeField] private float wrongSpotHintDelay = 6f;
        [Tooltip("NÃO USADO: por design, os passos do killer só soam quando ele VAI EMBORA (Beat 8 / footstepsLeavingSound). Mantido como reserva; a fase 7 agora é uma pausa silenciosa.")]
        [SerializeField] private AudioClip footstepsApproachSound;

        [Header("Beat 7 - Microfone no esconderijo")]
        [Tooltip("Arma o MicrophoneNoiseSensor no Beat 7: escondida, se o jogador fizer barulho real no microfone, o killer ouve, vai ao esconderijo, abre e a puxa pra fora.")]
        [SerializeField] private bool useMicrophoneInFinalHiding = true;
        [Tooltip("Tempo (s) que ela precisa aguentar escondida e imóvel no box no fim do Ato 4, antes da morte (Beat 8). " +
                 "Com o microfone armado, qualquer barulho faz o killer voltar e a contagem recomeça do zero. " +
                 "Antes eram approachSteps × approachStepInterval (5,4 s).")]
        [Min(0f)] [SerializeField] private float finalHideSeconds = 20f;
        [Tooltip("Onde o player recomeça o Beat 7 depois de ser pego. Vazio = fica onde foi solto.")]
        [SerializeField] private Transform finalHidingRetryPoint;
        [Tooltip("Tempo (s) de tela preta depois de ser arrancada do esconderijo, antes de recomeçar o Beat 7.")]
        [Min(0f)]
        [SerializeField] private float caughtBlackHold = 1.75f;
        [Tooltip("Fade (s) da tela preta de volta ao jogo no recomeço do Beat 7.")]
        [Min(0f)]
        [SerializeField] private float retryFadeIn = 1f;

        [Header("Beat 8 - Death")]
        [Tooltip("Som dos passos do killer se AFASTANDO (indo embora - falso alívio).")]
        [SerializeField] private AudioClip footstepsLeavingSound;
        [Tooltip("Passos se afastando, um clip por passo (cada um mais fraco e abafado). Se preenchido, substitui o footstepsLeavingSound; o último se repete se faltarem clips.")]
        [SerializeField] private AudioClip[] footstepsLeavingSequence;
        [Tooltip("Quantos passos de afastamento.")]
        [SerializeField] private int leavingSteps = 5;
        [Tooltip("Intervalo entre os passos de afastamento (s).")]
        [SerializeField] private float leavingStepInterval = 0.8f;
        [Tooltip("Pausa de silêncio após o killer se afastar, antes das sirenes.")]
        [SerializeField] private float reliefPause = 2f;
        [Tooltip("Sirene de polícia ao fundo (placeholder).")]
        [SerializeField] private AudioClip policeSirenSound;
        [Tooltip("Crossfade (s) entre repetições da sirene: o fim de uma se sobrepõe ao início da próxima, eliminando o 'buraco' do loop. ~0.5-1.5s.")]
        [SerializeField] private float sirenCrossfade = 0.8f;
        [Tooltip("Comprimento efetivo (s) de cada repetição da sirene. 0 = usa o clip inteiro. Defina MENOR que o clip para PULAR o silêncio do fim que causa o 'intervalo grande' no loop.")]
        [SerializeField] private float sirenLoopLength = 0f;
        [Tooltip("Fade in (s) da sirene ao entrar pela primeira vez.")]
        [SerializeField] private float sirenFadeIn = 1f;
        [Tooltip("Fade out (s) da sirene ao encerrar (no fim do tempo no chão, antes da tela preta).")]
        [SerializeField] private float sirenFadeOut = 1.5f;
        [Tooltip("Luzes de sirene das VIATURAS (as montadas nos carros). Já vêm ACESAS na aproximação — ligadas quando as viaturas partem, para o giroflex piscar enquanto chegam. Desligadas na emboscada. Dê a cada uma phaseOffset/flashesPerSecond diferentes para dessincronizar. Opcional: vazio.")]
        [SerializeField] private SirenLightEffect[] sirenEffects;
        [Tooltip("Luzes de sirene que só acendem quando as viaturas ESTACIONAM (ex.: a sirene da JANELA / ParkedSiren, que varre o apê). Ligadas após WaitPoliceCarsParked, desligadas na emboscada. NÃO inclua aqui as sirenes das viaturas (essas vão em sirenEffects e já vêm acesas na aproximação).")]
        [SerializeField] private SirenLightEffect[] parkedSirenEffects;
        [Tooltip("Viaturas que PERCORREM um trajeto até a vaga antes de a sirene/luzes ligarem. Elas partem quando o killer some e a sirene + os SirenLightEffect só entram quando TODAS estacionarem. Opcional: vazio = a sirene toca logo após o reliefPause (comportamento antigo, viaturas estáticas).")]
        [SerializeField] private PoliceCarArrival[] policeCars;
        [Tooltip("Timeout (s) de segurança esperando as viaturas estacionarem: se um trajeto emperrar, a sirene entra assim mesmo para não travar o clímax. 0 = espera indefinidamente.")]
        [SerializeField] private float policeCarsParkTimeout = 20f;
        [Tooltip("Pensamento que incentiva o player a sair: \"Ele foi embora?\"")]
        [FormerlySerializedAs("heFoiEmboraThought")]
        [SerializeField] private ThoughtData heLeftThought;
        [Tooltip("Zona no corredor (indo pra sala) que dispara a porrada.")]
        [SerializeField] private Transform ambushZone;
        [Tooltip("Raio da zona de emboscada.")]
        [SerializeField] private float ambushRadius = 1.5f;
        [Tooltip("Som da batida na cabeça (placeholder).")]
        [SerializeField] private AudioClip headHitSound;
        [Tooltip("O corpo dela batendo no piso no fim da queda (2026-11-26). Vazio = queda muda.")]
        [SerializeField] private AudioClip bodyFallSound;
        [Header("Beat 8 - O killer de pé na frente dela, caída")]
        [Tooltip("Depois da queda, o killer (o modelo do vulto) entra no quadro e para de pé na frente da Clear, em contraluz: ele ainda está no apartamento (2026-11-26).")]
        [SerializeField] private bool killerStandsOver = true;
        [Tooltip("Segundos no chão antes de ele aparecer.")]
        [SerializeField] private float killerOverDelay = 1.4f;
        [Tooltip("Distância (m) dos pés dele até a cabeça dela quando para.")]
        [SerializeField] private float killerOverDistance = 1.35f;
        private bool killerArrived;
        private Canvas lidsCanvas;
        private RectTransform upperLid, lowerLid;
        [Tooltip("Tempo (s) de tela preta após a porrada, antes do epílogo.")]
        [SerializeField] private float blackoutDuration = 4f;

        [Header("Beat 8 - Caído (post-processing)")]
        [Tooltip("Global Volume (URP) com Depth of Field + Vignette. A 'visão turva' da porrada é aplicada aqui. Opcional: sem ele, a porrada só faz som + tela preta súbita.")]
        [SerializeField] private Volume postProcessVolume;
        [Tooltip("Duração (s) da subida da visão turva (blur + vinheta) na porrada, antes do preto.")]
        [SerializeField] private float blurInDuration = 0.5f;
        [Tooltip("Intensidade alvo da vinheta na porrada (0-1).")]
        [SerializeField] private float vignetteTargetIntensity = 0.55f;
        [Tooltip("DoF Gaussian: valor alvo de 'End' (m) — quanto menor, mais borra (Start vai a 0).")]
        [SerializeField] private float dofGaussianEndTarget = 1f;
        [Tooltip("DoF Bokeh: valor alvo de 'Focus Distance' (m) — quanto menor, mais borra o longe.")]
        [SerializeField] private float dofBokehFocusTarget = 0.3f;

        [Header("Beat 8 - Queda no chão (câmera)")]
        [Tooltip("Duração (s) da queda da câmera ao chão após a porrada (a cabeça desabando).")]
        [SerializeField] private float collapseDuration = 1.5f;
        [Tooltip("Altura local da câmera caída no chão (olhos quase no piso).")]
        [SerializeField] private float collapseFloorHeight = 0.25f;
        [Tooltip("Pitch (graus) da câmera caída — leve inclinação olhando o chão/parede.")]
        [SerializeField] private float collapsePitch = 12f;
        [Tooltip("Roll (graus) da câmera caída — tombamento lateral da cabeça no chão.")]
        [SerializeField] private float collapseRoll = 75f;
        [Tooltip("Tempo (s) com a visão turva no chão (groggy) antes da tela apagar. Ideal 10-20s.")]
        [SerializeField] private float groggyOnFloorDuration = 14f;
        [Tooltip("Amplitude do balanço de POSIÇÃO da câmera no chão (m) — respiração/deriva sutil. 0 desliga.")]
        [SerializeField] private float groggySwayAmount = 0.02f;
        [Tooltip("Amplitude do balanço de ROTAÇÃO da câmera no chão (graus) — cabeça pesada oscilando. 0 desliga.")]
        [SerializeField] private float groggySwayAngle = 1.2f;
        [Tooltip("Velocidade do balanço groggy (rad/s aprox). Baixo = lento/cansado.")]
        [SerializeField] private float groggySwaySpeed = 1.1f;
        [Tooltip("Duração (s) do fade para preto após o tempo de visão turva no chão (perda final de consciência).")]
        [SerializeField] private float blackoutFadeDuration = 2.5f;

        [Header("Beat 9 - Epilogue")]
        [Tooltip("Duração (s) do fade da visão turva pro preto total. Vindo do Beat 8 a tela já está preta (vira um respiro); num pulo de debug direto faz o fade real.")]
        [SerializeField] private float epilogueFadeToBlack = 3f;
        [Tooltip("Texto do epílogo (TextMeshProUGUI) sobre a tela preta. Centralizado, branco, ACIMA do blackScreen na ordem do Canvas. Começa invisível/desativado.")]
        [SerializeField] private TextMeshProUGUI epilogueText;
        [Tooltip("As linhas do epílogo, exibidas em sequência com fade. Destino ambíguo — não revelar o que houve.")]
        [SerializeField, TextArea(2, 4)] private string[] epilogueLines = new string[]
        {
            "A viatura chegou às 3h47.",
            "Não encontraram ninguém.",
            "A porta estava trancada por dentro.",
            "Marina ligou de volta às 11:47 da manhã do dia seguinte.",
            "O telefone tocou seis vezes.",
            "Ninguém atendeu."
        };
        [Tooltip("Duração (s) do fade in de cada linha.")]
        [SerializeField] private float lineFadeIn = 1.5f;
        [Tooltip("Tempo (s) que cada linha permanece antes do fade out.")]
        [SerializeField] private float lineHold = 2.5f;
        [Tooltip("Duração (s) do fade out de cada linha.")]
        [SerializeField] private float lineFadeOut = 1.5f;
        [Tooltip("Pausa extra (s) após a linha indicada por pauseAfterLineIndex (separação dramática).")]
        [SerializeField] private float midPause = 2f;
        [Tooltip("Índice (0-based) após o qual inserir a pausa maior (ex.: 2 = após a 3ª linha).")]
        [SerializeField] private int pauseAfterLineIndex = 2;
        [Tooltip("Texto do título final.")]
        [SerializeField] private string titleText = "THE DELIVERY";
        [Tooltip("Duração (s) do fade in do título.")]
        [SerializeField] private float titleFadeIn = 3f;
        [Tooltip("Respiro (s) no preto antes da 1ª linha do epílogo.")]
        [SerializeField] private float epilogueIntroPause = 1f;
        [Tooltip("Respiro (s) após a última linha, antes do título.")]
        [SerializeField] private float epilogueBeforeTitlePause = 1.5f;

        [Header("Debug")]
        [Tooltip("Beat em que a sequência começa. Permite testar um beat específico sem jogar do início.")]
        [SerializeField] private Act4Beat startBeat = Act4Beat.Awakening;
        [Tooltip("Habilita as teclas numéricas (1-9) para pular entre beats durante o Play.")]
        [SerializeField] private bool debugMode = false;
        [Tooltip("Permite iniciar o Ato 4 sozinho mesmo sem CurrentAct==Act4 (testar o Ato 4 isolado dando Play na cena). No fluxo real (vindo do Ato 3), deixe FALSE — o Ato 4 é acionado pelo Act3Director via BeginAct4().")]
        [SerializeField] private bool autoStartForDebug = false;

        // Coroutine do beat atual — guardada para que um salto (debug) ou um
        // avanço cancele limpa o beat anterior antes de iniciar o próximo.

        // Fade de áudio em andamento. Como há um único AudioSource, um novo som
        // com fade cancela o anterior (sobrepor faria duas coroutines disputarem
        // o mesmo volume). Os beats atuais não tocam sons sobrepostos, mas isso
        // mantém o comportamento determinístico se vierem a tocar.
        private Coroutine audioFadeRoutine;

        // CharacterController do player — desabilitado durante o despertar para
        // teleportar e congelar a gravidade (a câmera deitada não pode derivar).
        private CharacterController characterController;

        // Loop da sirene (Beat 8) com crossfade: dois AudioSources se revezam, o fim
        // de uma repetição sobreposto ao início da próxima, para um loop contínuo sem
        // o "buraco" do loop simples. Auto-criados em EnsureSirenSources.
        private AudioSource sirenSourceA;
        private AudioSource sirenSourceB;
        private Coroutine sirenLoopRoutine;

        // --- Estado do Beat 4 (Dead Phone) --------------------------------
        // Componente FSM do antagonista, resolvido ao ativá-lo no Beat 3.
        // Usado por PlayerIsSafe para saber se o player está sob perseguição.
        private AntagonistAI antagonistAI;

        // Instante (Time.time) em que a caçada começou (FSM ativada no Beat 3).
        // O Beat 4 só pode ser lembrado depois de deadPhoneDelay a partir daqui.
        private float huntStartTime;

        // Coroutine que vigia a condição composta (tempo + segurança) do Beat 4.
        // Roda em paralelo ao gameplay de perseguição; cancelada em AdvanceToBeat.
        private Coroutine deadPhoneMonitor;

        // True após o lembrete "O celular": só então o DeadPhone aceita interação.
        // Consumido em OnPhonePickedUp para evitar disparo duplo.
        private bool phoneArmed;

        // True a partir do instante em que a saída do antagonista (respiro enganoso)
        // começa. Garante que a sequência de saída dispare uma única vez.
        private bool leavingScene;

        // True após o pensamento do fixo (Beat 5): só então o Landline aceita
        // interação. Consumido em OnLandlinePickedUp para evitar disparo duplo.
        private bool landlineArmed;

        // --- Estado do Beat 7 (microfone) --------------------------------
        // O killer ouviu o microfone nesta tentativa: o box deixa de ser "seguro" (não
        // dispara o final scriptado) até a FSM voltar a patrulhar.
        private bool micAlerted;
        // Já pego nesta tentativa: evita disparar o reinício duas vezes.
        private bool caughtThisAttempt;
        private Coroutine caughtRetryRoutine;
        private AntagonistAI subscribedAntagonist;

        private void OnEnable() => MicrophoneNoiseSensor.CriticalNoiseDetected += OnMicCriticalNoise;

        private void OnDisable()
        {
            MicrophoneNoiseSensor.CriticalNoiseDetected -= OnMicCriticalNoise;
            UnsubscribeCaught();
        }

        [Tooltip("Papel deixado na cozinha depois que Clear adormece.")]
        [SerializeField] private GameObject overnightNote;

        private void Start()
        {
            ProximityHeartbeat.Track(shadowFigure);
            if (!HasRequiredReferences())
                return;

            characterController = playerController.GetComponent<CharacterController>();

            EnsureAudioSource();

            // COEXISTÊNCIA NA MESMA CENA (Ato 3 e Ato 4 compartilham o apartamento): só
            // inicia sozinho se for a vez do Ato 4, OU em teste isolado (autoStartForDebug).
            // No fluxo real, fica INERTE até o Act3Director chamar BeginAct4() no handoff
            // (Clear dorme) — assim o despertar do Ato 4 não dispara durante o Ato 3.
            bool isAct4 = GameManager.Instance != null && GameManager.Instance.CurrentAct == GameAct.Act4;
            if (isAct4 || (autoStartForDebug && DebugAutoStartAllowed))
                AdvanceToBeat(startBeat);
            else
                Debug.Log("[Act4Director] Inerte: CurrentAct não é Act4 e autoStartForDebug=false. Aguardando BeginAct4() do Act3Director.", this);
        }

        /// <summary>
        /// Aciona o Ato 4 a partir do handoff do <see cref="Act3Director"/> (Clear dorme).
        /// Começa pelo primeiro beat (<see cref="Act4Beat.Awakening"/>, o despertar). Como
        /// é a MESMA cena, não há troca de cena — só a passagem de controle. Mantido
        /// separado do <see cref="Start"/> para preservar o teste isolado do Ato 4
        /// (autoStartForDebug), que continua iniciando por <see cref="startBeat"/>.
        /// </summary>
        public void BeginAct4()
        {
            AdvanceToBeat(Act4Beat.Awakening);
        }

        /// <summary>
        /// Garante um AudioSource utilizável para os sons scriptados. Se nenhum foi
        /// atribuído no Inspector, reaproveita um já presente no GameObject ou cria
        /// um na hora — configurado para narrativa: 2D (<c>spatialBlend = 0</c>, sempre
        /// audível, independente da posição/distância do listener), sem Play On Awake
        /// e sem loop. Sem isso, <see cref="PlaySoundFaded"/> abortaria com aviso e
        /// nenhum som tocaria (causa do "sting não dispara": o campo estava vazio).
        /// </summary>
        /// <summary>
        /// A casa como ela a deixou ao dormir: só a luz da sala acesa (abajures e TV já começam apagados).
        /// De madrugada não há cidade lá fora: sem trânsito e sem buzina. Ficam a chuva e o vento.
        /// </summary>
        private void ApplyWakeState()
        {
            if (roomSwitches != null)
                foreach (var sw in roomSwitches)
                    if (sw != null) sw.SetOnSilent(lightsOnAtWake != null && System.Array.IndexOf(lightsOnAtWake, sw) >= 0);
            if (ambienceOffInAct4 != null)
                foreach (var go in ambienceOffInAct4)
                    if (go != null) go.SetActive(false);
        }

        private void EnsureAudioSource()
        {
            audioSource = DirectorUtility.EnsureNarrativeAudioSource(this, audioSource);

            // Canal de one-shots separado: o audioSource principal tem o volume
            // dirigido pelos fades (PlaySoundFaded), e PlayOneShot é escalado AO VIVO
            // por esse volume — um "baque" disparado durante um fade sairia fraco.
            // Este source mantém volume fixo, então o one-shot toca no volume certo.
            if (sfxAudioSource == null)
            {
                sfxAudioSource = gameObject.AddComponent<AudioSource>();
                Debug.Log("[Act4Director] sfxAudioSource ausente; criado automaticamente (2D, sem Play On Awake).", this);
            }

            sfxAudioSource.playOnAwake = false;
            sfxAudioSource.loop = false;
            sfxAudioSource.spatialBlend = 0f;
            sfxAudioSource.volume = audioTargetVolume;
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (debugMode)
                HandleDebugKeys();
#endif
        }

        /// <summary>
        /// Referências realmente obrigatórias para o fluxo básico. Itens opcionais
        /// (áudio, clips, alguns pensamentos) são tratados com null-check no uso.
        /// </summary>
        private bool HasRequiredReferences()
        {
            bool ok = true;

            if (playerController == null)
            {
                Debug.LogError("[Act4Director] playerController não atribuído no Inspector.", this);
                ok = false;
            }
            if (blackScreen == null)
            {
                Debug.LogError("[Act4Director] blackScreen não atribuído no Inspector.", this);
                ok = false;
            }

            return ok;
        }

        // --- Avanço de beats ----------------------------------------------

        /// <summary>
        /// Troca de beat IMEDIATA (sem esperar um quadro): as vigias do Update leem o
        /// <see cref="BeatDirector{TBeat}.CurrentBeat"/> novo no mesmo quadro da troca e não
        /// podem disparar duas vezes.
        /// </summary>
        protected override bool DeferBeatSwitch => false;

        /// <summary>A coroutine de cada beat (ver <see cref="BeatDirector{TBeat}"/>).</summary>
        protected override IEnumerator CreateBeatRoutine(Act4Beat beat)
        {
            var capture = antagonist ? antagonist.GetComponentInChildren<KillerCapture>(true) : null;
            if (capture && !capture.TryGetComponent<KillerCaptureShot>(out _))
            {
                var shot = capture.gameObject.AddComponent<KillerCaptureShot>();
                shot.attackLoop = captureAttackLoop;
                shot.impact = captureImpact;
            }
            // INTERAÇÃO (2026-11-30): o Ato 3 desliga a interação quando a Clear deita para dormir e o Ato 4 (mesma
            // cena) nunca a religava — só o game over religava. Resultado: na primeira caçada o F não escondia ninguém
            // ("às vezes dá, às vezes não" = antes/depois de morrer uma vez). Agora cada beat de jogo a religa; o
            // despertar a religa quando ela levanta; a porrada (Beat 8) a desliga.
            if (beat != Act4Beat.Awakening && beat != Act4Beat.Epilogue) SetInteraction(true);
            if (beat == Act4Beat.Epilogue) SetInteraction(false);
            return beat switch
            {
                Act4Beat.Awakening     => BeatAwakening(),
                Act4Beat.Investigation => BeatInvestigation(),
                Act4Beat.Discovery     => BeatDiscovery(),
                Act4Beat.DeadPhone     => BeatDeadPhone(),
                Act4Beat.RunToLandline => BeatRunToLandline(),
                Act4Beat.TheCall       => BeatTheCall(),
                Act4Beat.FinalHiding   => BeatFinalHiding(),
                Act4Beat.Death         => BeatDeath(),
                Act4Beat.Epilogue      => BeatEpilogue(),
                _ => null,
            };
        }

        /// <summary>O que roda em paralelo aos beats e precisa morrer em qualquer troca.</summary>
        protected override void OnBeatExit(Act4Beat beat)
        {
            // Entrando em QUALQUER beat do Ato 4 (inclusive por salto de debug): chove.
            // O Ato 3 divide a cena e não liga a chuva — ela é marca da caçada.
            if (beat != Act4Beat.None)
            {
                EnsureRain();
                if (overnightNote != null) overnightNote.SetActive(true);
            }

            // O monitor do Beat 4 roda fora do beatRoutine (em paralelo à caçada).
            // Qualquer transição de beat o cancela para não disparar tarde demais
            // nem duas vezes (ex.: salto de debug ou o próprio avanço para DeadPhone).
            if (deadPhoneMonitor != null)
            {
                StopCoroutine(deadPhoneMonitor);
                deadPhoneMonitor = null;
            }

            // Saindo do Beat 7 (para a morte, ou num salto de debug): microfone desligado.
            // No reinício do próprio Beat 7 ele é rearmado logo na entrada.
            if (CurrentBeat == Act4Beat.FinalHiding)
            {
                SetMicArmed(false);
                UnsubscribeCaught();
            }
        }

        // --- BEAT 1: Awakening --------------------------------------------

        /// <summary>
        /// Despertar deitado: posiciona o player na cama (câmera baixa olhando o
        /// teto, física congelada) -> tela preta -> som de passos na cozinha ->
        /// fade para visível (abrir os olhos) -> pensamento "O que foi isso?" ->
        /// aviso "Pressione Espaço para levantar" -> ao apertar Espaço, transição
        /// automática de levantar (câmera sobe e endireita) -> devolve o controle
        /// já em pé e avança para a investigação.
        /// </summary>
        private TheDelivery.Interaction.PlayerInteraction cachedInteraction;

        /// <summary>Liga/desliga a interação (F) da Clear. O Act4Director não tinha referência a ela.</summary>
        private void SetInteraction(bool on)
        {
            if (cachedInteraction == null && playerController != null)
                cachedInteraction = playerController.GetComponentInChildren<TheDelivery.Interaction.PlayerInteraction>(true);
            if (cachedInteraction != null) cachedInteraction.InteractionEnabled = on;
        }

        private IEnumerator BeatAwakening()
        {
            // Estado inicial: só a luz da sala acesa, sem cidade lá fora; travado, deitado, olhos fechados.
            ApplyWakeState();
            playerController.CanMove = false;
            if (standUpPrompt != null)
                standUpPrompt.SetActive(false);

            // Teleporta para a cama e CONGELA a física (controller desabilitado)
            // por toda a sequência roteirizada: sem isso a gravidade puxaria o
            // player e a câmera deitada derivaria. Reativada só no handoff final.
            PlaceOnBed();
            SetCameraLying();

            blackScreen.alpha = 1f;
            blackScreen.blocksRaycasts = true;

            // Dorme no preto.
            yield return new WaitForSeconds(blackScreenDuration);

            // Som que desperta o protagonista (placeholder até a Fase 6).
            PlaySound(footstepsSound);
            Debug.Log("[Act4Director] SOM: passos abafados na cozinha");

            yield return new WaitForSeconds(1f);

            // Abre os olhos: fade da tela preta para visível (vendo o teto).
            yield return FadeBlackScreen(1f, 0f, fadeInDuration);
            blackScreen.blocksRaycasts = false;

            // "O que foi isso?"
            ShowThought(awakeningThought);

            // Espera 1 frame pra garantir que o runner do ThoughtSystem iniciou,
            // depois aguarda o pensamento sumir completamente da tela.
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);

            // Aviso e espera o jogador apertar Espaço para levantar.
            if (standUpPrompt != null)
                standUpPrompt.SetActive(true);
            yield return new WaitUntil(SpacePressed);
            if (standUpPrompt != null)
                standUpPrompt.SetActive(false);

            // Movimento de levantar em 3 fases (sem controle do jogador, pois
            // CanMove continua false). O StandUpRoutine já faz, ao final, a
            // reconexão câmera→corpo: reposiciona o corpo, reparenta a câmera,
            // reabilita o CharacterController e sincroniza o estado interno.
            yield return StandUpRoutine();

            // Devolve o controle total em pé.
            playerController.CanMove = true;

            AdvanceToBeat(Act4Beat.Investigation);
        }

        /// <summary>
        /// Teleporta o player para <see cref="bedPosition"/> com o controller
        /// desabilitado (CharacterController resiste a setar position direto e a
        /// gravidade derivaria a câmera). Mantém a cápsula em pé: só o yaw do
        /// Empty orienta o corpo — quem "deita" é a câmera, não o capsule.
        /// O controller é reativado apenas no fim do <see cref="BeatAwakening"/>.
        /// </summary>
        private void PlaceOnBed()
        {
            if (characterController != null)
                characterController.enabled = false;

            if (bedPosition == null)
            {
                Debug.LogWarning("[Act4Director] bedPosition não atribuído; player não será teleportado para a cama.", this);
                return;
            }

            Transform body = playerController.transform;
            body.position = bedPosition.position;
            float yaw = bedPosition.rotation.eulerAngles.y;
            body.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>
        /// Coloca a câmera no estado deitado: baixa (altura do travesseiro) e com
        /// o pitch apontado para o teto. Seguro só porque CanMove == false (o
        /// PlayerController não sobrescreve a câmera nesse estado).
        /// </summary>
        private void SetCameraLying()
        {
            Transform cam = playerController.CameraHolder;
            if (cam == null)
            {
                Debug.LogWarning("[Act4Director] CameraHolder nulo; não foi possível posicionar a câmera deitada.", this);
                return;
            }

            cam.localPosition = new Vector3(0f, lyingCameraHeight, 0f);
            cam.localRotation = Quaternion.Euler(lyingCameraPitch, 0f, 0f);
        }

        /// <summary>
        /// Movimento de levantar em 3 fases via waypoints mundiais: deitado →
        /// sentado (Sit) → borda virado (Edge) → em pé no chão (Stand). A câmera
        /// é DESPARENTADA do Player (igual ao modo cameraOnly do PlayerHiding)
        /// para ser movida por posições/rotações mundiais; ao final,
        /// <see cref="ReconnectCameraToBody"/> reposiciona o corpo, reparenta a
        /// câmera, reabilita a física e sincroniza o estado interno — garantindo
        /// que o player termine em pé e controlável, sem ir para o limbo.
        /// Se algum waypoint não estiver atribuído, cai num fallback simples
        /// (sobe + endireita em local space) para nunca travar o player deitado.
        /// </summary>
        private IEnumerator StandUpRoutine()
        {
            Transform cam = playerController.CameraHolder;
            if (cam == null)
            {
                Debug.LogWarning("[Act4Director] CameraHolder nulo; pulando transição de levantar.", this);
                yield break;
            }

            if (standUpWaypointSit == null || standUpWaypointEdge == null || standUpWaypointStand == null)
            {
                Debug.LogWarning("[Act4Director] Waypoints de levantar não atribuídos; usando fallback simples (sem 3 fases).", this);
                yield return SimpleStandFallback(cam);
                yield break;
            }

            // Desparenta para mover a câmera por posições mundiais dos waypoints,
            // sem eye height/head bob/local do Player interferindo.
            Transform originalParent = cam.parent;
            cam.SetParent(null, worldPositionStays: true);

            Vector3 startPos = cam.position;
            Quaternion startRot = cam.rotation;

            // Fase 1: deitado → sentado na cama.
            yield return LerpCameraWorld(cam, startPos, startRot,
                standUpWaypointSit.position, standUpWaypointSit.rotation, phaseSitDuration);
            // Fase 2: sentado → borda, corpo virado pro lado livre.
            yield return LerpCameraWorld(cam, standUpWaypointSit.position, standUpWaypointSit.rotation,
                standUpWaypointEdge.position, standUpWaypointEdge.rotation, phaseTurnDuration);
            // Fase 3: borda → de pé no chão ao lado da cama.
            yield return LerpCameraWorld(cam, standUpWaypointEdge.position, standUpWaypointEdge.rotation,
                standUpWaypointStand.position, standUpWaypointStand.rotation, phaseStandDuration);

            // Reconecta a câmera ao corpo do player (ponto crítico).
            ReconnectCameraToBody(cam, originalParent, standUpWaypointStand);
        }

        /// <summary>
        /// Interpola posição e rotação MUNDIAIS da câmera (desparentada) de um
        /// estado ao outro com SmoothStep (ease-in-out), garantindo o destino
        /// exato ao final.
        /// </summary>
        private IEnumerator LerpCameraWorld(Transform cam, Vector3 fromPos, Quaternion fromRot,
            Vector3 toPos, Quaternion toRot, float duration)
        {
            if (duration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                    cam.position = Vector3.Lerp(fromPos, toPos, t);
                    cam.rotation = Quaternion.Slerp(fromRot, toRot, t);
                    yield return null;
                }
            }

            cam.position = toPos;
            cam.rotation = toRot;
        }

        /// <summary>
        /// Reconexão câmera→corpo ao fim do levantar. Ordem importa:
        /// posiciona o corpo ANTES de reabilitar o CharacterController (senão a
        /// física resiste ao teleporte). O corpo vai para o XZ do waypoint Stand
        /// com Y = (Y dos olhos do waypoint − altura em pé), de modo que a câmera,
        /// de volta em <c>StandingEye</c> local, coincida exatamente com
        /// o waypoint — sem o player ir para o limbo. O yaw do corpo vem da
        /// direção horizontal para onde a câmera olhava.
        /// </summary>
        private void ReconnectCameraToBody(Transform cam, Transform originalParent, Transform standWaypoint)
        {
            Transform body = playerController.transform;

            // Yaw do corpo = direção horizontal do waypoint Stand.
            Vector3 flatForward = standWaypoint.forward;
            flatForward.y = 0f;
            float yaw = flatForward.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(flatForward, Vector3.up).eulerAngles.y
                : body.eulerAngles.y;

            // Posição dos pés: XZ do waypoint, Y descontando a altura dos olhos.
            Vector3 bodyPos = new Vector3(
                standWaypoint.position.x,
                standWaypoint.position.y - StandingEye,
                standWaypoint.position.z);

            // 1) Corpo no lugar ANTES de religar a física.
            body.SetPositionAndRotation(bodyPos, Quaternion.Euler(0f, yaw, 0f));

            // 2) Reparenta; worldPositionStays:false porque vamos forçar a pose
            //    local em pé logo abaixo (não importa o world intermediário).
            cam.SetParent(originalParent, worldPositionStays: false);
            cam.localPosition = new Vector3(0f, StandingEye, 0f);
            cam.localRotation = Quaternion.identity;

            // 3) Religa a física agora que o corpo já está posicionado.
            if (characterController != null)
                characterController.enabled = true;

            // 4) Alinha o estado interno da câmera do PlayerController (pitch 0,
            //    altura em pé) para o handoff não dar "snap".
            playerController.SyncCameraState(0f, StandingEye);
        }

        /// <summary>
        /// Fallback usado quando os waypoints não estão atribuídos: sobe a câmera
        /// (deitada → em pé) e endireita o pitch em local space, sem desparentar,
        /// depois religa a física e sincroniza o estado. Degrada para o player de
        /// pé sobre a cama, mas nunca o deixa preso deitado.
        /// </summary>
        private IEnumerator SimpleStandFallback(Transform cam)
        {
            float fromHeight = cam.localPosition.y;
            float fromPitch = lyingCameraPitch;
            float dur = phaseSitDuration + phaseTurnDuration + phaseStandDuration;

            if (dur > 0f)
            {
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                    cam.localPosition = new Vector3(0f, Mathf.Lerp(fromHeight, StandingEye, t), 0f);
                    cam.localRotation = Quaternion.Euler(Mathf.Lerp(fromPitch, 0f, t), 0f, 0f);
                    yield return null;
                }
            }

            cam.localPosition = new Vector3(0f, StandingEye, 0f);
            cam.localRotation = Quaternion.identity;

            if (characterController != null)
                characterController.enabled = true;
            playerController.SyncCameraState(0f, StandingEye);
        }

        /// <summary>True no frame em que a barra de Espaço é pressionada.</summary>
        private static bool SpacePressed()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && !PauseMenu.IsPaused && kb.spaceKey.wasPressedThisFrame;
        }

        // --- BEAT 2: Investigation ----------------------------------------

        /// <summary>
        /// Investigação: o player anda livre. Ao entrar na zona do corredor,
        /// dispara "Tem alguém aí?"; ao chegar na cozinha, dispara "Eu tranquei
        /// a porta..." e avança para o Beat 3.
        /// </summary>
        private IEnumerator BeatInvestigation()
        {
            // Garante que o player está livre (importante ao pular direto para cá).
            playerController.CanMove = true;

            // Espera o player entrar na zona do corredor.
            if (hallwayZone != null)
            {
                yield return new WaitUntil(() => PlayerInZone(hallwayZone));
                ShowThought(investigationThought1); // "Tem alguém aí?"
            }
            else
            {
                Debug.LogWarning("[Act4Director] hallwayZone não atribuída; pulando pensamento do corredor.", this);
            }

            // Espera o player chegar na sala/cozinha.
            if (kitchenZone != null)
            {
                yield return new WaitUntil(() => PlayerInZone(kitchenZone));
                ShowThought(investigationThought2); // "Eu tranquei a porta. Eu sei que tranquei."
            }
            else
            {
                Debug.LogWarning("[Act4Director] kitchenZone não atribuída; pulando pensamento da cozinha.", this);
            }

            yield return new WaitForSeconds(investigationThought2Hold);

            AdvanceToBeat(Act4Beat.Discovery);
        }

        // --- BEAT 3: Discovery --------------------------------------------

        /// <summary>
        /// Descoberta: o "vulto" (silhueta scriptada, separada do antagonista real)
        /// atravessa o corredor ao fundo com um sting de tensão e some na outra
        /// ponta. O player anda livre até a zona-gatilho (onde o vulto passou); ao
        /// chegar, um som alto ecoa, o prompt "Esconda-se" aparece e o antagonista
        /// REAL (FSM) é ativado numa posição distante para dar tempo de reagir. A
        /// partir daí o gameplay de perseguição/hiding da Fase 2 governa; quando o
        /// player se esconde pela primeira vez, o prompt some. O avanço para o
        /// Beat 4 será disparado depois (trigger narrativo), não aqui.
        /// </summary>
        /// <summary>O vulto está na tela e à vista: o peito dele dentro do enquadramento e nenhuma parede no meio.</summary>
        private bool ShadowInSight()
        {
            var cam = Camera.main;
            if (cam == null || shadowFigure == null) return false;
            Vector3 chest = shadowFigure.transform.position + Vector3.up * 1.3f;
            Vector3 vp = cam.WorldToViewportPoint(chest);
            if (vp.z <= 0f || vp.x < 0.05f || vp.x > 0.95f || vp.y < 0f || vp.y > 1f) return false;
            foreach (var hit in Physics.RaycastAll(cam.transform.position, chest - cam.transform.position, Vector3.Distance(cam.transform.position, chest), ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(shadowFigure.transform) || hit.transform.IsChildOf(playerController.transform)) continue;
                return false;
            }
            return true;
        }

        private IEnumerator BeatDiscovery()
        {
            // Estado inicial: player TRAVADO para a cutscene, prompt oculto,
            // antagonista real inativo. Travar com CanMove=false impede movimento
            // E olhar de uma vez: o Update do PlayerController dá early-return antes
            // de HandleLook quando CanMove==false (mesmo mecanismo do despertar/
            // Beat 1) — não há nem é preciso um CanLook separado. Como o
            // PlayerController não toca na câmera nesse estado, o Director controla
            // corpo+câmera diretamente durante a virada.
            playerController.CanMove = false;
            if (shadowJumpscareSound != null) JumpscareAudio.Preload(shadowJumpscareSound); // sem atraso no golpe
            if (hidePrompt != null)
                hidePrompt.SetActive(false);
            if (antagonist != null)
                antagonist.SetActive(false);

            // 1. Cutscene: vira o corpo ~180° suave para encarar o corredor.
            yield return TurnToFaceCorridor();

            // 2. O vulto cruza o corredor (movimento scriptado, NÃO a FSM). O
            //    player permanece travado, apenas assistindo.
            if (shadowFigure != null && shadowStartPoint != null && shadowEndPoint != null)
            {
                shadowFigure.transform.position = shadowStartPoint.position;
                FaceTowards(shadowFigure.transform, shadowEndPoint.position);
                shadowFigure.SetActive(true);

                // O vulto é PURAMENTE scriptado: desliga qualquer FSM/agente/sensor
                // nele para que ele apenas atravesse (MoveTowards) sem olhar nem
                // perseguir o player. A FSM real só entra no fim do Beat 3, no
                // antagonista de verdade (objeto separado).
                EnsureShadowIsScriptedOnly();

                // O vulto é o modelo do antagonista: dispara a animação Walking
                // (param Speed > 0) enquanto cruza. A translação fica por conta do
                // MoveTowards abaixo, então o root motion do clipe é desligado.
                SetShadowWalking(true);

                // Sting de tensão que SUSTENTA enquanto o vulto cruza (loop + fade
                // in, em paralelo para não travar a caminhada). Será parado com fade
                // out no instante em que o vulto chegar ao endpoint.
                if (tensionStingOneShot) PlaySoundOnce(tensionStingSound);
                else PlaySoundFadedLoop(tensionStingSound);
                // O susto cai no instante em que ELE aparece na porta (entra na visão da câmera, sem parede no meio),
                // não quando o vulto nasce atrás da parede.
                bool scared = shadowJumpscareSound == null;
                Debug.Log("[Act4Director] SOM: sting de tensão (vulto cruzando)");

                Vector3 target = shadowEndPoint.position;
                while ((shadowFigure.transform.position - target).sqrMagnitude > 0.05f * 0.05f)
                {
                    shadowFigure.transform.position = Vector3.MoveTowards(
                        shadowFigure.transform.position, target, shadowWalkSpeed * Time.deltaTime);
                    if (!scared && ShadowInSight())
                    {
                        scared = true;
                        JumpscareAudio.Play(shadowJumpscareSound);
                        Debug.Log("[Act4Director] SUSTO: o vulto apareceu na porta");
                    }
                    yield return null;
                }

                // Chegou ao endpoint: volta o Animator a parado, para o sting
                // suavemente (fade out) e o vulto some.
                SetShadowWalking(false);
                StopSoundWithFade();
                shadowFigure.SetActive(false);
            }
            else
            {
                Debug.LogWarning("[Act4Director] shadowFigure/pontos não atribuídos; pulando a passagem do vulto.", this);
            }

            // 3. Fim da cutscene: devolve o controle. SyncCameraState com o pitch
            //    e a altura ATUAIS da câmera evita "snap" quando o PlayerController
            //    reassume o controle de look/câmera no próximo frame.
            Transform releaseCam = playerController.CameraHolder;
            if (releaseCam != null)
            {
                float releasePitch = Mathf.DeltaAngle(0f, releaseCam.localEulerAngles.x);
                playerController.SyncCameraState(releasePitch, releaseCam.localPosition.y);
            }
            playerController.CanMove = true;

            // 4. Espera o player chegar na zona-gatilho (onde o vulto estava).
            if (discoveryTriggerZone != null)
                yield return new WaitUntil(() => PlayerInZone(discoveryTriggerZone, discoveryTriggerRadius));
            else
                Debug.LogWarning("[Act4Director] discoveryTriggerZone não atribuída; disparando a virada imediatamente.", this);

            // 5. O ponto de virada: som alto que ecoa + prompt "Esconda-se".
            //    Em paralelo (PlaySoundFaded) para não bloquear o resto do beat.
            PlaySoundFaded(loudEchoSound);
            Debug.Log("[Act4Director] SOM ALTO: eco (ponto de virada)");

            if (hidePrompt != null)
                hidePrompt.SetActive(true);

            // 6. Ativa o antagonista REAL (FSM) numa posição distante. Basta o
            //    SetActive(true): o Start do AntagonistAI resolve as referências,
            //    define a velocidade e entra em Patrol; o PatrolBehavior inicia
            //    sua própria rotina no Start dele. Posiciona ANTES de ativar.
            if (antagonist != null)
            {
                if (antagonistActivationPoint != null)
                    antagonist.transform.position = antagonistActivationPoint.position;
                else
                    Debug.LogWarning("[Act4Director] antagonistActivationPoint não atribuído; antagonista ativa na posição atual.", this);

                antagonist.SetActive(true);

                // Referência à FSM para PlayerIsSafe (Beat 4) consultar o estado.
                // GetComponentInChildren: o AntagonistAI pode estar num filho do GO.
                antagonistAI = FindInSelfOrChildren<AntagonistAI>(antagonist);
                if (antagonistAI == null)
                    Debug.LogWarning("[Act4Director] AntagonistAI não encontrado no antagonist; PlayerIsSafe usará só o estado de esconderijo.", this);
            }
            else
            {
                Debug.LogWarning("[Act4Director] antagonist não atribuído; a caçada não será iniciada.", this);
            }

            // Marca o início da caçada: o Beat 4 (DeadPhone) só pode ser lembrado
            // depois de deadPhoneDelay segundos a partir daqui.
            huntStartTime = Time.time;

            // 7. Quando o player se esconde pela primeira vez, esconde o prompt.
            yield return new WaitUntil(() => PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden);
            if (hidePrompt != null)
                hidePrompt.SetActive(false);

            // A partir daqui o gameplay de perseguição governa. O Beat 4 não é
            // encadeado direto: ele é MONITORADO (tempo de caçada + player seguro)
            // por uma coroutine paralela, fora do beatRoutine, que avança sozinha
            // quando a condição composta for satisfeita.
            Debug.Log("[Act4Director] Beat 3: caçada iniciada, gameplay no controle");
            deadPhoneMonitor = StartCoroutine(MonitorDeadPhoneTrigger());
        }

        /// <summary>
        /// Liga/desliga a animação de caminhada do vulto (o modelo do antagonista que
        /// cruza o corredor no Beat 3). Resolve o Animator a partir do shadowFigure se
        /// não foi atribuído, desliga o root motion (o vulto é transladado por
        /// MoveTowards — root motion duplicaria o deslocamento) e seta o param de
        /// velocidade: <see cref="shadowWalkSpeed"/> dispara o estado Walking,
        /// 0 volta para Idle. Mantém IsChasing em false (o vulto só caminha). No-op se
        /// não houver Animator — compatível com o placeholder antigo (mera silhueta).
        /// </summary>
        private void SetShadowWalking(bool walking)
        {
            if (shadowAnimator == null && shadowFigure != null)
                shadowAnimator = shadowFigure.GetComponentInChildren<Animator>();
            if (shadowAnimator == null)
            {
                Debug.LogWarning("[Act4Director] Vulto sem Animator: a animação Walking não vai tocar. " +
                                 "Garanta que o shadowFigure (ou um filho dele) tenha um componente Animator.", this);
                return;
            }
            if (walking && shadowAnimator.runtimeAnimatorController == null)
            {
                Debug.LogWarning("[Act4Director] O Animator do vulto está SEM Controller (atribua o Antagonist.controller " +
                                 "no campo Controller do Animator) — sem ele o Speed não dispara nenhuma animação.", this);
            }

            shadowAnimator.applyRootMotion = false;
            shadowAnimator.SetFloat(shadowSpeedParam, walking ? shadowWalkSpeed : 0f);
            shadowAnimator.SetBool(shadowChasingParam, false);
        }

        /// <summary>
        /// Garante que o vulto do Beat 3 seja apenas um movimento SCRIPTADO: desliga
        /// nele qualquer componente de IA (FSM <see cref="AntagonistAI"/>, NavMeshAgent
        /// e sensores <see cref="AIVision"/>/<see cref="AIHearing"/>/<see cref="PatrolBehavior"/>).
        /// Sem isso, um <see cref="shadowFigure"/> que seja uma cópia do antagonista
        /// completo olharia/perseguiria o player durante a travessia — a FSM real só
        /// deve agir no fim do Beat 3, no antagonista de verdade. O NavMeshAgent também
        /// precisa ficar desligado porque ele disputaria a posição com o MoveTowards.
        /// Se <see cref="shadowFigure"/> e <see cref="antagonist"/> forem o MESMO objeto,
        /// avisa: por design eles têm que ser separados (vulto visual × killer com FSM).
        /// </summary>
        private void EnsureShadowIsScriptedOnly()
        {
            if (shadowFigure == null)
                return;

            if (shadowFigure == antagonist)
            {
                Debug.LogWarning("[Act4Director] shadowFigure e antagonist apontam para o MESMO objeto. " +
                                 "O vulto (scriptado) e o killer (FSM) devem ser objetos SEPARADOS — " +
                                 "use um modelo visual-only para o shadowFigure.", this);
            }

            foreach (var ai in shadowFigure.GetComponentsInChildren<AntagonistAI>(true))
                ai.enabled = false;
            foreach (var agent in shadowFigure.GetComponentsInChildren<NavMeshAgent>(true))
                agent.enabled = false;
            foreach (var vision in shadowFigure.GetComponentsInChildren<AIVision>(true))
                vision.enabled = false;
            foreach (var hearing in shadowFigure.GetComponentsInChildren<AIHearing>(true))
                hearing.enabled = false;
            foreach (var patrol in shadowFigure.GetComponentsInChildren<PatrolBehavior>(true))
                patrol.enabled = false;
        }

        // --- BEAT 4: Dead Phone -------------------------------------------

        /// <summary>
        /// Vigia a condição composta que destrava o Beat 4: passou
        /// <see cref="deadPhoneDelay"/> desde o início da caçada E o player está
        /// seguro agora (<see cref="PlayerIsSafe"/>). Roda em paralelo ao gameplay
        /// de perseguição (não é o beatRoutine) e, ao satisfazer ambos, avança para
        /// <see cref="Act4Beat.DeadPhone"/>. Cancelada por <see cref="BeatDirector{TBeat}.AdvanceToBeat"/>
        /// em qualquer transição, então não dispara duas vezes nem tarde demais.
        /// </summary>
        private IEnumerator MonitorDeadPhoneTrigger()
        {
            var wait = new WaitForSeconds(Mathf.Max(0.05f, deadPhoneCheckInterval));

            // Espera o respiro: tempo mínimo de caçada E um instante seguro.
            while (Time.time - huntStartTime < deadPhoneDelay || !PlayerIsSafe())
                yield return wait;

            // Dispara uma única vez: o break do while já garante isso, mas o flag
            // deixa a intenção explícita e protege contra reentrância acidental.
            if (leavingScene)
                yield break;
            leavingScene = true;

            // Respiro enganoso: ANTES do lembrete do celular, o antagonista sai de
            // cena (caminha até a porta e some). Roda como continuação deste mesmo
            // monitor (mesmo Coroutine tracker em deadPhoneMonitor), então um salto
            // de beat o cancela junto. Só ao fim a sequência avança para o Beat 4.
            yield return AntagonistLeaveRoutine();

            // Importante zerar antes de avançar: AdvanceToBeat tentaria parar esta
            // mesma coroutine (que já está terminando) — nulo evita o StopCoroutine
            // redundante sobre uma referência morta.
            deadPhoneMonitor = null;
            AdvanceToBeat(Act4Beat.DeadPhone);
        }

        /// <summary>
        /// "Respiro enganoso": com a condição do Beat 4 satisfeita, o Director assume
        /// o controle direto do NavMeshAgent e leva o antagonista até a porta da frente,
        /// onde ele desaparece (SetActive false — vai voltar no clímax). NÃO usa a FSM
        /// para mover: ela é suspensa antes (<see cref="AntagonistAI.SuspendForDirector"/>)
        /// para não disputar o agente. Após sumir, segura <see cref="breatherDuration"/>
        /// de silêncio. Não avança o beat — quem chama (o monitor) faz isso ao retornar.
        /// </summary>
        private IEnumerator AntagonistLeaveRoutine()
        {
            // 1. Suspende a FSM: para de perseguir, pausa a patrulha e libera o agente.
            if (antagonistAI != null)
                antagonistAI.SuspendForDirector();

            // 2. Caminha até a porta sob controle direto do NavMeshAgent.
            NavMeshAgent agent = antagonist != null ? antagonist.GetComponent<NavMeshAgent>() : null;
            if (agent != null && agent.isOnNavMesh && frontDoorPoint != null)
            {
                agent.speed = leaveWalkSpeed;
                agent.isStopped = false;
                agent.ResetPath();
                agent.SetDestination(frontDoorPoint.position);

                // Espera o caminho ser calculado e o agente chegar perto da porta.
                yield return new WaitUntil(() =>
                    !agent.pathPending && agent.remainingDistance <= doorArrivalThreshold);
            }
            else
            {
                Debug.LogWarning("[Act4Director] Saída do antagonista: NavMeshAgent/frontDoorPoint ausente ou agente fora do NavMesh; pulando a caminhada.", this);
            }

            // 3. Some: "saiu do apartamento". Reativado num beat futuro (clímax).
            if (antagonist != null)
                antagonist.SetActive(false);
            Debug.Log("[Act4Director] Antagonista saiu de cena (respiro enganoso)");

            // 4. Pausa de respiro (silêncio) antes do lembrete do celular.
            yield return new WaitForSeconds(Mathf.Max(0f, breatherDuration));
        }

        /// <summary>
        /// Player "seguro" o bastante para lembrar do celular: ou está escondido,
        /// ou o antagonista não está em perseguição/ataque. Evita que o lembrete
        /// (e o respiro narrativo) caia no meio de uma fuga ativa.
        /// </summary>
        private bool PlayerIsSafe()
        {
            bool hidden = PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden;

            bool notBeingChased = true;
            if (antagonistAI != null)
            {
                AntagonistAI.AIState s = antagonistAI.CurrentState;
                notBeingChased = s != AntagonistAI.AIState.Chase && s != AntagonistAI.AIState.Attack;
            }

            return hidden || notBeingChased;
        }

        /// <summary>
        /// Beat 4: dispara o lembrete "O celular." e ARMA o celular interativo na
        /// mesa de cabeceira. A partir daqui o player tem o controle: precisa ir até
        /// a mesa e interagir (F). A interação chama <see cref="OnPhonePickedUp"/>,
        /// que roda <see cref="PickUpPhoneRoutine"/> (overlay + desespero + avanço).
        /// A caçada continua existindo — o antagonista NÃO é desativado.
        /// </summary>
        private IEnumerator BeatDeadPhone()
        {
            phoneArmed = false;

            // Lembrete. Espera ele sumir antes de armar o celular, para o player
            // associar o pensamento ao objeto e não interagir "no escuro".
            ShowThought(phoneReminderThought);
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);

            // Arma o celular: só agora o componente DeadPhone aceita interação.
            if (phoneObject != null)
            {
                DeadPhone phone = FindInSelfOrChildren<DeadPhone>(phoneObject);
                if (phone != null)
                {
                    phone.Arm(OnPhonePickedUp);
                    phoneArmed = true;
                }
                else
                {
                    Debug.LogError("[Act4Director] phoneObject sem componente DeadPhone; o celular não ficará interativo.", this);
                }
            }
            else
            {
                Debug.LogWarning("[Act4Director] phoneObject não atribuído; o Beat 4 não tem celular para pegar.", this);
            }

            // O resto do beat é dirigido pela interação do player (OnPhonePickedUp).
            Debug.Log("[Act4Director] Beat 4: celular lembrado e armado, aguardando interação");
        }

        /// <summary>
        /// Chamado pelo <see cref="DeadPhone"/> quando o player interage com o
        /// celular (F). Só responde com o celular armado (após o lembrete) e uma
        /// única vez. Dá início à <see cref="PickUpPhoneRoutine"/>.
        /// </summary>
        public void OnPhonePickedUp()
        {
            if (!phoneArmed)
                return;
            phoneArmed = false; // consome: evita reentrância/duplo disparo.

            // Reusa o slot de beatRoutine: AdvanceToBeat o cancelaria de qualquer
            // forma, mas aqui a transição para o Beat 5 sai de dentro da rotina.
            RunInBeatSlot(PickUpPhoneRoutine());
        }

        /// <summary>
        /// Pega o celular: trava o player, mostra o OVERLAY de UI (tela morta) —
        /// sem mexer na câmera 3D — segura um instante, dispara o pensamento de
        /// desespero, espera ele sumir, fecha o overlay, devolve o controle e avança
        /// para o Beat 5 (RunToLandline).
        /// </summary>
        /// <summary>O celular foi para o bolso: o modelo da cabeceira some (renderers e colisores desligados) e
        /// deixa de ser interativo. Não desativa o objeto (o Ato 3 e saltos de debug ainda o referenciam).</summary>
        private void PocketWorldPhone()
        {
            if (phoneObject == null) return;
            var phone = FindInSelfOrChildren<DeadPhone>(phoneObject);
            if (phone != null) phone.Disarm();
            foreach (var r in phoneObject.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in phoneObject.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        private IEnumerator PickUpPhoneRoutine()
        {
            // CanMove==false já trava também o olhar (HandleLook dá early-return),
            // então não há CanLook separado a desligar — mesmo padrão dos outros beats.
            playerController.CanMove = false;

            if (batteryCutscene != null)
            {
                // A tela do celular: toca, aperta o botão lateral, a bateria vazia... e o desespero.
                batteryCutscene.gameObject.SetActive(true);
                yield return batteryCutscene.PlayDeadBattery();
                ShowThought(deadPhoneThought);
                yield return null;
                yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);
                // Guarda o celular no bolso (não volta para a cabeceira): o aparelho desce para fora da tela
                // com o farfalhar da roupa, e o modelo da mesa some.
                yield return batteryCutscene.PocketAway(pocketPhoneSound);
                batteryCutscene.gameObject.SetActive(false);
                PocketWorldPhone();
                playerController.CanMove = true;
                AdvanceToBeat(Act4Beat.RunToLandline);
                yield break;
            }

            if (deadPhoneOverlay != null)
                deadPhoneOverlay.SetActive(true);

            // Pequena pausa "olhando" o celular antes do baque — ela toca a tela, e nada.
            if (deadPhoneTapSounds != null && deadPhoneTapSounds.Length > 0 && sfxAudioSource != null)
            {
                float look = Mathf.Max(0f, deadPhoneLookDuration);
                for (int k = 0; k < 3; k++)
                {
                    var tap = deadPhoneTapSounds[Random.Range(0, deadPhoneTapSounds.Length)];
                    if (tap != null) sfxAudioSource.PlayOneShot(tap, 0.8f);
                    yield return new WaitForSeconds(Mathf.Max(0.25f, look / 3f));
                }
            }
            else
                yield return new WaitForSeconds(Mathf.Max(0f, deadPhoneLookDuration));

            // "Não... deixei carregando a noite toda."
            ShowThought(deadPhoneThought);
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);

            // Fecha o overlay, guarda o celular no bolso e devolve o controle.
            if (deadPhoneOverlay != null)
                deadPhoneOverlay.SetActive(false);
            if (pocketPhoneSound != null && sfxAudioSource != null) sfxAudioSource.PlayOneShot(pocketPhoneSound, 0.8f);
            PocketWorldPhone();
            playerController.CanMove = true;

            AdvanceToBeat(Act4Beat.RunToLandline);
        }

        // --- BEAT 5: Run To Landline --------------------------------------

        /// <summary>
        /// Beat 5: o celular está morto, então um pensamento redireciona o player
        /// para o telefone fixo da sala ("O telefone fixo. Na sala."). Após o
        /// pensamento sumir, ARMA o fixo (componente <see cref="Landline"/>) para
        /// aceitar interação. O player anda livre até lá; ao se APROXIMAR (entrar na
        /// <see cref="landlineApproachZone"/>), dispara uma única pontada de tensão —
        /// um som distante do antagonista (ele NÃO volta de verdade aqui, só se
        /// anuncia). O avanço para o Beat 6 é dirigido pela interação
        /// (<see cref="OnLandlinePickedUp"/>), não encadeado aqui.
        /// </summary>
        private IEnumerator BeatRunToLandline()
        {
            landlineArmed = false;
            playerController.CanMove = true;

            // Pensamento aponta pro fixo. Espera ele sumir antes de armar, para o
            // player associar o pensamento ao objeto (mesmo padrão do Beat 4).
            ShowThought(landlineReminderThought);
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);

            // Arma o fixo: só agora o componente Landline aceita interação.
            if (landlineObject != null)
            {
                Landline ll = FindInSelfOrChildren<Landline>(landlineObject);
                if (ll != null)
                {
                    ll.Arm(OnLandlinePickedUp);
                    landlineArmed = true;
                }
                else
                {
                    Debug.LogError("[Act4Director] landlineObject sem componente Landline; o fixo não ficará interativo.", this);
                }
            }
            else
            {
                Debug.LogWarning("[Act4Director] landlineObject não atribuído; o Beat 5 não tem fixo para usar.", this);
            }

            // Pontada de tensão: ao se aproximar do fixo, um som distante do
            // antagonista (passos/batida) toca uma única vez — ele está voltando.
            if (landlineApproachZone != null)
            {
                yield return new WaitUntil(() => PlayerInZone(landlineApproachZone, landlineApproachRadius));
                PlayDistantDoorSound(distantAntagonistSound);
                Debug.Log("[Act4Director] SOM 3D (porta): passos distantes do antagonista voltando");
            }
            else
            {
                Debug.LogWarning("[Act4Director] landlineApproachZone não atribuída; pulando a pontada de tensão.", this);
            }

            // O resto do beat é dirigido pela interação do player (OnLandlinePickedUp).
            Debug.Log("[Act4Director] Beat 5: fixo armado, aguardando interação");
        }

        /// <summary>
        /// Chamado pelo <see cref="Landline"/> quando o player interage com o
        /// telefone fixo (F). Só responde com o fixo armado (após o pensamento) e
        /// uma única vez. Avança para o Beat 6 (TheCall).
        /// </summary>
        public void OnLandlinePickedUp()
        {
            if (!landlineArmed)
                return;
            landlineArmed = false; // consome: evita reentrância/duplo disparo.

            AdvanceToBeat(Act4Beat.TheCall);
        }

        // --- BEAT 6: The Call ---------------------------------------------

        /// <summary>
        /// Beat 6: a ligação. Trava o player ("ao telefone", parado) e roda o
        /// diálogo da emergência — um único ThoughtData multi-linha
        /// (<see cref="callDialogueThought"/>) cujas falas o ThoughtSystem encadeia
        /// com fade e lineGap; o ritmo lento/tenso vem das durations das linhas (não
        /// há lógica de ritmo aqui). Após a última fala ("está—"), a linha cai:
        /// toca <see cref="deadLineSound"/> e segura <see cref="deadLineSilence"/> de
        /// silêncio antes de devolver o controle e avançar para o Beat 7. A FSM do
        /// antagonista NÃO é reativada aqui (isso é o FinalHiding).
        /// </summary>
        private IEnumerator BeatTheCall()
        {
            // Trava o player: ele está ao telefone, parado (CanMove==false também
            // trava o olhar, mesmo padrão dos outros beats — sem CanLook separado).
            playerController.CanMove = false;

            // Disca e chama, no fone. Depois a atendente fala baixinho (abafada) por baixo das legendas.
            if (phoneLineSource == null)
            {
                phoneLineSource = gameObject.AddComponent<AudioSource>();
                phoneLineSource.playOnAwake = false; phoneLineSource.spatialBlend = 0f;
            }
            if (phoneDialSound != null)
            {
                phoneLineSource.loop = false; phoneLineSource.clip = phoneDialSound; phoneLineSource.volume = phoneLineVolume;
                phoneLineSource.Play();
                yield return new WaitForSeconds(phoneDialSound.length);
            }
            if (operatorMurmurSound != null)
            {
                phoneLineSource.loop = true; phoneLineSource.clip = operatorMurmurSound; phoneLineSource.volume = operatorMurmurVolume;
                phoneLineSource.Play();
            }

            // Roda o diálogo (ThoughtData multi-linha). Espera 1 frame pra garantir
            // que o runner do ThoughtSystem iniciou, depois aguarda o diálogo INTEIRO
            // terminar (todas as falas encadeadas) antes da linha cair.
            ShowThought(callDialogueThought);
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);

            // A linha cai: silêncio súbito + som de linha morta.
            if (phoneLineSource != null) phoneLineSource.Stop();
            PlaySoundFaded(deadLineSound);
            Debug.Log("[Act4Director] A linha caiu (o antagonista voltou)");

            // As luzes dos cômodos piscam erraticamente e apagam de vez (o luar fica).
            yield return FlickerAndKillLights();

            // Pequeno silêncio tenso antes de avançar.
            yield return new WaitForSeconds(Mathf.Max(0f, deadLineSilence));

            // Devolve o controle (o player vai precisar correr/se esconder no Beat 7).
            playerController.CanMove = true;

            AdvanceToBeat(Act4Beat.FinalHiding);
        }

        /// <summary>
        /// Efeito de "queda de energia" após o telefonema: as <see cref="roomLights"/>
        /// (luzes dos cômodos) piscam erraticamente — a cada passo, cada luz recebe um
        /// estado aleatório (on/off) e o intervalo até o próximo passo varia entre
        /// <see cref="flickerMinInterval"/> e <see cref="flickerMaxInterval"/>, dando um
        /// piscar orgânico/irregular — e depois APAGAM de vez (enabled=false),
        /// permanentemente (não são religadas no resto do Ato 4). As luzes do luar NÃO
        /// entram no array, então permanecem acesas. Seguro com o array vazio/nulo.
        /// </summary>
        private IEnumerator FlickerAndKillLights()
        {
            if (roomLights == null || roomLights.Length == 0)
                yield break;

            // Piscar errático: cada luz pisca de forma independente a cada passo.
            for (int i = 0; i < flickerCount; i++)
            {
                foreach (Light l in roomLights)
                {
                    if (l != null)
                        l.enabled = Random.value > 0.5f;
                }
                yield return new WaitForSeconds(Random.Range(flickerMinInterval, flickerMaxInterval));
            }

            // Apaga de vez: todas desligadas, permanente.
            foreach (Light l in roomLights)
            {
                if (l != null)
                    l.enabled = false;
            }

            // Corta a energia dos interruptores: a partir daqui eles clicam seco e não
            // religam as luzes (o escuro do clímax não pode ser desfeito com um [F]).
            if (roomSwitches != null)
            {
                foreach (LightSwitch sw in roomSwitches)
                    if (sw != null)
                        sw.Powered = false;
            }

            // Som do "baque" da energia caindo, no instante exato do apagar. Toca no
            // sfxAudioSource (volume fixo), e NÃO no audioSource principal: este tem o
            // volume dirigido pelo fade do deadLineSound ainda em andamento, e um
            // PlayOneShot ali sairia escalado por esse volume (fraco/inconsistente).
            // Em sources separados os dois sons se sobrepõem sem disputar volume.
            if (sfxAudioSource != null && lightsOutSound != null)
                sfxAudioSource.PlayOneShot(lightsOutSound);
            else
                Debug.LogWarning("[Act4Director] FlickerAndKillLights: sfxAudioSource ou lightsOutSound ausente.", this);
        }

        // --- BEAT 7: Final Hiding -----------------------------------------

        /// <summary>
        /// Beat 7 (clímax): vindo do Beat 6 (luzes apagadas, casa no escuro só com
        /// luar), um pensamento direciona o player ao banheiro e o prompt "Esconda-se"
        /// (o mesmo do Beat 3) reaparece. Há uma FOLGA FIXA de <see cref="graceBeforeHunt"/>
        /// segundos para o player se orientar no escuro ANTES de a caçada recomeçar —
        /// a FSM só volta ao FIM da folga, mesmo que o player já tenha se escondido.
        /// Encerrada a folga, o prompt some e o antagonista volta na porta da frente
        /// (<see cref="frontDoorPoint"/>) com a FSM religada (<see cref="AntagonistAI.ResumeFromDirector"/>).
        ///
        /// A caçada real (sistemas da Fase 2) governa até o player se esconder no BOX
        /// (<see cref="showerBoxSpot"/>): só ali dispara o final scriptado. Em outro
        /// esconderijo furtivo, após <see cref="wrongSpotHintDelay"/>, um pensamento
        /// (uma única vez) incentiva o box; se for visto entrando, a captura é tratada
        /// pela própria FSM (Attack → OnPlayerCaught), não aqui. No box, a FSM é
        /// suspensa (<see cref="AntagonistAI.SuspendForDirector"/>) e os passos do
        /// antagonista se aproximam scriptados (tensão máxima) antes do Beat 8 (morte).
        /// </summary>
        private IEnumerator BeatFinalHiding()
        {
            playerController.CanMove = true;

            // Microfone: arma no começo do beat (só escuta quando ela estiver escondida).
            micAlerted = false;
            caughtThisAttempt = false;
            SetMicArmed(useMicrophoneInFinalHiding);

            // 1. Direciona ao banheiro. Espera o pensamento sumir antes do prompt.
            ShowThought(hideInBathroomThought);
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);

            // 2. Prompt "Esconda-se" reaparece (reutiliza o do Beat 3).
            if (hidePrompt != null)
                hidePrompt.SetActive(true);

            // 3. Folga FIXA: o player se orienta/esconde no escuro antes da caçada.
            //    Espera fixa de propósito — a FSM só liga ao fim dos graceBeforeHunt.
            yield return new WaitForSeconds(Mathf.Max(0f, graceBeforeHunt));

            // 4. Fim da folga: esconde o prompt e o antagonista VOLTA caçando.
            if (hidePrompt != null)
                hidePrompt.SetActive(false);

            if (antagonist != null)
            {
                // Reposiciona ANTES de ativar (mesmo padrão do Beat 3).
                if (frontDoorPoint != null)
                    antagonist.transform.position = frontDoorPoint.position;
                else
                    Debug.LogWarning("[Act4Director] frontDoorPoint não atribuído; antagonista volta na posição atual.", this);

                antagonist.SetActive(true);

                if (antagonistAI == null)
                    antagonistAI = FindInSelfOrChildren<AntagonistAI>(antagonist);

                if (antagonistAI != null)
                {
                    antagonistAI.ResumeFromDirector(); // religa a FSM suspensa no Beat 4.
                    SubscribeCaught(antagonistAI);
                }
                else
                    Debug.LogWarning("[Act4Director] AntagonistAI não encontrado; a caçada final não terá FSM.", this);
            }
            else
            {
                Debug.LogWarning("[Act4Director] antagonist não atribuído; a caçada final não será iniciada.", this);
            }

            // 5-7 em laço: se o killer OUVIR o microfone durante a pausa no box, a FSM volta
            // e a caçada recomeça daqui (o box deixa de ser seguro até ele voltar a patrulhar).
            while (true)
            {
                yield return HuntUntilSafeInBox();

                // 6. FINAL SCRIPTADO: player no box. Suspende a FSM para a aproximação
                //    roteirizada — ela NÃO pode disputar o agente nem matar aqui (a morte
                //    é o Beat 8).
                if (antagonistAI != null)
                    antagonistAI.SuspendForDirector();

                // 7. Tensão máxima: o player, escondido e imóvel no box, espera no escuro.
                //    Os passos do killer NÃO soam aqui — por design, os passos só são
                //    ouvidos quando ele VAI EMBORA do apartamento (Beat 8). Esta é uma
                //    pausa de pavor SILENCIOSA antes da morte; sua duração reaproveita
                //    finalHideSeconds (antes approachSteps × approachStepInterval = 5,4 s).
                //    É AQUI que o microfone mais pesa: qualquer barulho e ele volta.
                float pause = Mathf.Max(0f, finalHideSeconds);
                Debug.Log($"[Act4Director] No box: aguentar {pause:0.#} s em silêncio.", this);
                for (float t = 0f; t < pause && !micAlerted; t += Time.deltaTime)
                    yield return null;

                if (!micAlerted)
                    break;
            }

            // 8. Pico -> morte (Beat 8).
            AdvanceToBeat(Act4Beat.Death);
        }

        /// <summary>
        /// Passo 5 do Beat 7: a caçada real (FSM) roda até o player estar escondido no BOX
        /// sem o killer em alerta pelo microfone. Em outro spot furtivo, incentiva o box (uma
        /// vez). A captura (spot comprometido, barulho no microfone ou a céu aberto) é da FSM
        /// + <see cref="OnAntagonistCaughtPlayer"/> — não duplicar aqui.
        /// </summary>
        private IEnumerator HuntUntilSafeInBox()
        {
            float wrongSpotTimer = 0f;
            bool hintShown = false;

            while (true)
            {
                // O alerta do microfone acaba quando a FSM desiste e volta a patrulhar.
                if (micAlerted && antagonistAI != null && antagonistAI.enabled &&
                    antagonistAI.CurrentState == AntagonistAI.AIState.Patrol)
                    micAlerted = false;

                bool hidden = PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden;

                if (hidden && !caughtThisAttempt)
                {
                    if (PlayerHiding.Instance.CurrentHideSpot == showerBoxSpot)
                    {
                        if (!micAlerted && !PlayerHiding.Instance.IsTransitioning)
                            yield break;
                        yield return null;
                        continue;
                    }

                    // Spot errado: após o atraso, incentiva o box (uma única vez).
                    wrongSpotTimer += Time.deltaTime;
                    if (!hintShown && wrongSpotTimer >= wrongSpotHintDelay)
                    {
                        ShowThought(wrongHideSpotThought);
                        hintShown = true;
                    }
                }
                else
                {
                    // Saiu/não está escondido: zera para reavaliar no próximo esconderijo.
                    wrongSpotTimer = 0f;
                    hintShown = false;
                }

                yield return null;
            }
        }

        // --- Clima ----------------------------------------------------------

        private void EnsureRain()
        {
            if (rain == null)
                rain = FindFirstObjectByType<RainController>(FindObjectsInactive.Include);
            if (rain == null)
            {
                Debug.LogWarning("[Act4Director] RainController não encontrado — rode Tools/The Delivery/Chuva do Ato 4.", this);
                return;
            }
            if (!rain.gameObject.activeSelf)
                rain.gameObject.SetActive(true);
            // Vindo do Ato 3 (ela acorda no meio da noite) a chuva já está caindo: sem fade.
            rain.SetRaining(true, instant: CurrentBeat == Act4Beat.None);
        }

        // --- Beat 7: microfone e captura ----------------------------------

        private static void SetMicArmed(bool armed)
        {
            if (MicrophoneNoiseSensor.Instance != null)
                MicrophoneNoiseSensor.Instance.SetArmed(armed);
            else if (armed)
                Debug.LogWarning("[Act4Director] MicrophoneNoiseSensor não encontrado no Player — rode Tools/The Delivery/Microfone no Esconderijo.");
        }

        /// <summary>
        /// Barulho crítico no microfone durante o Beat 7. Com a FSM LIGADA ela mesma reage
        /// (AntagonistAI assina o evento); aqui só marcamos o alerta. Com a FSM SUSPENSA
        /// (pausa silenciosa no box) quem religa o killer e o manda ao esconderijo é o diretor.
        /// </summary>
        private void OnMicCriticalNoise(HideSpot spot, Vector3 origin)
        {
            if (CurrentBeat != Act4Beat.FinalHiding || caughtThisAttempt)
                return;

            micAlerted = true;

            if (antagonistAI != null && !antagonistAI.enabled)
            {
                Debug.Log("[Act4Director] Barulho no box durante a pausa — o killer volta para abrir.", this);
                if (antagonist != null && !antagonist.activeSelf)
                    antagonist.SetActive(true);
                antagonistAI.ResumeFromDirector();
                antagonistAI.OnPlayerHeardWhileHiding(spot);
            }
        }

        private void SubscribeCaught(AntagonistAI ai)
        {
            UnsubscribeCaught();
            subscribedAntagonist = ai;
            ai.PlayerCaught += OnAntagonistCaughtPlayer;
        }

        private void UnsubscribeCaught()
        {
            if (subscribedAntagonist != null)
                subscribedAntagonist.PlayerCaught -= OnAntagonistCaughtPlayer;
            subscribedAntagonist = null;
        }

        private void OnAntagonistCaughtPlayer(HideSpot fromHideSpot)
        {
            if (CurrentBeat != Act4Beat.FinalHiding || caughtThisAttempt)
                return;

            // Com a tela de morte na cena (prefab GameOver), a captura é GAME OVER — quem trata é
            // o KillerCapture + GameOverManager. O reinício do Beat 7 abaixo fica só como reserva
            // para uma cena sem Game Over.
            if (GameOverManager.Instance != null)
            {
                caughtThisAttempt = true;
                SetMicArmed(false);
                return;
            }

            caughtThisAttempt = true;
            if (caughtRetryRoutine != null)
                StopCoroutine(caughtRetryRoutine);
            caughtRetryRoutine = StartCoroutine(CaughtRetryRoutine(fromHideSpot));
        }

        /// <summary>
        /// Pega no Beat 7: espera o "abre e puxa" (<see cref="HideSpotPullOut"/>) terminar,
        /// corta para preto, limpa o estado (player solto, killer fora de cena) e recomeça o
        /// Beat 7 — checkpoint do clímax, sem refazer o ato inteiro.
        /// </summary>
        private IEnumerator CaughtRetryRoutine(HideSpot fromHideSpot)
        {
            SetMicArmed(false);

            HideSpotPullOut pullOut = antagonist != null ? FindInSelfOrChildren<HideSpotPullOut>(antagonist) : null;
            yield return null; // o PullOut liga o IsPlaying no mesmo evento
            if (fromHideSpot != null && pullOut != null)
                yield return new WaitUntil(() => !pullOut.IsPlaying);
            else
                yield return new WaitForSeconds(0.5f);

            // Corte seco para o preto.
            if (blackScreen != null)
            {
                blackScreen.alpha = 1f;
                blackScreen.blocksRaycasts = true;
            }
            yield return new WaitForSeconds(caughtBlackHold);

            // Limpa atrás do preto.
            if (PlayerHiding.Instance != null)
                PlayerHiding.Instance.ForceRelease();
            if (antagonistAI != null)
                antagonistAI.SuspendForDirector();
            if (antagonist != null)
                antagonist.SetActive(false);

            if (finalHidingRetryPoint != null && playerController != null)
            {
                bool ccOn = characterController != null && characterController.enabled;
                if (characterController != null) characterController.enabled = false;
                playerController.transform.SetPositionAndRotation(finalHidingRetryPoint.position, finalHidingRetryPoint.rotation);
                if (characterController != null) characterController.enabled = ccOn;
            }

            Debug.Log("[Act4Director] Pega no Beat 7 — recomeçando o Beat 7.", this);
            caughtRetryRoutine = null;
            AdvanceToBeat(Act4Beat.FinalHiding);

            yield return FadeBlackScreen(1f, 0f, retryFadeIn);
            if (blackScreen != null)
                blackScreen.blocksRaycasts = false;
        }

        // --- BEAT 8: Death ------------------------------------------------

        /// <summary>
        /// Beat 8 (a morte — dupla reviravolta trágica, violência mínima). Vindo do
        /// Beat 7 com o player ESCONDIDO no box e a FSM suspensa: os passos do killer
        /// se AFASTAM (falso alívio — ele "vai embora"), seguidos de um silêncio. As
        /// sirenes de polícia entram ao fundo (a ajuda do telefonema chegou — esperança)
        /// e PERMANECEM tocando, conectando com o epílogo. Um pensamento
        /// (<see cref="heLeftThought"/>) incentiva o player a sair; ele sai do box
        /// manualmente (F → <see cref="PlayerHiding.ExitHideSpot"/>, que devolve CanMove)
        /// e anda livre rumo à sala. Ao entrar na <see cref="ambushZone"/> do corredor,
        /// a emboscada dispara: uma batida na cabeça (só som, sem gore), tela preta
        /// súbita e um blecaute sustentado antes do Beat 9. A FSM NÃO é reativada — a
        /// morte é inteiramente scriptada; o killer nunca foi embora, só esperou.
        /// </summary>
        private IEnumerator BeatDeath()
        {
            // 1. O killer "vai embora": passos se afastando (falso alívio).
            for (int i = 0; i < leavingSteps; i++)
            {
                PlayStep(footstepsLeavingSequence != null && footstepsLeavingSequence.Length > 0
                    ? footstepsLeavingSequence[Mathf.Min(i, footstepsLeavingSequence.Length - 1)]
                    : footstepsLeavingSound);
                Debug.Log($"[Act4Director] Passos se afastando {i + 1}/{leavingSteps} (falso alívio)");
                yield return new WaitForSeconds(Mathf.Max(0f, leavingStepInterval));
            }

            // Espera o ÚLTIMO passo terminar de SOAR: o loop acima só aguarda o
            // intervalo ENTRE passos, não o fim do clip do último — sem isso, o áudio
            // do passo final ainda estaria tocando quando a sirene/pensamento entrassem.
            // A sirene e o "Ele foi embora" só podem disparar DEPOIS que os passos
            // realmente acabaram E o killer saiu (senão o falso alívio se sobrepõe ao
            // som da saída).
            yield return new WaitWhile(() => sfxAudioSource != null && sfxAudioSource.isPlaying);

            // O antagonista SOME de cena: terminou de sair do apartamento. A partir
            // daqui ele NÃO pode mais ser visto dentro do apê. A FSM foi suspensa no
            // Beat 7 (enabled=false), mas o GameObject seguia ATIVO e ficaria congelado
            // e VISÍVEL (sintoma: o player o via ao sair do box rumo ao corredor). A
            // emboscada final é 100% scriptada (só som), então o GameObject não precisa
            // estar ativo — narrativamente ele "saiu", mas na verdade espera a porrada.
            if (antagonist != null)
                antagonist.SetActive(false);

            // As viaturas PARTEM rumo à vaga em paralelo, enquanto o player tem o
            // respiro de alívio. A SIRENE entra já na aproximação (passo 3); as LUZES
            // de varredura na janela só quando elas estacionam (passo 3b). Vazio: pula
            // o trajeto (viaturas estáticas), sirene e luzes acendem em seguida.
            StartPoliceCarsDriving();

            // As sirenes DAS VIATURAS já vêm ACESAS na aproximação: o giroflex pisca
            // enquanto elas chegam. A luz da JANELA (ParkedSiren) NÃO — essa só acende ao
            // estacionar (passo 3b). Só luzes; o áudio da sirene entra no passo 3.
            StartSirenEffects(sirenEffects);

            // 2. Pausa de alívio (silêncio real - "ele foi?"), já sem passos tocando.
            yield return new WaitForSeconds(Mathf.Max(0f, reliefPause));

            // 3. A SIRENE entra JÁ na aproximação: você OUVE a polícia CHEGANDO,
            //    enquanto as viaturas ainda percorrem o trajeto — não só quando param.
            //    Loop com CROSSFADE (StartSirenLoop): duas instâncias se revezam
            //    sobrepondo o fim de uma no início da próxima, para um loop contínuo e
            //    natural (sem o "buraco" do loop simples). Permanece tocando até o epílogo.
            StartSirenLoop(policeSirenSound);
            Debug.Log("[Act4Director] Sirenes de polícia se aproximando (loop com crossfade)");

            // 3b. Espera as viaturas ESTACIONAREM (com timeout de segurança). As sirenes
            //     das viaturas já estão acesas desde a aproximação; aqui só falta a luz
            //     da JANELA (ParkedSiren), que passa a varrer o apê agora que a viatura
            //     chegou lá fora. Sem viaturas atribuídas, retorna na hora.
            yield return WaitPoliceCarsParked();

            // Ao estacionar: acende as luzes de estacionamento (a da janela / ParkedSiren).
            StartSirenEffects(parkedSirenEffects);

            // 4. Pensamento incentiva sair.
            ShowThought(heLeftThought);
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);

            // 5. Libera a saída. O player está escondido no box: ele sai MANUALMENTE
            //    com F (PlayerHiding.Update → ExitHideSpot, que ao final devolve
            //    CanMove=true). NÃO forço CanMove aqui enquanto ele está escondido —
            //    isso faria o PlayerController disputar a câmera com o PlayerHiding
            //    durante o hide. Só forço quando ele NÃO está escondido (ex.: salto
            //    de debug direto pro Beat 8), e então espero ele de fato sair do box.
            if (PlayerHiding.Instance == null || !PlayerHiding.Instance.IsHidden)
                playerController.CanMove = true;
            else
                yield return new WaitUntil(() => PlayerHiding.Instance == null || !PlayerHiding.Instance.IsHidden);

            // 6. Espera o player entrar na zona de emboscada (corredor indo pra sala).
            //    Como ele acabou de sair do box, só chega aqui ao andar até o corredor.
            if (ambushZone != null)
                yield return new WaitUntil(() => PlayerInZone(ambushZone, ambushRadius));
            else
                Debug.LogWarning("[Act4Director] ambushZone não atribuída; a emboscada dispara imediatamente.", this);

            // 7. A PORRADA: trava o player, som da batida. Toca no sfxAudioSource
            //    (volume FIXO), e NÃO via PlaySound (audioSource principal): o volume
            //    do audioSource ficou em 0 após o fade out do deadLineSound (Beat 6) e
            //    não é mais reerguido aqui (a sirene migrou para sources próprios), então
            //    um PlayOneShot ali sairia MUDO. Mesmo canal/razão do "baque" das luzes.
            playerController.CanMove = false;
            // As luzes do giroflex CONTINUAM batendo nas janelas com ela caída (pedido do usuário, 2026-11-26):
            // só apagam junto com a sirene, no apagão final (depois do StopSirenLoop do groggy).


            if (headHitSound != null)
                JumpscareAudio.Play(headHitSound, 1f, 0.1f, 1.6f, 3.5f); // abaixa sirene/chuva: o golpe na frente de tudo
            else
                Debug.LogWarning("[Act4Director] PORRADA: sfxAudioSource ou headHitSound ausente; sem som da batida.", this);
            Debug.Log("[Act4Director] PORRADA - player cai inconsciente");
            SetInteraction(false);   // nocauteada: nada de sentar no sofá, acender luz etc.

            // Visão turva (blur + vinheta) E queda da câmera ao chão acontecem JUNTAS:
            // o blur sobe em paralelo enquanto a câmera tomba e desce até o piso (o
            // protagonista desabando). Null-safe: sem volume, o blur é pulado e a
            // porrada continua só com a queda + som + preto.
            StartCoroutine(BlurVisionOnImpact());
            yield return CollapseCameraToFloor();

            if (killerStandsOver) StartCoroutine(KillerStandsOver());
            // 8. Caída, a visão turva: o killer vem e fica PARADO na frente dela. O balanço do groggy continua por
            //    baixo de tudo até o olho fechar.
            StartCoroutine(GroggyOnFloor(groggyOnFloorDuration + 12f));
            yield return new WaitForSeconds(Mathf.Max(0f, groggyOnFloorDuration));
            for (float w = 0f; killerStandsOver && !killerArrived && w < 10f; w += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(1.5f);                          // ele ali, parado, olhando para ela

            // 9. Ela luta para manter os olhos abertos e eles fecham de vez; a sirene some junto.
            StartCoroutine(StopSirenLoop());
            yield return EyesClose();
            StopSirenEffects(sirenEffects);
            StopSirenEffects(parkedSirenEffects);

            // 10. Olho fechado = tela preta (as pálpebras saem, o preto fica para o corte).
            if (blackScreen != null) { blackScreen.alpha = 1f; blackScreen.blocksRaycasts = true; }
            SetLids(0f);

            // 10b. O sequestro, só pelo som: no preto, o corpo dela sendo arrastado. Toca num objeto que sobrevive à
            //      troca de cena e se apaga sozinho já no navio — a transição não corta o som (2026-11-30).
            //      Ela apagou: o coração disparado (ProximityHeartbeat, com o killer em cima dela) não faz mais sentido e
            //      cobria o arrasto — o killer e a sombra saem de cena, e o batimento para.
            if (antagonist != null) antagonist.SetActive(false);
            if (shadowFigure != null) shadowFigure.SetActive(false);
            if (kidnapDragSound != null)
                TransitionAudio.Play(kidnapDragSound, kidnapDragVolume, kidnapDragDelay, 2600f, 1.5f);

            // Segura a tela preta um tempo (inconsciente), agora em silêncio (a sirene
            // já se encerrou antes do apagão).
            yield return new WaitForSeconds(Mathf.Max(0f, blackoutDuration));

            // 11. O jogo NÃO termina aqui: Clear foi levada, e a história continua na
            //     cena Escape. O fade do GameManager escurece sobre um preto que já
            //     está de pé, então a troca é invisível. O Beat 9 (epílogo + título)
            //     saiu do fluxo normal — segue acessível só por debug (tecla 9 / startBeat).
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToAct(GameAct.ActEscape, GameScene.Escape);
            }
            else
            {
                Debug.LogError("[Act4Director] GameManager.Instance nulo; impossível transicionar para a Escape.", this);
            }
        }

        // --- BEAT 9: Epilogue (ÚLTIMO beat) -------------------------------

        /// <summary>
        /// Beat 9 (desfecho, fim do Ato 4). Vindo do Beat 8 (player caído, tela já
        /// preta e sirene já encerrada): garante o preto total, confirma o silêncio da
        /// sirene (defensivo, p/ pulo de debug direto) e exibe uma sequência de frases
        /// de epílogo sobre a tela preta — fade lento e pausado, desfecho INDIRETO e de
        /// destino ambíguo — seguidas do título do jogo. Termina estático: o gameplay
        /// NÃO volta. Usa um TextMeshProUGUI dedicado (<see cref="epilogueText"/>), e
        /// NÃO o ThoughtSystem (que é a "voz interna" do gameplay, estilo diferente).
        /// </summary>
        private IEnumerator BeatEpilogue()
        {
            playerController.CanMove = false;

            // 1. Garante o preto total. Vindo do Beat 8 a tela já está preta (vira um
            //    respiro de epilogueFadeToBlack no preto); num pulo de debug direto pro
            //    9, faz o fade de verdade a partir do alpha atual.
            float startAlpha = blackScreen != null ? blackScreen.alpha : 0f;
            if (blackScreen != null)
                blackScreen.blocksRaycasts = true;
            yield return FadeBlackScreen(startAlpha, 1f, epilogueFadeToBlack);

            // 2. Garante o silêncio da sirene. No fluxo normal o Beat 8 já a encerrou;
            //    StopSirenLoop é idempotente (cobre o pulo de debug direto pro Beat 9).
            //    NÃO usar StopSoundWithFade: aquele só afeta o audioSource 2D (sting do
            //    Beat 3), não os sources dedicados da sirene (sirenSourceA/B).
            yield return StopSirenLoop();

            // 3. Texto do epílogo começa invisível, sobre o preto.
            if (epilogueText != null)
            {
                epilogueText.gameObject.SetActive(true);
                SetTextAlpha(epilogueText, 0f);
            }
            else
            {
                Debug.LogWarning("[Act4Director] epilogueText não atribuído; o epílogo não terá texto na tela.", this);
            }

            // Respiro no preto antes da 1ª linha.
            yield return new WaitForSeconds(Mathf.Max(0f, epilogueIntroPause));

            // 4. Cada linha: fade in -> hold -> fade out. Pausa dramática extra após
            //    a linha indicada (pauseAfterLineIndex).
            if (epilogueText != null && epilogueLines != null)
            {
                for (int i = 0; i < epilogueLines.Length; i++)
                {
                    epilogueText.text = epilogueLines[i];
                    yield return FadeText(epilogueText, 0f, 1f, lineFadeIn);
                    yield return new WaitForSeconds(Mathf.Max(0f, lineHold));
                    yield return FadeText(epilogueText, 1f, 0f, lineFadeOut);

                    if (i == pauseAfterLineIndex)
                        yield return new WaitForSeconds(Mathf.Max(0f, midPause));
                }
            }

            // Respiro antes do título.
            yield return new WaitForSeconds(Mathf.Max(0f, epilogueBeforeTitlePause));

            // 5. Título final, que permanece na tela.
            if (epilogueText != null)
            {
                epilogueText.text = titleText;
                yield return FadeText(epilogueText, 0f, 1f, titleFadeIn);
            }

            // 6. Fim. Permanece estático nesta tela — o gameplay não retorna.
            Debug.Log("[Act4Director] FIM - Ato 4 completo");
        }

        /// <summary>Define o alpha (transparência) da cor de um TextMeshProUGUI.</summary>
        private static void SetTextAlpha(TextMeshProUGUI t, float a)
        {
            if (t == null)
                return;
            Color c = t.color;
            c.a = a;
            t.color = c;
        }

        /// <summary>
        /// Interpola o alpha de um TextMeshProUGUI de <paramref name="from"/> a
        /// <paramref name="to"/> ao longo de <paramref name="duration"/> segundos,
        /// garantindo o alpha final exato. Usado nos fades das linhas do epílogo.
        /// </summary>
        private IEnumerator FadeText(TextMeshProUGUI t, float from, float to, float duration)
        {
            if (t == null)
                yield break;

            if (duration <= 0f)
            {
                SetTextAlpha(t, to);
                yield break;
            }

            float elapsed = 0f;
            SetTextAlpha(t, from);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                SetTextAlpha(t, Mathf.Lerp(from, to, elapsed / duration));
                yield return null;
            }
            SetTextAlpha(t, to);
        }

        /// <summary>
        /// "Visão turva" da porrada: intensifica progressivamente o Depth of Field
        /// (desfoque) e a Vignette (escurecimento das bordas) do <see cref="postProcessVolume"/>
        /// ao longo de <see cref="blurInDuration"/>, simulando a perda de consciência
        /// antes do apagão. Usa <c>volume.profile</c> (instância de runtime), então NÃO
        /// altera o asset do profile em disco. Detecta o MODO do DoF em runtime e anima
        /// o parâmetro certo: Gaussian → reduz <c>gaussianEnd</c> (com <c>gaussianStart</c>
        /// em 0, borra tudo além de ~alvo); Bokeh → reduz <c>focusDistance</c>. Cada
        /// peça é tratada com null-check independente: se o Volume, o override de DoF ou
        /// o de Vignette faltar, apenas avisa e segue (a porrada nunca trava por isso).
        /// </summary>
        private IEnumerator BlurVisionOnImpact()
        {
            if (postProcessVolume == null)
            {
                Debug.LogWarning("[Act4Director] postProcessVolume não atribuído; pulando a visão turva (porrada continua só com som + preto).", this);
                yield break;
            }

            VolumeProfile profile = postProcessVolume.profile; // runtime instance: não toca no asset.

            // --- Vignette ---
            float vignetteFrom = 0f;
            Vignette vignette;
            bool hasVignette = profile.TryGet(out vignette);
            if (hasVignette)
            {
                vignette.active = true;
                vignette.intensity.overrideState = true;
                vignetteFrom = vignette.intensity.value;
            }
            else
            {
                Debug.LogWarning("[Act4Director] Volume sem override de Vignette; a vinheta da porrada não será aplicada.", this);
            }

            // --- Depth of Field (modo detectado em runtime) ---
            float dofFrom = 0f, dofTo = 0f;
            DepthOfField dof;
            DepthOfFieldMode dofMode = DepthOfFieldMode.Off;
            bool hasDof = profile.TryGet(out dof);
            if (hasDof)
            {
                dof.active = true;
                dofMode = dof.mode.value;
                switch (dofMode)
                {
                    case DepthOfFieldMode.Gaussian:
                        dof.gaussianStart.overrideState = true;
                        dof.gaussianEnd.overrideState = true;
                        dof.gaussianStart.value = 0f; // foco começa coladinho: tudo além de gaussianEnd borra.
                        dofFrom = dof.gaussianEnd.value;
                        dofTo = dofGaussianEndTarget;
                        Debug.Log($"[Act4Director] DoF detectado: Gaussian (gaussianEnd {dofFrom:0.##} -> {dofTo:0.##}).");
                        break;
                    case DepthOfFieldMode.Bokeh:
                        dof.focusDistance.overrideState = true;
                        dofFrom = dof.focusDistance.value;
                        dofTo = dofBokehFocusTarget;
                        Debug.Log($"[Act4Director] DoF detectado: Bokeh (focusDistance {dofFrom:0.##} -> {dofTo:0.##}).");
                        break;
                    default:
                        Debug.LogWarning("[Act4Director] DoF com Mode = Off; defina Gaussian ou Bokeh no profile para a visão turva borrar.", this);
                        break;
                }
            }
            else
            {
                Debug.LogWarning("[Act4Director] Volume sem override de Depth of Field; o desfoque da porrada não será aplicado.", this);
            }

            bool animateDof = hasDof && dofMode != DepthOfFieldMode.Off;

            // --- Ramp suave (SmoothStep) até os alvos ---
            float dur = Mathf.Max(0.0001f, blurInDuration);
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / dur);

                if (hasVignette)
                    vignette.intensity.value = Mathf.Lerp(vignetteFrom, vignetteTargetIntensity, t);

                if (animateDof)
                    SetDofBlur(dof, dofMode, Mathf.Lerp(dofFrom, dofTo, t));

                yield return null;
            }

            // Garante os alvos exatos no fim.
            if (hasVignette)
                vignette.intensity.value = vignetteTargetIntensity;
            if (animateDof)
                SetDofBlur(dof, dofMode, dofTo);
        }

        /// <summary>
        /// Queda da câmera ao chão após a porrada: a câmera TOMBA lateralmente (roll)
        /// e DESCE da altura dos olhos em pé até <see cref="collapseFloorHeight"/> ao
        /// longo de <see cref="collapseDuration"/>, simulando o protagonista desabando
        /// no piso. Roda com CanMove==false, então o PlayerController não disputa a
        /// câmera (Update dá early-return antes de HandleLook — mesmo mecanismo das
        /// outras cutscenes). Anima a localPosition/localRotation do CameraHolder
        /// direto, preservando o yaw atual e aplicando pitch/roll de "cabeça no chão".
        /// Null-safe: sem CameraHolder, apenas avisa e segue.
        /// </summary>
        private IEnumerator CollapseCameraToFloor()
        {
            // Queda em 3 tempos (refeita em 2026-11-26: a versão antiga deslizava 1,5 s numa curva suave, sem peso):
            //  1. o GOLPE: a cabeça é jogada para a frente, tremor forte e um piscar de consciência (tela escurece e volta);
            //  2. os JOELHOS cedem: a altura cai até a metade, acelerando, com o corpo tombando de lado;
            //  3. o corpo DESPENCA: acelera até o chão, bate (som do corpo no piso), dá um quique curto e treme de novo.
            Transform cam = playerController.CameraHolder;
            if (cam == null)
            {
                Debug.LogWarning("[Act4Director] CameraHolder nulo; pulando a queda da câmera.", this);
                yield break;
            }

            Vector3 p0 = cam.localPosition;
            Vector3 e0 = cam.localRotation.eulerAngles;
            float yaw = e0.y, pitch0 = Mathf.DeltaAngle(0f, e0.x), roll0 = Mathf.DeltaAngle(0f, e0.z);
            float floorY = collapseFloorHeight;
            float kneeY = Mathf.Lerp(floorY, p0.y, 0.55f);

            float shake = 0f;                       // amplitude atual do tremor (graus), decai sozinha
            float seed = Random.value * 100f;
            void Apply(float y, float fwd, float pitch, float roll)
            {
                float t = Time.time * 38f + seed;
                float sx = (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f * shake;
                float sz = (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * shake;
                cam.localPosition = new Vector3(p0.x, y, p0.z + fwd);
                cam.localRotation = Quaternion.Euler(pitch + sx, yaw, roll + sz);
            }
            IEnumerator Phase(float dur, System.Action<float> step)
            {
                float el = 0f;
                while (el < dur)
                {
                    el += Time.deltaTime;
                    shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 9f);
                    step(Mathf.Clamp01(el / dur));
                    yield return null;
                }
            }

            // 1. O golpe: tranco para a frente/baixo, tremor forte e um piscar de tela preta.
            shake = 8f;
            if (blackScreen != null) StartCoroutine(ImpactBlink());
            StartCoroutine(FovPunch());
            float hitPitch = pitch0 + 34f, hitRoll = roll0 + 14f;
            yield return Phase(0.06f, k => Apply(p0.y - 0.09f * k, 0.14f * k, Mathf.Lerp(pitch0, hitPitch, k), Mathf.Lerp(roll0, hitRoll, k)));
            yield return Phase(0.22f, k => Apply(p0.y - 0.09f, 0.14f * (1f - k * 0.5f), Mathf.Lerp(hitPitch, hitPitch - 9f, k), hitRoll));

            // 2. Os joelhos cedem: cai até a altura dos joelhos acelerando; o corpo começa a tombar.
            float buckPitch = hitPitch - 4f, buckRoll = hitRoll + 16f;
            yield return Phase(0.42f, k =>
            {
                float a = k * k;                    // acelera (sem perna para segurar)
                Apply(Mathf.Lerp(p0.y - 0.09f, kneeY, a), 0.07f, Mathf.Lerp(hitPitch - 9f, buckPitch, k), Mathf.Lerp(hitRoll, buckRoll, a));
            });

            // 3. Despenca até o chão: queda livre e o tombo de lado.
            yield return Phase(0.3f, k =>
            {
                float a = k * k;
                Apply(Mathf.Lerp(kneeY, floorY, a), 0.045f, Mathf.Lerp(buckPitch, collapsePitch, a), Mathf.Lerp(buckRoll, collapseRoll, a));
            });

            // Batida no chão: som do corpo, tremor e um quique curto da cabeça.
            if (bodyFallSound != null)
            {
                // fonte PRÓPRIA, criada agora: o abaixamento do golpe (JumpscareAudio) não a pega, e o baque soa inteiro
                var fallGo = new GameObject("BodyFallSfx");
                var fallSrc = fallGo.AddComponent<AudioSource>();
                fallSrc.spatialBlend = 0f; fallSrc.priority = 0; fallSrc.PlayOneShot(bodyFallSound, 1f);
                Destroy(fallGo, bodyFallSound.length + 0.2f);
            }
            shake = 3.2f;
            yield return Phase(0.1f, k => Apply(floorY + 0.05f * Mathf.Sin(k * Mathf.PI * 0.5f), 0.045f, collapsePitch - 3f * k, collapseRoll + 3f * k));
            yield return Phase(0.22f, k => Apply(floorY + 0.05f * (1f - k), 0.045f, collapsePitch - 3f * (1f - k), collapseRoll + 3f * (1f - k)));
            yield return Phase(0.35f, k => Apply(floorY, 0.045f, collapsePitch, collapseRoll));

            shake = 0f;
            cam.localPosition = new Vector3(p0.x, floorY, p0.z + 0.045f);
            cam.localRotation = Quaternion.Euler(collapsePitch, yaw, collapseRoll);
        }

        /// <summary>
        /// Ela caída, a visão turva: o killer entra no quadro andando devagar e para de pé na frente dela, olhando para
        /// baixo. Uma luz fraca atrás dele (no corredor) o deixa em contraluz e estica a sombra dele sobre ela. Usa o
        /// modelo do vulto do Beat 3 (só animação, sem IA).
        /// </summary>
        private IEnumerator KillerStandsOver()
        {
            killerArrived = false;
            yield return new WaitForSeconds(Mathf.Max(0f, killerOverDelay));
            if (shadowFigure == null) yield break;
            Transform body = playerController.transform;
            Vector3 fwd = body.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 floor = body.position;
            Vector3 stop = floor + fwd * killerOverDistance + right * 0.15f;
            if (UnityEngine.AI.NavMesh.SamplePosition(stop, out var hs, 1f, UnityEngine.AI.NavMesh.AllAreas)) stop = hs.position;

            // Ele vem de FORA do apartamento (corredor do prédio), abre a porta da frente, entra e atravessa a sala até
            // ela. Começa atrás da porta FECHADA: o jogador nunca o vê surgir.
            Door aptDoor = null;
            foreach (var dd in FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (dd.name == "ApartmentDoor") { aptDoor = dd; break; }
            Vector3 doorC = aptDoor != null ? DoorCenter(aptDoor) : (frontDoorPoint != null ? frontDoorPoint.position : stop + fwd * 3.5f);
            Vector3 normal = aptDoor != null ? aptDoor.transform.forward : fwd; normal.y = 0f; normal.Normalize();
            var corridor = GameObject.Find("BuildingCorridor");
            Vector3 corridorRef = corridor != null ? corridor.transform.position : doorC + normal;
            Vector3 outDir = Vector3.Dot(corridorRef - doorC, normal) >= 0f ? normal : -normal;   // para fora (corredor)
            Vector3 Snap(Vector3 v, float r) => UnityEngine.AI.NavMesh.SamplePosition(v, out var h, r, UnityEngine.AI.NavMesh.AllAreas) ? h.position : v;
            Vector3 origin = Snap(doorC + outDir * 3.2f, 2f);
            Vector3 outside = Snap(doorC + outDir * 0.75f, 1f);
            Vector3 inside = Snap(doorC - outDir * 0.85f, 1f);

            // a porta tem de estar FECHADA (se estiver aberta e ela não a enxergar, fecha sem animação)
            if (aptDoor != null && aptDoor.IsOpen && !SeenByCamera(doorC)) aptDoor.SetOpenInstant(false);

            EnsureShadowIsScriptedOnly();
            shadowFigure.transform.position = origin;
            FaceTowards(shadowFigure.transform, outside);
            shadowFigure.SetActive(true);
            Debug.Log($"[Act4Director] Killer vem de fora: corredor {origin} -> porta {doorC} (aberta={aptDoor != null && aptDoor.IsOpen}) -> sala -> ela.");
            // contraluz: uma luz fraca e fria atrás do ponto onde ele vai parar, apontada para ela, com sombra
            var lightGo = new GameObject("KillerBacklight");
            var bl = lightGo.AddComponent<Light>();
            bl.type = LightType.Spot; bl.spotAngle = 70f; bl.range = 9f; bl.intensity = 0f;
            bl.color = new Color(0.62f, 0.68f, 0.85f); bl.shadows = LightShadows.Soft; bl.shadowStrength = 1f;
            Vector3 lightPos = stop + fwd * 2.4f + Vector3.up * 2.1f;
            lightGo.transform.position = lightPos;
            lightGo.transform.rotation = Quaternion.LookRotation((floor + Vector3.up * 0.2f) - lightPos);

            float speed = Mathf.Max(0.4f, shadowWalkSpeed * 0.75f);
            IEnumerator WalkTo(Vector3 target)
            {
                SetShadowWalking(true);
                while ((shadowFigure.transform.position - target).sqrMagnitude > 0.02f * 0.02f)
                {
                    Vector3 d = target - shadowFigure.transform.position; d.y = 0f;
                    if (d.sqrMagnitude > 0.0001f)
                        shadowFigure.transform.rotation = Quaternion.Slerp(shadowFigure.transform.rotation, Quaternion.LookRotation(d), 6f * Time.deltaTime);
                    shadowFigure.transform.position = Vector3.MoveTowards(shadowFigure.transform.position, target, speed * Time.deltaTime);
                    yield return null;
                }
            }

            // 1. no corredor, até a porta
            yield return WalkTo(outside);
            // 2. para, e a porta abre (o rangido da própria porta)
            if (aptDoor != null && aptDoor.IsClosed)
            {
                SetShadowWalking(false);
                yield return new WaitForSeconds(0.6f);
                aptDoor.IsLocked = false;
                aptDoor.Open();
                for (float t = 0f; t < 2.5f && !aptDoor.IsOpen; t += Time.deltaTime) yield return null;
                yield return new WaitForSeconds(0.4f);
            }
            // 3. entra
            yield return WalkTo(inside);
            // 4. atravessa a sala pela NavMesh até a frente dela; a contraluz acende enquanto ele vem
            var path = new UnityEngine.AI.NavMeshPath();
            UnityEngine.AI.NavMesh.CalculatePath(inside, stop, UnityEngine.AI.NavMesh.AllAreas, path);
            var corners = path.corners != null && path.corners.Length >= 2 ? path.corners : new[] { inside, stop };
            for (int k = 1; k < corners.Length; k++)
            {
                var walkK = WalkTo(corners[k]);
                while (walkK.MoveNext())
                {
                    bl.intensity = Mathf.MoveTowards(bl.intensity, 3.2f, 1.2f * Time.deltaTime);
                    yield return walkK.Current;
                }
            }
            SetShadowWalking(false);
            killerArrived = true;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)              // vira de frente para ela, parado
            {
                Vector3 d = floor - shadowFigure.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.0001f)
                    shadowFigure.transform.rotation = Quaternion.Slerp(shadowFigure.transform.rotation, Quaternion.LookRotation(d), 5f * Time.deltaTime);
                bl.intensity = Mathf.MoveTowards(bl.intensity, 3.2f, 2.5f * Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>Centro da folha da porta (o pivô do Door costuma ficar na dobradiça).</summary>
        private static Vector3 DoorCenter(Door d)
        {
            var rs = d.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return d.transform.position;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return new Vector3(b.center.x, d.transform.position.y, b.center.z);
        }

        /// <summary>A câmera vê este ponto do chão (o tronco de quem estiver ali): dentro do quadro e sem parede no meio.</summary>
        private bool SeenByCamera(Vector3 floorPoint)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            foreach (float h in new[] { 0.2f, 1.0f, 1.7f })                // pés, tronco, cabeça
            {
                Vector3 p = floorPoint + Vector3.up * h;
                Vector3 vp = cam.WorldToViewportPoint(p);
                if (vp.z <= 0f || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f) continue;
                Vector3 o = cam.transform.position; Vector3 dir = p - o; float dist = dir.magnitude;
                bool blocked = false;
                foreach (var hit in Physics.RaycastAll(o, dir / dist, dist - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.IsChildOf(playerController.transform) || (shadowFigure != null && hit.transform.IsChildOf(shadowFigure.transform))) continue;
                    blocked = true; break;
                }
                if (!blocked) return true;
            }
            return false;
        }

        /// <summary>
        /// Os olhos dela fechando (pálpebras, como no pesadelo: duas faixas pretas que comem a tela de cima e de baixo,
        /// não um fade). Uma piscada pesada que reabre; outra que já não abre direito; e o fechamento final, devagar.
        /// </summary>
        private IEnumerator EyesClose()
        {
            IEnumerator Lid(float from, float to, float dur, bool falling)
            {
                for (float t = 0f; t < dur; t += Time.deltaTime)
                {
                    float u = Mathf.Clamp01(t / dur);
                    float k = falling ? 1f - (1f - u) * (1f - u) : Mathf.SmoothStep(0f, 1f, u);   // cai em estalo, sobe com esforço
                    SetLids(Mathf.Lerp(from, to, k));
                    yield return null;
                }
                SetLids(to);
            }
            yield return Lid(0f, 1f, 0.45f, true);       // piscada pesada
            yield return new WaitForSeconds(0.35f);
            yield return Lid(1f, 0f, 1.1f, false);       // reabre: ele continua ali
            yield return new WaitForSeconds(1.3f);
            yield return Lid(0f, 1f, 0.6f, true);        // de novo...
            yield return new WaitForSeconds(0.6f);
            yield return Lid(1f, 0.42f, 1.4f, false);    // ...e já não abre direito
            yield return new WaitForSeconds(1.2f);
            yield return Lid(0.42f, 1f, 2.2f, false);    // fecha de vez, devagar
            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>Altura das pálpebras: 0 = olho aberto, 1 = fechado. O Canvas é montado na primeira vez.</summary>
        private void SetLids(float closed)
        {
            closed = Mathf.Clamp01(closed);
            if (lidsCanvas == null)
            {
                if (closed <= 0f) return;
                var go = new GameObject("Act4Eyelids", typeof(Canvas));
                lidsCanvas = go.GetComponent<Canvas>();
                lidsCanvas.renderMode = RenderMode.ScreenSpaceOverlay; lidsCanvas.sortingOrder = 30000;
                RectTransform Bar(string n)
                {
                    var b = new GameObject(n, typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    b.transform.SetParent(go.transform, false);
                    var img = b.GetComponent<UnityEngine.UI.Image>(); img.color = Color.black; img.raycastTarget = false;
                    var rt = (RectTransform)b.transform; rt.offsetMin = rt.offsetMax = Vector2.zero;
                    return rt;
                }
                upperLid = Bar("UpperLid"); lowerLid = Bar("LowerLid");
            }
            lidsCanvas.gameObject.SetActive(closed > 0f);
            float half = 0.5f * closed + (closed >= 1f ? 0.02f : 0f);      // fechado: as duas se sobrepõem no meio
            upperLid.anchorMin = new Vector2(0f, 1f - half); upperLid.anchorMax = new Vector2(1f, 1f);
            lowerLid.anchorMin = new Vector2(0f, 0f); lowerLid.anchorMax = new Vector2(1f, half);
        }

        /// <summary>O apagão de meio segundo do golpe: a tela escurece de uma vez e a consciência volta, turva.</summary>
        private IEnumerator ImpactBlink()
        {
            if (blackScreen == null) yield break;
            float a0 = blackScreen.alpha;
            blackScreen.alpha = 1f;                                   // apaga de vez por um instante
            yield return new WaitForSeconds(0.12f);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) { blackScreen.alpha = Mathf.Lerp(0.85f, a0, t / 0.5f); yield return null; }
            blackScreen.alpha = a0;
        }

        /// <summary>O "soco" de zoom do golpe: o campo de visão fecha de uma vez e volta devagar.</summary>
        private IEnumerator FovPunch()
        {
            var c = Camera.main;
            if (c == null) yield break;
            float f0 = c.fieldOfView;
            c.fieldOfView = f0 - 14f;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) { c.fieldOfView = Mathf.Lerp(f0 - 14f, f0, Mathf.SmoothStep(0f, 1f, t / 0.6f)); yield return null; }
            c.fieldOfView = f0;
        }

        /// <summary>
        /// Mantém a câmera caída no chão por <paramref name="duration"/> segundos com um
        /// SWAY sutil — respiração (leve sobe/desce em Y + deriva lateral mínima) e
        /// cabeça pesada oscilando (micro pitch/roll) — para a visão turva não ficar
        /// uma imagem totalmente congelada/morta durante a longa espera groggy. Parte
        /// da pose ATUAL da câmera (a pose caída deixada por <see cref="CollapseCameraToFloor"/>)
        /// como base e aplica offsets senoidais por cima, com fases dessincronizadas
        /// para não parecer mecânico. Roda com CanMove==false (o PlayerController não
        /// disputa a câmera). Ao fim, restaura a pose-base exata. Null-safe: sem
        /// CameraHolder ou com amplitudes 0, apenas espera o tempo sem mexer na câmera.
        /// </summary>
        private IEnumerator GroggyOnFloor(float duration)
        {
            float dur = Mathf.Max(0f, duration);

            Transform cam = playerController.CameraHolder;
            if (cam == null)
            {
                yield return new WaitForSeconds(dur);
                yield break;
            }

            Vector3 basePos = cam.localPosition;
            Quaternion baseRot = cam.localRotation;

            // Fases iniciais aleatórias: posição e rotação não batem o mesmo ciclo.
            float phaseA = Random.value * Mathf.PI * 2f;
            float phaseB = Random.value * Mathf.PI * 2f;

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float w = elapsed * groggySwaySpeed;

                // Respiração: sobe/desce leve em Y; deriva lateral ainda menor e mais lenta.
                float bob = Mathf.Sin(w + phaseA) * groggySwayAmount;
                float drift = Mathf.Sin(w * 0.5f + phaseB) * groggySwayAmount * 0.5f;
                cam.localPosition = basePos + new Vector3(drift, bob, 0f);

                // Cabeça pesada: micro-oscilação de pitch e roll, ciclos diferentes.
                float pitchSway = Mathf.Sin(w * 0.7f + phaseB) * groggySwayAngle;
                float rollSway = Mathf.Sin(w + phaseA) * groggySwayAngle;
                cam.localRotation = baseRot * Quaternion.Euler(pitchSway, 0f, rollSway);

                yield return null;
            }

            // Restaura a pose-base exata antes do apagão.
            cam.localPosition = basePos;
            cam.localRotation = baseRot;
        }

        /// <summary>Aplica o valor de desfoque no parâmetro certo conforme o modo do DoF.</summary>
        private static void SetDofBlur(DepthOfField dof, DepthOfFieldMode mode, float value)
        {
            if (mode == DepthOfFieldMode.Gaussian)
                dof.gaussianEnd.value = value;
            else if (mode == DepthOfFieldMode.Bokeh)
                dof.focusDistance.value = value;
        }

        /// <summary>
        /// Virada da cutscene: gira o CORPO do player (yaw, pois é onde mora o yaw —
        /// ver <c>HandleLook</c> do PlayerController, que faz <c>transform.Rotate</c>)
        /// suavemente até encarar <see cref="lookAtCorridorTarget"/> na horizontal,
        /// enquanto nivela o pitch da câmera para 0. Roda com CanMove==false, então
        /// o PlayerController não disputa o controle da câmera. Se o alvo não estiver
        /// atribuído (ou estiver praticamente sobre o player), apenas avisa e sai sem
        /// girar — nunca trava a sequência.
        /// </summary>
        private IEnumerator TurnToFaceCorridor()
        {
            if (lookAtCorridorTarget == null)
            {
                Debug.LogWarning("[Act4Director] lookAtCorridorTarget não atribuído; pulando a virada da cutscene.", this);
                yield break;
            }

            Transform body = playerController.transform;
            Transform cam = playerController.CameraHolder;

            Vector3 dir = lookAtCorridorTarget.position - body.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
            {
                Debug.LogWarning("[Act4Director] lookAtCorridorTarget praticamente sobre o player; nada a virar.", this);
                yield break;
            }

            Quaternion fromRot = body.rotation;
            Quaternion toRot = Quaternion.LookRotation(dir, Vector3.up);
            float fromPitch = cam != null ? Mathf.DeltaAngle(0f, cam.localEulerAngles.x) : 0f;

            float dur = Mathf.Max(0.0001f, turnToCorridorDuration);
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                body.rotation = Quaternion.Slerp(fromRot, toRot, t);
                if (cam != null)
                    cam.localRotation = Quaternion.Euler(Mathf.Lerp(fromPitch, 0f, t), 0f, 0f);
                yield return null;
            }

            body.rotation = toRot;
            if (cam != null)
                cam.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// Verdadeiro quando o player está dentro do <see cref="zoneTriggerRadius"/>
        /// do ponto de referência. Distância no plano XZ — a altura não conta,
        /// já que o ponto pode estar no chão e a câmera/player na altura dos olhos.
        /// </summary>
        private bool PlayerInZone(Transform zone) => PlayerInZone(zone, zoneTriggerRadius);

        /// <summary>
        /// Igual ao <see cref="PlayerInZone(Transform)"/>, mas com um raio explícito,
        /// para zonas que precisam de uma tolerância diferente da padrão.
        /// </summary>
        private bool PlayerInZone(Transform zone, float radius) =>
            DirectorUtility.IsWithinRadiusXZ(playerController.transform.position, zone.position, radius);

        // --- Helpers -------------------------------------------------------
        // ShowThought/FaceTowards vêm de DirectorUtility (using static).

        /// <summary>
        /// Toca um clip via PlayOneShot (sem controle de volume/fade) apenas se
        /// source e clip existirem. Mantido para sons simples (ex.: passos do
        /// Beat 1). Loga um aviso de diagnóstico se algo estiver faltando.
        /// </summary>
        private void PlaySound(AudioClip clip)
        {
            if (audioSource == null)
                Debug.LogWarning("[Act4Director] PlaySound: audioSource não atribuído.", this);
            if (clip == null)
                Debug.LogWarning("[Act4Director] PlaySound: clip nulo.", this);

            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }

        /// <summary>
        /// Toca um "passo" garantindo que NÃO se sobreponha ao anterior: usa o
        /// <see cref="sfxAudioSource"/> (volume fixo, separado dos fades) e o reinicia
        /// a cada passo (<c>Stop</c> + <c>clip</c> + <c>Play</c>), cortando qualquer
        /// passo ainda soando. Diferente de <see cref="PlaySound"/> (PlayOneShot), que
        /// EMPILHA instâncias e, com o clip mais longo que o intervalo entre passos,
        /// soava "borrado"/sobreposto na aproximação e no afastamento finais. Fallback
        /// para <see cref="PlaySound"/> se o sfxAudioSource não existir.
        /// </summary>
        private void PlayStep(AudioClip clip)
        {
            if (sfxAudioSource == null)
            {
                Debug.LogWarning("[Act4Director] PlayStep: sfxAudioSource ausente; usando PlayOneShot.", this);
                PlaySound(clip);
                return;
            }
            if (clip == null)
            {
                Debug.LogWarning("[Act4Director] PlayStep: clip nulo.", this);
                return;
            }

            sfxAudioSource.Stop();      // corta o passo anterior ainda soando.
            sfxAudioSource.clip = clip;
            sfxAudioSource.Play();
        }

        /// <summary>
        /// Dispara <see cref="PlaySoundWithFade"/> em paralelo (não bloqueia o
        /// beat), cancelando qualquer fade anterior — há um único AudioSource, e
        /// duas coroutines disputando o mesmo <c>volume</c> dariam glitch. Use este
        /// atalho nos beats em vez de <c>StartCoroutine</c> direto.
        /// </summary>
        private void PlaySoundFaded(AudioClip clip)
        {
            if (audioFadeRoutine != null)
            {
                StopCoroutine(audioFadeRoutine);
                audioFadeRoutine = null;
            }
            audioFadeRoutine = StartCoroutine(PlaySoundWithFade(clip));
        }

        /// <summary>
        /// Wrapper do AudioSource 2D padrão (<see cref="audioSource"/>): roda o fade
        /// compartilhado (<see cref="PlaySoundWithFadeOn"/>) e, ao terminar, libera
        /// <see cref="audioFadeRoutine"/> — o bookkeeping do "single-source 2D" (um
        /// novo som cancela o anterior) é responsabilidade deste caminho, não da
        /// lógica de fade em si.
        /// </summary>
        private IEnumerator PlaySoundWithFade(AudioClip clip)
        {
            yield return PlaySoundWithFadeOn(audioSource, clip);
            audioFadeRoutine = null;
        }

        /// <summary>
        /// Lógica de fade in/out reutilizável, parametrizada pelo AudioSource alvo.
        /// Toca <paramref name="clip"/> em <paramref name="src"/> via <c>clip</c> +
        /// <c>Play()</c> interpolando o volume (PlayOneShot não permite controlar o
        /// volume ao longo do tempo): fade in (<see cref="audioFadeInDuration"/>),
        /// sustentação no pico e fade out (<see cref="audioFadeOutDuration"/>); se o
        /// clip for curto demais para os dois fades, eles encolhem proporcionalmente
        /// (sem hold). NÃO faz bookkeeping de <see cref="audioFadeRoutine"/> — isso
        /// fica a cargo do chamador (o caminho 2D usa o wrapper
        /// <see cref="PlaySoundWithFade"/>; o caminho 3D da porta dispara direto, num
        /// AudioSource separado que não compete pelo mesmo controle). Toca em
        /// paralelo: o chamador não espera.
        /// </summary>
        private IEnumerator PlaySoundWithFadeOn(AudioSource src, AudioClip clip)
        {
            if (src == null)
                Debug.LogWarning("[Act4Director] PlaySoundWithFadeOn: AudioSource nulo.", this);
            if (clip == null)
                Debug.LogWarning("[Act4Director] PlaySoundWithFadeOn: clip nulo.", this);
            if (src == null || clip == null)
                yield break;

            float fadeIn = Mathf.Max(0f, audioFadeInDuration);
            float fadeOut = Mathf.Max(0f, audioFadeOutDuration);

            // Clip curto demais: encolhe os fades proporcionalmente para caberem
            // na duração do clip, sem tempo de sustentação no volume de pico.
            float total = fadeIn + fadeOut;
            if (total > clip.length && total > 0f)
            {
                float scale = clip.length / total;
                fadeIn *= scale;
                fadeOut *= scale;
            }

            src.clip = clip;
            src.volume = 0f;
            src.Play();

            // Fade in.
            float elapsed = 0f;
            while (elapsed < fadeIn)
            {
                elapsed += Time.deltaTime;
                src.volume = Mathf.Lerp(0f, audioTargetVolume, elapsed / fadeIn);
                yield return null;
            }
            src.volume = audioTargetVolume;

            // Sustenta no pico até faltar exatamente o fade out para o fim do clip.
            float holdTime = clip.length - fadeIn - fadeOut;
            if (holdTime > 0f)
                yield return new WaitForSeconds(holdTime);

            // Fade out.
            elapsed = 0f;
            float startVol = src.volume;
            while (elapsed < fadeOut)
            {
                elapsed += Time.deltaTime;
                src.volume = Mathf.Lerp(startVol, 0f, elapsed / fadeOut);
                yield return null;
            }
            src.volume = 0f;
            src.Stop();
        }

        /// <summary>
        /// Toca o som distante do antagonista em 3D, a partir do
        /// <see cref="doorAudioSource"/> (posicionado na porta da frente), para que o
        /// som venha DAQUELA direção — o sinal de que ele está voltando (Beat 5).
        /// Usa a mesma lógica de fade (<see cref="PlaySoundWithFadeOn"/>), mas num
        /// AudioSource separado do 2D, então NÃO interfere no <see cref="audioSource"/>
        /// nem em <see cref="audioFadeRoutine"/>. Sem <c>doorAudioSource</c> atribuído,
        /// cai no caminho 2D (<see cref="PlaySoundFaded"/>) como fallback.
        /// </summary>
        private void PlayDistantDoorSound(AudioClip clip)
        {
            if (doorAudioSource == null)
            {
                Debug.LogWarning("[Act4Director] doorAudioSource não atribuído; tocando em 2D como fallback.", this);
                PlaySoundFaded(clip);
                return;
            }

            StartCoroutine(PlaySoundWithFadeOn(doorAudioSource, clip));
        }

        /// <summary>
        /// Toca um clip em LOOP, com fade in, e o SUSTENTA no volume de pico até que
        /// <see cref="StopSoundWithFade"/> seja chamado. Diferente de
        /// <see cref="PlaySoundFaded"/> (cujo fade out é cronometrado pela duração do
        /// clip), aqui o fim é controlado externamente — usado quando o som deve
        /// durar enquanto uma ação acontece (ex.: o vulto cruzando) e parar no
        /// instante exato em que a ação termina. Toca em paralelo: não bloqueia.
        /// </summary>
        private void PlaySoundFadedLoop(AudioClip clip)
        {
            if (audioFadeRoutine != null)
            {
                StopCoroutine(audioFadeRoutine);
                audioFadeRoutine = null;
            }
            audioFadeRoutine = StartCoroutine(FadeInAndSustain(clip));
        }

        /// <summary>
        /// Toca <paramref name="clip"/> uma vez na fonte narrativa, no volume cheio desde o primeiro quadro (sem fade-in
        /// nem loop). Usa a mesma fonte do <see cref="PlaySoundFadedLoop"/>, então o <see cref="StopSoundWithFade"/>
        /// continua valendo para encerrá-lo.
        /// </summary>
        private void PlaySoundOnce(AudioClip clip)
        {
            if (audioFadeRoutine != null)
            {
                StopCoroutine(audioFadeRoutine);
                audioFadeRoutine = null;
            }
            if (audioSource == null || clip == null)
            {
                Debug.LogWarning("[Act4Director] PlaySoundOnce: audioSource ou clip nulo.", this);
                return;
            }
            audioSource.clip = clip;
            audioSource.loop = false;
            audioSource.volume = audioTargetVolume;
            audioSource.Play();
        }

        private IEnumerator FadeInAndSustain(AudioClip clip)
        {
            if (audioSource == null)
                Debug.LogWarning("[Act4Director] PlaySoundFadedLoop: audioSource não atribuído.", this);
            if (clip == null)
                Debug.LogWarning("[Act4Director] PlaySoundFadedLoop: clip nulo.", this);
            if (audioSource == null || clip == null)
                yield break;

            audioSource.clip = clip;
            audioSource.loop = true; // sustenta enquanto a ação dura; resetado no StopSoundWithFade.
            audioSource.volume = 0f;
            audioSource.Play();

            float fadeIn = Mathf.Max(0f, audioFadeInDuration);
            float elapsed = 0f;
            while (elapsed < fadeIn)
            {
                elapsed += Time.deltaTime;
                audioSource.volume = Mathf.Lerp(0f, audioTargetVolume, elapsed / fadeIn);
                yield return null;
            }
            audioSource.volume = audioTargetVolume;

            // Fade in terminou; o som sustenta em loop até StopSoundWithFade.
            audioFadeRoutine = null;
        }

        /// <summary>
        /// Para suavemente o som em andamento: cancela qualquer fade ativo e
        /// interpola o volume atual até 0 ao longo de <see cref="audioFadeOutDuration"/>,
        /// depois faz <c>Stop()</c> e zera o <c>loop</c> (para não afetar sons
        /// posteriores). Seguro de chamar mesmo se nada estiver tocando.
        /// </summary>
        private void StopSoundWithFade()
        {
            if (audioFadeRoutine != null)
            {
                StopCoroutine(audioFadeRoutine);
                audioFadeRoutine = null;
            }
            audioFadeRoutine = StartCoroutine(FadeOutAndStop(audioFadeOutDuration));
        }

        private IEnumerator FadeOutAndStop(float duration)
        {
            if (audioSource == null || !audioSource.isPlaying)
            {
                audioFadeRoutine = null;
                yield break;
            }

            float dur = Mathf.Max(0.0001f, duration);
            float startVol = audioSource.volume;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                audioSource.volume = Mathf.Lerp(startVol, 0f, elapsed / dur);
                yield return null;
            }
            audioSource.volume = 0f;
            audioSource.Stop();
            audioSource.loop = false; // reseta o loop ligado pelo FadeInAndSustain.

            audioFadeRoutine = null;
        }

        /// <summary>
        /// Inicia o loop contínuo da sirene (Beat 8) com crossfade entre repetições.
        /// Cancela um loop anterior, garante os dois AudioSources e dispara
        /// <see cref="SirenLoop"/>. Sem clip, apenas avisa.
        /// </summary>
        private void StartSirenLoop(AudioClip clip)
        {
            if (clip == null)
            {
                Debug.LogWarning("[Act4Director] StartSirenLoop: clip nulo (sirene não tocará).", this);
                return;
            }

            EnsureSirenSources();

            if (sirenLoopRoutine != null)
                StopCoroutine(sirenLoopRoutine);
            sirenLoopRoutine = StartCoroutine(SirenLoop(clip));
        }

        /// <summary>
        /// Garante os dois AudioSources dedicados ao crossfade da sirene, criados sob
        /// demanda e configurados para narrativa: 2D (sempre audível), sem Play On
        /// Awake e sem loop nativo (o revezamento/loop é feito por <see cref="SirenLoop"/>,
        /// não pelo loop do AudioSource).
        /// </summary>
        private void EnsureSirenSources()
        {
            if (sirenSourceA == null)
                sirenSourceA = gameObject.AddComponent<AudioSource>();
            if (sirenSourceB == null)
                sirenSourceB = gameObject.AddComponent<AudioSource>();

            foreach (AudioSource s in new[] { sirenSourceA, sirenSourceB })
            {
                s.playOnAwake = false;
                s.loop = false;       // o loop é manual (crossfade entre as duas).
                s.spatialBlend = 0f;  // 2D: sirene de fundo sempre audível.
                s.volume = 0f;
            }
        }

        /// <summary>
        /// Loop contínuo da sirene com CROSSFADE: duas instâncias se revezam, e cada
        /// nova repetição começa <see cref="sirenCrossfade"/> segundos ANTES da atual
        /// terminar — durante a sobreposição, a que sai faz fade out enquanto a que
        /// entra faz fade in, eliminando o "buraco" do loop simples (silêncio no fim
        /// do clip ou ponto de loop que não casa). <see cref="sirenLoopLength"/> permite
        /// usar só um trecho do clip (pulando silêncio no fim que causa o intervalo
        /// grande); 0 usa o clip inteiro. A primeira entrada usa <see cref="sirenFadeIn"/>.
        /// Roda indefinidamente (a sirene sustenta até o epílogo) — cancelada apenas se
        /// um novo <see cref="StartSirenLoop"/> for chamado.
        /// </summary>
        private IEnumerator SirenLoop(AudioClip clip)
        {
            float len = sirenLoopLength > 0f ? Mathf.Min(sirenLoopLength, clip.length) : clip.length;
            float xfade = Mathf.Clamp(sirenCrossfade, 0.01f, len * 0.5f);
            float period = len - xfade; // intervalo entre os inícios de repetições sucessivas.

            bool useA = true;
            bool first = true;

            while (true)
            {
                AudioSource cur = useA ? sirenSourceA : sirenSourceB;
                AudioSource prev = useA ? sirenSourceB : sirenSourceA;

                cur.clip = clip;
                cur.time = 0f;
                cur.volume = 0f;
                cur.Play();

                // Sobe a atual; se a anterior ainda toca, desce junto (crossfade).
                float fadeIn = first ? Mathf.Max(0.01f, sirenFadeIn) : xfade;
                float prevStartVol = prev.isPlaying ? prev.volume : 0f;
                float t = 0f;
                while (t < fadeIn)
                {
                    t += Time.deltaTime;
                    float k = Mathf.Clamp01(t / fadeIn);
                    cur.volume = Mathf.Lerp(0f, audioTargetVolume, k);
                    if (prev.isPlaying)
                        prev.volume = Mathf.Lerp(prevStartVol, 0f, k);
                    yield return null;
                }
                cur.volume = audioTargetVolume;
                if (prev.isPlaying)
                {
                    prev.Stop();
                    prev.volume = 0f;
                }

                // Sustenta no pico até a hora de iniciar a próxima repetição (que
                // sobreporá xfade segundos). Subtrai o tempo já gasto no fade in.
                float sustain = period - fadeIn;
                if (sustain > 0f)
                    yield return new WaitForSeconds(sustain);

                first = false;
                useA = !useA;
            }
        }

        /// <summary>
        /// Encerra o loop da sirene: para a coroutine de revezamento e faz fade out
        /// (<see cref="sirenFadeOut"/>) dos dois AudioSources que possam estar tocando,
        /// terminando ambos em silêncio. Usado no fim do Beat 8 — quando a sirene
        /// "acaba", a tela preta entra logo em cima para encerrar. Seguro de chamar
        /// mesmo se nada estiver tocando.
        /// </summary>
        private IEnumerator StopSirenLoop()
        {
            if (sirenLoopRoutine != null)
            {
                StopCoroutine(sirenLoopRoutine);
                sirenLoopRoutine = null;
            }

            float aFrom = sirenSourceA != null ? sirenSourceA.volume : 0f;
            float bFrom = sirenSourceB != null ? sirenSourceB.volume : 0f;

            float dur = Mathf.Max(0.0001f, sirenFadeOut);
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(elapsed / dur);
                if (sirenSourceA != null && sirenSourceA.isPlaying)
                    sirenSourceA.volume = aFrom * k;
                if (sirenSourceB != null && sirenSourceB.isPlaying)
                    sirenSourceB.volume = bFrom * k;
                yield return null;
            }

            if (sirenSourceA != null) { sirenSourceA.Stop(); sirenSourceA.volume = 0f; }
            if (sirenSourceB != null) { sirenSourceB.Stop(); sirenSourceB.volume = 0f; }
        }

        // --- Luzes de sirene (Beat 8) -------------------------------------

        /// <summary>Liga todos os <see cref="SirenLightEffect"/> do array (null-safe por item e por array).</summary>
        private void StartSirenEffects(SirenLightEffect[] effects)
        {
            if (effects == null)
                return;
            foreach (SirenLightEffect fx in effects)
                if (fx != null)
                    fx.StartSiren();
        }

        /// <summary>Desliga todos os <see cref="SirenLightEffect"/> do array (null-safe por item e por array).</summary>
        private void StopSirenEffects(SirenLightEffect[] effects)
        {
            if (effects == null)
                return;
            foreach (SirenLightEffect fx in effects)
                if (fx != null)
                    fx.StopSiren();
        }

        // --- Chegada das viaturas (Beat 8) --------------------------------

        /// <summary>
        /// Dispara o trajeto de TODAS as <see cref="policeCars"/> em paralelo — cada
        /// viatura roda sua própria <see cref="PoliceCarArrival.BeginDrive"/> e se move
        /// sozinha até a vaga. Retorna imediatamente; o estacionamento é aguardado por
        /// <see cref="WaitPoliceCarsParked"/>. Seguro com o array vazio/nulo.
        /// </summary>
        private void StartPoliceCarsDriving()
        {
            if (policeCars == null)
                return;

            foreach (PoliceCarArrival car in policeCars)
                if (car != null)
                    car.BeginDrive();
        }

        /// <summary>True quando todas as viaturas atribuídas já estacionaram (ou não há
        /// nenhuma) — condição para a sirene e as luzes entrarem.</summary>
        private bool AllPoliceCarsParked()
        {
            if (policeCars == null || policeCars.Length == 0)
                return true;

            foreach (PoliceCarArrival car in policeCars)
                if (car != null && !car.IsParked)
                    return false;
            return true;
        }

        /// <summary>
        /// Espera todas as viaturas estacionarem antes de liberar a sirene/luzes, com
        /// um TIMEOUT de segurança (<see cref="policeCarsParkTimeout"/>): se um trajeto
        /// emperrar, a sequência segue assim mesmo para não travar o clímax. Retorna na
        /// hora se não houver viaturas ou se todas já estiverem estacionadas.
        /// </summary>
        private IEnumerator WaitPoliceCarsParked()
        {
            if (AllPoliceCarsParked())
                yield break;

            float elapsed = 0f;
            while (!AllPoliceCarsParked())
            {
                if (policeCarsParkTimeout > 0f && elapsed >= policeCarsParkTimeout)
                {
                    Debug.LogWarning("[Act4Director] Timeout esperando as viaturas estacionarem; a sirene entra assim mesmo.", this);
                    yield break;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>
        /// Interpola o alpha da tela preta de <paramref name="from"/> até
        /// <paramref name="to"/> ao longo de <paramref name="duration"/> segundos,
        /// garantindo o alpha final exato.
        /// </summary>
        private IEnumerator FadeBlackScreen(float from, float to, float duration)
        {
            if (blackScreen == null)
                yield break;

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

#if UNITY_EDITOR
        // Visualiza as zonas de investigação no Editor para facilitar o setup.
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            if (hallwayZone != null)
                Gizmos.DrawWireSphere(hallwayZone.position, zoneTriggerRadius);
            Gizmos.color = Color.yellow;
            if (kitchenZone != null)
                Gizmos.DrawWireSphere(kitchenZone.position, zoneTriggerRadius);

            // Beat 3: zona-gatilho da descoberta e o trajeto do vulto.
            Gizmos.color = Color.red;
            if (discoveryTriggerZone != null)
                Gizmos.DrawWireSphere(discoveryTriggerZone.position, discoveryTriggerRadius);
            if (shadowStartPoint != null && shadowEndPoint != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(shadowStartPoint.position, shadowEndPoint.position);
                Gizmos.DrawWireSphere(shadowStartPoint.position, 0.2f);
                Gizmos.DrawWireSphere(shadowEndPoint.position, 0.2f);
            }
            if (antagonistActivationPoint != null)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f); // laranja
                Gizmos.DrawWireSphere(antagonistActivationPoint.position, 0.3f);
            }
            if (lookAtCorridorTarget != null)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawWireCube(lookAtCorridorTarget.position, Vector3.one * 0.25f);
            }

            // Beat 5: zona de aproximação do telefone fixo.
            if (landlineApproachZone != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(landlineApproachZone.position, landlineApproachRadius);
            }
        }
#endif
    }
}
