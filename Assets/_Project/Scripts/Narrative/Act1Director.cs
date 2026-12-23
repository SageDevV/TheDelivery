using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.InputSystem;
using TheDelivery.Characters;
using TheDelivery.Core;
using TheDelivery.Interaction;
using TheDelivery.Player;
using TheDelivery.UI;
using static TheDelivery.Narrative.DirectorUtility;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// Beats da sequência do Ato 1 (cafeteria). A ordem do enum é a ordem
    /// cronológica da experiência. Pular para um beat via <c>startBeat</c>/teclas
    /// de debug, no mesmo espírito do <see cref="Act4Director"/>.
    /// </summary>
    public enum Act1Beat
    {
        None = 0,
        Awakening = 1,     // Beat 1: desperta no café (câmera endireita)
        FreeRoam = 2,      // Beat 2: anda livre até a Marina chegar
        MarinaArrives = 3, // Beat 3: Marina caminha até a mesa e senta
        Conversation = 4,  // Beat 4: conversa (ambas sentadas)
        MarinaLeaves = 5,  // Beat 5: Marina vai embora e some
        ClearLeaves = 6,   // Beat 6: Clear levanta e sai -> transição p/ o Journey (a rua)
        WaitForMarina = 7, // Beat 2b (2026-11-30): já ligou e convidou a Marina; espera ela chegar. Número 7 só para
                           // não renumerar os saves antigos — no fluxo vem entre FreeRoam e MarinaArrives.
        Study = 8          // Beat 4b (2026-12-22): depois do cumprimento, as duas estudam meia hora (CafeStudySession); no
                           // fluxo vem entre Conversation e MarinaLeaves, e termina com o resto da conversa.
    }

    /// <summary>
    /// "Maestro" do Ato 1. Conduz a cena da cafeteria beat a beat por coroutines
    /// sequenciais — cada beat é uma coroutine isolada e o avanço é explícito via
    /// <see cref="BeatDirector{TBeat}.AdvanceToBeat"/>, espelhando o <see cref="Act4Director"/>. Não
    /// desenha UI: dispara pensamentos pelo <see cref="ThoughtSystem"/>, a conversa
    /// pelo <see cref="DialogueSystem"/>, comanda a <see cref="Marina"/> (NavMesh) e
    /// lê o <see cref="SittableChair.IsSeated"/> da Clear. A transição final delega
    /// ao <see cref="GameManager"/>.
    ///
    /// Expansão: para um beat novo, implemente <c>BeatXxx()</c>, encadeie
    /// <see cref="BeatDirector{TBeat}.AdvanceToBeat"/> ao final e registre o case no switch.
    /// </summary>
    public sealed class Act1Director : BeatDirector<Act1Beat>
    {
        [Header("Referências")]
        [Tooltip("PlayerController travado/liberado ao longo dos beats.")]
        [SerializeField] private PlayerController playerController;
        [Tooltip("Marina (script com NavMeshAgent). Começa inativa; ativada no MarinaArrives.")]
        [SerializeField] private Marina marina;
        [Tooltip("Cadeira em que a Clear senta (expõe IsSeated).")]
        [SerializeField] private SittableChair clearChair;
        [Tooltip("PlayerSpawnPoint: onde a Clear começa SENTADA na cadeira. O corpo é " +
                 "teleportado para cá no Awakening. Posicione ao nível do CHÃO/pés (origem " +
                 "do Player é nos pés), na cadeira, com o yaw olhando para a mesa/Marina.")]
        [SerializeField] private Transform spawnPoint;

        /// <summary>
        /// O PRIMEIRO pensamento do ato: o que sobra do PESADELO, e não o fim de tarde. O ato anterior
        /// termina no baque da queda e entrega a cafeteria no corte, então a Clear acorda AINDA dentro
        /// daquilo — sem esta linha o primeiro som da voz dela é sobre ter dormido estudando, e o
        /// pesadelo inteiro fica sem reação nenhuma.
        ///
        /// Aparece com a cabeça ainda na mesa e NÃO segura o endireitar: ela levanta a cabeça enquanto
        /// ainda pensa no sonho, e o pensamento de fim de tarde entra atrás dele (o ThoughtSystem é uma
        /// fila). O respiro antes da primeira linha é o DELAY DA LINHA, no próprio asset — é lá que se
        /// ajusta, porque a tela ainda está clareando do fade quando o beat começa. Opcional: vazio, o
        /// ato abre direto no fim de tarde, como antes.
        /// </summary>
        [Header("Beat 1 - Awakening")]
        [Tooltip("O PRIMEIRO pensamento do ato: o que sobra do PESADELO, e não o fim de tarde.")]
        [SerializeField] private ThoughtData nightmareThought;
        [Tooltip("Pensamento ao acordar (sobre o fim de tarde). Entra DEPOIS do pensamento do pesadelo.")]
        [SerializeField] private ThoughtData awakeningThought;
        [Tooltip("Roll inicial da câmera (graus) — cabeça tombada de lado na mesa.")]
        [SerializeField] private float wakeCameraRoll = 70f;
        [Tooltip("Altura local da câmera ao começar (cabeça na mesa).")]
        [SerializeField] private float wakeCameraHeightStart = 0.85f;
        [Tooltip("Altura local da câmera ao terminar de endireitar (sentada normal).")]
        [SerializeField] private float wakeCameraHeightEnd = 1.1f;
        [Tooltip("Duração do endireitar da câmera (s).")]
        [SerializeField] private float wakeDuration = 1.5f;
        [Tooltip("UI \"Pressione Espaço para levantar\". Ativada após o endireitar, escondida ao apertar Espaço. Opcional.")]
        [SerializeField] private GameObject standUpPrompt;
        [Tooltip("PlayerInteraction do player. Desabilitado enquanto a Clear \"dorme\"/está sentada " +
                 "para ela não interagir com o mundo antes de levantar. Opcional.")]
        [SerializeField] private PlayerInteraction playerInteraction;

        [Header("Beat 1 - Levantar da cadeira (gate do Espaço)")]
        [Tooltip("Altura local da câmera em pé ao fim do levantar. Ideal ~ standEyeHeight " +
                 "do PlayerController (~1.65) para o handoff não dar 'snap'.")]
        [SerializeField] private float standingCameraHeight = 1.45f;
        /// <summary>Altura dos olhos em pé: a do PlayerController (fonte única); o campo só vale sem player.</summary>
        private float StandingEye => playerController != null ? playerController.StandEyeHeight : standingCameraHeight;
        [Tooltip("Duração (s) da subida da câmera ao levantar da cadeira.")]
        [SerializeField] private float standUpDuration = 1f;
        [Tooltip("Onde a Clear fica EM PÉ depois de levantar — fora da cadeira. " +
                 "Posicione no chão, num ponto livre ao lado/à frente da mesa, com o " +
                 "yaw apontando para onde ela deve olhar ao se levantar (salão/saída). " +
                 "Se não atribuído, ela apenas dá um passo para trás (standExitDistance).")]
        [SerializeField] private Transform standExitPoint;
        [Tooltip("Fallback quando standExitPoint não está atribuído: distância (m) que " +
                 "o corpo recua (afastando-se da mesa) ao levantar, para sair da cadeira.")]
        [SerializeField] private float standExitDistance = 0.7f;
        [Tooltip("Camadas consideradas \"chão\" ao posicionar a Clear em pé fora da " +
                 "cadeira. Um raycast para baixo garante que ela termine apoiada no chão, " +
                 "sem flutuar e cair quando o controle volta. Exclua a layer do Player.")]
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Beat 2 - FreeRoam")]
        [Tooltip("Tempo (s) de liberdade antes da Marina chegar.")]
        [SerializeField] private float marinaArrivalDelay = 8f;

        [Header("Beat 2 - Ligação para a Marina (2026-11-30)")]
        [Tooltip("O celular da Clear na mesa (componente DeadPhone). Armado no Beat 2: 'Ligar para a Marina'. Vazio = a Marina chega por tempo, como antes.")]
        [SerializeField] private TheDelivery.Interaction.DeadPhone marinaCallPhone;
        [Tooltip("A tela do celular (PhoneOrderCutscene) — mostra 'chamando', o cronômetro e o desligar.")]
        [SerializeField] private TheDelivery.UI.PhoneOrderCutscene callCutscene;
        [Tooltip("Pensamento que dá o objetivo: ligar para a Marina e chamá-la ao café.")]
        [SerializeField] private ThoughtData callMarinaThought;
        [Tooltip("A conversa ao telefone (a Clear convida a Marina).")]
        [SerializeField] private DialogueData callDialogue;
        [Tooltip("Pensamento depois de desligar (próximo objetivo: esperar a Marina).")]
        [SerializeField] private ThoughtData afterCallThought;
        [Tooltip("Tom de chamada (ringback) enquanto o telefone da Marina toca.")]
        [SerializeField] private AudioClip callRingback;
        [Tooltip("Farfalhar da roupa ao guardar o celular no bolso depois da ligação.")]
        [SerializeField] private AudioClip callPocketSound;
        [Tooltip("Se a Clear não ligar, o pensamento do objetivo se repete a cada N segundos.")]
        [SerializeField] private float callReminderInterval = 30f;

        [Header("Beat 3/5 - Marina")]
        [Tooltip("Ponto de spawn/saída da Marina (porta).")]
        [SerializeField] private Transform marinaSpawnPoint;
        [Tooltip("Ponto onde a Marina senta (na mesa).")]
        [SerializeField] private Transform marinaSitPoint;
        [Tooltip("Limiar (m) para considerar que a Marina chegou ao destino.")]
        [SerializeField] private float marinaArriveThreshold = 0.4f;

        [Header("Beat 4 - Conversa")]
        [Tooltip("O cumprimento quando a Marina senta (2026-12-22): ela chega, as duas se falam e ela chama para estudar. Vazio = sem estudo, só a cafeDialogue.")]
        [SerializeField] private DialogueData greetingDialogue;
        [Tooltip("O estudo das duas (2026-12-22): pegar as anotações, ler meia hora junto com a Marina. Vazio = sem estudo.")]
        [SerializeField] private CafeStudySession studySession;
        [Tooltip("A conversa da cafeteria (Marina + Você).")]
        [SerializeField] private DialogueData cafeDialogue;
        [Tooltip("Pensamento sutil incentivando sentar, se a Clear demorar (opcional).")]
        [SerializeField] private ThoughtData sitDownThought;
        [Tooltip("Tempo (s) sem sentar antes de disparar o pensamento de incentivo.")]
        [SerializeField] private float sitNudgeDelay = 6f;

        [Header("Beat 5 - Marina sai")]
        [Tooltip("Pensamento da Clear após a Marina sair (opcional).")]
        [SerializeField] private ThoughtData afterMarinaThought;

        [Header("Beat 6 - Saída")]
        [Tooltip("Pensamento da Clear ao se levantar para ir embora (ex.: \"Vamos embora...\"). " +
                 "Não bloqueia: aparece enquanto ela caminha até a porta. Opcional.")]
        [SerializeField] private ThoughtData leaveThought;
        [Tooltip("Ponto da porta que dispara a transição para o Journey (a rua até o prédio).")]
        [FormerlySerializedAs("saidaZone")]
        [SerializeField] private Transform exitZone;
        [Tooltip("Raio (m) em torno do ponto de saída que conta como \"chegou\".")]
        [FormerlySerializedAs("saidaRadius")]
        [SerializeField] private float exitRadius = 1.5f;

        /// <summary>
        /// Os sons do roteiro da cafeteria. O AMBIENTE (salão, balcão, rua) não mora aqui: fica
        /// no <c>AmbientMusic</c> e nos <c>AmbientSoundEmitter</c>/<c>TrafficCar</c> da cena. O
        /// diretor só toca o que depende de um beat — o susto de acordar e a porta.
        /// </summary>
        [Header("Áudio")]
        [Tooltip("AudioSource 2D dos sons narrativos. Auto-criado se vazio.")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Beat 1: o arquejo de quem acorda de um pesadelo (2D). Opcional.")]
        [SerializeField] private AudioClip wakeSound;
        [Tooltip("Volume do arquejo ao acordar.")]
        [Range(0f, 1f)]
        [SerializeField] private float wakeVolume = 0.9f;
        [Tooltip("Sino da porta: Marina chegando/saindo e a Clear indo embora (3D, na porta). Opcional.")]
        [SerializeField] private AudioClip doorBellSound;
        [Tooltip("Volume do sino da porta.")]
        [Range(0f, 1f)]
        [SerializeField] private float doorBellVolume = 0.8f;
        [Tooltip("Cadeira arrastando quando a Marina senta (3D, no MarinaSitPoint). Opcional.")]
        [SerializeField] private AudioClip marinaChairSound;

        [Header("Debug")]
        [Tooltip("Beat inicial. Use para pular beats ao testar.")]
        [SerializeField] private Act1Beat startBeat = Act1Beat.Awakening;
        [Tooltip("Habilita teclas numéricas para saltar entre beats.")]
        [SerializeField] private bool debugMode = false;

        // CharacterController do player — desabilitado durante o teleporte do spawn
        // (o CC resiste a setar position direto), reabilitado ao liberar o controle.
        private CharacterController characterController;

        private void Start()
        {
            if (!HasRequiredReferences())
                return;

            characterController = playerController.GetComponent<CharacterController>();
            audioSource = DirectorUtility.EnsureNarrativeAudioSource(this, audioSource);

            // Marina não deve aparecer antes da hora: começa inativa.
            if (marina != null)
                marina.gameObject.SetActive(false);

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
                Debug.LogError("[Act1Director] playerController não atribuído no Inspector.", this);
                ok = false;
            }
            if (marina == null)
            {
                Debug.LogError("[Act1Director] marina não atribuída no Inspector.", this);
                ok = false;
            }
            if (clearChair == null)
            {
                Debug.LogError("[Act1Director] clearChair não atribuída no Inspector.", this);
                ok = false;
            }

            return ok;
        }

        // --- Avanço de beats ----------------------------------------------

        /// <summary>A coroutine de cada beat (ver <see cref="BeatDirector{TBeat}"/>).</summary>
        protected override IEnumerator CreateBeatRoutine(Act1Beat beat)
        {
            // (2026-12-21) depois da ligação o celular já está na bolsa (retomada pelo save ou salto de beat)
            if (beat != Act1Beat.Awakening && beat != Act1Beat.FreeRoam && marinaCallPhone != null) GrantPhoneAfterCall();
            return beat switch
            {
                Act1Beat.Awakening     => BeatAwakening(),
                Act1Beat.FreeRoam      => BeatFreeRoam(),
                Act1Beat.MarinaArrives => BeatMarinaArrives(),
                Act1Beat.Conversation  => BeatConversation(),
                Act1Beat.MarinaLeaves  => BeatMarinaLeaves(),
                Act1Beat.ClearLeaves   => BeatClearLeaves(),
                Act1Beat.WaitForMarina => BeatWaitForMarina(),
                Act1Beat.Study         => BeatStudy(),
                _ => null,
            };
        }

        // --- BEAT 1: Awakening --------------------------------------------

        /// <summary>
        /// Despertar SENTADO: a Clear não levanta o corpo — só a câmera endireita.
        /// Começa tombada de lado (roll) e baixa (cabeça na mesa); endireita
        /// suavemente para roll/pitch 0 na altura sentada. Após o endireitar, a Clear
        /// PERMANECE sentada e travada (CanMove==false, CC congelado) até o jogador
        /// apertar Espaço; então a câmera sobe da altura sentada para a altura em pé
        /// (<see cref="StandUpFromChair"/>) e só então o controle é devolvido. Como
        /// CanMove==false, o PlayerController não toca na câmera; ao fim,
        /// SyncCameraState alinha o estado interno antes do handoff (sem "snap").
        /// </summary>
        private IEnumerator BeatAwakening()
        {
            playerController.CanMove = false;
            // Durante o endireitar da câmera o director comanda a câmera
            // diretamente: o olhar do jogador NÃO pode interferir ainda. Só
            // liberamos o olhar (CanLookOverride) depois que a câmera endireitar.
            playerController.CanLookOverride = false;

            // "Adormecida": não interage com o mundo enquanto está sentada/dormindo.
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = false;

            // Começa SENTADA na cadeira: teleporta o corpo para o PlayerSpawnPoint
            // com o CharacterController desabilitado (senão a física resiste ao
            // teleporte). Mantido desabilitado durante toda a espera sentada — assim
            // a gravidade não atua e o corpo fica perfeitamente imóvel na cadeira.
            PlaceAtSpawn();

            // O QUE SOBRA DO PESADELO, e por isso AQUI — com a cabeça ainda na mesa, antes
            // de o corpo reagir a qualquer coisa. O ato anterior acaba no baque da queda e
            // entrega esta cena no corte: o primeiro pensamento da Clear é sobre AQUILO, e
            // não sobre a hora do dia. Sem ele o pesadelo inteiro não tem eco nenhum do
            // outro lado do corte.
            //
            // NÃO segura o endireitar de propósito: ele é enfileirado e a câmera sobe por
            // baixo, então ela levanta a cabeça ainda pensando no sonho — é o que costura
            // as duas cenas em vez de deixar uma pausa entre elas. O respiro antes da
            // primeira linha é o delay DA LINHA, no asset, porque a tela ainda está
            // clareando do fade do GameManager quando este beat começa.
            ShowThought(nightmareThought);

            // O corpo acorda antes da cabeça: o arquejo vem junto do corte, ainda com a cena
            // escura, e é a primeira coisa que separa o pesadelo da cafeteria.
            if (wakeSound != null && audioSource != null)
                audioSource.PlayOneShot(wakeSound, wakeVolume);

            Transform cam = playerController.CameraHolder;
            if (cam != null)
            {
                // Pose inicial: tombada de lado e baixa.
                cam.localPosition = new Vector3(0f, wakeCameraHeightStart, 0f);
                cam.localRotation = Quaternion.Euler(0f, 0f, wakeCameraRoll);

                yield return WakeCameraRoutine(cam);

                // Câmera endireitada (sentada, roll/pitch 0, altura
                // wakeCameraHeightEnd): alinha o estado interno do PlayerController
                // a essa pose ANTES de liberar o olhar, senão o primeiro frame de
                // ApplyCameraTransform "saltaria" para o pitch/altura antigos.
                playerController.SyncCameraState(0f, wakeCameraHeightEnd);
            }
            else
            {
                Debug.LogWarning("[Act1Director] CameraHolder nulo; pulando o endireitar da câmera.", this);
            }

            // Sentada e estável: o jogador pode OLHAR (mouse) mas ainda NÃO andar
            // (CanMove segue false). Só agora, depois do endireitar.
            playerController.CanLookOverride = true;

            // Pensamento sobre o fim de tarde. Entra ATRÁS do pensamento do pesadelo (o
            // ThoughtSystem é uma fila), e a espera abaixo drena os dois: o Espaço só é
            // oferecido quando a Clear terminou de pensar as duas coisas.
            ShowThought(awakeningThought);
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);

            // PERMANECE SENTADA: aviso "Pressione Espaço para levantar" e espera o Espaço.
            if (standUpPrompt != null)
                standUpPrompt.SetActive(true);
            yield return new WaitUntil(SpacePressed);
            if (standUpPrompt != null)
                standUpPrompt.SetActive(false);

            // Levantar é uma animação comandada pelo director: tranca o olhar de
            // novo para o input do jogador não brigar com a subida da câmera.
            playerController.CanLookOverride = false;

            // A cadeira da Clear arrasta ao levantar (o som é da própria cadeira).
            if (clearChair != null)
                clearChair.PlayStandSound();

            // Levanta da cadeira: a câmera sobe da altura sentada para a altura em pé.
            // O CharacterController segue desabilitado durante a subida (a câmera é
            // movida em local space, sem física) e é religado ao final, dentro do
            // StandUpFromChair, junto com o SyncCameraState — espelhando o handoff
            // do Act4Director, mas com uma subida simples (sem as 3 fases da cama).
            yield return StandUpFromChair();

            // De pé: religa a interação com o mundo e devolve o controle ao jogador.
            if (playerInteraction != null)
                playerInteraction.InteractionEnabled = true;
            playerController.CanMove = true;

            AdvanceToBeat(Act1Beat.FreeRoam);
        }

        /// <summary>
        /// Levantar da cadeira: subida simples da câmera da altura sentada (onde o
        /// endireitar parou) até a altura em pé (<see cref="standingCameraHeight"/>),
        /// zerando qualquer pitch residual, com SmoothStep (ease-in-out). EM PARALELO,
        /// o corpo desliza para fora da cadeira — até <see cref="standExitPoint"/> (ou
        /// um recuo de <see cref="standExitDistance"/> se ele não for atribuído) — para
        /// a Clear não terminar em pé dentro da cadeira.
        /// Diferente do <see cref="Act4Director"/> (3 fases deitado→sentado→em pé),
        /// aqui é uma única fase.
        ///
        /// O CharacterController, desabilitado desde o despertar (para a câmera
        /// sentada não derivar com a gravidade), é religado SÓ ao final — depois da
        /// subida — e então o estado interno da câmera é sincronizado para o handoff
        /// ao PlayerController não dar "snap".
        /// </summary>
        private IEnumerator StandUpFromChair()
        {
            Transform body = playerController.transform;

            // Pose alvo do CORPO ao levantar: a Clear SAI da cadeira em vez de ficar
            // em pé "dentro" dela. Com standExitPoint definido, vai para ele (e adota
            // seu yaw, para já encarar o salão/saída); senão, recua standExitDistance
            // (afastando-se da mesa) mantendo o yaw atual.
            Vector3 fromBodyPos = body.position;
            Quaternion fromBodyRot = body.rotation;
            Vector3 toBodyPos;
            Quaternion toBodyRot;
            if (standExitPoint != null)
            {
                toBodyPos = new Vector3(standExitPoint.position.x, fromBodyPos.y, standExitPoint.position.z);
                toBodyRot = Quaternion.Euler(0f, standExitPoint.rotation.eulerAngles.y, 0f);
            }
            else
            {
                toBodyPos = fromBodyPos - body.forward * standExitDistance;
                toBodyRot = fromBodyRot;
            }

            // Apoia o alvo no chão: sem isso a Clear pode terminar flutuando (e
            // "cair" quando o CC religa) ou ser empurrada para cima pela
            // depenetração do CC se ainda sobrepuser a cadeira/mesa. Se o chão for
            // plano, o y do corpo nem muda — só a câmera/olhos sobem (o esperado).
            toBodyPos = SnapToGround(toBodyPos);

            Transform cam = playerController.CameraHolder;
            if (cam == null)
            {
                Debug.LogWarning("[Act1Director] CameraHolder nulo; pulando a subida de levantar.", this);
                // Sem câmera: ao menos tira o corpo da cadeira, religa a física e sincroniza.
                body.SetPositionAndRotation(toBodyPos, toBodyRot);
                if (characterController != null)
                    characterController.enabled = true;
                playerController.SyncCameraState(0f, StandingEye);
                yield break;
            }

            float fromHeight = cam.localPosition.y;                 // altura sentada (~wakeCameraHeightEnd)
            float fromPitch = Mathf.DeltaAngle(0f, cam.localEulerAngles.x);

            float dur = Mathf.Max(0.0001f, standUpDuration);
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));

                // Corpo desliza para fora da cadeira (CC desabilitado: posição direta).
                // A câmera é filha do corpo, então ela acompanha o deslocamento e a
                // subida de altura compõe por cima.
                body.SetPositionAndRotation(
                    Vector3.Lerp(fromBodyPos, toBodyPos, t),
                    Quaternion.Slerp(fromBodyRot, toBodyRot, t));

                float h = Mathf.Lerp(fromHeight, StandingEye, t);
                cam.localPosition = new Vector3(cam.localPosition.x, h, cam.localPosition.z);
                cam.localRotation = Quaternion.Euler(Mathf.Lerp(fromPitch, 0f, t), 0f, 0f);
                yield return null;
            }

            body.SetPositionAndRotation(toBodyPos, toBodyRot);
            cam.localPosition = new Vector3(cam.localPosition.x, StandingEye, cam.localPosition.z);
            cam.localRotation = Quaternion.identity;

            // De pé e fora da cadeira: religa a física e alinha o estado interno da
            // câmera (pitch 0, altura em pé) para o handoff sem "snap".
            if (characterController != null)
                characterController.enabled = true;
            playerController.SyncCameraState(0f, StandingEye);
        }

        /// <summary>
        /// True no frame em que a barra de Espaço é pressionada — mesmo gesto de
        /// "levantar" do <see cref="Act4Director"/> (despertar na cama).
        /// </summary>
        private static bool SpacePressed()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && !PauseMenu.IsPaused && kb.spaceKey.wasPressedThisFrame;
        }

        /// <summary>
        /// Teleporta o player para <see cref="spawnPoint"/> com o CharacterController
        /// desabilitado (o CC resiste a setar position direto). Mantém a cápsula em
        /// pé: só o yaw orienta o corpo — quem "dorme na mesa" é a câmera (tombada),
        /// não o capsule. O CC é reabilitado ao fim do <see cref="BeatAwakening"/>.
        /// </summary>
        private void PlaceAtSpawn()
        {
            if (characterController != null)
                characterController.enabled = false;

            if (spawnPoint == null)
            {
                Debug.LogWarning("[Act1Director] spawnPoint não atribuído; player não será posicionado na cadeira.", this);
                return;
            }

            Transform body = playerController.transform;
            body.position = spawnPoint.position;
            float yaw = spawnPoint.rotation.eulerAngles.y;
            body.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>
        /// Endireita a câmera (desparentada NÃO é preciso aqui: roll/altura são
        /// local, e o PlayerController está mudo com CanMove==false). Interpola o
        /// roll para 0 e a altura local do olho com SmoothStep (ease-in-out).
        /// </summary>
        private IEnumerator WakeCameraRoutine(Transform cam)
        {
            Quaternion fromRot = Quaternion.Euler(0f, 0f, wakeCameraRoll);
            Quaternion toRot = Quaternion.identity;

            if (wakeDuration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < wakeDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / wakeDuration));
                    cam.localPosition = new Vector3(0f, Mathf.Lerp(wakeCameraHeightStart, wakeCameraHeightEnd, t), 0f);
                    cam.localRotation = Quaternion.Slerp(fromRot, toRot, t);
                    yield return null;
                }
            }

            cam.localPosition = new Vector3(0f, wakeCameraHeightEnd, 0f);
            cam.localRotation = Quaternion.identity;
        }

        // --- BEAT 2: FreeRoam ---------------------------------------------

        /// <summary>
        /// Liberdade antes da Marina: a Clear anda à vontade (e pode sentar na
        /// cadeira quando quiser). Um timer simples conta até a chegada da Marina.
        /// </summary>
        private IEnumerator BeatFreeRoam()
        {
            // Sem o celular configurado: o comportamento antigo (a Marina chega por tempo).
            if (marinaCallPhone == null)
            {
                yield return new WaitForSeconds(marinaArrivalDelay);
                AdvanceToBeat(Act1Beat.MarinaArrives);
                yield break;
            }

            // OBJETIVO: ligar para a Marina e chamá-la ao café.
            // (2026-12-21, pedido) 1) F no celular da mesa: "Pegar o celular" → vitrine de item novo, ele vai para o
            // inventário; 2) no inventário (I), escolher o Celular e USAR → a ligação. Usar aqui não equipa o celular na mão.
            bool picked = TheDelivery.Items.JourneyItems.Found(PhoneItemId);   // retomada no meio do beat: já está na bolsa
            ShowMarinaPhone(!picked);
            if (!picked)
            {
                marinaCallPhone.SetPrompt("Pegar o celular");
                marinaCallPhone.Arm(() => picked = true);
            }
            yield return ShowThoughtAndWait(callMarinaThought);
            float idle = 0f;
            while (!picked)
            {
                idle += Time.deltaTime;
                UpdateSeatedStandHint();
                if (callReminderInterval > 0f && idle >= callReminderInterval && callMarinaThought != null &&
                    (ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing))
                {
                    idle = 0f;
                    ShowThought(callMarinaThought);
                }
                yield return null;
            }

            if (!TheDelivery.Items.JourneyItems.Found(PhoneItemId))
            {
                // a vitrine de item novo: "Novo item — Celular", carimbo NA BOLSA
                bool shown = false;
                // o modelo do item (o celular da mesa é estático: o Unity junta as malhas e a cópia sairia vazia)
                var look = Resources.Load<GameObject>("ItemShowcase/" + PhoneItemId);
                TheDelivery.Items.JourneyItems.Pick(PhoneItemId, look != null ? look : marinaCallPhone.gameObject, "Celular", () => shown = true);
                ShowMarinaPhone(false);
                while (!shown) yield return null;
            }
            ShowMarinaPhone(false);

            bool called = false;
            TheDelivery.Items.JourneyItems.SetUse(PhoneItemId, () => called = true);
            ShowPhoneHint();
            idle = 0f;
            while (!called)
            {
                idle += Time.deltaTime;
                UpdateSeatedStandHint();
                if (callReminderInterval > 0f && idle >= callReminderInterval && !InventoryMenu.IsOpen && !ItemShowcase.IsShowing &&
                    (ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing))
                {
                    idle = 0f;
                    if (callMarinaThought != null) ShowThought(callMarinaThought);
                    ShowPhoneHint();
                }
                yield return null;
            }
            TheDelivery.Items.JourneyItems.SetUse(PhoneItemId, null);
            yield return MarinaPhoneCall();
            TheDelivery.Items.JourneyItems.MarkUsed(PhoneItemId);
            AdvanceToBeat(Act1Beat.WaitForMarina);
        }

        /// <summary>Id do celular do Ato 1 no inventário da jornada.</summary>
        public const string PhoneItemId = "phone_cafe";

        private static void ShowPhoneHint() => InventoryMenu.Hint("[I] Inventário   ·   Celular   ·   [F] Usar", 8f);

        /// <summary>Beats depois da ligação (retomada, salto de beat): o celular já está na bolsa, usado.</summary>
        private static void GrantPhoneAfterCall()
        {
            TheDelivery.Items.JourneyItems.Grant(PhoneItemId);
            TheDelivery.Items.JourneyItems.MarkUsed(PhoneItemId);
        }

        private void OnDestroy() => TheDelivery.Items.JourneyItems.SetUse(PhoneItemId, null);

        /// <summary>
        /// A LIGAÇÃO: trava a Clear, o celular sai da mesa (vai para a mão), a tela de chamada aparece com o tom de
        /// chamando, a Marina atende e a conversa (texto, como a do café) corre por cima; ao fim ela desliga e guarda o
        /// celular no bolso. Sem a tela configurada, só a conversa.
        /// </summary>
        private IEnumerator MarinaPhoneCall()
        {
            // (2026-12-21) a ligação agora vem do inventário e pode ser feita sentada: devolve o que estava antes
            bool couldMove = playerController.CanMove, lookWas = playerController.CanLookOverride;
            UpdateSeatedStandHint(false);
            playerController.CanMove = false;
            playerController.CanLookOverride = false;
            if (playerInteraction != null) playerInteraction.InteractionEnabled = false;
            ShowMarinaPhone(false);

            if (callCutscene != null)
            {
                callCutscene.gameObject.SetActive(true);
                yield return callCutscene.PlayCall("Marina", callRingback);
            }

            ShowDialogue(callDialogue);
            yield return null;
            yield return new WaitUntil(() => DialogueSystem.Instance == null || !DialogueSystem.Instance.IsShowing);

            if (callCutscene != null)
            {
                yield return callCutscene.EndCall();
                yield return callCutscene.PocketAway(callPocketSound);
                callCutscene.gameObject.SetActive(false);
            }

            playerController.CanMove = couldMove;
            playerController.CanLookOverride = lookWas;
            if (playerInteraction != null) playerInteraction.InteractionEnabled = true;
            Debug.Log("[Act1Director] Ligação feita: a Marina está a caminho (próximo objetivo: esperar na mesa).", this);
        }

        // --- BEAT 2b: WaitForMarina ---------------------------------------

        /// <summary>Depois da ligação: a Marina chega depois de <see cref="marinaArrivalDelay"/>. Um save feito aqui volta
        /// direto à espera, sem refazer a ligação.
        /// (2026-12-22, pedido) Enquanto ela não chega, a Clear ANDA LIVRE pela cafeteria: não precisa ficar parada na
        /// mesa. Se ligou sentada, a cadeira continua dona do controle (CanMove=true aqui deixaria o corpo andar
        /// escondido com a câmera presa no assento, e ela parecia travada); o aviso "Aperte espaço para levantar"
        /// mostra a saída. Quando a Marina entra, um pensamento chama a Clear de volta à mesa (ver BeatMarinaArrives).</summary>
        private IEnumerator BeatWaitForMarina()
        {
            ShowMarinaPhone(false);   // o celular já está no bolso
            if (marinaCallPhone != null) marinaCallPhone.Disarm();
            if (clearChair == null || !clearChair.IsSeated) playerController.CanMove = true;
            if (playerInteraction != null) playerInteraction.InteractionEnabled = true;
            if (afterCallThought != null)
            {
                ShowThought(afterCallThought);
                yield return null;
                while (ThoughtSystem.Instance != null && ThoughtSystem.Instance.IsShowing) { UpdateSeatedStandHint(); yield return null; }
            }
            for (float waited = 0f; waited < marinaArrivalDelay; waited += Time.deltaTime)
            {
                UpdateSeatedStandHint();
                yield return null;
            }
            UpdateSeatedStandHint(false);
            AdvanceToBeat(Act1Beat.MarinaArrives);
        }

        /// <summary>Sentada nos beats livres (antes e depois da ligação), o aviso de levantar fica na tela: ela pode sair
        /// da mesa quando quiser. Some com o inventário, a vitrine, um diálogo ou a ligação.</summary>
        private void UpdateSeatedStandHint(bool allow = true)
        {
            if (standUpPrompt == null || clearChair == null) return;
            // o aviso ocupa o mesmo lugar da legenda: espera o pensamento acabar (como no despertar)
            bool show = allow && clearChair.IsSeated && clearChair.CanStandUp && !InventoryMenu.IsOpen && !ItemShowcase.IsShowing &&
                        (DialogueSystem.Instance == null || !DialogueSystem.Instance.IsShowing) &&
                        (ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);
            if (standUpPrompt.activeSelf != show) standUpPrompt.SetActive(show);
        }

        // Quando o pensamento de "vou sentar com ela" apareceu por último (Time.time; -1 = nunca).
        private float lastSitCueAt = -1f;

        private void ShowSitCue()
        {
            if (sitDownThought == null) return;
            ShowThought(sitDownThought);
            lastSitCueAt = Time.time;
        }

        /// <summary>Mostra/esconde o celular da mesa (renderers e colisores; o objeto segue ativo).</summary>
        private void ShowMarinaPhone(bool on)
        {
            if (marinaCallPhone == null) return;
            foreach (var r in marinaCallPhone.GetComponentsInChildren<Renderer>(true)) r.enabled = on;
            foreach (var c in marinaCallPhone.GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }

        private IEnumerator ShowThoughtAndWait(ThoughtData thought)
        {
            if (thought == null) yield break;
            ShowThought(thought);
            yield return null;
            yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);
        }

        // --- BEAT 3: MarinaArrives ----------------------------------------

        /// <summary>
        /// Posiciona a Marina na porta, ativa, e a manda caminhar até a mesa pela
        /// NavMesh. Ao chegar, ela senta na pose do <see cref="marinaSitPoint"/> — posição E
        /// rotação vêm do ponto, que é onde o level design definiu como ela encara a mesa.
        /// </summary>
        private IEnumerator BeatMarinaArrives()
        {
            if (marinaSpawnPoint != null)
                marina.transform.SetPositionAndRotation(marinaSpawnPoint.position, marinaSpawnPoint.rotation);

            marina.gameObject.SetActive(true);
            PlayDoorBell(marinaSpawnPoint);
            // (2026-12-22) a Clear pode estar andando pela cafeteria: o sino e o pensamento a chamam de volta à mesa
            if (clearChair != null && !clearChair.IsSeated) ShowSitCue();
            // Um frame para o NavMeshAgent registrar na malha após reativar.
            yield return null;

            if (marinaSitPoint != null)
            {
                marina.WalkTo(marinaSitPoint.position);
                yield return new WaitUntil(() => marina.HasArrived(marinaArriveThreshold));
                PlayAt(marinaChairSound, marinaSitPoint, 0.8f);
                marina.Sit(marinaSitPoint);
            }
            else
            {
                Debug.LogWarning("[Act1Director] marinaSitPoint não atribuído; Marina não caminha.", this);
            }

            AdvanceToBeat(Act1Beat.Conversation);
        }

        // --- BEAT 4: Conversation -----------------------------------------

        /// <summary>
        /// A conversa só começa com AMBAS sentadas. A Marina já sentou no beat
        /// anterior; aqui esperamos a Clear sentar (<see cref="SittableChair.IsSeated"/>),
        /// disparando um pensamento de incentivo se ela demorar. Então roda o
        /// diálogo e espera ele terminar.
        /// </summary>
        private IEnumerator BeatConversation()
        {
            yield return WaitClearSeated();

            // (2026-12-22) com o estudo: primeiro o cumprimento, depois as duas estudam (BeatStudy), e o resto da
            // conversa vem depois da meia hora.
            if (studySession != null && greetingDialogue != null)
            {
                ShowFaceToFace(greetingDialogue);
                yield return null;
                yield return new WaitUntil(() => DialogueSystem.Instance == null || !DialogueSystem.Instance.IsShowing);
                AdvanceToBeat(Act1Beat.Study);
                yield break;
            }

            ShowFaceToFace(cafeDialogue);
            yield return null;
            yield return new WaitUntil(() => DialogueSystem.Instance == null || !DialogueSystem.Instance.IsShowing);

            AdvanceToBeat(Act1Beat.MarinaLeaves);
        }

        // --- BEAT 4b: Study (2026-12-22) ----------------------------------

        /// <summary>
        /// As duas estudam meia hora (<see cref="CafeStudySession"/>): a Clear pega as anotações (vitrine de item
        /// novo), lê com a Marina escrevendo do outro lado, e a tela escurece para "30 minutos depois". Então vem o
        /// resto da conversa (a prova, a recursão, o fim de semana) e a Marina vai embora.
        /// </summary>
        private IEnumerator BeatStudy()
        {
            EnsureMarinaSeated();
            yield return WaitClearSeated();
            if (studySession != null)
                yield return studySession.Run(playerController, clearChair, playerInteraction);
            ShowFaceToFace(cafeDialogue);
            yield return null;
            yield return new WaitUntil(() => DialogueSystem.Instance == null || !DialogueSystem.Instance.IsShowing);
            AdvanceToBeat(Act1Beat.MarinaLeaves);
        }

        /// <summary>Salto de beat/retomada direto no estudo: a Marina já está sentada no lugar dela.</summary>
        private void EnsureMarinaSeated()
        {
            if (marina == null || marinaSitPoint == null || marina.gameObject.activeSelf) return;
            marina.transform.SetPositionAndRotation(marinaSitPoint.position, marinaSitPoint.rotation);
            marina.gameObject.SetActive(true);
            marina.Sit(marinaSitPoint);
        }

        /// <summary>Conversa PRESENCIAL (2026-12-12): close no rosto da Marina + texto digitado com clique. A Marina NÃO
        /// é regirada para encarar a Clear — ela mantém a pose do marinaSitPoint (ver Marina.FaceDirection).</summary>
        private void ShowFaceToFace(DialogueData dialogue)
        {
            if (DialogueSystem.Instance != null && dialogue != null && marina != null)
                DialogueSystem.Instance.ShowFaceToFace(dialogue, marina.transform);
            else
                ShowDialogue(dialogue);
        }

        /// <summary>Espera a Clear sentar. Pensamento de incentivo opcional depois de sitNudgeDelay e, se ela continuar
        /// andando por aí (2026-12-22: depois da ligação ela anda livre), de novo a cada callReminderInterval.</summary>
        private IEnumerator WaitClearSeated()
        {
            float waited = 0f;
            while (clearChair != null && !clearChair.IsSeated)
            {
                waited += Time.deltaTime;
                bool due = lastSitCueAt < 0f ? waited >= sitNudgeDelay
                                              : callReminderInterval > 0f && Time.time - lastSitCueAt >= callReminderInterval;
                if (due && sitDownThought != null && !InventoryMenu.IsOpen && !ItemShowcase.IsShowing &&
                    (ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing))
                    ShowSitCue();
                yield return null;
            }
        }

        // --- BEAT 5: MarinaLeaves -----------------------------------------

        /// <summary>
        /// A Marina levanta, caminha de volta à porta e some. Um pensamento da Clear
        /// pode fechar o beat.
        /// </summary>
        private IEnumerator BeatMarinaLeaves()
        {
            // (2026-12-22) o estudo já passou (salto/retomada também): ela leva o caderno e a caneta
            if (studySession != null) { studySession.ApplyAfterStudy(); studySession.MarinaPacksUp(); }
            if (marinaSpawnPoint != null)
            {
                marina.WalkTo(marinaSpawnPoint.position);
                yield return new WaitUntil(() => marina.HasArrived(marinaArriveThreshold));
            }

            PlayDoorBell(marinaSpawnPoint);
            marina.gameObject.SetActive(false);

            if (afterMarinaThought != null)
            {
                ShowThought(afterMarinaThought);
                yield return null;
                yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);
            }

            AdvanceToBeat(Act1Beat.ClearLeaves);
        }

        // --- BEAT 6: ClearLeaves ------------------------------------------

        /// <summary>
        /// A Clear levanta (se sentada) e vai até a porta. Ao entrar na zona de
        /// saída, marca o avanço para o <see cref="GameAct.ActJourney"/> (a rua até
        /// o prédio, ver <see cref="JourneyDirector"/>) e delega a transição de cena
        /// ao GameManager (persistente) — a coroutine roda NELE para sobreviver ao
        /// unload desta cena.
        /// </summary>
        private IEnumerator BeatClearLeaves()
        {
            // (2026-12-22) salto/retomada depois do estudo; ao levantar, o caderno volta para a mochila
            if (studySession != null) { studySession.ApplyAfterStudy(); studySession.ClearPacksUp(); }

            // Levanta da cadeira, se estiver sentada, e espera a transição terminar.
            if (clearChair != null && clearChair.IsSeated)
            {
                clearChair.StandUp();
                yield return new WaitUntil(() => !clearChair.IsSeated);
            }

            // Garante controle nas mãos do jogador para caminhar até a porta.
            playerController.CanMove = true;

            // Cue para ir embora ("Vamos embora..."). Não bloqueia: ela pode caminhar
            // até a porta enquanto o pensamento aparece.
            ShowThought(leaveThought);

            if (exitZone != null)
                yield return new WaitUntil(() => PlayerInZone(exitZone, exitRadius));
            else
                Debug.LogWarning("[Act1Director] exitZone não atribuída; transição não será disparada.", this);

            // O sino é a última coisa segura que ela ouve: dali em diante é a rua escurecendo.
            PlayDoorBell(exitZone);

            // Avança o ato e troca de cena via GameManager persistente. O Ato 1 NÃO
            // vai direto para a Recepção: entre eles há o PERCURSO (a caminhada pela
            // rua até o prédio), conduzido pelo JourneyDirector — é ELE quem marca
            // o Act2 e carrega a Recepção ao chegar no destino.
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToAct(GameAct.ActJourney, GameScene.Road);
            }
            else
            {
                Debug.LogError("[Act1Director] GameManager.Instance nulo; impossível transicionar para o Journey.", this);
            }

            ReleaseBeatRoutine();
        }

        // --- Áudio ---------------------------------------------------------

        /// <summary>Sino da porta na posição dada (a porta da cafeteria). Null-safe.</summary>
        private void PlayDoorBell(Transform where) => PlayAt(doorBellSound, where, doorBellVolume);

        /// <summary>
        /// Toca um clipe 3D num ponto da cena. Sem ponto, cai no AudioSource 2D do diretor —
        /// o som do roteiro nunca some por falta de referência. Null-safe no clipe.
        /// </summary>
        private void PlayAt(AudioClip clip, Transform where, float volume)
        {
            if (clip == null)
                return;

            if (where == null)
            {
                if (audioSource != null)
                    audioSource.PlayOneShot(clip, volume);
                return;
            }

            // Fonte temporária MEIO 3D: a direção vem da porta/cadeira, mas o salão é pequeno e
            // o sino precisa ser ouvido da mesa (o PlayClipAtPoint, 100% 3D com rolloff
            // logarítmico, o deixava quase inaudível a poucos metros).
            var go = new GameObject($"Sfx_{clip.name}");
            go.transform.position = where.position;
            AudioSource src = go.AddComponent<AudioSource>();
            src.spatialBlend = 0.6f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = 25f;
            src.PlayOneShot(clip, volume);
            Destroy(go, clip.length + 0.2f);
        }

        // --- Helpers -------------------------------------------------------
        // ShowThought/ShowDialogue vêm de DirectorUtility (using static).

        /// <summary>Encaixa a posição no chão do <see cref="groundMask"/> (ver <see cref="DirectorUtility.SnapToGround"/>).</summary>
        private Vector3 SnapToGround(Vector3 position) => DirectorUtility.SnapToGround(position, groundMask);

        /// <summary>True se o player está dentro do raio (XZ) da zona.</summary>
        private bool PlayerInZone(Transform zone, float radius) =>
            DirectorUtility.IsWithinRadiusXZ(playerController.transform.position, zone.position, radius);

#if UNITY_EDITOR
        // Visualiza os pontos-chave da cena no Editor para facilitar o setup.
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.magenta;
            if (spawnPoint != null)
                Gizmos.DrawWireSphere(spawnPoint.position, 0.3f);

            Gizmos.color = Color.yellow;
            if (standExitPoint != null)
            {
                Gizmos.DrawWireSphere(standExitPoint.position, 0.3f);
                // Seta curta indicando o yaw (para onde a Clear olha ao levantar).
                Gizmos.DrawLine(standExitPoint.position,
                    standExitPoint.position + standExitPoint.forward * 0.5f);
            }

            Gizmos.color = Color.green;
            if (marinaSpawnPoint != null)
                Gizmos.DrawWireSphere(marinaSpawnPoint.position, 0.3f);
            if (marinaSitPoint != null)
                Gizmos.DrawWireSphere(marinaSitPoint.position, 0.3f);

            Gizmos.color = Color.cyan;
            if (exitZone != null)
                Gizmos.DrawWireSphere(exitZone.position, exitRadius);
        }
#endif
    }
}
