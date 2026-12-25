using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.UI
{
    /// <summary>
    /// FIM DA DEMONSTRAÇÃO: tela preta com o título, o carimbo e o agradecimento, na mesma linguagem do menu (MenuTheme).
    /// Fica até uma tecla (ou <see cref="MaxSeconds"/>). Quem chama é o GameManager, já com o preto de pé.
    /// </summary>
    public static class DemoEndScreen
    {
        private const float MinSeconds = 2.5f, MaxSeconds = 40f;

        /// <summary>A tela de morte dos outros atos (GameOverManager), mas de passagem: aqui a fuga recomeça.</summary>
        public static IEnumerator Caught(Transform parent)
        {
            GameObject go = Black(parent, out MenuTheme theme);
            var title = Text(go.transform, "Title", "VOCÊ MORREU", theme.stampFont, theme.ink, 110f, 60f, 160f);
            var order = Text(go.transform, "Stamp", $"PEDIDO Nº 0413  —  <color=#{theme.inkHex}>NÃO ENTREGUE</color>", theme.typewriterFont, theme.typewriter, 28f, -50f, 50f);
            var foot = Text(go.transform, "Footer", "tentando outra vez...", theme.typewriterFont, theme.faint, 22f, -120f, 40f);
            for (float t = 0f; t < 4.4f; t += Time.unscaledDeltaTime)
            {
                float outro = 1f - Ramp(t, 3.7f, 0.6f);
                title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, Ramp(t, 0.3f, 0.25f));
                title.alpha = Ramp(t, 0.3f, 0.2f) * outro; order.alpha = Ramp(t, 0.8f, 0.4f) * outro; foot.alpha = Ramp(t, 1.8f, 0.6f) * outro;
                yield return null;
            }
            Object.Destroy(go);
        }

        private static GameObject Black(Transform parent, out MenuTheme theme)
        {
            theme = MenuTheme.Load();
            if (theme == null) theme = ScriptableObject.CreateInstance<MenuTheme>();

            var go = new GameObject("DemoCanvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;

            var bg = Child<Image>("Background", go.transform); bg.color = Color.black; bg.raycastTarget = false; bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one; bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
            return go;
        }

        public static IEnumerator Show(Transform parent)
        {
            GameObject go = Black(parent, out MenuTheme theme);

            var title = Text(go.transform, "Title", "<size=55%><color=#E9D9B8>Static memory</color></size>\nThe Delivery", theme.stampFont, theme.ink, 120f, 150f, 300f);
            var stamp = Text(go.transform, "Stamp", $"FIM DA DEMONSTRAÇÃO  —  <color=#{theme.inkHex}>NÃO ENTREGUE</color>", theme.typewriterFont, theme.typewriter, 30f, -70f, 50f);
            var thanks = Text(go.transform, "Thanks", "Obrigado por jogar.", theme.typewriterFont, theme.typewriter, 26f, -140f, 44f);
            var foot = Text(go.transform, "Footer", "[ Qualquer tecla ]  Voltar ao menu", theme.typewriterFont, theme.faint, 20f, -430f, 40f);

            float t = 0f;
            while (t < MaxSeconds)
            {
                t += Time.unscaledDeltaTime;
                title.alpha = Ramp(t, 0.6f, 1.6f); stamp.alpha = Ramp(t, 1.8f, 0.8f); thanks.alpha = Ramp(t, 2.6f, 0.8f); foot.alpha = Ramp(t, 4f, 1f);
                if (t > MinSeconds && Pressed()) break;
                yield return null;
            }
            for (float f = 1f; f > 0f; f -= Time.unscaledDeltaTime / 0.6f)
            {
                title.alpha = Mathf.Min(title.alpha, f); stamp.alpha = Mathf.Min(stamp.alpha, f); thanks.alpha = Mathf.Min(thanks.alpha, f); foot.alpha = Mathf.Min(foot.alpha, f);
                yield return null;
            }
            Object.Destroy(go);
        }

        private static float Ramp(float t, float from, float time) => Mathf.SmoothStep(0f, 1f, (t - from) / time);

        private static bool Pressed() =>
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
            (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame));

        private static T Child<T>(string name, Transform parent) where T : Component
        {
            var g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(parent, false); return g.AddComponent<T>();
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string content, TMP_FontAsset font, Color color, float size, float y, float height)
        {
            var t = Child<TextMeshProUGUI>(name, parent); if (font != null) t.font = font;
            t.text = content; t.color = color; t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.characterSpacing = 3f; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap; t.alpha = 0f;
            var r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(1500f, height); r.anchoredPosition = new Vector2(0f, y);
            return t;
        }
    }
}
