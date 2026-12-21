using System;
using TheDelivery.Player;
using TheDelivery.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheDelivery.Interaction
{
    /// <summary>
    /// Detector de objetos interativos no player. Faz um SphereCast a partir do
    /// centro da câmera; o raio (em vez de um raycast fino) reduz o "flicker" ao
    /// mirar na borda de colliders. Não conhece a UI — apenas dispara eventos.
    /// </summary>
    public sealed class PlayerInteraction : MonoBehaviour
    {
        private const string ActionMapName = "Player";
        private const string InteractActionName = "Interact";

        [Header("Input")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Referências")]
        [Tooltip("Câmera de onde parte a detecção (a Main Camera do player).")]
        [SerializeField] private Camera playerCamera;

        [Header("Detecção")]
        [Tooltip("Alcance da interação em metros.")]
        [SerializeField] private float range = 2.5f;
        [Tooltip("Raio do SphereCast. Maior = mais tolerante a mira imprecisa, menos flicker.")]
        [SerializeField] private float castRadius = 0.1f;
        [Tooltip("Apenas estas layers são testadas (crie uma layer 'Interactable').")]
        [SerializeField] private LayerMask interactableMask = ~0;

        /// <summary>Objeto atualmente no foco da mira (null se nenhum). Reavaliado por frame.</summary>
        public IInteractable Current { get; private set; }

        /// <summary>A tecla de interagir foi apertada NESTE quadro sem nada interativo na mira (ex.: no Ato 5, o F
        /// sem alvo liga/desliga a lanterna do celular). Falso quando a interação está desligada (cutscenes).</summary>
        public bool PressedOnNothing { get; private set; }

        /// <summary>Habilita/desabilita a interação inteira (cutscenes). Espelha o padrão de PlayerController.CanMove.</summary>
        public bool InteractionEnabled { get; set; } = true;

        /// <summary>Disparado quando o objeto em foco MUDA (novo objeto ou null). Para UI/SFX.</summary>
        public event Action<IInteractable> FocusChanged;

        private InputAction interactAction;
        private PlayerController player;
        private LoreNoteReader reader;
        private Component currentBehaviour; // referência concreta para detectar destruição/desativação
        private string cachedKeyDisplay = "F";

        private void Awake()
        {
            player = GetComponentInParent<PlayerController>();
            if (inputActions == null)
            {
                Debug.LogError("[PlayerInteraction] InputActionAsset não atribuído.", this);
                enabled = false;
                return;
            }

            if (playerCamera == null)
                playerCamera = Camera.main;

            InputActionMap map = inputActions.FindActionMap(ActionMapName, throwIfNotFound: true);
            interactAction = map.FindAction(InteractActionName, throwIfNotFound: true);

            // Binding index 0 = teclado (F).
            try { cachedKeyDisplay = interactAction.GetBindingDisplayString(0); }
            catch { cachedKeyDisplay = "F"; }
        }

        private void OnEnable() => interactAction?.Enable();

        private void OnDisable()
        {
            if (reader != null) reader.Close();
            PressedOnNothing = false;
            interactAction?.Disable();
            ClearFocus();
        }

        private void Update()
        {
            if (reader != null && reader.IsOpen)
            {
                PressedOnNothing = false;
                if (!CanRead || InteractPressedThisFrame() ||
                    !reader.InReach(playerCamera.transform.position, range + castRadius + 0.15f))
                    reader.Close();
                return;
            }
            if (!InteractionEnabled)
            {
                PressedOnNothing = false;
                ClearFocus();
                return;
            }

            DetectTarget();

            bool pressed = interactAction.WasPressedThisFrame();
            PressedOnNothing = pressed && (Current == null || !Current.CanInteract);
            if (Current != null && Current.CanInteract && pressed)
                Current.Interact(this);
        }

        private void DetectTarget()
        {
            IInteractable found = null;

            Transform cam = playerCamera.transform;
            Ray ray = new Ray(cam.position, cam.forward);

            if (Physics.SphereCast(ray, castRadius, out RaycastHit hit, range,
                    interactableMask, QueryTriggerInteraction.Collide))
            {
                // GetComponentInParent: collider pode estar num filho (mesh),
                // script na raiz do prefab (ex: pivô da porta).
                found = Pick(hit.collider);
                if (found is LoreNote)
                {
                    // A máscara do foco inclui só Default e Interactable. Uma parede
                    // de cenário em outra layer também precisa esconder o papel.
                    Vector3 toPage = hit.point - cam.position;
                    if (!CanRead || Physics.Raycast(cam.position, toPage, toPage.magnitude - 0.01f,
                        Physics.DefaultRaycastLayers & ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
                        found = null;
                }
                // Um GATILHO do roteiro já gasto (ex.: "Falar com o morador" depois da conversa) na frente de um NPC
                // não esconde a conversa livre dele. Só atravessa gatilhos sem interação disponível — parede, móvel ou
                // qualquer collider sólido continua bloqueando.
                if ((found == null || !found.CanInteract) && hit.collider.isTrigger)
                {
                    var npc = NpcBehindSpentTriggers(ray);
                    if (npc != null) found = npc;
                }
            }

            // Só notifica quando a referência realmente troca (anti-flicker).
            if (!ReferenceEquals(found, Current))
            {
                Current = found;
                currentBehaviour = found as Component;
                FocusChanged?.Invoke(Current);
            }
            else if (Current != null && currentBehaviour == null)
            {
                // Objeto foi destruído/desativado enquanto estava em foco.
                ClearFocus();
            }
        }

        private readonly System.Collections.Generic.List<IInteractable> candidates = new System.Collections.Generic.List<IInteractable>(4);
        private readonly RaycastHit[] behind = new RaycastHit[12];

        /// <summary>O NPC de conversa livre disponível logo atrás de gatilhos sem interação disponível (o primeiro collider
        /// sólido ou interativo disponível no caminho encerra a busca).</summary>
        private NPCInteractable NpcBehindSpentTriggers(Ray ray)
        {
            int n = Physics.SphereCastNonAlloc(ray, castRadius, behind, range, interactableMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(behind, 0, n, HitDistance.Instance);
            for (int i = 0; i < n; i++)
            {
                var c = behind[i].collider;
                if (c == null) continue;
                var npc = c.GetComponentInParent<NPCInteractable>();
                if (npc != null) return npc.CanInteract ? npc : null;
                if (!c.isTrigger) return null;                       // parede / móvel
                var other = c.GetComponentInParent<IInteractable>();
                if (other != null && other.CanInteract) return null; // outro interativo disponível vem antes
            }
            return null;
        }

        private sealed class HitDistance : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistance Instance = new HitDistance();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        /// <summary>
        /// O interativo do collider mirado. Com mais de um no mesmo personagem (2026-12-20: a conversa livre do
        /// <see cref="NPCInteractable"/> ao lado de uma fala do roteiro, ex.: "Falar com o policial"), o do ROTEIRO tem
        /// prioridade quando está disponível; a conversa livre só vale quando ele não está; sem nenhum disponível, fica o
        /// primeiro (comportamento antigo: o prompt some sozinho). Sem conversa livre na hierarquia, nada muda: vale o
        /// interativo mais próximo do collider, como sempre.
        /// </summary>
        private IInteractable Pick(Collider c)
        {
            c.GetComponentsInParent(false, candidates);
            if (candidates.Count == 0) return null;
            NPCInteractable npc = null;
            foreach (var i in candidates) if (i is NPCInteractable n) { npc = n; break; }
            if (npc == null || candidates.Count == 1) return candidates[0];
            foreach (var i in candidates) if (!(i is NPCInteractable) && i.CanInteract) return i;
            return npc.CanInteract ? npc : candidates[0];
        }

        private bool CanRead => InteractionEnabled && !PauseMenu.IsPaused &&
            (player == null || player.CanMove) &&
            (GameOverManager.Instance == null || !GameOverManager.Instance.IsActive);

        internal void ReadNote(LoreNote note)
        {
            if (!CanRead) return;
            if (reader == null) reader = LoreNoteReader.Create(transform);
            reader.Open(note, GetInteractKeyDisplay());
            ClearFocus();
        }

        private void ClearFocus()
        {
            if (Current == null)
                return;

            Current = null;
            currentBehaviour = null;
            FocusChanged?.Invoke(null);
        }

        /// <summary>String da tecla para a UI montar "[E] Abrir". Atualiza com remapeamento.</summary>
        public string GetInteractKeyDisplay() => cachedKeyDisplay;

        public bool InteractHeld => interactAction != null && interactAction.IsPressed();

        /// <summary>
        /// True no frame em que a tecla de interação foi pressionada, INDEPENDENTE de haver
        /// algo em foco no raycast E de <see cref="InteractionEnabled"/> — reporta o aperto
        /// CRU da ação (como o Espaço lido direto no teclado). Para objetos que ASSUMEM a
        /// câmera ao interagir e por isso perdem o foco (o SphereCast deixa de mirá-los), e
        /// que ainda precisam ler a tecla mesmo com a interação do MUNDO desligada — ex.:
        /// <see cref="SittableChair"/>, que ao sentar DESLIGA a interação (para o raycast não
        /// mirar um HideSpot à frente e oferecer "Esconder-se"), mas precisa LEVANTAR com a
        /// mesma tecla. Quem chama decide quando faz sentido usar (o SittableChair só o
        /// consulta enquanto sentado e com o levantar permitido). Respeita o remapeamento.
        /// </summary>
        public bool InteractPressedThisFrame() =>
            interactAction != null && interactAction.WasPressedThisFrame();
    }
}
