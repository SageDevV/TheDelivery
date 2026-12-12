using TheDelivery.AI;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// Música de PERSEGUIÇÃO do killer (2026-11-25), no estilo Puppet Combo: entra de uma vez, agressiva, no instante
    /// em que o killer a vê (AIState.Chase) e fica enquanto ele persegue. Quando ele a perde, segura
    /// <see cref="holdAfterLost"/> s e some. Se ela se esconde, some mais rápido e mascara o microfone pelo tempo do
    /// fade, porque o som das caixas não pode denunciá-la no esconderijo.
    /// Sem clip atribuído, só registra as transições no log; o som do ElevenLabs entra depois.
    /// </summary>
    public sealed class ChaseMusic : MonoBehaviour
    {
        [Tooltip("Golpe de entrada (one-shot) quando a perseguição começa. Opcional.")]
        [SerializeField] private AudioClip chaseSting;
        [Tooltip("Loop da perseguição.")]
        [SerializeField] private AudioClip chaseLoop;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.9f;
        [SerializeField] private float fadeIn = 0.08f;
        [Tooltip("Segundos que a música segura depois que o killer a perde de vista.")]
        [SerializeField] private float holdAfterLost = 2.5f;
        [SerializeField] private float fadeOut = 2.5f;
        [Tooltip("Fade (s) quando ela entra num esconderijo.")]
        [SerializeField] private float fadeOutWhenHidden = 0.8f;
        [Tooltip("Prioridade das fontes (0 = máxima). Ato 6: abaixo da motosserra, que é o som prioritário.")]
        [Range(0, 256)] [SerializeField] private int sourcePriority = 0;

        private AudioSource loopSrc, stingSrc;
        private AntagonistAI[] killers;
        private float nextLookup, lostAt = -1f;
        private bool chasing, hiddenNow;
        private float level;   // volume da perseguição antes do ExternalGain

        /// <summary>Killer entrou em Chase/Attack (a música entrou). Ato 7: o diretor atenua o suspense.</summary>
        public event System.Action ChaseStarted;
        /// <summary>Killer perdeu a Clear (despistou ou se escondeu); a música segura e começa a sumir.</summary>
        public event System.Action ChaseLost;
        /// <summary>A música da perseguição terminou de sumir (fonte parada).</summary>
        public event System.Action ChaseEnded;

        /// <summary>
        /// Bloqueio externo (Ato 7, 2026-12-10): durante cutscenes a perseguição não entra, e se estiver tocando sai em fade
        /// rápido — a música de uma cutscene nunca é interrompida nem trocada pela do chase.
        /// </summary>
        public bool Suppressed { get; set; }
        /// <summary>A perseguição está "valendo" para a mixagem: perseguindo agora, ou segurando logo depois de perdê-la a céu aberto.</summary>
        public bool Active => !Suppressed && (chasing || (!hiddenNow && lostAt >= 0f && Time.time - lostAt < holdAfterLost));
        public bool IsChasing => chasing;
        /// <summary>Volume atual do loop em 0..1 (relativo a <see cref="volume"/>).</summary>
        public float Level01 => volume > 0f ? Mathf.Clamp01(level / volume) : 0f;
        /// <summary>Ganho extra aplicado por cima (Ato 6: abaixa quando a motosserra está perto, ela tem prioridade).</summary>
        public float ExternalGain { get; set; } = 1f;

        /// <summary>Ajuste por cena (setup de Editor): volume e tempos.</summary>
        public void Configure(float vol, float fadeInSec, float holdSec, float fadeOutSec, float fadeHiddenSec, int priority = 0)
        {
            sourcePriority = priority; volume = vol; fadeIn = fadeInSec; holdAfterLost = holdSec; fadeOut = fadeOutSec; fadeOutWhenHidden = fadeHiddenSec;
        }
        /// <summary>Só para testes: loga o estado a cada 0,5 s.</summary>
        public static bool verboseLog;
        private float nextLog, nextRetry;
        private static int CountPlaying() { int n = 0; foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) if (a.isPlaying) n++; return n; }

        private void Awake()
        {
            loopSrc = gameObject.AddComponent<AudioSource>();
            loopSrc.playOnAwake = false; loopSrc.loop = true; loopSrc.spatialBlend = 0f; loopSrc.volume = 0f;
            loopSrc.priority = sourcePriority; // padrão 0 = prioridade máxima: com muitas fontes na cena, o Unity cortava a música (limite de vozes)
            stingSrc = gameObject.AddComponent<AudioSource>();
            stingSrc.playOnAwake = false; stingSrc.spatialBlend = 0f; stingSrc.priority = sourcePriority;
        }

        private void Update()
        {
            // pode haver mais de um AntagonistAI ativo na cena (o killer e, conforme o atalho de debug, outro corpo):
            // basta QUALQUER um estar em perseguição
            if (Time.time >= nextLookup) { killers = FindObjectsByType<AntagonistAI>(FindObjectsSortMode.None); nextLookup = Time.time + 0.5f; }
            bool seen = false;
            if (killers != null && !Suppressed)
                foreach (var k in killers)
                    if (k != null && k.isActiveAndEnabled && (k.CurrentState == AntagonistAI.AIState.Chase || k.CurrentState == AntagonistAI.AIState.Attack)) { seen = true; break; }
            bool hidden = PlayerHiding.Instance != null && PlayerHiding.Instance.IsHidden;
            hiddenNow = hidden;

            if (seen && !chasing)
            {
                chasing = true; lostAt = -1f;
                Debug.Log($"[ChaseMusic] PERSEGUIÇÃO: entra (loop={(chaseLoop != null ? chaseLoop.name : "nenhum")}, id {GetInstanceID()})");
                if (chaseSting != null) stingSrc.PlayOneShot(chaseSting, volume * Mathf.Clamp01(ExternalGain));
                if (chaseLoop != null)
                {
                    if (loopSrc.clip != chaseLoop) loopSrc.clip = chaseLoop;
                    if (!loopSrc.isPlaying) { loopSrc.time = 0f; loopSrc.Play(); }
                    if (verboseLog) Debug.Log($"[ChaseMusic] loop {chaseLoop.name} carregado={chaseLoop.loadState} tocando={loopSrc.isPlaying} fonte ativa={loopSrc.isActiveAndEnabled}");
                }
                ChaseStarted?.Invoke();
            }
            else if (!seen && chasing)
            {
                chasing = false; lostAt = Time.time;
                Debug.Log(Suppressed ? "[ChaseMusic] bloqueada (cutscene): some rápido" : $"[ChaseMusic] perdeu de vista ({(hidden ? "escondida" : "despistou")}): segura e some");
                if (hidden) TheDelivery.Player.MicrophoneNoiseSensor.MaskFor(fadeOutWhenHidden + 0.5f);
                ChaseLost?.Invoke();
            }

            float target;
            float rate;
            if (chasing) { target = volume; rate = volume / Mathf.Max(0.01f, fadeIn); }
            else if (hidden || Suppressed) { target = 0f; rate = volume / Mathf.Max(0.01f, fadeOutWhenHidden); }
            else if (lostAt >= 0f && Time.time - lostAt < holdAfterLost) { target = volume; rate = volume / Mathf.Max(0.01f, fadeIn); }
            else { target = 0f; rate = volume / Mathf.Max(0.01f, fadeOut); }

            level = Mathf.MoveTowards(level, target, rate * Time.deltaTime);
            loopSrc.volume = level * Mathf.Clamp01(ExternalGain);
            if (verboseLog && Time.time >= nextLog) { nextLog = Time.time + 0.5f; Debug.Log($"[ChaseMusic] t={Time.time:0.0} pausa={AudioListener.pause} vol={AudioListener.volume:0.00} fontes tocando={CountPlaying()} timeScale={Time.timeScale} chasing={chasing} hidden={hidden} alvo={target:0.00} volume={loopSrc.volume:0.00} tocando={loopSrc.isPlaying}"); }
            // se algo parar a fonte no meio da perseguição, religa (a música não pode sumir com ele atrás dela)
            if (target > 0f && chaseLoop != null && !loopSrc.isPlaying && Time.time >= nextRetry)
            {
                nextRetry = Time.time + 1f;
                if (loopSrc.clip != chaseLoop) loopSrc.clip = chaseLoop;
                loopSrc.Play();
                if (verboseLog) Debug.Log("[ChaseMusic] a fonte tinha parado: religada");
            }
            if (!chasing && loopSrc.isPlaying && level <= 0.001f)
            {
                loopSrc.Stop();
                Debug.Log("[ChaseMusic] perseguição encerrada: música parada");
                ChaseEnded?.Invoke();
            }
        }
    }
}
