using System.Collections;
using TMPro;
using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// Exibe diálogos entre personagens como legenda no rodapé (estilo cinema):
    /// uma fala por vez, no formato "Nome: fala", com tempo proporcional ao
    /// tamanho do texto. Singleton de cena. Coexiste com o
    /// <see cref="ThoughtSystem"/> (voz interna) — são sistemas distintos.
    /// </summary>
    public sealed class DialogueSystem : MonoBehaviour
    {
        public static DialogueSystem Instance { get; private set; }

        /// <summary>True enquanto um diálogo está rodando.</summary>
        public bool IsShowing => runner != null;

        /// <summary>Nome de quem fala na legenda AGORA (null fora de diálogo). A conversa livre usa para trocar o NPC
        /// entre o clipe de fala e o de escuta.</summary>
        public string CurrentSpeaker { get; private set; }

        /// <summary>A fala é da Clear ("Clear", "Você", "Você (Clear)").</summary>
        public static bool IsClearSpeaker(string speaker) => IsClear(speaker);

        [Header("UI")]
        [Tooltip("CanvasGroup da legenda (fundo + texto). Alpha controla visibilidade.")]
        [SerializeField] private CanvasGroup subtitleGroup;
        [Tooltip("Texto da legenda (TextMeshProUGUI).")]
        [SerializeField] private TextMeshProUGUI subtitleText;

        [Header("Áudio")]
        [Tooltip("AudioSource 2D para os sons por linha (ex: sting de suspense). Auto-criado se vazio. NÃO marque \"Play On Awake\".")]
        [SerializeField] private AudioSource audioSource;

        [Header("Diálogo presencial (máquina de escrever)")]
        [Tooltip("Cliques de digitação, um por letra (sorteados). Vazio = carrega Resources/DialogueType/*.")]
        [SerializeField] private AudioClip[] typeClips;
        [Tooltip("Letras por segundo no efeito máquina de escrever.")]
        [SerializeField] private float typeCharsPerSecond = 32f;
        [Tooltip("Toca o clique a cada N letras (espaços e pontuação não contam).")]
        [SerializeField] private int typeSoundEvery = 2;
        [Tooltip("Volume do clique de digitação.")]
        [SerializeField] private float typeVolume = 0.45f;
        [Tooltip("Variação de pitch (±) por clique, contra fadiga.")]
        [SerializeField] private float typePitchJitter = 0.08f;

        [Header("Timing")]
        [Tooltip("Tempo base (s) que toda fala fica visível, independente do tamanho.")]
        [SerializeField] private float baseTime = 1.2f;
        [Tooltip("Tempo (s) somado por caractere da fala — simula ritmo de leitura.")]
        [SerializeField] private float timePerChar = 0.045f;
        [Tooltip("Duração do fade in/out de cada fala.")]
        [SerializeField] private float fadeDuration = 0.3f;
        [Tooltip("Pausa entre uma fala e a próxima.")]
        [SerializeField] private float lineGap = 0.3f;

        private Coroutine runner;
        private AudioSource typeSource;
        private DialogueFaceCamera faceCam;
        private Transform sessionNpc;   // close mantido por FocusOn/EndFocus (cutscenes com falas avulsas)

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            EnsureAudioSource();

            // Começa escondida.
            if (subtitleGroup != null)
                subtitleGroup.alpha = 0f;
        }

        /// <summary>
        /// Garante um AudioSource 2D utilizável para os sons por linha. Reaproveita
        /// um já presente no GameObject ou cria na hora — 2D (sempre audível), sem
        /// Play On Awake e sem loop. Espelha o padrão dos diretores.
        /// </summary>
        private void EnsureAudioSource()
        {
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f; // 2D: som narrativo sempre audível.

            // Fonte separada para os cliques: o pitch varia a cada letra e não pode
            // alterar os stings por linha (audioSource).
            typeSource = gameObject.AddComponent<AudioSource>();
            typeSource.playOnAwake = false;
            typeSource.loop = false;
            typeSource.spatialBlend = 0f;
            if (typeClips == null || typeClips.Length == 0)
                typeClips = Resources.LoadAll<AudioClip>("DialogueType");
        }

        private static bool IsClear(string speaker) =>
            !string.IsNullOrEmpty(speaker) && (speaker.Contains("Clear") || speaker.StartsWith("Voc"));

        // Barras de cinema: com o close dentro, a legenda desce para o centro da barra de baixo
        // (nunca cobre o rosto) e volta à posição original quando o close sai.
        // 2026-12-20: o centro da barra vira ÂNCORA (fração da altura da tela), não uma posição em unidades calculada pela
        // Screen.height — no jogo dá o mesmo; na gravação 1080p (Canvas redimensionado) a 2ª linha caía para fora do quadro.
        private RectTransform subtitleRect;
        private Canvas subtitleCanvas;
        private float subtitleRestY;
        private Vector2 subtitleRestMin, subtitleRestMax;
        private bool subtitleRestKnown;

        private void LateUpdate()
        {
            if (subtitleGroup == null) return;
            if (!subtitleRestKnown)
            {
                subtitleRect = subtitleGroup.transform as RectTransform;
                subtitleCanvas = subtitleGroup.GetComponentInParent<Canvas>();
                if (subtitleRect == null) return;
                subtitleRestY = subtitleRect.anchoredPosition.y;
                subtitleRestMin = subtitleRect.anchorMin;
                subtitleRestMax = subtitleRect.anchorMax;
                subtitleRestKnown = true;
            }
            float w = faceCam != null ? faceCam.Weight : 0f;
            var p = subtitleRect.anchoredPosition;
            if (Mathf.Approximately(subtitleRestMin.y, subtitleRestMax.y) && faceCam != null)
            {
                float barA = faceCam.LetterboxFraction * 0.5f;
                var mn = subtitleRect.anchorMin; var mx = subtitleRect.anchorMax;
                mn.y = mx.y = Mathf.Lerp(subtitleRestMin.y, barA, w);
                subtitleRect.anchorMin = mn; subtitleRect.anchorMax = mx;
                p.y = Mathf.Lerp(subtitleRestY, 0f, w);
            }
            else
            {
                float scale = subtitleCanvas != null && subtitleCanvas.scaleFactor > 0f ? subtitleCanvas.scaleFactor : 1f;
                float barY = faceCam != null ? Screen.height * faceCam.LetterboxFraction * 0.5f / scale : subtitleRestY;
                p.y = Mathf.Lerp(subtitleRestY, barY, w);
            }
            subtitleRect.anchoredPosition = p;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // --- API pública --------------------------------------------------

        /// <summary>Inicia a exibição sequencial das falas da conversa.</summary>
        public void Show(DialogueData dialogue)
        {
            if (dialogue == null || dialogue.Lines == null || dialogue.Lines.Length == 0)
                return;

            // Diálogo tem prioridade sobre a voz interna: ao entrar uma conversa,
            // qualquer pensamento em exibição/fila é interrompido (fade out rápido),
            // para os dois sistemas não competirem pela atenção na tela.
            if (ThoughtSystem.Instance != null)
                ThoughtSystem.Instance.Interrupt();

            Begin(dialogue.Lines, null);
        }

        /// <summary>
        /// Diálogo PRESENCIAL (duas pessoas próximas): câmera em close no rosto de
        /// <paramref name="npc"/> durante toda a conversa, texto letra por letra com clique de
        /// digitação, e volta suave da câmera ao fim. Não usar em ligação nem pensamento.
        /// </summary>
        /// <param name="shotAngle">Ângulo por intenção (graus): negativo = de baixo (ameaça), positivo = de cima.</param>
        public void ShowFaceToFace(DialogueData dialogue, Transform npc, float shotAngle = 0f, bool allowTilt = true)
        {
            faceAngle = shotAngle; faceTilt = allowTilt;
            if (dialogue == null || dialogue.Lines == null || dialogue.Lines.Length == 0)
                return;
            if (ThoughtSystem.Instance != null)
                ThoughtSystem.Instance.Interrupt();
            Begin(dialogue.Lines, npc);
        }

        private void Begin(DialogueData.Line[] lines, Transform faceToFace)
        {
            if (runner != null)
                StopCoroutine(runner);
            if (faceToFace == null)
                ReleaseFace();
            runner = StartCoroutine(RunDialogue(lines, faceToFace));
        }

        /// <summary>
        /// Close no rosto de <paramref name="npc"/> MANTIDO entre falas avulsas (<see cref="ShowLines"/>),
        /// para cutscenes que intercalam falas com eventos. Fica até <see cref="EndFocus"/>.
        /// </summary>
        /// <param name="mediumShot">Plano médio (rosto + ombros + mãos) para quem gesticula muito.</param>
        /// <param name="allowTilt">false = câmera nunca desce abaixo da altura inicial do rosto.</param>
        /// <param name="shotAngle">Ângulo por intenção (graus): negativo = de baixo (ameaça), positivo = de cima.</param>
        /// <param name="lookAtCamera">false = o NPC não vira a cabeça para a câmera (o olhar dele é da cena).</param>
        public void FocusOn(Transform npc, bool mediumShot = false, bool allowTilt = true, float shotAngle = 0f, bool lookAtCamera = true)
        {
            if (npc == null) return;
            sessionNpc = npc;
            faceCam = DialogueFaceCamera.For(Camera.main);
            if (faceCam != null) faceCam.Focus(npc, mediumShot, allowTilt, shotAngle, lookAtCamera);
        }

        private float faceAngle;
        private bool faceTilt = true;

        /// <summary>Encerra o close de <see cref="FocusOn"/> (volta suave ao jogador).</summary>
        public void EndFocus()
        {
            sessionNpc = null;
            if (faceCam != null) faceCam.Release();
        }

        private void ReleaseFace()
        {
            if (sessionNpc == null && faceCam != null) faceCam.Release();
        }

        /// <summary>Mesma exibição do <see cref="Show(DialogueData)"/>, para falas montadas por código
        /// (cutscenes que intercalam falas com eventos). Aguarde <see cref="IsShowing"/> ficar false.</summary>
        public void ShowLines(params DialogueData.Line[] lines)
        {
            if (lines == null || lines.Length == 0)
                return;
            if (ThoughtSystem.Instance != null)
                ThoughtSystem.Instance.Interrupt();
            Begin(lines, null);
        }

        /// <summary>Corta a fala atual (fade rápido). Usado quando um evento interrompe quem está falando.</summary>
        public void CutOff()
        {
            if (runner != null) { StopCoroutine(runner); runner = null; }
            CurrentSpeaker = null;
            ReleaseFace();
            if (subtitleGroup != null) StartCoroutine(Fade(subtitleGroup, 0f, 0.12f));
        }

        // --- Loop de exibição ---------------------------------------------

        private IEnumerator RunDialogue(DialogueData.Line[] lines, Transform faceToFace)
        {
            bool presential = faceToFace != null;
            if (presential)
            {
                faceCam = DialogueFaceCamera.For(Camera.main);
                if (faceCam != null)
                {
                    faceCam.Focus(faceToFace, false, faceTilt, faceAngle);
                    // Deixa a câmera chegar quase toda ao rosto antes da primeira fala.
                    yield return new WaitForSeconds(0.8f);
                }
            }

            foreach (var line in lines)
            {
                CurrentSpeaker = line.speaker;
                // Monta "Nome: fala" (ou só a fala se sem nome).
                string display = string.IsNullOrEmpty(line.speaker)
                    ? line.text
                    : $"<b>{line.speaker}:</b> {line.text}";
                if (subtitleText != null)
                {
                    subtitleText.text = display;
                    subtitleText.maxVisibleCharacters = 0;
                }

                // Som opcional desta fala (ex: sting de suspense), no instante em
                // que ela aparece. PlayOneShot para não cortar nada anterior.
                if (line.sfx != null && audioSource != null)
                    audioSource.PlayOneShot(line.sfx);

                // Plano de reação: enquanto a Clear fala, o close no NPC abre um pouco.
                if (faceCam != null && faceCam.Busy)
                    faceCam.SetListening(IsClear(line.speaker), line.text != null && line.text.Contains("..."));

                int len = line.text != null ? line.text.Length : 0;
                if (subtitleText != null)
                {
                    // Fundo aparece rápido, o nome vem inteiro e a fala é "digitada".
                    subtitleText.ForceMeshUpdate();
                    int total = subtitleText.textInfo.characterCount;
                    int start = Mathf.Clamp(total - len, 0, total);
                    subtitleText.maxVisibleCharacters = start;
                    yield return Fade(subtitleGroup, 1f, 0.15f);
                    yield return Typewrite(start, total);
                    yield return new WaitForSeconds(baseTime + len * timePerChar * 0.5f + line.extraHold);
                }
                else
                {
                    yield return Fade(subtitleGroup, 1f, fadeDuration);
                    yield return new WaitForSeconds(baseTime + len * timePerChar + line.extraHold);
                }

                // Fade out.
                yield return Fade(subtitleGroup, 0f, 0.2f);

                // Gap entre falas.
                if (lineGap > 0f)
                    yield return new WaitForSeconds(lineGap);
            }
            CurrentSpeaker = null;

            if (subtitleText != null) subtitleText.maxVisibleCharacters = 99999;
            if (presential && faceCam != null)
            {
                faceCam.Release();
                // O diálogo só "termina" com a câmera de volta ao jogador.
                while (faceCam != null && faceCam.Busy) yield return null;
            }
            runner = null;
        }

        /// <summary>Revela os caracteres [from, to) no ritmo de <see cref="typeCharsPerSecond"/>,
        /// com um clique a cada <see cref="typeSoundEvery"/> letras.</summary>
        private IEnumerator Typewrite(int from, int to)
        {
            var info = subtitleText.textInfo;
            float shown = from;
            int lastShown = from;
            int letters = 0;
            while (lastShown < to)
            {
                shown += Time.deltaTime * typeCharsPerSecond;
                int now = Mathf.Min(to, Mathf.FloorToInt(shown));
                for (int i = lastShown; i < now; i++)
                {
                    char c = i < info.characterCount ? info.characterInfo[i].character : ' ';
                    if (!char.IsLetterOrDigit(c)) continue;
                    if (letters++ % Mathf.Max(1, typeSoundEvery) == 0) TypeClick();
                }
                lastShown = now;
                subtitleText.maxVisibleCharacters = now;
                yield return null;
            }
        }

        private void TypeClick()
        {
            if (typeSource == null || typeClips == null || typeClips.Length == 0) return;
            typeSource.pitch = 1f + Random.Range(-typePitchJitter, typePitchJitter);
            typeSource.PlayOneShot(typeClips[Random.Range(0, typeClips.Length)], typeVolume);
        }

        private IEnumerator Fade(CanvasGroup g, float target, float duration)
        {
            if (g == null)
                yield break;

            float start = g.alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                g.alpha = Mathf.Lerp(start, target, elapsed / duration);
                yield return null;
            }
            g.alpha = target;
        }
    }
}
