using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheDelivery.Act6
{
    /// <summary>Legenda das vozes do Ato 6 (moradora no interfone, voz no rádio): rodapé, "Nome: fala". Cria o próprio
    /// Canvas (acima dos pensamentos, ordem 46) e some sozinha. Também guarda a tela preta + cartela do fim do ato.</summary>
    public sealed class Act6Subtitles : MonoBehaviour
    {
        private static Act6Subtitles instance;
        private TextMeshProUGUI text, card;
        private CanvasGroup group;
        private Image black;
        private float hideAt;
        // Máquina de escrever (2026-12-12): mesma regra do DialogueSystem — fala com nome é digitada com clique
        // a cada 2 letras; avisos sem nome (dicas, "Ligando para 190...") aparecem inteiros e calados.
        private AudioSource typeSource;
        private AudioClip[] typeClips;
        private float typed;
        private int typeEnd, letters;

        private static Act6Subtitles I
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("Act6Subtitles");
                instance = go.AddComponent<Act6Subtitles>();
                instance.Build();
                return instance;
            }
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 46;
            var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            var bgo = new GameObject("Preto", typeof(RectTransform)); bgo.transform.SetParent(transform, false);
            black = bgo.AddComponent<Image>(); black.color = new Color(0, 0, 0, 0); black.raycastTarget = false;
            var br = (RectTransform)bgo.transform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
            var g = new GameObject("Legenda", typeof(RectTransform)); g.transform.SetParent(transform, false);
            group = g.AddComponent<CanvasGroup>(); group.alpha = 0f;
            var r = (RectTransform)g.transform; r.anchorMin = new Vector2(0.1f, 0.06f); r.anchorMax = new Vector2(0.9f, 0.2f); r.offsetMin = r.offsetMax = Vector2.zero;
            text = g.AddComponent<TextMeshProUGUI>(); text.alignment = TextAlignmentOptions.Bottom; text.fontSize = 34f; text.color = new Color(0.95f, 0.93f, 0.88f);
            text.textWrappingMode = TextWrappingModes.Normal; text.outlineWidth = 0.18f; text.outlineColor = new Color32(0, 0, 0, 220);
            var c = new GameObject("Cartela", typeof(RectTransform)); c.transform.SetParent(transform, false);
            var cr = (RectTransform)c.transform; cr.anchorMin = new Vector2(0.1f, 0.35f); cr.anchorMax = new Vector2(0.9f, 0.65f); cr.offsetMin = cr.offsetMax = Vector2.zero;
            typeSource = gameObject.AddComponent<AudioSource>(); typeSource.playOnAwake = false; typeSource.spatialBlend = 0f;
            typeClips = Resources.LoadAll<AudioClip>("DialogueType");
            card = c.AddComponent<TextMeshProUGUI>(); card.alignment = TextAlignmentOptions.Center; card.fontSize = 54f; card.color = new Color(0.9f, 0.88f, 0.84f, 0f);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            SetHolding(false);
        }

        // Enquanto a legenda está na tela (ou sumindo), os pensamentos da Clear esperam: nunca os dois textos juntos.
        private bool holding;
        private void SetHolding(bool on)
        {
            if (on == holding) return;
            var ts = TheDelivery.Narrative.ThoughtSystem.Instance;
            if (on) { if (ts == null) return; ts.Hold(); }
            else if (ts != null) ts.Release();
            holding = on;
        }

        /// <summary>True enquanto há uma fala na tela (inclusive sumindo).</summary>
        public static bool IsShowing => instance != null && (Time.time < instance.hideAt || instance.group.alpha > 0.01f);

        private RectTransform legendRect;

        private void Update()
        {
            // Barras de cinema do close: a legenda desce para dentro da barra de baixo e volta depois.
            if (legendRect == null && group != null) legendRect = (RectTransform)group.transform;
            var fc = TheDelivery.Narrative.DialogueFaceCamera.Current;
            float w = fc != null ? fc.Weight : 0f;
            if (legendRect != null)
            {
                float bar = fc != null ? fc.LetterboxFraction : 0.11f;
                legendRect.anchorMin = new Vector2(0.1f, Mathf.Lerp(0.06f, 0.008f, w));
                legendRect.anchorMax = new Vector2(0.9f, Mathf.Lerp(0.2f, bar - 0.008f, w));
            }
            float target = Time.time < hideAt ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.deltaTime * 4f);
            if (text.maxVisibleCharacters < typeEnd)
            {
                int from = text.maxVisibleCharacters;
                typed += Time.deltaTime * 32f;
                int now = Mathf.Min(typeEnd, Mathf.FloorToInt(typed));
                var info = text.textInfo;
                for (int i = from; i < now; i++)
                {
                    char ch = i < info.characterCount ? info.characterInfo[i].character : ' ';
                    if (!char.IsLetterOrDigit(ch)) continue;
                    if (letters++ % 2 == 0 && typeClips != null && typeClips.Length > 0)
                    {
                        typeSource.pitch = 1f + Random.Range(-0.08f, 0.08f);
                        typeSource.PlayOneShot(typeClips[Random.Range(0, typeClips.Length)], 0.45f);
                    }
                }
                text.maxVisibleCharacters = now;
            }
            if (holding && target == 0f && group.alpha <= 0.01f) SetHolding(false);
        }

        /// <summary>Mostra "Nome: fala" por <paramref name="seconds"/> s. O pensamento que estiver na tela some e a
        /// fila de pensamentos espera a legenda sair.</summary>
        public static void Show(string speaker, string line, float seconds)
        {
            var s = I;
            s.text.text = string.IsNullOrEmpty(speaker) ? line : $"<b>{speaker}:</b> {line}";
            s.text.maxVisibleCharacters = 99999;
            s.typeEnd = 0;
            if (!string.IsNullOrEmpty(speaker) && !string.IsNullOrEmpty(line))
            {
                s.text.ForceMeshUpdate();
                int total = s.text.textInfo.characterCount;
                int start = Mathf.Clamp(total - line.Length, 0, total);
                s.text.maxVisibleCharacters = start;
                s.typed = start; s.typeEnd = total; s.letters = 0;
            }
            s.hideAt = Time.time + seconds;
            s.SetHolding(true);
        }

        public static void Hide() { if (instance != null) instance.hideAt = 0f; }

        /// <summary>Escurece a tela (alpha 0..1) em <paramref name="seconds"/> s.</summary>
        public static IEnumerator FadeBlack(float to, float seconds)
        {
            var s = I; float from = s.black.color.a;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            { s.black.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t / seconds)); yield return null; }
            s.black.color = new Color(0, 0, 0, to);
        }

        public static IEnumerator Card(string body, float hold)
        {
            var s = I; s.card.text = body;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { s.card.color = new Color(0.9f, 0.88f, 0.84f, t / 1.2f); yield return null; }
            yield return new WaitForSeconds(hold);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { s.card.color = new Color(0.9f, 0.88f, 0.84f, 1f - t / 1.2f); yield return null; }
            s.card.color = new Color(0.9f, 0.88f, 0.84f, 0f);
        }
    }
}
