using TheDelivery.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheDelivery.UI
{
    /// <summary>
    /// Peças do visual de CADERNO (o mesmo do caderno de anotações, <c>PauseMenu.Journal</c>) usadas pelo
    /// inventário da jornada (<see cref="InventoryMenu"/>) e pela vitrine de item novo (<see cref="ItemShowcase"/>):
    /// cores da capa/papel/tinta, texto datilografado, a foto do item presa com fita e o carimbo de borracha da
    /// situação (fonte e moldura do <see cref="MenuTheme"/>).
    /// </summary>
    internal static class NotebookUI
    {
        public static readonly Color Cover = new Color32(36, 31, 31, 255);
        public static readonly Color Paper = new Color32(232, 224, 204, 255);
        public static readonly Color Ink = new Color32(44, 37, 32, 255);
        public static readonly Color RedInk = new Color32(119, 44, 35, 255);
        public static readonly Color PhotoPaper = new Color32(244, 240, 230, 255);
        // tintas do carimbo: vermelho = está na mão; azul de repartição = guardado; preto gasto = usado
        public static readonly Color StampBlue = new Color(0.17f, 0.25f, 0.48f, 0.90f);
        public static readonly Color StampGray = new Color(0.33f, 0.31f, 0.29f, 0.78f);
        public static readonly Color StampBlack = new Color(0.13f, 0.11f, 0.10f, 0.92f);

        public static TMP_FontAsset Typewriter { get { var t = MenuTheme.Load(); return t != null ? t.typewriterFont : null; } }

        public static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static Color StampInk(JourneyState s)
        {
            var t = MenuTheme.Load();
            return s switch
            {
                JourneyState.Equippable => t != null ? t.ink : new Color(0.58f, 0.07f, 0.06f, 0.92f),
                JourneyState.Carried => StampBlue,
                JourneyState.Broken => StampBlack,
                _ => StampGray,
            };
        }

        /// <summary>Texto datilografado do caderno (auto-ajuste até 60% do tamanho, sem rich text).</summary>
        public static TextMeshProUGUI Txt(Transform parent, string text, TMP_FontAsset font, Color color, int size)
        {
            var go = new GameObject("Texto", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font; else if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
            t.text = text;
            t.color = color;
            t.raycastTarget = false;
            t.richText = false;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.enableAutoSizing = true;
            t.fontSizeMin = size * .6f;
            t.fontSizeMax = size;
            return t;
        }

        public static Image Img(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static void Place(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Foto do item presa com fita: papel fotográfico com sombra, quadro escuro revelado e o RawImage do
        /// <see cref="ItemStudio"/> dentro. <paramref name="anchor"/> é o centro, relativo ao pai.
        /// </summary>
        public static RectTransform Photo(RectTransform parent, Vector2 anchor, float w, float h, float tilt, Texture tex, out RawImage view)
        {
            float pad = Mathf.Round(w * 0.057f), inner = w - pad * 2f;
            var holder = new GameObject("Foto", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            holder.anchorMin = holder.anchorMax = anchor;
            holder.sizeDelta = new Vector2(w, h);
            holder.localRotation = Quaternion.Euler(0f, 0f, tilt);

            var shadow = Img("Sombra", holder, new Color(0f, 0f, 0f, 0.22f));
            Place(shadow.rectTransform, 0f, 0f, 1f, 1f);
            shadow.rectTransform.offsetMin = shadow.rectTransform.offsetMax = new Vector2(7f, -9f);
            var frame = Img("PapelFoto", holder, PhotoPaper);
            Place(frame.rectTransform, 0f, 0f, 1f, 1f);

            var dark = Img("Revelado", holder, new Color32(27, 24, 23, 255));
            var dr = dark.rectTransform;
            dr.anchorMin = dr.anchorMax = dr.pivot = new Vector2(0.5f, 1f);
            dr.anchoredPosition = new Vector2(0f, -pad); dr.sizeDelta = new Vector2(inner, inner);
            var glow = Img("Luz", dark.transform, new Color(1f, 0.9f, 0.75f, 0.16f));
            glow.sprite = UIKit.RadialSprite();
            Place(glow.rectTransform, -0.1f, -0.1f, 1.1f, 1.1f);
            view = new GameObject("Item", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            view.transform.SetParent(dark.transform, false);
            view.raycastTarget = false;
            view.texture = tex;
            Place(view.rectTransform, 0f, 0f, 1f, 1f);

            var tape = Img("Fita", holder, new Color(0.86f, 0.81f, 0.66f, 0.78f));
            var tr = tape.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(-w * 0.036f, 4f); tr.sizeDelta = new Vector2(w * 0.39f, 40f);
            tr.localRotation = Quaternion.Euler(0f, 0f, -5f);
            return holder;
        }

        /// <summary>Carimbo de borracha (texto + moldura gasta), centrado em <paramref name="anchor"/>.</summary>
        public static TextMeshProUGUI Stamp(RectTransform parent, Vector2 anchor, Vector2 size, out Image frame)
        {
            var theme = MenuTheme.Load();
            var holder = new GameObject("Carimbo", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            holder.anchorMin = holder.anchorMax = anchor;
            holder.sizeDelta = size;
            var label = Txt(holder, "", theme != null ? theme.stampFont : Typewriter, RedInk, Mathf.RoundToInt(size.y * 0.68f));
            Place(label.rectTransform, 0f, 0f, 1f, 1f);
            label.alignment = TextAlignmentOptions.Center;
            label.fontSizeMin = 8f;
            label.characterSpacing = 4f;
            label.margin = new Vector4(18f, 6f, 18f, 6f);
            frame = null;
            if (theme != null && theme.stampFrame != null)
            {
                frame = Img("Moldura", label.transform, RedInk);
                frame.sprite = theme.stampFrame;
                frame.type = Image.Type.Sliced;
                frame.rectTransform.SetAsFirstSibling();
                Place(frame.rectTransform, 0f, 0f, 1f, 1f);
                frame.rectTransform.offsetMin = new Vector2(-4f, -4f);
                frame.rectTransform.offsetMax = new Vector2(4f, 4f);
            }
            return label;
        }

        /// <summary>Entinta o carimbo: texto, cor e inclinação (carimbo nunca sai igual: varia um pouco por item).</summary>
        public static void InkStamp(TextMeshProUGUI stamp, Image frame, string text, Color ink, string seed)
        {
            stamp.text = text;
            stamp.color = ink;
            if (frame != null) frame.color = ink;
            var theme = MenuTheme.Load();
            float tilt = (theme != null ? theme.stampTilt : -2.5f) * 2.4f + (Mathf.Abs((seed ?? "").GetHashCode()) % 5 - 2) * 0.9f;
            stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }
    }
}
