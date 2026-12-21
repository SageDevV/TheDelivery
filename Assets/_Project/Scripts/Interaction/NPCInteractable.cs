using System.Collections;
using System.Collections.Generic;
using TheDelivery.Act6;
using TheDelivery.AI;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using UnityEngine;

namespace TheDelivery.Interaction
{
    /// <summary>
    /// CONVERSA LIVRE COM NPC (2026-12-20, todos os atos). Mirar no NPC e apertar F ("[F] Conversar") fora dos eventos do
    /// roteiro abre uma mini conversa do <see cref="NpcTalkBank"/> dele, no mesmo diálogo presencial do jogo (close no
    /// rosto, texto digitado com clique por letra; os pensamentos continuam separados e sem clique).
    /// <list type="bullet">
    /// <item><b>Detecção:</b> a mesma do resto do jogo (<see cref="PlayerInteraction"/>, mira + 2,5 m). Um colisor de
    /// gatilho na layer Interactable é criado no Awake no tamanho do corpo (NPCs da Meshy não têm colisor).</item>
    /// <item><b>Bloqueios:</b> só aceita com a Clear andando livre (cutscene, esconderijo, captura, pausa, inventário,
    /// vitrine, outro diálogo ou game over bloqueiam), sem antagonista desconfiado/caçando por perto, fora do intervalo
    /// depois da última conversa e quando a rotina do NPC deixa. Hostis nunca têm este componente (ou marcam
    /// <see cref="hostile"/>); o diretor do ato pode travar com <see cref="Blocked"/>.</item>
    /// <item><b>Prioridade do roteiro:</b> se o mesmo personagem tem uma fala do roteiro disponível (outro
    /// <see cref="IInteractable"/>), o <see cref="PlayerInteraction"/> escolhe a do roteiro.</item>
    /// <item><b>Rotina:</b> pausa e volta ao estado anterior — dupla da calçada (<see cref="StreetConversation"/>: para a
    /// troca de turnos e ele fica no Idle), morador do Ato 6 (<see cref="Act6Morador"/>: para de varrer,
    /// encosta a vassoura, conversa e volta a varrer, só depois da conversa do roteiro), figurantes da Cafeteria (param a atividade e ficam no Breathing Idle, o mesmo da Clear, assado no esqueleto de cada um; ver <see cref="idleState"/>).</item>
    /// </list>
    /// A conversa roda no <see cref="PlayerInteraction"/> (não neste objeto): se o NPC sumir no meio (o anoitecer apaga os
    /// figurantes), a fala é cortada e a Clear é solta do mesmo jeito.
    /// </summary>
    public enum NpcVoice { Male, Female }

    [DisallowMultipleComponent]
    public sealed class NPCInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private NpcTalkBank bank;
        [SerializeField] private string prompt = "Conversar";

        [Header("Close no rosto (DialogueSystem.FocusOn)")]
        [Tooltip("Plano médio (rosto + ombros + mãos) para quem gesticula.")]
        [SerializeField] private bool mediumShot;
        [Tooltip("false = a câmera nunca desce abaixo da altura do rosto (quem pende a cabeça seria filmado de baixo).")]
        [SerializeField] private bool allowTilt = true;
        [Tooltip("Graus: negativo = de baixo (ameaça), positivo = de cima.")]
        [SerializeField] private float shotAngle;

        [Header("Corpo")]
        [Tooltip("Em pé: vira o corpo para a Clear antes do close (o close filma pela frente) e volta depois. Sentados: desligado.")]
        [SerializeField] private bool turnToClear = true;

        [Header("Idle na conversa")]
        [Tooltip("Estado do Animator tocado enquanto conversa (o mesmo Breathing Idle da Clear, assado no esqueleto dele). Vazio = a rotina cuida (dupla da calçada, morador).")]
        [SerializeField] private string idleState = "";

        [Header("Reação ao ser chamado")]
        [Tooltip("Voz do \"Hm?\" que ele solta quando a Clear o chama (clipes em Resources/NpcTalkHm: Hm_Male_* / Hm_Female_*).")]
        [SerializeField] private NpcVoice voice = NpcVoice.Male;
        [Tooltip("Ajuste fino de tom deste NPC sobre o take (1 = original).")]
        [Range(0.85f, 1.15f)] [SerializeField] private float hmPitch = 1f;
        [Range(0f, 1f)] [SerializeField] private float hmVolume = 0.9f;

        [Header("Alcance")]
        [Tooltip("Raio do colisor de gatilho criado em volta do corpo (m).")]
        [SerializeField] private float colliderRadius = 0.4f;

        [Header("Bloqueio")]
        [Tooltip("Hostil / cena de morte: nunca conversa.")]
        [SerializeField] private bool hostile;

        /// <summary>Trava por roteiro (o diretor do ato liga enquanto o NPC é dele).</summary>
        public bool Blocked { get; set; }
        public bool Talking { get; private set; }
        public NpcTalkBank Bank => bank;
        /// <summary>O NPC em conversa livre agora (null = nenhum).</summary>
        public static NPCInteractable Active { get; private set; }

        private Animator animator;
        private StreetConversation pair;
        private Act6Morador resident;
        private Act6Director act6;
        private PlayerController player;
        private float readyAt;
        private int talks;
        private readonly List<int> recent = new List<int>();
        private int restStateHash;

        // (2026-12-21, pedido) ponto de origem: depois da conversa ele volta para cá (posição e giro). Guardado em relação ao
        // pai, na primeira conversa; outro script que o mude de lugar de verdade (mais de RehomeDistance) refaz a origem.
        private Vector3 homeLocalPos;
        private Quaternion homeLocalRot = Quaternion.identity;
        private bool homeSet;
        private int moveToken;
        private const float RehomeDistance = 2.5f;
        /// <summary>Testes: grava o "antes" da volta ao ponto de origem (Temp/NpcReturnHomeOff.flag).</summary>
        public static bool ReturnHomeBypass;
        /// <summary>Para os testes: a origem em coordenadas do mundo (false = ainda não guardada).</summary>
        public bool TryGetHome(out Vector3 pos, out Quaternion rot)
        {
            Transform p = transform.parent;
            pos = p != null ? p.TransformPoint(homeLocalPos) : homeLocalPos;
            rot = p != null ? p.rotation * homeLocalRot : homeLocalRot;
            return homeSet;
        }

        private static readonly List<AntagonistAI> Threats = new List<AntagonistAI>();
        private static float threatsScannedAt = -10f;

        public void Configure(NpcTalkBank talkBank, bool medium, bool tilt, float angle, bool turn, float radius, string idle, NpcVoice npcVoice, float pitch = 1f)
        {
            bank = talkBank; mediumShot = medium; allowTilt = tilt; shotAngle = angle; turnToClear = turn; colliderRadius = radius; idleState = idle ?? "";
            voice = npcVoice; hmPitch = pitch;
        }

        public NpcVoice Voice => voice;
        /// <summary>O último "Hm?" tocado por qualquer NPC (nome do clipe; null = nenhum clipe disponível). Para os testes.</summary>
        public static string LastHm { get; private set; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            pair = GetComponentInParent<StreetConversation>();
            resident = GetComponent<Act6Morador>();
            if (resident != null) turnToClear = false;   // a rotina dele já termina de frente para a Clear
            EnsureCollider();
        }

        /// <summary>Gatilho na layer Interactable, do tamanho do corpo: a mira do <see cref="PlayerInteraction"/> acha o NPC.</summary>
        private void EnsureCollider()
        {
            var child = transform.Find("TalkCollider");
            if (child == null)
            {
                child = new GameObject("TalkCollider").transform;
                child.SetParent(transform, false);
            }
            int layer = LayerMask.NameToLayer("Interactable");
            if (layer >= 0) child.gameObject.layer = layer;
            var cap = child.GetComponent<CapsuleCollider>();
            if (cap == null) cap = child.gameObject.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            cap.direction = 1;

            Bounds b = default; bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            Vector3 s = transform.lossyScale;
            float sy = Mathf.Max(1e-4f, Mathf.Abs(s.y)), sx = Mathf.Max(1e-4f, Mathf.Abs(s.x));
            float height = any ? Mathf.Clamp(b.size.y, 0.9f, 2.1f) : 1.75f;
            Vector3 bottom = any ? new Vector3(transform.position.x, b.min.y, transform.position.z) : transform.position;
            cap.center = transform.InverseTransformPoint(bottom + Vector3.up * height * 0.5f);
            cap.height = height / sy;
            cap.radius = colliderRadius / sx;
        }

        // ------------------------------------------------------------------ IInteractable
        public string InteractionPrompt => prompt;

        public bool CanInteract =>
            isActiveAndEnabled && !Talking && !hostile && !Blocked && bank != null && bank.Exchanges != null &&
            bank.Exchanges.Length > 0 && Active == null && Time.time >= readyAt && RoutineAllows() && WorldCalm();

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract || source == null) return;
            source.StartCoroutine(Talk(source));
        }

        // ------------------------------------------------------------------ bloqueios
        private bool WorldCalm()
        {
            var ds = DialogueSystem.Instance;
            if (ds == null || ds.IsShowing) return false;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player == null || !player.CanMove) return false;
            var hide = PlayerHiding.Instance;
            if (hide != null && (hide.IsHidden || hide.IsTransitioning || hide.IsCaptured)) return false;
            if (PauseMenu.IsPaused || ItemShowcase.IsShowing || InventoryMenu.IsOpen) return false;
            if (GameOverManager.Instance != null && GameOverManager.Instance.IsActive) return false;
            return !ThreatActive();
        }

        /// <summary>Algum antagonista ativo desconfiado, procurando, caçando ou atacando.</summary>
        private static bool ThreatActive()
        {
            if (Time.unscaledTime - threatsScannedAt > 1f)
            {
                threatsScannedAt = Time.unscaledTime;
                Threats.Clear();
                Threats.AddRange(FindObjectsByType<AntagonistAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            }
            foreach (var ai in Threats)
                if (ai != null && ai.isActiveAndEnabled && ai.CurrentState != AntagonistAI.AIState.Patrol) return true;
            return false;
        }

        private bool RoutineAllows()
        {
            if (resident != null)
            {
                // O morador só conversa livre DEPOIS da conversa do roteiro (gasolina, torre, tomada), ainda no condomínio.
                if (act6 == null) act6 = FindAnyObjectByType<Act6Director>();
                return act6 != null && act6.Talked && act6.CurrentBeat == Act6Beat.Condo && !resident.Busy && !resident.ReadyToTalk;
            }
            return true;
        }

        // ------------------------------------------------------------------ conversa
        private IEnumerator Talk(PlayerInteraction source)
        {
            Talking = true; Active = this;
            var ds = DialogueSystem.Instance;
            bool prevLook = player.CanLookOverride;
            player.CanMove = false;
            bool interactionWas = source.InteractionEnabled;
            source.InteractionEnabled = false;
            Transform clear = player.CameraHolder != null ? player.CameraHolder : player.transform;
            // origem (antes de qualquer giro): a primeira conversa guarda; uma volta em andamento é cancelada
            moveToken++;
            if (!homeSet || (TryGetHome(out var hp, out _) && Vector3.Distance(hp, transform.position) > RehomeDistance)) SetHomeHere();
            // durante a conversa nada desloca o corpo (o idle assado não pode arrastar a raiz)
            bool rootMotionWas = animator != null && animator.applyRootMotion;
            if (rootMotionWas && resident == null && !ReturnHomeBypass) animator.applyRootMotion = false;
            // lembretes do ato (ex.: "A tomada da guarita...") esperam a conversa acabar, em vez de aparecer por cima da fala
            var thoughts = ThoughtSystem.Instance;
            if (thoughts != null) { thoughts.Hold(); heldThoughts = thoughts; }   // o que estiver na tela sai rápido; a fila espera

            // (2026-12-20, pedido) ao ser chamado ele solta um "Hm?" (voz masculina ou feminina) antes de virar para ela
            PlayHm();
            yield return new WaitForSeconds(0.3f);

            // 0. (2026-12-20, pedido) para o que estava fazendo e fica no idle, como a Clear
            if (HasIdle())
            {
                var st = animator.GetCurrentAnimatorStateInfo(0);
                restStateHash = st.fullPathHash;
                animator.CrossFadeInFixedTime(idleState, 0.45f);
                yield return new WaitForSeconds(0.35f);
            }
            // 1. a rotina para (a dupla para de conversar entre si; o morador encosta a vassoura e vem)
            if (pair != null && animator != null) pair.HoldForTalk(animator, !HasIdle());
            if (resident != null)
            {
                player.CanLookOverride = true;   // enquanto ele vem, ela pode olhar
                resident.StowBroom(clear);
                float t0 = Time.time;
                while (Alive() && !resident.ReadyToTalk && Time.time - t0 < 15f) yield return null;
                // o CORPO da Clear, como na conversa do roteiro: o corpo dele vira para ela e o olhar (IK) acha a câmera filha.
                // Passar a câmera fazia ele girar atrás da câmera do close, que se move — e o rosto saía de perfil.
                if (Alive()) resident.BeginTalk(player.transform);
                // o close mede a frente DELE na hora do foco: espera ele terminar de virar para ela (na rotina do roteiro
                // isso acontece durante a virada da Clear) — e vira a Clear para o rosto dele ao mesmo tempo
                float t2 = Time.time;
                while (Alive() && Time.time - t2 < 2.5f)
                {
                    Vector3 to = player.transform.position - transform.position; to.y = 0f;
                    bool facing = to.sqrMagnitude < 0.01f || Vector3.Angle(transform.forward, to) < 8f;
                    bool aimed = AimClearAt(resident.FacePoint);
                    if (facing && aimed && Time.time - t2 > 0.5f) break;
                    yield return null;
                }
                player.CanLookOverride = false;
            }

            // 2. vira de frente para ela (em pé)
            if (Alive() && turnToClear) yield return TurnTowards(clear.position, 0.45f);

            // 3. a conversa no diálogo presencial
            if (Alive() && ds != null)
            {
                var lines = NextExchange();
                ds.FocusOn(transform, mediumShot, allowTilt, shotAngle, true);
                yield return new WaitForSeconds(0.8f);   // a câmera chega ao rosto antes da primeira fala
                if (Alive()) ds.ShowLines(lines);
                while (ds != null && ds.IsShowing)
                {
                    if (!Alive() || ThreatActive() || (GameOverManager.Instance != null && GameOverManager.Instance.IsActive))
                    {
                        ds.CutOff();
                        break;
                    }
                    yield return null;
                }
                if (ds != null) ds.EndFocus();
                var cam = DialogueFaceCamera.Current;
                float t1 = Time.time;
                while (cam != null && cam.Busy && Time.time - t1 < 3f) yield return null;
            }

            // 4. volta à rotina e solta a Clear
            if (Alive())
            {
                if (pair != null && animator != null) pair.ReleaseTalk();
                if (HasIdle() && restStateHash != 0) animator.CrossFadeInFixedTime(restStateHash, 0.5f, 0);
                if (resident != null) resident.EndTalk();   // o morador volta andando (vassoura → ponto de varrer, de frente como antes)
                if (rootMotionWas && animator != null) animator.applyRootMotion = true;
            }
            ReleaseThoughts();
            player.CanLookOverride = prevLook;
            player.CanMove = true;
            source.InteractionEnabled = interactionWas;
            talks++;
            readyAt = Time.time + (bank != null ? bank.Cooldown : 4f);
            Talking = false;
            if (Active == this || Active == null) Active = null;
            // (2026-12-21, pedido) volta ao ponto de origem, posição e giro. Antes a volta do giro começava com Talking ainda
            // ligado e se cancelava no primeiro quadro: ele ficava virado para onde a Clear estava.
            if (Alive() && resident == null && !ReturnHomeBypass) source.StartCoroutine(ReturnHome());
        }

        /// <summary>A origem passa a ser onde ele está agora (o diretor do ato chama se reposicionar o NPC de propósito).</summary>
        public void SetHomeHere()
        {
            homeLocalPos = transform.localPosition;
            homeLocalRot = transform.localRotation;
            homeSet = true;
        }

        /// <summary>Um passo da virada da Clear para um ponto (corpo no giro, câmera no pitch), como o KeepOnFace do Ato 6.
        /// Devolve true quando já está mirando (menos de 4°).</summary>
        private bool AimClearAt(Vector3 target)
        {
            var body = player.transform; var head = player.CameraHolder;
            if (head == null) return true;
            Vector3 flat = target - body.position; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) return true;
            float pitch = -Mathf.Atan2(target.y - head.position.y, flat.magnitude) * Mathf.Rad2Deg;
            body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(flat), Time.deltaTime * 4f);
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(pitch, 0f, 0f), Time.deltaTime * 4f);
            player.SyncCameraState(head.localEulerAngles.x > 180f ? head.localEulerAngles.x - 360f : head.localEulerAngles.x, player.StandEyeHeight);
            return Vector3.Angle(head.forward, target - head.position) < 4f;
        }

        private ThoughtSystem heldThoughts;
        private void ReleaseThoughts() { if (heldThoughts != null) heldThoughts.Release(); heldThoughts = null; }

        // ------------------------------------------------------------------ "Hm?"
        private const string HmFolder = "NpcTalkHm";
        private static AudioClip[] hmMale, hmFemale;
        private static bool hmLoaded;
        private static int lastMale = -1, lastFemale = -1;
        private AudioSource hmSource;

        private static void LoadHm()
        {
            if (hmLoaded) return;
            hmLoaded = true;
            var all = Resources.LoadAll<AudioClip>(HmFolder);
            var m = new List<AudioClip>(); var f = new List<AudioClip>();
            foreach (var c in all)
            {
                if (c == null) continue;
                if (c.name.StartsWith("Hm_Female")) f.Add(c);
                else if (c.name.StartsWith("Hm_Male")) m.Add(c);
            }
            m.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            f.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            hmMale = m.ToArray(); hmFemale = f.ToArray();
        }

        /// <summary>Toca um dos takes da voz dele, na boca (3D), sem repetir o take anterior da mesma voz.</summary>
        private void PlayHm()
        {
            LoadHm();
            var set = voice == NpcVoice.Female ? hmFemale : hmMale;
            if (set == null || set.Length == 0) { LastHm = null; return; }   // sem os takes ainda: conversa segue em silêncio
            ref int last = ref (voice == NpcVoice.Female ? ref lastFemale : ref lastMale);
            int pick = set.Length == 1 ? 0 : Random.Range(0, set.Length - 1);
            if (set.Length > 1 && pick >= last && last >= 0) pick++;
            last = pick;
            if (hmSource == null)
            {
                var go = new GameObject("HmVoice");
                go.transform.SetParent(transform, false);
                hmSource = go.AddComponent<AudioSource>();
                hmSource.playOnAwake = false;
                hmSource.spatialBlend = 0.85f;
                hmSource.rolloffMode = AudioRolloffMode.Linear;
                hmSource.minDistance = 1.5f;
                hmSource.maxDistance = 14f;
                hmSource.dopplerLevel = 0f;
            }
            hmSource.transform.position = MouthPoint();
            hmSource.pitch = hmPitch * Random.Range(0.98f, 1.02f);
            hmSource.PlayOneShot(set[pick], hmVolume);
            LastHm = set[pick].name;
        }

        private Vector3 MouthPoint()
        {
            Bounds b = default; bool any = false;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any ? new Vector3(transform.position.x, b.max.y - 0.13f, transform.position.z) + transform.forward * 0.08f
                       : transform.position + Vector3.up * 1.55f;
        }

        private bool Alive() => this != null && isActiveAndEnabled;

        private bool HasIdle() => animator != null && !string.IsNullOrEmpty(idleState) && animator.isActiveAndEnabled && animator.HasState(0, Animator.StringToHash(idleState));

        private IEnumerator TurnTowards(Vector3 point, float seconds)
        {
            Vector3 to = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (to.sqrMagnitude < 1e-4f) yield break;
            Quaternion from = transform.rotation, want = Quaternion.LookRotation(to.normalized, Vector3.up);
            for (float t = 0f; t < 1f && Alive(); t += Time.deltaTime / seconds)
            {
                transform.rotation = Quaternion.Slerp(from, want, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            if (Alive()) transform.rotation = want;
        }

        /// <summary>(2026-12-21) Volta ao ponto de origem: posição e giro juntos, suave, no ritmo de quem se vira de volta
        /// (meia volta ≈ 1 s). Cancelada se outra conversa começar no meio (<see cref="moveToken"/>).</summary>
        private IEnumerator ReturnHome()
        {
            int my = moveToken;
            Vector3 fromP = transform.localPosition; Quaternion fromR = transform.localRotation;
            float angle = Quaternion.Angle(fromR, homeLocalRot);
            float dist = Vector3.Distance(TryGetHome(out var hp, out _) ? hp : transform.position, transform.position);
            if (angle < 0.3f && dist < 0.005f) { transform.localPosition = homeLocalPos; transform.localRotation = homeLocalRot; yield break; }
            float seconds = Mathf.Clamp(0.45f + angle / 180f * 0.55f + dist * 0.8f, 0.45f, 1.4f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                if (!Alive() || Talking || my != moveToken) yield break;
                float k = Mathf.SmoothStep(0f, 1f, t);
                transform.localPosition = Vector3.Lerp(fromP, homeLocalPos, k);
                transform.localRotation = Quaternion.Slerp(fromR, homeLocalRot, k);
                yield return null;
            }
            if (Alive() && !Talking && my == moveToken) { transform.localPosition = homeLocalPos; transform.localRotation = homeLocalRot; }
        }

        /// <summary>Primeira conversa = cumprimento (troca 0); depois, sorteio sem repetir as últimas.</summary>
        private DialogueData.Line[] NextExchange()
        {
            var ex = bank.Exchanges;
            int n = ex.Length, pick = 0;
            if (talks > 0 && n > 1)
            {
                int avoid = Mathf.Clamp(bank.NoRepeat, 0, n - 2);
                var pool = new List<int>();
                for (int i = 1; i < n; i++) if (!recent.Contains(i)) pool.Add(i);
                if (pool.Count == 0) for (int i = 1; i < n; i++) if (recent.Count == 0 || recent[recent.Count - 1] != i) pool.Add(i);
                pick = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : 1;
                recent.Add(pick);
                while (recent.Count > Mathf.Max(1, avoid)) recent.RemoveAt(0);
            }
            return ex[pick].lines;
        }

        private void OnDisable()
        {
            if (Active == this && !Talking) Active = null;
            ReleaseThoughts();
        }
    }
}
