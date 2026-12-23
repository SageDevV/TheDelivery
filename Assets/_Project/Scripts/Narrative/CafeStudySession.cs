using System.Collections;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Items;
using TheDelivery.Player;
using TheDelivery.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// O ESTUDO no café (2026-12-22, pedido do usuário: "quando a Marina chega, inicialmente ambas devem estudar um
    /// pouco. A Clear deve pegar as anotações e ler por meia hora junto com a Marina"). Roda dentro do beat
    /// <see cref="Act1Beat.Study"/>, depois do cumprimento:
    /// <list type="number">
    /// <item>o olhar dela vai até o caderno em cima do livro; [F] Pegar as anotações → vitrine de item novo
    /// ("Anotações"), e o caderno vai para o inventário;</item>
    /// <item>enquanto a vitrine aparece, o caderno passa para a frente dela, aberto, e a Marina tira o dela;</item>
    /// <item>ela lê (as mãos sobre o caderno), vira a folha, olha a Marina escrevendo, volta à leitura;</item>
    /// <item>escurece, "30 minutos depois", e ao voltar o relógio marca 18h18 e lá fora está mais escuro.</item>
    /// </list>
    /// <see cref="ApplyAfterStudy"/> deixa a cena no estado de depois do estudo (retomada de save, salto de beat).
    /// </summary>
    public sealed class CafeStudySession : MonoBehaviour
    {
        [Header("As anotações da Clear")]
        [Tooltip("Interação sobre o caderno da mesa: 'Pegar as anotações'.")]
        [SerializeField] private DeadPhone notesPickup;
        [SerializeField] private string pickupPrompt = "Pegar as anotações";
        [Tooltip("O caderno em cima do livro (estático): some quando ela pega.")]
        [SerializeField] private Renderer[] tableNotes;
        [Tooltip("Arrumação da mesa por trás da vitrine: o que ela guarda na mochila para abrir espaço (o notebook).")]
        [SerializeField] private GameObject[] stowDuringStudy;
        [Tooltip("Arrumação da mesa por trás da vitrine: o que muda de lugar (a xícara da Marina) e para onde (mesmo índice).")]
        [SerializeField] private Transform[] moveDuringStudy;
        [SerializeField] private Transform[] moveTargets;
        [Tooltip("A cópia do caderno, aberta na frente dela (começa desligada).")]
        [SerializeField] private Transform readingNotes;
        [Tooltip("As folhas soltas que ela vira, de cima para baixo (filhas do caderno, origem na espiral). Depois da última aparece a página da recursão e do PROVA SEXTA!!.")]
        [SerializeField] private Transform[] flipSheets;
        [Tooltip("Eixo local da folha em torno do qual ela vira, e o ângulo (sinal = para que lado levanta).")]
        [SerializeField] private Vector3 flipAxis = Vector3.forward;
        [SerializeField] private float flipAngle = 180f;
        [Tooltip("Ponto no canto de baixo de cada folha (filho dela): a mão direita da Clear pega a folha por ele.")]
        [SerializeField] private Transform[] flipCorners;
        [Tooltip("Para onde a Clear olha quando se distrai com a rua (pela janela, atrás da Marina).")]
        [SerializeField] private Transform windowFocus;
        [Tooltip("Ponto de onde a Clear lê (o centro das páginas).")]
        [SerializeField] private Transform readFocus;
        [SerializeField] private CafeSeatedReaderIK clearReader;
        [SerializeField] private string notesItemId = "notes_cafe";
        [SerializeField] private string notesName = "Anotações";

        [Header("A Marina")]
        [SerializeField] private CafeWritingIK marinaWriting;
        [SerializeField] private GameObject marinaNotes;
        [Tooltip("Falas curtas da Marina no meio do estudo (só legenda, sem close): depois da 1ª folha, depois do gole, no espreguiçar.")]
        [SerializeField] private string marinaSpeaker = "Marina";
        [SerializeField, TextArea(1, 3)] private string[] marinaLines =
        {
            "Pilha é LIFO, fila é FIFO... tá, isso eu já sei.",
            "Preciso de mais café pra aguentar essa matéria.",
            "Ai, minhas costas... Mais um pouquinho e a gente para.",
        };
        [Tooltip("Para onde a Clear olha quando levanta os olhos para a Marina (entre o rosto e o caderno dela).")]
        [SerializeField] private Transform marinaFocus;

        [Header("A meia hora")]
        [SerializeField] private CafeClock clock;
        [SerializeField] private int skipMinutes = 30;
        [Tooltip("Luzes de fora (o fim de tarde pela janela) que escurecem com a meia hora.")]
        [SerializeField] private Light[] dimLights;
        [SerializeField] private float dimFactor = 0.72f;
        [SerializeField] private string skipCard = "30 minutos depois";

        [Header("Sons (ElevenLabs)")]
        [SerializeField] private AudioClip pageFlipSound;
        [SerializeField] private AudioClip penLoopSound;
        [SerializeField, Range(0f, 1f)] private float pageVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float penVolume = 0.55f;

        [Header("Tempos (s)")]
        [SerializeField] private float lookAtNotes = 0.9f;
        [Tooltip("Leitura entre os momentos (s): a 1ª página, depois de cada folha, entre a fala e o gole, antes do espreguiçar.")]
        [SerializeField] private float readFirst = 5.5f;
        [SerializeField] private float readAfterFlip = 4.5f;
        [SerializeField] private float readBetween = 3.5f;
        [SerializeField] private float readEnd = 5.0f;
        [SerializeField] private float flipDuration = 0.95f;
        [Tooltip("A mão direita sai do colo até o canto da folha / volta para o colo (s): os braços só aparecem na virada.")]
        [SerializeField] private float reachIn = 0.75f, reachOut = 0.65f;
        [Tooltip("Quanto ela fica olhando a Marina (s) quando ela fala, e a rua pela janela.")]
        [SerializeField] private float lookAtMarina = 3.2f;
        [SerializeField] private float lookAtWindow = 3.6f;
        [SerializeField] private float fadeOut = 1.3f;
        [SerializeField] private float cardHold = 2.0f;
        [SerializeField] private float fadeIn = 1.4f;

        private bool after;
        private float[] lightBase;
        private AudioSource penSource, pageSource;
        private Quaternion[] sheetRest;
        private float[] sheetRightY;
        private CanvasGroup overlay;
        private TextMeshProUGUI overlayText;

        public bool Done => after;

        private void Awake()
        {
            if (dimLights != null)
            {
                lightBase = new float[dimLights.Length];
                for (int i = 0; i < dimLights.Length; i++) lightBase[i] = dimLights[i] != null ? dimLights[i].intensity : 0f;
            }
            int n = flipSheets != null ? flipSheets.Length : 0;
            sheetRest = new Quaternion[n]; sheetRightY = new float[n];
            for (int i = 0; i < n; i++) if (flipSheets[i] != null) { sheetRest[i] = flipSheets[i].localRotation; sheetRightY[i] = flipSheets[i].localPosition.y; }
            if (readingNotes != null) readingNotes.gameObject.SetActive(false);
            if (marinaNotes != null) marinaNotes.SetActive(false);
            if (clearReader != null) clearReader.gameObject.SetActive(false);
            if (notesPickup != null) notesPickup.Disarm();
        }

        /// <summary>O estudo inteiro. Termina com a tela já clara de volta, meia hora depois.</summary>
        public IEnumerator Run(PlayerController player, SittableChair chair, PlayerInteraction interaction)
        {
            if (after) yield break;
            Transform cam = player != null ? player.CameraHolder : null;
            Quaternion seatRot = cam != null ? cam.rotation : Quaternion.identity;
            bool couldStand = chair == null || chair.CanStandUp;
            if (chair != null) chair.CanStandUp = false;

            // 1) o olhar vai até o caderno; [F] pega (a vitrine de item novo)
            bool picked = JourneyItems.Found(notesItemId);
            if (!picked && notesPickup != null)
            {
                if (cam != null && tableNotes != null && tableNotes.Length > 0 && tableNotes[0] != null)
                    yield return LookAt(cam, tableNotes[0].bounds.center, lookAtNotes);
                notesPickup.SetPrompt(pickupPrompt);
                notesPickup.Arm(() => picked = true);
                if (interaction != null) interaction.InteractionEnabled = true;
                while (!picked) yield return null;
                notesPickup.Disarm();
                bool shown = false;
                var look = Resources.Load<GameObject>("ItemShowcase/" + notesItemId);
                JourneyItems.Pick(notesItemId, look != null ? look : notesPickup.gameObject, notesName, () => shown = true);
                yield return null;
                SetOut();   // atrás da vitrine: o caderno vai para a frente dela, a Marina tira o dela
                while (!shown) yield return null;
            }
            else SetOut();
            if (interaction != null) { interaction.InteractionEnabled = false; StartCoroutine(HoldInteractionOff(interaction)); }

            // 2) a leitura
            if (clearReader != null && cam != null) { clearReader.Begin(cam); while (!clearReader.Ready) yield return null; }
            StartCoroutine(MarinaWrites(1f, 0.9f));
            // ~1 min (pedido de 22/12: o estudo dura mais): 3 folhas, 3 falas da Marina, o gole, a rua, o espreguiçar
            if (cam != null && readFocus != null) yield return LookAt(cam, readFocus.position, 1.1f);
            yield return Read(cam, readFirst);
            yield return FlipPage(0);
            yield return Read(cam, readAfterFlip);
            // a Marina fala sozinha, a Clear levanta os olhos
            SayMarina(0);
            yield return LookAtMarina(cam, lookAtMarina);
            yield return Read(cam, readBetween);
            // o gole de café: no meio ela olha a amiga beber
            if (marinaWriting != null && marinaWriting.HasCup)
            {
                marinaWriting.PlaySip();
                yield return Read(cam, 1.2f);
                yield return LookAtMarina(cam, 0f, holdWhileBusy: true);
                SayMarina(1);
                yield return Hold(cam, 2.2f);
                yield return BackToNotes(cam);
            }
            yield return FlipPage(1);
            yield return Read(cam, readAfterFlip);
            // a rua pela janela
            if (cam != null && windowFocus != null)
            {
                SitUp(true);
                yield return LookAt(cam, windowFocus.position, 1.4f);
                yield return Hold(cam, lookAtWindow);
                yield return BackToNotes(cam, 1.3f);
            }
            yield return Read(cam, readBetween);
            // ela se espreguiça e reclama das costas
            if (marinaWriting != null)
            {
                marinaWriting.PlayStretch();
                yield return Read(cam, 0.5f);
                SayMarina(2);
                yield return LookAtMarina(cam, 0.6f, holdWhileBusy: true);
                yield return Hold(cam, 0.6f);
                yield return BackToNotes(cam);
            }
            yield return FlipPage(2);
            yield return Read(cam, readEnd);
            // a fala termina antes de escurecer
            for (float t = 0f; t < 4f && DialogueSystem.Instance != null && DialogueSystem.Instance.IsShowing; t += Time.deltaTime) yield return null;

            // 3) a meia hora: escurece, cartela, e volta 18h18 com a luz de fora mais baixa
            yield return Fade(1f, fadeOut);
            ApplyAfterStudy();
            if (cam != null) cam.rotation = seatRot;
            yield return Card(skipCard, cardHold);
            yield return Fade(0f, fadeIn);
            HideOverlay();
            if (chair != null) chair.CanStandUp = couldStand;
            if (interaction != null) interaction.InteractionEnabled = true;
        }

        /// <summary>Depois do estudo: relógio adiantado, luz de fora baixa, caderno na frente dela (folha virada), a
        /// Marina sem escrever, o item no inventário marcado como usado. Idempotente.</summary>
        public void ApplyAfterStudy()
        {
            if (after) return;
            after = true;
            SetOut();
            for (int i = 0; flipSheets != null && i < flipSheets.Length; i++) SheetAt(i, 1f);
            if (marinaWriting != null) marinaWriting.EndPause();
            if (clearReader != null) clearReader.End();
            // ela larga a caneta no caderno (atrás do escuro), não some com ela
            if (marinaWriting != null) { marinaWriting.Weight = 0f; if (marinaNotes != null && marinaNotes.activeInHierarchy) marinaWriting.LayPenOnNotes(); else marinaWriting.HidePen(); }
            if (penSource != null) penSource.Stop();
            if (clock != null) clock.AddMinutes(skipMinutes);
            if (dimLights != null)
                for (int i = 0; i < dimLights.Length; i++) if (dimLights[i] != null) dimLights[i].intensity = lightBase[i] * dimFactor;
            if (!JourneyItems.Found(notesItemId)) JourneyItems.Grant(notesItemId);
            JourneyItems.MarkUsed(notesItemId);
        }

        /// <summary>A Clear levanta: o caderno volta para a mochila.</summary>
        public void ClearPacksUp() { if (readingNotes != null) readingNotes.gameObject.SetActive(false); }

        /// <summary>A Marina levanta: leva o caderno e a caneta.</summary>
        public void MarinaPacksUp()
        {
            if (marinaNotes != null) marinaNotes.SetActive(false);
            if (marinaWriting != null) { marinaWriting.Weight = 0f; marinaWriting.HidePen(); }
        }

        private void SetOut()
        {
            if (stowDuringStudy != null) foreach (var g in stowDuringStudy) if (g != null) g.SetActive(false);
            if (moveDuringStudy != null && moveTargets != null)
                for (int i = 0; i < moveDuringStudy.Length && i < moveTargets.Length; i++)
                    if (moveDuringStudy[i] != null && moveTargets[i] != null) moveDuringStudy[i].SetPositionAndRotation(moveTargets[i].position, moveTargets[i].rotation);
            if (tableNotes != null) foreach (var r in tableNotes) if (r != null) r.enabled = false;
            if (notesPickup != null) foreach (var c in notesPickup.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            if (readingNotes != null) readingNotes.gameObject.SetActive(true);
            // a caneta dela fica deitada no caderno: ao começar a escrever, a mão vai até ela e a pega
            if (marinaNotes != null && !after) { marinaNotes.SetActive(true); if (marinaWriting != null) marinaWriting.LayPenOnNotes(); }
        }

        // --- a leitura ---------------------------------------------------------------

        private IEnumerator Read(Transform cam, float seconds)
        {
            if (cam == null) { yield return new WaitForSeconds(seconds); yield break; }
            // os olhos correm as linhas: um vaivém lento e pequeno, descendo devagar
            Quaternion baseRot = cam.rotation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float yaw = Mathf.Sin(t * 1.7f) * 1.6f, pitch = Mathf.Sin(t * 0.45f) * 0.8f + t * 0.15f;
                cam.rotation = baseRot * Quaternion.Euler(pitch, yaw, 0f);
                yield return null;
            }
            Quaternion from = cam.rotation;
            for (float t = 0f; t < 0.4f; t += Time.deltaTime) { cam.rotation = Quaternion.Slerp(from, baseRot, t / 0.4f); yield return null; }
            cam.rotation = baseRot;
        }

        /// <summary>Durante a leitura nada de "[F] Levantar": a vitrine e o assento religam a interação ao fechar.</summary>
        private IEnumerator HoldInteractionOff(PlayerInteraction interaction)
        {
            while (!after && interaction != null) { interaction.InteractionEnabled = false; yield return null; }
        }

        private static IEnumerator LookAt(Transform cam, Vector3 point, float seconds)
        {
            // o alvo é recalculado a cada quadro: os olhos andam quando ela se debruça ou endireita
            Quaternion from = cam.rotation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                cam.rotation = Quaternion.Slerp(from, Quaternion.LookRotation(point - cam.position, Vector3.up), Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            cam.rotation = Quaternion.LookRotation(point - cam.position, Vector3.up);
        }

        private void SitUp(bool up) { if (clearReader != null) clearReader.Upright = up ? 1f : 0f; }

        /// <summary>A folha <paramref name="i"/> virada em <paramref name="k"/> (0 = na direita, 1 = deitada na esquerda).
        /// A altura troca de pilha: a 1ª a virar fica embaixo na esquerda, a última em cima.</summary>
        private void SheetAt(int i, float k)
        {
            var s = flipSheets[i];
            if (s == null) return;
            int n = flipSheets.Length;
            float e = k * k * (3f - 2f * k);
            s.localRotation = sheetRest[i] * Quaternion.AngleAxis(flipAngle * e, flipAxis);
            Vector3 p = s.localPosition;
            p.y = Mathf.Lerp(sheetRightY[i], sheetRightY[n - 1 - i], e);
            s.localPosition = p;
        }

        private IEnumerator FlipPage(int i)
        {
            if (flipSheets == null || i >= flipSheets.Length || flipSheets[i] == null) yield break;
            Transform corner = flipCorners != null && i < flipCorners.Length ? flipCorners[i] : null;
            // a mão sai do colo (só agora os braços aparecem), passa por cima da borda da mesa e vai ao canto da folha
            if (clearReader != null && corner != null)
            {
                clearReader.RightHandFollow = corner; clearReader.RightFollowWeight = 1f;
                for (float t = 0f; t < reachIn; t += Time.deltaTime) { clearReader.RightReach = Mathf.SmoothStep(0f, 1f, t / reachIn); yield return null; }
                clearReader.RightReach = 1f;
            }
            PlayPage();
            for (float t = 0f; t < flipDuration; t += Time.deltaTime)
            {
                float k = t / flipDuration;
                SheetAt(i, k);
                // a mão levanta a ponta e solta a folha no meio do caminho (não atravessa para a outra página)
                float e = k * k * (3f - 2f * k);
                if (clearReader != null) clearReader.RightFollowWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.42f, e));
                yield return null;
            }
            SheetAt(i, 1f);
            if (clearReader != null) { clearReader.RightFollowWeight = 0f; clearReader.RightHandFollow = null; }
            // e volta para o colo (os braços saem da tela)
            if (clearReader != null)
            {
                for (float t = 0f; t < reachOut; t += Time.deltaTime) { clearReader.RightReach = 1f - Mathf.SmoothStep(0f, 1f, t / reachOut); yield return null; }
                clearReader.RightReach = 0f;
            }
        }

        // --- os momentos com a Marina ------------------------------------------------------

        private void SayMarina(int i)
        {
            if (marinaLines == null || i >= marinaLines.Length || string.IsNullOrEmpty(marinaLines[i]) || DialogueSystem.Instance == null) return;
            DialogueSystem.Instance.ShowLines(new DialogueData.Line { speaker = marinaSpeaker, text = marinaLines[i] });
        }

        private Vector3 MarinaFace() =>
            marinaWriting != null ? marinaWriting.HeadPosition - Vector3.up * 0.06f : (marinaFocus != null ? marinaFocus.position : Vector3.zero);

        /// <summary>Levanta os olhos para a Marina e fica <paramref name="hold"/> s (ou enquanto ela estiver na pausa); volta ao caderno.</summary>
        private IEnumerator LookAtMarina(Transform cam, float hold, bool holdWhileBusy = false)
        {
            if (cam == null || (marinaWriting == null && marinaFocus == null)) yield break;
            SitUp(true);
            yield return LookAt(cam, MarinaFace(), 1.0f);
            float t = 0f;
            // segue a cabeça dela devagar (ela se endireita no gole, vai para trás no espreguiçar)
            while (t < hold || (holdWhileBusy && marinaWriting != null && marinaWriting.Busy && t < 8f))
            {
                Quaternion to = Quaternion.LookRotation(MarinaFace() - cam.position, Vector3.up);
                cam.rotation = Quaternion.Slerp(cam.rotation, to, 1f - Mathf.Exp(-Time.deltaTime * 3f));
                t += Time.deltaTime;
                yield return null;
            }
            if (!holdWhileBusy) yield return BackToNotes(cam);
        }

        private IEnumerator BackToNotes(Transform cam, float seconds = 1.0f)
        {
            SitUp(false);
            if (cam != null && readFocus != null) yield return LookAt(cam, readFocus.position, seconds);
        }

        /// <summary>Fica olhando para onde está, com um respiro bem pequeno.</summary>
        private IEnumerator Hold(Transform cam, float seconds)
        {
            if (cam == null) { yield return new WaitForSeconds(seconds); yield break; }
            Quaternion baseRot = cam.rotation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                cam.rotation = baseRot * Quaternion.Euler(Mathf.Sin(t * 0.7f) * 0.35f, Mathf.Sin(t * 0.43f) * 0.6f, 0f);
                yield return null;
            }
            cam.rotation = baseRot;
        }

        private void PlayPage()
        {
            if (pageFlipSound == null || readingNotes == null) return;
            if (pageSource == null)
            {
                pageSource = readingNotes.gameObject.AddComponent<AudioSource>();
                pageSource.playOnAwake = false; pageSource.spatialBlend = 0.7f; pageSource.minDistance = 0.6f; pageSource.maxDistance = 8f;
            }
            pageSource.PlayOneShot(pageFlipSound, pageVolume);
        }

        private IEnumerator MarinaWrites(float target, float seconds)
        {
            if (marinaWriting == null) yield break;
            if (target > 0f) { marinaWriting.SeatPen(); }
            if (penLoopSound != null && marinaNotes != null && penSource == null)
            {
                penSource = marinaNotes.AddComponent<AudioSource>();
                penSource.clip = penLoopSound; penSource.loop = true; penSource.playOnAwake = false;
                penSource.spatialBlend = 1f; penSource.minDistance = 0.7f; penSource.maxDistance = 7f; penSource.volume = 0f;
            }
            if (penSource != null && !penSource.isPlaying) penSource.Play();
            float from = marinaWriting.Weight;
            for (float t = 0f; t < seconds; t += Time.deltaTime) { marinaWriting.Weight = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds)); yield return null; }
            marinaWriting.Weight = target;
            // o som da caneta acompanha a ponta no papel
            while (!after && penSource != null)
            {
                penSource.volume = Mathf.MoveTowards(penSource.volume, marinaWriting.PenDown ? penVolume : 0f, Time.deltaTime * 6f);
                yield return null;
            }
        }

        // --- a cartela ------------------------------------------------------------------

        private void EnsureOverlay()
        {
            if (overlay != null) return;
            var go = new GameObject("CafeStudyOverlay");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 80;
            var scaler = go.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            overlay = go.AddComponent<CanvasGroup>(); overlay.alpha = 0f; overlay.blocksRaycasts = false; overlay.interactable = false;
            var bg = new GameObject("Black").AddComponent<Image>(); bg.transform.SetParent(go.transform, false);
            bg.color = Color.black; bg.raycastTarget = false;
            var rt = bg.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            overlayText = new GameObject("Card").AddComponent<TextMeshProUGUI>(); overlayText.transform.SetParent(go.transform, false);
            var theme = MenuTheme.Load();
            if (theme != null && theme.typewriterFont != null) overlayText.font = theme.typewriterFont;
            overlayText.fontSize = 54f; overlayText.alignment = TextAlignmentOptions.Center; overlayText.raycastTarget = false;
            overlayText.color = new Color(0.91f, 0.88f, 0.80f, 0f);
            var tr = overlayText.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        }

        private IEnumerator Fade(float to, float seconds)
        {
            EnsureOverlay();
            float from = overlay.alpha;
            for (float t = 0f; t < seconds; t += Time.deltaTime) { overlay.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
            overlay.alpha = to;
        }

        private IEnumerator Card(string body, float hold)
        {
            EnsureOverlay();
            overlayText.text = body;
            Color c = overlayText.color;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime) { overlayText.color = new Color(c.r, c.g, c.b, t / 0.8f); yield return null; }
            overlayText.color = new Color(c.r, c.g, c.b, 1f);
            yield return new WaitForSeconds(hold);
            for (float t = 0f; t < 0.7f; t += Time.deltaTime) { overlayText.color = new Color(c.r, c.g, c.b, 1f - t / 0.7f); yield return null; }
            overlayText.color = new Color(c.r, c.g, c.b, 0f);
        }

        private void HideOverlay() { if (overlay != null) overlay.alpha = 0f; }
    }
}
