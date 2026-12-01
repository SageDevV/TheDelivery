using UnityEngine;
using UnityEngine.Video;
using TheDelivery.Interaction;

namespace TheDelivery.FX
{
    /// <summary>
    /// Controla uma TV: LIGA/DESLIGA o vídeo E o brilho da tela juntos, por roteiro
    /// (os directors do Ato 3/Ato 4 chamam <see cref="TurnOn"/>/<see cref="TurnOff"/>)
    /// E/OU pelo JOGADOR (implementa <see cref="IInteractable"/>: mira e aperta [F] na TV
    /// para alternar liga/desliga, prompt dinâmico "Ligar TV"/"Desligar TV" — mesmo padrão
    /// do <see cref="TheDelivery.Interaction.TableLamp"/>).
    /// Encapsula três coisas que devem acender/apagar em conjunto: o
    /// <see cref="VideoPlayer"/> (a estática/ruído), a EMISSÃO do material da tela (a tela
    /// "brilha" com o vídeo) e uma <see cref="Light"/> opcional na frente da TV (o brilho
    /// tremeluzente que ilumina a sala escura).
    ///
    /// NÃO cria o VideoPlayer/RenderTexture — isso é setup de Editor. Assume o pipeline
    /// padrão: um VideoPlayer em Render Mode = Render Texture (loop), a Render Texture usada
    /// no Base Map E no Emission Map do material da tela. Este script só COMANDA (Play/Stop,
    /// liga/desliga a emissão e a luz, tremula o brilho).
    ///
    /// Atmosfera: no Ato 3 (cotidiano) a TV humaniza o ambiente; no Ato 4 (terror) pode
    /// desligar sozinha num susto. O flicker do brilho cria sombras dançantes na sala.
    ///
    /// Emissão: mexe em <see cref="Renderer.material"/> (INSTÂNCIA própria do renderer), NÃO
    /// em sharedMaterial — assim o brilho não vaza para outros objetos que compartilhem o
    /// material nem altera o asset no disco. Mesmo cuidado do TableLamp.
    /// </summary>
    public sealed class TVScreen : MonoBehaviour, IInteractable
    {
        [Header("Vídeo")]
        [SerializeField] private VideoPlayer videoPlayer;

        [Header("Noticiário em QUADROS (sem VideoPlayer)")]
        [Tooltip("2026-11-30: o VideoPlayer falhava em alguns casos (build/decodificação). Com quadros aqui, a TV toca a " +
                 "sequência de imagens (desenhada na mesma Render Texture da tela) sincronizada com o áudio original, e o " +
                 "VideoPlayer nem é usado. Vazio = volta ao VideoPlayer.")]
        [SerializeField] private Texture2D[] frames;
        [SerializeField] private float framesPerSecond = 12f;
        [Tooltip("A faixa de áudio original do noticiário (o relógio da sequência).")]
        [SerializeField] private AudioClip frameAudio;
        [SerializeField] private AudioSource frameAudioSource;
        [Tooltip("Render Texture onde os quadros são desenhados (a mesma do material da tela).")]
        [SerializeField] private RenderTexture frameTarget;

        private bool UsesFrames => frames != null && frames.Length > 0 && frameTarget != null;
        private float seqTime;
        private int shownFrame = -1;
        private bool seqPlaying;

        [Header("Tela / Brilho")]
        [Tooltip("O Renderer da tela da TV (pra controlar a emissão).")]
        [SerializeField] private Renderer screenRenderer;
        [Tooltip("Cor base da emissão da tela (brilho de TV, ex: branco levemente azulado).")]
        [SerializeField] private Color emissionColor = new Color(0.6f, 0.7f, 1f);
        [SerializeField] private float emissionIntensity = 1.5f;
        [Tooltip("Cor com que a tela é LIMPA ao desligar (evita o último frame do vídeo ficar congelado). Preto = TV apagada.")]
        [SerializeField] private Color offScreenColor = Color.black;

        [Header("Luz ambiente da TV (opcional)")]
        [Tooltip("Uma Point Light opcional na frente da TV, pra iluminar a sala com o brilho tremeluzente.")]
        [SerializeField] private Light tvLight;
        [SerializeField] private float tvLightIntensity = 1f;

        [Header("Tremulação (realismo)")]
        [Tooltip("Se true, o brilho oscila levemente (a luz de TV nunca é estável).")]
        [SerializeField] private bool flickerGlow = true;
        [SerializeField] private float flickerAmount = 0.15f;
        [SerializeField] private float flickerSpeed = 12f;

        [Header("Estado inicial")]
        [SerializeField] private bool startOn = false;

        [Header("Interação do jogador")]
        [Tooltip("Se true, o jogador pode ligar/desligar a TV com [F] (além do controle por roteiro). Desmarque para uma TV que só os directors comandam.")]
        [SerializeField] private bool playerCanToggle = true;
        [Tooltip("Verbo do prompt quando a TV está DESLIGADA (a ação vai LIGAR).")]
        [SerializeField] private string promptTurnOn = "Ligar TV";
        [Tooltip("Verbo do prompt quando a TV está LIGADA (a ação vai DESLIGAR).")]
        [SerializeField] private string promptTurnOff = "Desligar TV";
        [Tooltip("Clique/estalo opcional ao ligar ou desligar a TV.")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip toggleClip;

        // "_EmissionColor" + keyword "_EMISSION" valem no URP/Lit e no Standard (Built-in).
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private const string EmissionKeyword = "_EMISSION";

        // Instância própria do material da tela (não sharedMaterial) — cacheada para não
        // reinstanciar a cada frame no flicker. .material já devolve uma instância clonada
        // no 1º acesso; guardamos essa referência.
        private Material screenMaterial;

        // Deslocamento aleatório na amostragem do Perlin, para duas TVs não tremularem em
        // sincronia (cada instância tremula "sozinha").
        private float flickerSeed;

        private bool isOn;

        /// <summary>Estado atual (true = ligada, mostrando vídeo e brilhando).</summary>
        public bool IsOn => isOn;

        /// <summary>
        /// True enquanto o <see cref="VideoPlayer"/> está de fato reproduzindo. Serve para o
        /// roteiro ESPERAR o vídeo TERMINAR (ex.: o Ato 3 só libera o "ir dormir" quando o
        /// programa da TV acaba). Só chega a false quando o vídeo NÃO está em loop — se o
        /// VideoPlayer estiver com Loop ligado, ele nunca "termina".
        /// </summary>
        public bool IsVideoPlaying => UsesFrames ? seqPlaying && Time.timeScale > 0f : videoPlayer != null && videoPlayer.isPlaying;

        /// <summary>
        /// True quando o programa desta ligada CHEGOU AO FIM (loopPointReached), deu erro, não tem
        /// vídeo, ou a TV foi desligada. É o sinal confiável de "acabou" para o roteiro — ao contrário
        /// de <see cref="IsVideoPlaying"/>, não fica true quando o vídeo está só PAUSADO (menu de pausa)
        /// ou ainda preparando.
        /// </summary>
        public bool VideoFinished { get; private set; } = true;

        /// <summary>Duração do vídeo em segundos (0 se não houver clip).</summary>
        public float VideoLength => UsesFrames ? (frameAudio != null ? frameAudio.length : frames.Length / Mathf.Max(1f, framesPerSecond))
                                              : videoPlayer != null && videoPlayer.clip != null ? (float)videoPlayer.clip.length : 0f;

        // pausado por nós porque o JOGO pausou (timeScale 0): retoma junto com o jogo
        private bool pausedWithGame;

        /// <summary>
        /// Liga/desliga em RUNTIME a possibilidade de o JOGADOR alternar a TV com [F]
        /// (espelha o campo <see cref="playerCanToggle"/>, controlando <see cref="CanInteract"/>).
        /// Um Director usa para deixar a TV INDISPONÍVEL ao jogador até o momento certo
        /// (ex.: o Ato 3 só a libera no Beat 6). NÃO afeta o controle por roteiro
        /// (<see cref="TurnOn"/>/<see cref="TurnOff"/> continuam funcionando).
        /// </summary>
        public bool PlayerCanToggle
        {
            get => playerCanToggle;
            set => playerCanToggle = value;
        }

        // --- IInteractable -------------------------------------------------

        /// <summary>Prompt dinâmico: "Ligar TV" quando desligada, "Desligar TV" quando ligada.</summary>
        public string InteractionPrompt => isOn ? promptTurnOff : promptTurnOn;

        /// <summary>
        /// Só oferece o [F] se <see cref="playerCanToggle"/> estiver ligado. Uma TV
        /// puramente cinematográfica (comandada só pelos directors) fica com false e some
        /// da mira do jogador.
        /// </summary>
        public bool CanInteract => playerCanToggle;

        /// <summary>Alterna liga/desliga ao interagir, com clique opcional.</summary>
        public void Interact(PlayerInteraction source)
        {
            Toggle();

            if (audioSource != null && toggleClip != null)
                audioSource.PlayOneShot(toggleClip);
        }

        /// <summary>Alterna ligada&lt;-&gt;desligada. Público para roteiro/atalho.</summary>
        public void Toggle()
        {
            if (isOn)
                TurnOff();
            else
                TurnOn();
        }

        private void Awake()
        {
            if (screenRenderer != null)
                screenMaterial = screenRenderer.material; // instância (não sharedMaterial)
            else
                Debug.LogWarning("[TVScreen] screenRenderer não atribuído; a tela não vai brilhar.", this);

            // Surfacea no Console a causa real quando o vídeo trava (codec/VFR/áudio) em vez
            // de silenciosamente congelar no 1º frame.
            if (UsesFrames && videoPlayer != null)
            {
                videoPlayer.Stop();
                videoPlayer.enabled = false;      // a sequência de quadros manda na tela
                videoPlayer = null;
            }
            if (UsesFrames && frameAudioSource == null)
            {
                frameAudioSource = gameObject.AddComponent<AudioSource>();
                frameAudioSource.spatialBlend = 1f; frameAudioSource.minDistance = 1.5f; frameAudioSource.maxDistance = 14f;
            }
            if (frameAudioSource != null) { frameAudioSource.playOnAwake = false; frameAudioSource.loop = false; }

            if (videoPlayer != null)
            {
                videoPlayer.errorReceived += OnVideoError;
                videoPlayer.loopPointReached += OnVideoEnded;
                // Segue o tempo do JOGO: o menu de pausa (timeScale 0) congela o vídeo junto. Em
                // UnscaledGameTime o noticiário seguia passando mudo na pausa (o AudioListener pausa o som)
                // e, ao voltar, imagem e som ficavam fora de sincronia.
                videoPlayer.timeUpdateMode = VideoTimeUpdateMode.GameTime;
            }

            flickerSeed = Random.value * 100f;
        }

        private void OnDestroy()
        {
            if (videoPlayer != null)
            {
                videoPlayer.errorReceived -= OnVideoError;
                videoPlayer.loopPointReached -= OnVideoEnded;
            }
        }

        private void OnVideoError(VideoPlayer vp, string message)
        {
            Debug.LogError($"[TVScreen] VideoPlayer travou/erro: {message}", this);
            VideoFinished = true; // nunca prende o roteiro esperando um vídeo que não vai tocar
        }

        private void OnVideoEnded(VideoPlayer vp)
        {
            if (!vp.isLooping) VideoFinished = true;
        }

        private void Start()
        {
            // Garante o estado inicial coerente (e nunca deixa a emissão "presa" ligada).
            if (startOn)
                TurnOn();
            else
                TurnOff();
        }

        private void Update()
        {
            UpdateFrames();
            // Pausa/retoma o vídeo junto com o jogo (o menu de pausa zera o timeScale e pausa o áudio).
            if (videoPlayer != null && isOn && !VideoFinished)
            {
                bool gamePaused = Time.timeScale == 0f;
                if (gamePaused && videoPlayer.isPlaying) { videoPlayer.Pause(); pausedWithGame = true; }
                else if (!gamePaused && pausedWithGame) { videoPlayer.Play(); pausedWithGame = false; }
            }

            // A luz de TV nunca é estável: o brilho oscila levemente conforme o conteúdo.
            // Perlin dá um tremular mais orgânico que um seno puro.
            if (isOn && flickerGlow)
            {
                float noise = Mathf.PerlinNoise(flickerSeed + Time.time * flickerSpeed, 0f); // 0..1
                float mul = 1f + (noise - 0.5f) * 2f * flickerAmount;                        // 1 ± flickerAmount

                ApplyEmission(emissionIntensity * mul);
                if (tvLight != null)
                    tvLight.intensity = tvLightIntensity * mul;
            }
        }

        // --- API pública ---------------------------------------------------

        /// <summary>Liga a TV: toca o vídeo, acende a emissão da tela e a luz da TV.</summary>
        public void TurnOn()
        {
            isOn = true;
            pausedWithGame = false;

            if (UsesFrames)
            {
                VideoFinished = false;
                seqTime = 0f; shownFrame = -1; seqPlaying = true;
                if (frameAudioSource != null && frameAudio != null) { frameAudioSource.clip = frameAudio; frameAudioSource.time = 0f; frameAudioSource.Play(); }
                DrawFrame(0);
            }
            else if (videoPlayer != null && (videoPlayer.clip != null || !string.IsNullOrEmpty(videoPlayer.url)))
            {
                VideoFinished = false;
                videoPlayer.Play();
            }
            else
            {
                VideoFinished = true;
                if (videoPlayer != null)
                    Debug.LogError("[TVScreen] VideoPlayer sem clip/URL — a TV acende sem programa.", this);
            }
            if (videoPlayer != null && videoPlayer.renderMode == VideoRenderMode.RenderTexture && videoPlayer.targetTexture == null)
                Debug.LogError("[TVScreen] VideoPlayer em Render Texture sem targetTexture — a tela não mostra o vídeo.", this);

            ApplyEmission(emissionIntensity);

            if (tvLight != null)
            {
                tvLight.enabled = true;
                tvLight.intensity = tvLightIntensity;
            }
        }

        /// <summary>Desliga a TV: para o vídeo, apaga a tela (emissão preta) e a luz.</summary>
        public void TurnOff()
        {
            isOn = false;
            pausedWithGame = false;
            VideoFinished = true;
            seqPlaying = false;
            if (frameAudioSource != null) frameAudioSource.Stop();
            if (UsesFrames) { RenderTexture rtF = frameTarget; var prevF = RenderTexture.active; RenderTexture.active = rtF; GL.Clear(true, true, offScreenColor); RenderTexture.active = prevF; }

            if (videoPlayer != null)
                videoPlayer.Stop();

            // Stop() para o vídeo mas DEIXA o último frame congelado na RenderTexture — e
            // como ela também é o Base Map da tela, a imagem parada continuaria aparecendo.
            // Limpa a RenderTexture para a cor de tela desligada (preto) para a TV apagar
            // de verdade.
            ClearScreen();

            // Apaga a emissão de vez (tela preta) — nunca deixa o brilho "preso".
            if (screenMaterial != null)
            {
                screenMaterial.SetColor(EmissionColorId, Color.black);
                screenMaterial.DisableKeyword(EmissionKeyword);
            }

            if (tvLight != null)
                tvLight.enabled = false;
        }

        // --- Sequência de quadros ------------------------------------------

        /// <summary>O relógio é o próprio áudio (sincronia exata, e congela junto na pausa — o AudioListener pausa o
        /// som); sem áudio, o tempo do jogo. No fim do áudio/quadros, VideoFinished = true e a tela fica no último quadro.</summary>
        private void UpdateFrames()
        {
            if (!UsesFrames || !seqPlaying) return;
            if (frameAudioSource != null && frameAudio != null)
            {
                if (frameAudioSource.isPlaying) seqTime = frameAudioSource.time;
                else if (!AudioListener.pause && Time.timeScale > 0f && seqTime > 0.1f) { seqPlaying = false; VideoFinished = true; }
            }
            else if (Time.timeScale > 0f) seqTime += Time.deltaTime;
            int f = Mathf.FloorToInt(seqTime * framesPerSecond);
            if (f >= frames.Length) { f = frames.Length - 1; if (frameAudio == null) { seqPlaying = false; VideoFinished = true; } }
            if (f != shownFrame) DrawFrame(f);
        }

        private void DrawFrame(int f)
        {
            if (frames[f] == null) return;
            Graphics.Blit(frames[f], frameTarget);
            shownFrame = f;
        }

        /// <summary>Quadro atual (testes).</summary>
        public int CurrentFrame => shownFrame;
        public bool UsingFrames => UsesFrames;

        // --- Interno -------------------------------------------------------

        /// <summary>
        /// Limpa a RenderTexture do vídeo para <see cref="offScreenColor"/> (preto), para
        /// que ao desligar a tela não fique com o último frame congelado. No-op se a TV não
        /// usa Render Texture (ex.: VideoPlayer em outro Render Mode).
        /// </summary>
        private void ClearScreen()
        {
            RenderTexture rt = UsesFrames ? frameTarget : videoPlayer != null ? videoPlayer.targetTexture : null;
            if (rt == null)
                return;

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, offScreenColor);
            RenderTexture.active = previous;
        }

        /// <summary>
        /// Acende a emissão da tela na intensidade dada (habilita o keyword e escreve
        /// <c>emissionColor * intensity</c>). No-op sem material. Usado no ligar e a cada
        /// frame no flicker.
        /// </summary>
        private void ApplyEmission(float intensity)
        {
            if (screenMaterial == null)
                return;

            screenMaterial.EnableKeyword(EmissionKeyword);
            screenMaterial.SetColor(EmissionColorId, emissionColor * intensity);
        }
    }
}
