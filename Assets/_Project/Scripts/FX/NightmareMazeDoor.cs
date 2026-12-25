using System.Collections;
using TheDelivery.Interaction;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// Porta que fecha uma seção do labirinto do pesadelo. O +Z do objeto é o sentido do caminho. Abre para longe da Clear;
    /// na caminhada bate sozinha atrás dela (e pode virar parede quando ela não olha); na fuga abre no tranco, pode
    /// emperrar, e a criatura a arrebenta quando chega.
    /// </summary>
    public sealed class NightmareMazeDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform leaf;
        [SerializeField] private Collider leafCollider;
        [SerializeField] private float openAngle = 102f;
        [SerializeField] private float calmTime = 0.95f;
        [SerializeField] private float chaseTime = 0.34f;
        [Tooltip("Segundos de empurrão até ceder (0 = não emperra).")] [SerializeField] private float jam;
        [SerializeField] private float breath = 0.4f;
        [Tooltip("Bate e tranca atrás dela na caminhada.")] [SerializeField] private bool slamBehind;
        [Tooltip("Meia largura do corredor e do vão, para a criatura não ver através da parede.")]
        [SerializeField] private float hallHalf = 1.63f, gapHalf = 0.6f;
        [Header("Vira parede")]
        [SerializeField] private GameObject doorway;
        [SerializeField] private GameObject sealedWall;
        [Header("Arrebentada pela criatura")]
        [SerializeField] private GameObject intact;
        [SerializeField] private GameObject wreck;
        [SerializeField] private ParticleSystem dust;
        [Header("Som")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip openClip, slamClip, lockedClip, burstClip;

        private enum State { Closed, Moving, Open, Locked, Sealed, Burst }
        private State state;
        private float closedYaw;
        private bool calm = true;

        [Tooltip("A porta que encerra a fuga: a criatura não a arrebenta (senão a fuga não teria fim).")] [SerializeField] private bool unbreakable;
        /// <summary>Soterrada: não abre nem responde mais.</summary>
        public void Bury() { StopAllCoroutines(); SetYaw(0f); leafCollider.enabled = true; state = State.Sealed; }

        public bool IsOpen => state == State.Open || state == State.Burst;
        public bool IsSealed => state == State.Sealed;
        public bool IsBurst => state == State.Burst;
        public bool IsOpenOrOpening => state == State.Open || state == State.Moving && !shutting;
        private bool shutting;
        /// <summary>Bate e tranca agora (a porta que encerra a fuga).</summary>
        public void Shut() { StopAllCoroutines(); shutting = true; StartCoroutine(Slam()); }
        /// <summary>Pancada do outro lado: a folha trinca no batente e a poeira cai.</summary>
        public void Pound(float power) { if (state != State.Locked) return; Say(burstClip, power); if (dust) dust.Play(); StartCoroutine(Shake(power)); }
        private IEnumerator Shake(float power) { for (float t = 0f; t < 0.4f; t += Time.deltaTime) { SetYaw(Mathf.Abs(Mathf.Sin(t * 34f)) * 3.2f * power * (1f - t / 0.4f)); yield return null; } SetYaw(0f); }
        public string InteractionPrompt => state == State.Locked ? "Trancada" : jam > 0f && !calm ? "Empurrar" : "Abrir";
        public bool CanInteract => state == State.Closed || state == State.Locked;

        private void Awake() { closedYaw = leaf.localEulerAngles.y; if (sealedWall) sealedWall.SetActive(false); if (wreck) wreck.SetActive(false); }

        private float Along(Vector3 p) => Vector3.Dot(p - transform.position, transform.forward);
        private float Aside(Vector3 p) => Mathf.Abs(Vector3.Dot(p - transform.position, transform.right));

        public void Interact(PlayerInteraction from)
        {
            if (state == State.Locked) { Say(lockedClip, 0.8f); return; }
            if (state == State.Closed) StartCoroutine(OpenRoutine());
        }

        private IEnumerator OpenRoutine()
        {
            state = State.Moving;
            if (jam > 0f && !calm)
            {
                float t0 = Time.time, next = 0f;
                while (Time.time - t0 < jam)
                {
                    float t = Time.time - t0;
                    if (t >= next) { Say(lockedClip, 1f); next += jam / 3f; }
                    SetYaw(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f / jam)) * 5f);
                    yield return null;
                }
            }
            Say(openClip, calm ? 0.8f : 1f);
            leafCollider.enabled = false;   // a folha não empurra nem prende a Clear no vão
            yield return Swing(0f, openAngle, calm ? calmTime : chaseTime);
            // atravessar uma porta na fuga dá um respiro: ela ganha fôlego para o trecho seguinte
            if (!calm && breath > 0f && TheDelivery.Player.StaminaSystem.Instance is { } st) st.SetNormalized(st.Normalized + breath);
            if (state == State.Moving) state = State.Open;
        }

        private IEnumerator Swing(float from, float to, float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime) { SetYaw(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time))); yield return null; }
            SetYaw(to);
        }

        /// <summary>0 fechada, 1 escancarada.</summary>
        public float OpenAmount { get; private set; }
        private void SetYaw(float open) { OpenAmount = open / openAngle; var e = leaf.localEulerAngles; leaf.localEulerAngles = new Vector3(e.x, closedYaw - open, e.z); }

        /// <summary>Chamado pelo labirinto a cada quadro.</summary>
        public void Tick(Transform player, bool isCalm)
        {
            calm = isCalm;
            if (!slamBehind) return;
            float a = Along(player.position);
            if (state == State.Open && isCalm && a > 2.4f && a < 12f) StartCoroutine(Slam());
            if (state == State.Locked && sealedWall != null && a > 5f)
            {
                var cam = Camera.main; if (cam == null) return;
                if (Vector3.Dot(cam.transform.forward, (transform.position - cam.transform.position).normalized) > 0f) return;   // só quando ela não vê
                doorway.SetActive(false); sealedWall.SetActive(true); state = State.Sealed;
            }
        }

        private IEnumerator Slam()
        {
            state = State.Moving;
            yield return Swing(OpenAmount * openAngle, 0f, 0.16f);
            leafCollider.enabled = true;
            Say(slamClip, 1f);
            state = State.Locked; shutting = false;
        }

        /// <returns>Verdadeiro no quadro em que ela arrebenta a porta.</returns>
        public bool CreatureAt(Vector3 p)
        {
            if (unbreakable || state == State.Burst || state == State.Sealed || state == State.Locked) return false;
            if (Mathf.Abs(Along(p)) > 1.5f || Aside(p) > 1.5f) return false;
            StopAllCoroutines(); state = State.Burst;
            if (intact) intact.SetActive(false);
            Say(burstClip, 1f);
            if (dust) dust.Play();
            if (!wreck) return true;
            wreck.SetActive(true);
            foreach (var b in wreck.GetComponentsInChildren<Rigidbody>())
            {
                b.linearVelocity = transform.forward * Random.Range(3.5f, 8f) + transform.right * Random.Range(-1.6f, 1.6f) + Vector3.up * Random.Range(0.2f, 2.4f);
                b.angularVelocity = Random.insideUnitSphere * 9f;
            }
            return true;
        }

        /// <summary>A parede desta porta corta a linha a→b? (passar pelo vão não conta)</summary>
        public bool Blocks(Vector3 a, Vector3 b)
        {
            if (state == State.Burst) return false;
            float da = Along(a), db = Along(b);
            if (da > 0f == db > 0f) return false;
            float side = Aside(Vector3.Lerp(a, b, da / (da - db)));
            return side < hallHalf + 0.2f && (state == State.Sealed || side > gapHalf);
        }

        private void Say(AudioClip c, float v) { if (c != null && source != null) source.PlayOneShot(c, v); }
    }
}
