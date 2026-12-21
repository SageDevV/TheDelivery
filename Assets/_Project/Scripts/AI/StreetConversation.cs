using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.AI
{
    /// <summary>
    /// DUPLA CONVERSANDO NA CALÇADA (Interlúdio, 2026-11-30). Dois figurantes parados frente a frente: a vez de falar
    /// passa de um para o outro (4–9 s cada), quem fala toca um clipe de fala e quem ouve um de escuta/parado, com
    /// crossfade. Opcional: um deles às vezes "atende o celular" (clipe próprio) e o outro espera. Quando a Clear passa
    /// perto (<see cref="lookDistance"/>), os dois viram o pescoço e a cabeça para ela — a rotação é somada por cima da
    /// animação no LateUpdate, em espaço de mundo (vale para o esqueleto Generic da Meshy, sem IK).
    /// Os estados do Animator têm o NOME dos clipes (ver RoadConversationSetup).
    /// </summary>
    public sealed class StreetConversation : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Member
        {
            public Animator animator;
            [Tooltip("Estados de FALA (um é sorteado a cada vez).")]
            public string[] talkStates;
            [Tooltip("Estados de ESCUTA / parado.")]
            public string[] listenStates;
            [Tooltip("Estado de 'atender o celular' (opcional).")]
            public string phoneState;
            [HideInInspector] public Transform head, neck;
            [HideInInspector] public float lookWeight;
            [HideInInspector] public string current;
        }

        [SerializeField] private Member a = new Member(), b = new Member();
        [SerializeField] private Vector2 turnSeconds = new Vector2(4f, 9f);
        [Tooltip("Chance, a cada troca, de quem tem phoneState atender o celular em vez de falar.")]
        [Range(0f, 1f)] [SerializeField] private float phoneChance = 0.25f;
        [SerializeField] private float crossFade = 0.45f;
        [Header("Reação à Clear")]
        [SerializeField] private float lookDistance = 3.2f;
        [SerializeField] private float maxYaw = 70f, maxPitch = 25f;

        private float nextTurn;
        private bool aTalks;
        private Transform clear;

        private void Start()
        {
            foreach (var m in new[] { a, b })
            {
                if (m.animator == null) continue;
                m.head = Find(m.animator.transform, "Head");
                m.neck = m.head != null ? m.head.parent : null;
                // começa num ponto diferente do clipe, para os dois não respirarem juntos
                Play(m, Pick(m.listenStates), Random.value);
            }
            aTalks = Random.value < 0.5f;
            nextTurn = Time.time + Random.Range(0.5f, 2f);
        }

        private static Transform Find(Transform t, string name)
        {
            if (t.name.EndsWith(name) || t.name.EndsWith(name + "_01")) return t;
            foreach (Transform c in t) { var r = Find(c, name); if (r != null) return r; }
            return null;
        }

        private static string Pick(string[] s) => s == null || s.Length == 0 ? null : s[Random.Range(0, s.Length)];

        private void Play(Member m, string state, float normalizedTime = -1f)
        {
            if (m.animator == null || string.IsNullOrEmpty(state) || state == m.current) return;
            int hash = Animator.StringToHash(state);
            if (!m.animator.HasState(0, hash)) return;
            if (normalizedTime >= 0f) m.animator.Play(hash, 0, normalizedTime);
            else m.animator.CrossFadeInFixedTime(hash, crossFade);
            m.current = state;
        }

        // --- Conversa livre com a Clear (2026-12-20, NPCInteractable) -------------------------------------------
        private Animator heldFor;

        /// <summary>A Clear puxou conversa com <paramref name="who"/>: a troca de turnos para, <paramref name="who"/> fica no Idle
        /// e o outro ouvindo (e segue virando a cabeça para ela); a cabeça de <paramref name="who"/> fica com o close do diálogo.</summary>
        public void HoldForTalk(Animator who, bool playIdle = true)
        {
            heldFor = who;
            Member other = who == a.animator ? b : a;
            Play(other, Pick(other.listenStates));
            // (2026-12-20, pedido) quem conversa com a Clear fica parado, no Idle, como ela (se o NPCInteractable não
            // trouxe o próprio — o Breathing Idle da Clear assado no esqueleto dele, estado "TalkIdle")
            if (!playIdle) return;
            Member held = who == a.animator ? a : b;
            if (held.animator != null && held.animator.HasState(0, Animator.StringToHash("Idle"))) Play(held, "Idle");
        }

        /// <summary>Fim da conversa livre: a dupla volta a conversar entre si.</summary>
        public void ReleaseTalk()
        {
            heldFor = null;
            nextTurn = Time.time + Random.Range(0.8f, 2f);
        }

        private void Update()
        {
            if (heldFor != null) return;
            if (Time.time < nextTurn) return;
            aTalks = !aTalks;
            Member talker = aTalks ? a : b, listener = aTalks ? b : a;
            if (!string.IsNullOrEmpty(talker.phoneState) && Random.value < phoneChance)
            {
                Play(talker, talker.phoneState);
                Play(listener, Pick(listener.listenStates));
            }
            else
            {
                Play(talker, Pick(talker.talkStates));
                Play(listener, Pick(listener.listenStates));
            }
            nextTurn = Time.time + Random.Range(turnSeconds.x, turnSeconds.y);
        }

        private void LateUpdate()
        {
            if (clear == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) clear = pc.CameraHolder != null ? pc.CameraHolder : pc.transform;
                if (clear == null) return;
            }
            foreach (var m in new[] { a, b })
            {
                if (m.animator == null || m.head == null) continue;
                if (m.animator == heldFor) { m.lookWeight = 0f; continue; }   // o close do diálogo cuida da cabeça dele
                Transform root = m.animator.transform;
                Vector3 to = clear.position - m.head.position;
                Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
                float yaw = Vector3.SignedAngle(root.forward, flat, Vector3.up);
                bool wants = flat.magnitude < lookDistance && Mathf.Abs(yaw) < 120f;
                m.lookWeight = Mathf.MoveTowards(m.lookWeight, wants ? 1f : 0f, Time.deltaTime * (wants ? 2.5f : 1.5f));
                if (m.lookWeight <= 0.001f) continue;
                yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw) * m.lookWeight;
                float pitch = Mathf.Clamp(-Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch) * m.lookWeight;
                // 40% no pescoço, 60% na cabeça
                if (m.neck != null)
                    m.neck.rotation = Quaternion.AngleAxis(yaw * 0.4f, Vector3.up) * Quaternion.AngleAxis(pitch * 0.4f, root.right) * m.neck.rotation;
                m.head.rotation = Quaternion.AngleAxis(yaw * 0.6f, Vector3.up) * Quaternion.AngleAxis(pitch * 0.6f, root.right) * m.head.rotation;
            }
        }

        /// <summary>Para testes: o estado atual de cada um e o peso do olhar.</summary>
        public string DebugState => $"A={a.current}({a.lookWeight:0.00}) B={b.current}({b.lookWeight:0.00})";
    }
}
