using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.UI
{
    /// <summary>
    /// Vitrine de ITEM NOVO (2026-12-17): toda vez que a Clear pega um item, o modelo dele aparece no centro
    /// da tela girando, com a legenda "Novo item" + o nome, sobre o quadro do jogo congelado e DESFOCADO.
    ///
    /// VISUAL DE CADERNO (o mesmo do caderno de anotações e do inventário, <see cref="NotebookUI"/>): uma capa
    /// escura "Novo item" com a folha de papel; na folha, o item girando numa foto presa com fita, o nome
    /// datilografado e o carimbo da situação (EQUIPÁVEL / NA BOLSA), que bate na folha logo depois de ela abrir.
    /// A linha do ato saiu (2026-12-17); a linha vermelha no alto da folha só aparece num item COMBINADO no
    /// inventário ("Barra de ferro  +  Arame"), que volta ao inventário quando a vitrine fecha. Rodapé "[F] Continuar" / "[I] Inventário", como o "[Tab] Fechar" do caderno.
    /// O jogo congela (<see cref="GameplayFreeze"/>) enquanto a vitrine está aberta; fecha sozinha em
    /// <see cref="HoldSeconds"/> ou antes, com F / clique / A do controle.
    ///
    /// O visual do item é COPIADO na hora (só malhas + materiais, nenhum script do objeto original roda) para
    /// um <see cref="ItemStudio"/> isolado, então o objeto original pode sumir logo em seguida. Vários pedidos em
    /// sequência entram numa fila (a barra e logo depois o gancho, por exemplo).
    ///
    /// Normalmente chamada por <c>JourneyItems.Pick</c>, que também registra o item no inventário da jornada.
    /// </summary>
    public sealed class ItemShowcase : MonoBehaviour
    {
        public const float HoldSeconds = 3.2f;
        private const float SkipAfter = 0.6f, FadeIn = 0.25f, FadeOut = 0.3f;

        private static ItemShowcase instance;
        /// <summary>True enquanto a vitrine está na tela (ou há itens na fila).</summary>
        public static bool IsShowing => instance != null && (instance.running || instance.current != null || instance.queue.Count > 0);
        /// <summary>Disparado quando a vitrine abre um item (nome). Para log/demo.</summary>
        public static event Action<string> Opened;

        private sealed class Request { public GameObject model; public string name, act, stamp; public Color ink; public Action done; }
        private readonly Queue<Request> queue = new Queue<Request>();
        private Request current;
        private bool running;
        private bool skipRequested, wantInventory;   // [I] Inventário: fecha a vitrine e abre o inventário
        private string inventorySelect;              // item escolhido no inventário que abre depois (combinação)

        private ItemStudio studio;
        private CanvasGroup group, hintGroup, stampGroup;
        private RectTransform card, stampHolder;
        private RawImage view, backdrop;
        private Texture2D backdropTex;
        private TextMeshProUGUI act, title, stamp;
        private Image stampFrame;
        private AudioSource page;
        private readonly GameplayFreeze freeze = new GameplayFreeze();

        // ------------------------------------------------------------------ API
        /// <summary>
        /// Mostra o item. <paramref name="visualSource"/> é o objeto (cena ou prefab) cuja APARÊNCIA vai para a
        /// vitrine — é copiado agora, então pode ser desativado/destruído logo em seguida.
        /// </summary>
        /// <param name="actLine">linha em tinta vermelha no alto da folha (num item combinado, "Barra de ferro  +  Arame"); vazio esconde.</param>
        /// <param name="stampText">texto do carimbo da situação (EQUIPÁVEL, NA BOLSA); vazio = sem carimbo.</param>
        public static void Show(GameObject visualSource, string itemName, Action onDone = null,
            string actLine = null, string stampText = null, Color stampInk = default)
        {
            if (!Application.isPlaying) { onDone?.Invoke(); return; }
            var inst = Ensure();
            var model = ItemStudio.CopyVisual(visualSource, inst.transform);
            inst.queue.Enqueue(new Request
            {
                model = model, name = string.IsNullOrEmpty(itemName) ? "Item" : itemName, done = onDone,
                act = actLine, stamp = stampText, ink = stampInk.a > 0f ? stampInk : NotebookUI.RedInk,
            });
            if (!inst.running) { inst.running = true; inst.StartCoroutine(inst.Run()); }
        }

        /// <summary>Versão para coroutine: espera a vitrine deste item fechar.</summary>
        public static IEnumerator ShowAndWait(GameObject visualSource, string itemName)
        {
            bool closed = false;
            Show(visualSource, itemName, () => closed = true);
            while (!closed) yield return null;
        }

        /// <summary>O mesmo que apertar I na vitrine: fecha e abre o inventário logo depois (demo/testes).</summary>
        public static void ContinueToInventory()
        {
            if (instance == null || !IsShowing) return;
            instance.wantInventory = true;
            instance.skipRequested = true;
        }

        /// <summary>
        /// Quando a vitrine fechar, abre o inventário com <paramref name="selectId"/> escolhido (o item que acabou de
        /// ser combinado lá). Não encurta a vitrine.
        /// </summary>
        public static void ReturnToInventory(string selectId)
        {
            if (instance == null || !IsShowing) return;
            instance.wantInventory = true;
            instance.inventorySelect = selectId;
        }

        private static ItemShowcase Ensure()
        {
            if (instance != null) return instance;
            var go = new GameObject("ItemShowcase");
            instance = go.AddComponent<ItemShowcase>();
            instance.Build();
            return instance;
        }

        // ------------------------------------------------------------------ montagem
        private void Build()
        {
            studio = new ItemStudio(transform, new Vector3(0f, -5000f, 0f), 1024, "ShowcaseStudio");
            var font = NotebookUI.Typewriter;

            var canvasGo = new GameObject("ItemShowcaseCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 950;   // acima do HUD e dos diálogos, abaixo da pausa (1000)
            var sc = canvasGo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 1f;   // a capa tem tamanho fixo: casa pela altura, como o inventário
            group = canvasGo.GetComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
            var root = (RectTransform)canvasGo.transform;

            // o quadro do jogo, congelado e DESFOCADO, atrás (foca o olhar no que ela pegou) + o véu do caderno
            backdrop = UIKit.NewUI<RawImage>("BlurredBackdrop", root);
            UIKit.Stretch(backdrop.rectTransform);
            backdrop.enabled = false;
            var dim = NotebookUI.Img("Veu", root, new Color(0f, 0f, 0f, 0.62f));
            UIKit.Stretch(dim.rectTransform);

            page = gameObject.AddComponent<AudioSource>();
            page.playOnAwake = false; page.ignoreListenerPause = true; page.spatialBlend = 0f; page.volume = 0.5f;
            page.clip = Resources.Load<AudioClip>("JournalPageTurn");

            // capa do caderno, no centro da tela
            var cover = NotebookUI.Img("Caderno", root, NotebookUI.Cover);
            card = cover.rectTransform;
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(800f, 880f);
            var header = NotebookUI.Txt(card, "Novo item", font, NotebookUI.Paper, 43);
            NotebookUI.Place(header.rectTransform, .06f, .895f, .94f, .975f);

            var sheet = NotebookUI.Img("Folha", card, NotebookUI.Paper).rectTransform;
            NotebookUI.Place(sheet, .045f, .105f, .955f, .88f);
            act = NotebookUI.Txt(sheet, "", font, NotebookUI.RedInk, 28);
            NotebookUI.Place(act.rectTransform, .075f, .895f, .93f, .97f);
            NotebookUI.Photo(sheet, new Vector2(.5f, .55f), 380f, 430f, 2.2f, studio.Texture, out view);
            title = NotebookUI.Txt(sheet, "", font, NotebookUI.Ink, 50);
            title.alignment = TextAlignmentOptions.Center;
            NotebookUI.Place(title.rectTransform, .07f, .095f, .93f, .205f);
            var rule = NotebookUI.Img("Linha", sheet, NotebookUI.RedInk);
            NotebookUI.Place(rule.rectTransform, .22f, .078f, .78f, .082f);
            stamp = NotebookUI.Stamp(sheet, new Vector2(.75f, .265f), new Vector2(300f, 80f), out stampFrame);
            stampHolder = (RectTransform)stamp.transform.parent;
            stampGroup = stampHolder.GetComponent<CanvasGroup>();

            // rodapé da capa, como o "[Tab] Fechar" do caderno (aparece quando já dá para pular)
            var hints = new GameObject("Rodape", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            hints.SetParent(card, false);
            NotebookUI.Place(hints, .06f, .02f, .94f, .095f);
            hintGroup = hints.GetComponent<CanvasGroup>();
            var go = NotebookUI.Txt(hints, "[F] Continuar", font, NotebookUI.Paper, 27);
            NotebookUI.Place(go.rectTransform, 0f, 0f, .5f, 1f);
            var inv = NotebookUI.Txt(hints, "[I] Inventário", font, NotebookUI.Paper, 27);
            inv.alignment = TextAlignmentOptions.MidlineRight;
            NotebookUI.Place(inv.rectTransform, .5f, 0f, 1f, 1f);
        }

        // ------------------------------------------------------------------ ciclo
        private IEnumerator Run()
        {
            freeze.Freeze();
            yield return ScreenBlur.Capture(backdropTex, t => backdropTex = t);
            backdrop.texture = backdropTex;
            backdrop.enabled = backdropTex != null;
            while (queue.Count > 0)
            {
                current = queue.Dequeue();
                yield return ShowOne(current);
                var done = current.done;
                current = null;
                done?.Invoke();
            }
            studio.Clear();
            // um frame com o jogo ainda travado: o F que fechou a vitrine não interage com o mundo
            yield return null;
            freeze.Unfreeze();
            running = false;
            skipRequested = false;
            if (wantInventory)
            {
                wantInventory = false;
                string sel = inventorySelect; inventorySelect = null;
                InventoryMenu.TryOpen(sel);
            }
        }

        private IEnumerator ShowOne(Request req)
        {
            Opened?.Invoke(req.name);
            Debug.Log($"[ItemShowcase] Novo item: {req.name}");
            studio.SetModel(req.model);
            title.text = req.name;
            act.text = req.act ?? "";
            bool stamped = !string.IsNullOrEmpty(req.stamp);
            stampHolder.gameObject.SetActive(stamped);
            if (stamped) NotebookUI.InkStamp(stamp, stampFrame, req.stamp, req.ink, req.name);
            stampGroup.alpha = 0f;
            hintGroup.alpha = 0f;
            studio.Rendering = true;
            if (page.clip != null) page.Play();
            float t = 0f, life = 0f;
            bool closing = false;
            while (true)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt; life += dt;
                studio.Tick(dt, life);
                if (!closing)
                {
                    group.alpha = Mathf.Clamp01(t / FadeIn);
                    card.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.35f));
                    // o carimbo bate na folha logo depois de ela abrir: desce grande e assenta
                    float k = Mathf.Clamp01((t - 0.45f) / 0.16f);
                    stampGroup.alpha = k;
                    stampHolder.localScale = Vector3.one * Mathf.Lerp(1.55f, 1f, k * k);
                    hintGroup.alpha = Mathf.Clamp01((t - SkipAfter) / 0.3f) * 0.9f;
                    if (t >= SkipAfter && InventoryPressed()) { wantInventory = true; skipRequested = true; }
                    if (t >= HoldSeconds || (t >= SkipAfter && (SkipPressed() || skipRequested))) { closing = true; t = 0f; }
                }
                else
                {
                    group.alpha = 1f - Mathf.Clamp01(t / FadeOut);
                    if (t >= FadeOut) break;
                }
                yield return null;
            }
            group.alpha = 0f;
            studio.Rendering = false;
        }

        private static bool InventoryPressed()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            return (kb != null && kb.iKey.wasPressedThisFrame) || (gp != null && gp.selectButton.wasPressedThisFrame);
        }

        private static bool SkipPressed()
        {
            var kb = Keyboard.current; var ms = Mouse.current; var gp = Gamepad.current;
            return (kb != null && (kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (ms != null && ms.leftButton.wasPressedThisFrame)
                || (gp != null && gp.buttonSouth.wasPressedThisFrame);
        }

        private void OnDestroy()
        {
            // troca de cena no meio da vitrine: nunca deixa o jogo congelado
            freeze.Unfreeze();
            studio?.Dispose();
            if (backdropTex != null) Destroy(backdropTex);
            if (instance == this) instance = null;
        }
    }

    /// <summary>Utilitários de UI montada por código (vitrine e inventário).</summary>
    internal static class UIKit
    {
        public static T NewUI<T>(string n, Transform parent) where T : Graphic
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(T));
            go.transform.SetParent(parent, false);
            var g = go.GetComponent<T>();
            g.raycastTarget = false;
            return g;
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public static TextMeshProUGUI Label(string n, Transform parent, Vector2 pos, float size, Color c)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.rectTransform.sizeDelta = new Vector2(1400, 90);
            t.rectTransform.anchoredPosition = pos;
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.color = c;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        private static Sprite radial;
        public static Sprite RadialSprite()
        {
            if (radial != null) return radial;
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                    byte a = (byte)(255 * Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d));
                    px[y * s + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            radial = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            return radial;
        }
    }
}
