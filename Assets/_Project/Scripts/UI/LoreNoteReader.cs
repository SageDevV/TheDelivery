using TheDelivery.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheDelivery.UI
{
    // Um leitor por jogador, criado na primeira leitura e reutilizado até sair da cena.
    public sealed class LoreNoteReader : MonoBehaviour
    {
        private TextMeshProUGUI heading, passage, hint;
        private Collider page;
        private AudioSource paperSound;

        public bool IsOpen => gameObject.activeSelf;

        public static LoreNoteReader Create(Transform player)
        {
            var root = new GameObject("Leitura", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(player, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            var paper = new GameObject("Folha", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)paper.transform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = new Vector2(0.14f, 0.23f);
            rect.anchorMax = new Vector2(0.86f, 0.77f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = paper.GetComponent<Image>();
            image.color = new Color32(232, 224, 204, 255);
            image.raycastTarget = false;

            var reader = root.AddComponent<LoreNoteReader>();
            reader.paperSound = root.AddComponent<AudioSource>();
            reader.paperSound.playOnAwake = false;
            reader.paperSound.clip = Resources.Load<AudioClip>("NewspaperUnfold");
            reader.paperSound.volume = 0.75f;
            reader.heading = Label(rect, "Título", 0.69f, 0.93f, 32, new Color32(110, 38, 32, 255));
            reader.passage = Label(rect, "Texto", 0.21f, 0.68f, 28, new Color32(39, 34, 29, 255));
            reader.hint = Label(rect, "Tecla", 0.05f, 0.18f, 21, new Color32(85, 72, 60, 255));
            reader.hint.alignment = TextAlignmentOptions.MidlineRight;
            root.SetActive(false);
            return reader;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, float bottom, float top,
            float size, Color32 color)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            var rect = label.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.06f, bottom);
            rect.anchorMax = new Vector2(0.94f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var theme = MenuTheme.Load();
            if (theme != null && theme.typewriterFont != null) label.font = theme.typewriterFont;
            label.color = color;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * 0.60f;
            label.fontSizeMax = size;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }

        public void Open(LoreNote note, string key)
        {
            page = note.GetComponent<BoxCollider>();
            note.Entry.Collect();
            heading.text = note.Entry.title;
            passage.text = note.Entry.body;
            hint.text = $"[{key}] Guardar     [Tab] Anotações";
            gameObject.SetActive(true);
            paperSound.Play();
        }

        public bool InReach(Vector3 eye, float distance) =>
            page != null && page.enabled && page.gameObject.activeInHierarchy &&
            (page.ClosestPoint(eye) - eye).sqrMagnitude <= distance * distance;

        public void Close()
        {
            page = null;
            gameObject.SetActive(false);
        }
    }
}
