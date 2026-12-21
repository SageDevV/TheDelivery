using System.Collections;
using TheDelivery.AI;
using TheDelivery.Narrative;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheDelivery.Player
{
    /// <summary>
    /// Controla o ato de se esconder. Suporta dois modos, escolhidos pelo
    /// <see cref="HideSpot.CameraOnlyMode"/>:
    ///
    /// <list type="bullet">
    /// <item><b>Teleporte do player</b> (padrão): o GameObject Player inteiro é
    /// movido até a posição do hide spot. Usado em guarda-roupas, atrás de
    /// sofás — esconderijos em pé, onde a física do CharacterController não
    /// atrapalha.</item>
    /// <item><b>Apenas câmera</b>: o CharacterController é desabilitado e só o
    /// CameraHolder é desparentado e movido. O transform do Player permanece
    /// onde estava. Usado em esconderijos baixos (embaixo da cama) onde
    /// teleportar o player faria ele cair em geometria ou ficar com a câmera
    /// na altura errada.</item>
    /// </list>
    ///
    /// Em ambos os modos, o PlayerController desliga look/crouch/headbob quando
    /// <see cref="PlayerController.CanMove"/> == false, então é este script que
    /// lê a ação Look e aplica o clamp.
    /// </summary>
    public sealed class PlayerHiding : MonoBehaviour
    {
        private const string ActionMapName = "Player";
        private const string LookActionName = "Look";
        private const string InteractActionName = "Interact";
        private const string AntagonistTag = "Antagonist";

        public static PlayerHiding Instance { get; private set; }

        [Header("References")]
        [SerializeField] private PlayerController playerController;
        [Tooltip("CharacterController do player. Desabilitado apenas no modo cameraOnly.")]
        [SerializeField] private CharacterController characterController;
        [Tooltip("CameraHolder do player (filho do Player, pai da Main Camera).")]
        [SerializeField] private Transform cameraHolder;
        [SerializeField] private InputActionAsset inputActions;

        [Header("Transition")]
        [Tooltip("Duração (s) do Lerp de entrada/saída do esconderijo.")]
        [SerializeField] private float transitionDuration = 0.3f;
        [Tooltip("Modo teleporte: distância à frente onde o player reaparece ao sair (evita reaparecer dentro do móvel).")]
        [SerializeField] private float exitForwardOffset = 0.5f;

        [Header("Look enquanto escondido")]
        [Tooltip("Sensibilidade do mouse enquanto escondido. Deve casar com o PlayerController.")]
        [SerializeField] private float lookSensitivity = 0.08f;
        [Tooltip("Sensibilidade do analógico enquanto escondido. Deve casar com o PlayerController.")]
        [SerializeField] private float gamepadLookSensitivity = 140f;

        [Header("Detecção")]
        [Tooltip("Sensor de visão do antagonista. Se vazio, busca pela tag 'Antagonist' no Start.")]
        [SerializeField] private AIVision antagonistVision;
        [Tooltip("FSM do antagonista. Se vazio, busca pela tag 'Antagonist' no Start.")]
        [SerializeField] private AntagonistAI antagonistAI;

        /// <summary>True enquanto o player está dentro de um esconderijo.</summary>
        public bool IsHidden { get; private set; }

        /// <summary>Esconderijo atual (null quando não escondido).</summary>
        public HideSpot CurrentHideSpot { get; private set; }

        /// <summary>True durante o lerp de entrada/saída do esconderijo.</summary>
        public bool IsTransitioning => isTransitioning;

        /// <summary>
        /// True enquanto o antagonista está arrancando o player do esconderijo
        /// (<see cref="BeginCapture"/>): look e saída ficam travados, a câmera é de quem captura.
        /// </summary>
        public bool IsCaptured { get; private set; }

        /// <summary>CameraHolder do player (a câmera animada pela captura).</summary>
        public Transform CameraHolder => cameraHolder;

        private InputAction lookAction;
        private InputAction interactAction;

        // Estado comum aos dois modos.
        private float baseYaw;     // direção "central" do esconderijo (forward do HideSpot)
        private float hiddenYaw;   // offset de yaw atual, clampado, relativo a baseYaw
        private float hiddenPitch; // pitch atual, clampado, relativo a 0

        // Qual modo está ativo neste hide (precisamos lembrar entre Enter e Exit).
        private bool currentCameraOnly;

        // Estado modo "teleporte do player".
        private Vector3 savedPosition;
        private float savedYaw;
        private float entryPitch;

        // Estado modo "apenas câmera".
        private Transform savedCameraParent;
        private Vector3 savedCameraLocalPos;
        private Quaternion savedCameraLocalRot;
        // 2026-12-19: plano de corte da câmera, baixado enquanto ela está num vão baixo (mesa, cama) para o
        // tampo a poucos centímetros não "abrir" na tela; restaurado na saída.
        private Camera nearClipCamera;
        private float savedNearClip = -1f;
        private const float LowSpotNearClip = 0.05f;

        private bool isTransitioning;
        private Coroutine transitionRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[PlayerHiding] Instância duplicada — destruindo a nova.", this);
                Destroy(this);
                return;
            }
            Instance = this;

            if (playerController == null || characterController == null || cameraHolder == null || inputActions == null)
            {
                Debug.LogError("[PlayerHiding] Referências não atribuídas no Inspector.", this);
                enabled = false;
                return;
            }

            InputActionMap map = inputActions.FindActionMap(ActionMapName, throwIfNotFound: true);
            lookAction = map.FindAction(LookActionName, throwIfNotFound: true);
            interactAction = map.FindAction(InteractActionName, throwIfNotFound: true);
        }

        private void Start()
        {
            // Resolve as referências do antagonista (a regra do esconderijo comprometido
            // precisa saber se ele estava vendo o player no instante da entrada).
            if (antagonistVision == null || antagonistAI == null)
            {
                GameObject antagonist = GameObject.FindGameObjectWithTag(AntagonistTag);
                if (antagonist != null)
                {
                    if (antagonistVision == null) antagonistVision = antagonist.GetComponent<AIVision>();
                    if (antagonistAI == null) antagonistAI = antagonist.GetComponent<AntagonistAI>();
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (!IsHidden || isTransitioning || IsCaptured)
                return;

            HandleHiddenLook(Time.deltaTime);

            if (interactAction.WasPressedThisFrame())
                ExitHideSpot();
        }

        // --- API pública ---------------------------------------------------

        public void EnterHideSpot(HideSpot spot)
        {
            if (IsHidden || isTransitioning || spot == null)
                return;

            Transform hide = spot.GetHidePosition();
            if (hide == null)
                return;

            // Captura a visibilidade ANTES de IsHidden virar true — depois disso o
            // AIVision passa a ignorar o player e CanSeePlayer cairia para false.
            bool wasSeenEntering = antagonistVision != null && antagonistVision.CanSeePlayer;

            CurrentHideSpot = spot;
            IsHidden = true;
            currentCameraOnly = spot.CameraOnlyMode;

            baseYaw = NormalizeAngle(hide.eulerAngles.y);
            hiddenYaw = 0f;
            hiddenPitch = 0f;

            playerController.CanMove = false;

            if (spot.EnterThought != null && ThoughtSystem.Instance != null)
                ThoughtSystem.Instance.Show(spot.EnterThought);

            if (currentCameraOnly)
                EnterCameraOnly(hide);
            else
                EnterPlayerTeleport(hide);

            // Esconderijo comprometido: o antagonista viu o player entrar e virá tirá-lo daqui.
            if (wasSeenEntering && antagonistAI != null)
                antagonistAI.OnPlayerHidWhileSeen(spot);
        }

        /// <summary>
        /// O antagonista pegou o player no esconderijo: trava look e saída e entrega a
        /// câmera a quem captura (que a anima em world space). Encerrar com <see cref="ForceRelease"/>.
        /// </summary>
        public void BeginCapture()
        {
            if (!IsHidden)
                return;

            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }
            isTransitioning = false;
            IsCaptured = true;
        }

        /// <summary>
        /// Tira o player do esconderijo NA HORA, sem lerp (usado atrás da tela preta, após a
        /// captura, ou num reinício de beat): devolve a câmera ao corpo na pose original,
        /// religa o CharacterController e zera o estado. NÃO devolve o CanMove — quem chama
        /// decide quando o player volta a andar.
        /// </summary>
        public void ForceRelease()
        {
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }
            isTransitioning = false;

            if (IsHidden)
            {
                if (currentCameraOnly)
                {
                    cameraHolder.SetParent(savedCameraParent, worldPositionStays: false);
                    cameraHolder.localPosition = savedCameraLocalPos;
                    cameraHolder.localRotation = savedCameraLocalRot;
                    characterController.enabled = true;
                    RestoreNearClip();
                }
                else
                {
                    Vector3 forward = Quaternion.Euler(0f, savedYaw, 0f) * Vector3.forward;
                    bool ccWasEnabled = characterController.enabled;
                    characterController.enabled = false; // teleporte limpo
                    playerController.transform.SetPositionAndRotation(
                        savedPosition + forward * exitForwardOffset,
                        Quaternion.Euler(0f, savedYaw, 0f));
                    characterController.enabled = ccWasEnabled;
                    cameraHolder.localPosition = savedCameraLocalPos;
                    cameraHolder.localRotation = Quaternion.Euler(entryPitch, 0f, 0f);
                }
            }

            IsHidden = false;
            IsCaptured = false;
            CurrentHideSpot = null;
        }

        public void ExitHideSpot()
        {
            if (!IsHidden || isTransitioning || IsCaptured)
                return;

            if (currentCameraOnly)
                ExitCameraOnly();
            else
                ExitPlayerTeleport();
        }

        // --- Modo: teleporte do player (guarda-roupa, atrás do sofá, etc.) -

        private void EnterPlayerTeleport(Transform hide)
        {
            savedPosition = playerController.transform.position;
            savedYaw = NormalizeAngle(playerController.transform.eulerAngles.y);
            entryPitch = NormalizeAngle(cameraHolder.localEulerAngles.x);
            savedCameraLocalPos = cameraHolder.localPosition; // restaurado no ForceRelease (a captura mexe na câmera)

            StartPlayerTransition(hide.position, baseYaw, 0f, finishHidden: true);
        }

        private void ExitPlayerTeleport()
        {
            Vector3 forward = Quaternion.Euler(0f, savedYaw, 0f) * Vector3.forward;
            Vector3 target = savedPosition + forward * exitForwardOffset;
            StartPlayerTransition(target, savedYaw, entryPitch, finishHidden: false);
        }

        // --- Modo: apenas câmera (esconderijos baixos como embaixo da cama) -

        private void EnterCameraOnly(Transform hide)
        {
            savedCameraParent = cameraHolder.parent;
            savedCameraLocalPos = cameraHolder.localPosition;
            savedCameraLocalRot = cameraHolder.localRotation;

            // Trava o transform do player no lugar.
            characterController.enabled = false;

            // Desparenta a câmera para controlar a posição mundial direta,
            // sem eye height nem head bob somando.
            cameraHolder.SetParent(null, worldPositionStays: true);
            LowerNearClip();

            Quaternion targetRot = Quaternion.Euler(0f, baseYaw, 0f);
            StartWorldTransition(CameraOnlyPath(cameraHolder.position, hide.position, entering: true), targetRot, finishHidden: true);
        }

        private void ExitCameraOnly()
        {
            // 2026-12-19: com ponto de passagem (vão sob a mesa), sai pelo mesmo caminho em world space —
            // rente ao chão até fora do vão, sobe, e só então volta ao corpo; reata no fim.
            if (CurrentHideSpot != null && CurrentHideSpot.InteriorWaypoint != null && savedCameraParent != null)
            {
                Vector3 eye = savedCameraParent.TransformPoint(savedCameraLocalPos);
                Quaternion rot = savedCameraParent.rotation * savedCameraLocalRot;
                StartWorldTransition(CameraOnlyPath(cameraHolder.position, eye, entering: false), rot, finishHidden: false);
                return;
            }

            // Reata a câmera ao player mantendo a posição mundial; o Lerp que
            // segue acontece em local space até a pose original, sem saltos.
            cameraHolder.SetParent(savedCameraParent, worldPositionStays: true);
            StartLocalTransition(savedCameraLocalPos, savedCameraLocalRot);
        }

        /// <summary>
        /// Caminho da câmera no modo cameraOnly. Sem <see cref="HideSpot.InteriorWaypoint"/>: reta (como sempre foi).
        /// Com ele (o ponto rente ao chão logo FORA do vão): entrando, vai na altura do olho até em cima do ponto,
        /// desce, e entra deslizando; saindo, o inverso. Assim a câmera nunca corta o tampo da mesa.
        /// </summary>
        private Vector3[] CameraOnlyPath(Vector3 from, Vector3 to, bool entering)
        {
            Transform via = CurrentHideSpot != null ? CurrentHideSpot.InteriorWaypoint : null;
            if (via == null)
                return new[] { from, to };
            Vector3 w = via.position;
            return entering
                ? new[] { from, new Vector3(w.x, from.y, w.z), w, to }
                : new[] { from, w, new Vector3(w.x, to.y, w.z), to };
        }

        /// <summary>Ponto a uma fração (0..1) do comprimento de uma polilinha.</summary>
        public static Vector3 AlongPath(Vector3[] path, float k)
        {
            float total = 0f;
            for (int i = 1; i < path.Length; i++) total += Vector3.Distance(path[i - 1], path[i]);
            float d = Mathf.Clamp01(k) * total;
            for (int i = 1; i < path.Length; i++)
            {
                float seg = Vector3.Distance(path[i - 1], path[i]);
                if (d <= seg || i == path.Length - 1)
                    return Vector3.MoveTowards(path[i - 1], path[i], d);
                d -= seg;
            }
            return path[path.Length - 1];
        }

        private void LowerNearClip()
        {
            nearClipCamera = cameraHolder.GetComponentInChildren<Camera>();
            if (nearClipCamera == null || savedNearClip >= 0f) return;
            savedNearClip = nearClipCamera.nearClipPlane;
            nearClipCamera.nearClipPlane = Mathf.Min(savedNearClip, LowSpotNearClip);
        }

        private void RestoreNearClip()
        {
            if (nearClipCamera != null && savedNearClip >= 0f)
                nearClipCamera.nearClipPlane = savedNearClip;
            savedNearClip = -1f;
            nearClipCamera = null;
        }

        // --- Câmera enquanto escondido ------------------------------------

        private void HandleHiddenLook(float dt)
        {
            Vector2 input = lookAction.ReadValue<Vector2>();

            bool fromGamepad = lookAction.activeControl?.device is Gamepad;
            float yawDelta, pitchDelta;

            if (fromGamepad)
            {
                yawDelta = input.x * gamepadLookSensitivity * dt;
                pitchDelta = input.y * gamepadLookSensitivity * dt;
            }
            else
            {
                yawDelta = input.x * lookSensitivity;
                pitchDelta = input.y * lookSensitivity;
            }

            float maxYaw = CurrentHideSpot.MaxYawAngle;
            float maxPitch = CurrentHideSpot.MaxPitchAngle;

            hiddenYaw = Mathf.Clamp(hiddenYaw + yawDelta, -maxYaw, maxYaw);
            hiddenPitch = Mathf.Clamp(hiddenPitch - pitchDelta, -maxPitch, maxPitch);

            if (currentCameraOnly)
            {
                // Câmera está desparentada: aplica rotação em world space.
                cameraHolder.rotation = Quaternion.Euler(hiddenPitch, baseYaw + hiddenYaw, 0f);
            }
            else
            {
                // Modo teleporte: yaw no corpo (transform do player), pitch no
                // cameraHolder local (filho do player).
                playerController.transform.rotation = Quaternion.Euler(0f, baseYaw + hiddenYaw, 0f);
                cameraHolder.localRotation = Quaternion.Euler(hiddenPitch, 0f, 0f);
            }
        }

        // --- Transições ---------------------------------------------------

        // Modo teleporte: lerp do GameObject Player + pitch local da câmera.
        private void StartPlayerTransition(Vector3 targetPos, float targetYaw, float targetPitch, bool finishHidden)
        {
            if (transitionRoutine != null)
                StopCoroutine(transitionRoutine);
            transitionRoutine = StartCoroutine(PlayerTransitionRoutine(targetPos, targetYaw, targetPitch, finishHidden));
        }

        private IEnumerator PlayerTransitionRoutine(Vector3 targetPos, float targetYaw, float targetPitch, bool finishHidden)
        {
            isTransitioning = true;

            Vector3 startPos = playerController.transform.position;
            var waypoint = CurrentHideSpot != null ? CurrentHideSpot.InteriorWaypoint : null;
            Vector3 corner = waypoint != null ? waypoint.position : startPos;
            float firstLeg = Vector3.Distance(startPos, corner);
            float pathLength = firstLeg + Vector3.Distance(corner, targetPos);
            float startYaw = NormalizeAngle(playerController.transform.eulerAngles.y);
            float startPitch = NormalizeAngle(cameraHolder.localEulerAngles.x);

            float dur = Mathf.Max(0.0001f, transitionDuration);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                float distance = k * pathLength;
                playerController.transform.position = distance < firstLeg
                    ? Vector3.MoveTowards(startPos, corner, distance)
                    : Vector3.MoveTowards(corner, targetPos, distance - firstLeg);
                playerController.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(startYaw, targetYaw, k), 0f);
                cameraHolder.localRotation = Quaternion.Euler(Mathf.LerpAngle(startPitch, targetPitch, k), 0f, 0f);
                yield return null;
            }

            playerController.transform.position = targetPos;
            playerController.transform.rotation = Quaternion.Euler(0f, targetYaw, 0f);
            cameraHolder.localRotation = Quaternion.Euler(targetPitch, 0f, 0f);

            isTransitioning = false;
            transitionRoutine = null;

            if (!finishHidden)
            {
                IsHidden = false;
                CurrentHideSpot = null;
                playerController.CanMove = true;
            }
        }

        // Modo cameraOnly — entrada (e saída com ponto de passagem): câmera desparentada percorrendo o
        // caminho em world space. finishHidden=false = saída: no fim reata a câmera ao corpo e devolve o controle.
        private void StartWorldTransition(Vector3[] path, Quaternion targetRot, bool finishHidden)
        {
            if (transitionRoutine != null)
                StopCoroutine(transitionRoutine);
            transitionRoutine = StartCoroutine(WorldTransitionRoutine(path, targetRot, finishHidden));
        }

        private IEnumerator WorldTransitionRoutine(Vector3[] path, Quaternion targetRot, bool finishHidden)
        {
            isTransitioning = true;

            Quaternion startRot = cameraHolder.rotation;
            Vector3 targetPos = path[path.Length - 1];

            // caminho com desvio (agachar e entrar no vão) é mais longo que a reta: dá um pouco mais de tempo
            float dur = Mathf.Max(0.0001f, transitionDuration * (path.Length > 2 ? 2.2f : 1f));
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                cameraHolder.position = path.Length > 2 ? AlongPath(path, k) : Vector3.Lerp(path[0], targetPos, k);
                cameraHolder.rotation = Quaternion.Slerp(startRot, targetRot, k);
                yield return null;
            }

            cameraHolder.position = targetPos;
            cameraHolder.rotation = targetRot;

            isTransitioning = false;
            transitionRoutine = null;

            if (!finishHidden)
            {
                cameraHolder.SetParent(savedCameraParent, worldPositionStays: false);
                cameraHolder.localPosition = savedCameraLocalPos;
                cameraHolder.localRotation = savedCameraLocalRot;
                RestoreNearClip();
                IsHidden = false;
                CurrentHideSpot = null;
                characterController.enabled = true;
                playerController.CanMove = true;
            }
        }

        // Modo cameraOnly — saída: lerp em local space até a pose original
        // salva e devolve o controle ao PlayerController (reabilitando o CC).
        private void StartLocalTransition(Vector3 targetLocalPos, Quaternion targetLocalRot)
        {
            if (transitionRoutine != null)
                StopCoroutine(transitionRoutine);
            transitionRoutine = StartCoroutine(LocalTransitionRoutine(targetLocalPos, targetLocalRot));
        }

        private IEnumerator LocalTransitionRoutine(Vector3 targetLocalPos, Quaternion targetLocalRot)
        {
            isTransitioning = true;

            Vector3 startLocalPos = cameraHolder.localPosition;
            Quaternion startLocalRot = cameraHolder.localRotation;

            float dur = Mathf.Max(0.0001f, transitionDuration);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                cameraHolder.localPosition = Vector3.Lerp(startLocalPos, targetLocalPos, k);
                cameraHolder.localRotation = Quaternion.Slerp(startLocalRot, targetLocalRot, k);
                yield return null;
            }

            cameraHolder.localPosition = targetLocalPos;
            cameraHolder.localRotation = targetLocalRot;

            isTransitioning = false;
            transitionRoutine = null;

            RestoreNearClip();
            IsHidden = false;
            CurrentHideSpot = null;
            characterController.enabled = true;
            playerController.CanMove = true;
        }

        // --- Utilitários ---------------------------------------------------

        /// <summary>Normaliza um ângulo em graus para o intervalo (-180, 180].</summary>
        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f)
                angle -= 360f;
            else if (angle < -180f)
                angle += 360f;
            return angle;
        }
    }
}
