using System;
using System.Collections;
using UnityEngine;

namespace TheDelivery.UI
{
    /// <summary>
    /// Foto DESFOCADA do quadro do jogo (2026-12-17), para fundo de telas que congelam o jogo (vitrine de item,
    /// inventário). Renderiza só a cena (sem a UI) em baixa resolução e desfoca na CPU com 3 passadas de caixa
    /// por eixo (≈ gaussiano), escurecendo 20% e tirando um pouco da cor. Com o jogo congelado a foto não envelhece.
    /// </summary>
    public static class ScreenBlur
    {
        /// <summary>Espera o fim do quadro, fotografa e devolve a textura em <paramref name="done"/> (null sem câmera).</summary>
        public static IEnumerator Capture(Texture2D reuse, Action<Texture2D> done)
        {
            yield return new WaitForEndOfFrame();
            Camera src = Camera.main;
            if (src == null || !src.isActiveAndEnabled || src.targetTexture != null)
            {
                src = null;
                foreach (var c in Camera.allCameras)
                    if (c.targetTexture == null && (src == null || c.depth > src.depth)) src = c;
            }
            if (src == null) { done?.Invoke(null); yield break; }
            float aspect = Mathf.Clamp((float)Screen.width / Mathf.Max(1, Screen.height), 1.3f, 2.4f);
            int h = 216, w = Mathf.RoundToInt(h * aspect);
            var tmp = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = src.targetTexture;
            try { src.targetTexture = tmp; src.Render(); }
            finally { src.targetTexture = prevTarget; }
            Texture2D tex = reuse;
            if (tex == null || tex.width != w || tex.height != h)
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "BlurredBackdrop" };
            }
            var prevActive = RenderTexture.active;
            RenderTexture.active = tmp;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(tmp);

            var px = tex.GetPixels32();
            var buf = new Color32[px.Length];
            const int radius = 6;
            for (int pass = 0; pass < 3; pass++)
            {
                BoxBlur(px, buf, w, h, radius, true);
                BoxBlur(buf, px, w, h, radius, false);
            }
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                px[i] = new Color32((byte)(Mathf.Lerp(c.r, l, 0.35f) * 0.8f), (byte)(Mathf.Lerp(c.g, l, 0.35f) * 0.8f),
                                    (byte)(Mathf.Lerp(c.b, l, 0.35f) * 0.8f), 255);
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            done?.Invoke(tex);
        }

        /// <summary>Desfoque de caixa separável (janela deslizante, O(1) por pixel), com as bordas repetidas.</summary>
        private static void BoxBlur(Color32[] src, Color32[] dst, int w, int h, int r, bool horizontal)
        {
            int lines = horizontal ? h : w, len = horizontal ? w : h;
            float inv = 1f / (2 * r + 1);
            for (int line = 0; line < lines; line++)
            {
                int Idx(int k) { k = k < 0 ? 0 : k >= len ? len - 1 : k; return horizontal ? line * w + k : k * w + line; }
                int sr = 0, sg = 0, sb = 0;
                for (int k = -r; k <= r; k++) { var c = src[Idx(k)]; sr += c.r; sg += c.g; sb += c.b; }
                for (int k = 0; k < len; k++)
                {
                    dst[Idx(k)] = new Color32((byte)(sr * inv), (byte)(sg * inv), (byte)(sb * inv), 255);
                    var a = src[Idx(k + r + 1)]; var b = src[Idx(k - r)];
                    sr += a.r - b.r; sg += a.g - b.g; sb += a.b - b.b;
                }
            }
        }
    }
}
