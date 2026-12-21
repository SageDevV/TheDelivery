using System.Collections;
using System.Collections.Generic;
using TheDelivery.Core;
using TheDelivery.Items;
using TheDelivery.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.UI
{
    /// <summary>
    /// INVENTÁRIO DA JORNADA (2026-12-17), tecla I (ou Select no controle): todos os itens que a Clear pegou
    /// (<see cref="JourneyItems"/>), cada um com a situação — EQUIPÁVEL, NA BOLSA, CONSUMIDO ou QUEBRADO.
    ///
    /// MESMO DESIGN DO CADERNO DE ANOTAÇÕES (Tab, <see cref="PauseMenu"/>): capa escura, índice datilografado à
    /// esquerda (na ordem da jornada, linha escolhida em tinta vermelha) e a folha de papel à direita. Sem legenda
    /// de ato (2026-12-17, a pedido): nem título de grupo no índice nem linha do ato na folha. Na folha, o
    /// item gira numa foto presa com fita (<see cref="ItemStudio"/>) e a situação é um carimbo de borracha
    /// (fonte e moldura do <see cref="MenuTheme"/>, o "comprovante de entrega" dos menus). Item usado sai riscado
    /// no índice e com a foto desbotada.
    ///
    /// Abre só com a Clear no controle (fora de cutscene, pausa, vitrine, game over e troca de cena). O jogo e o
    /// som congelam como no caderno. ↑/↓ (W/S, direcional, roda do mouse ou o mouse em cima) escolhem; I, Esc,
    /// Tab ou B fecham.
    ///
    /// COMBINAR (2026-12-17): C (Enter, A do controle ou clique em "[C] Combinar") marca o item escolhido; as setas
    /// passam só pelos outros que ela ainda tem; C de novo junta. Com receita (<see cref="JourneyItems.Combine"/>),
    /// o inventário fecha, abre a vitrine do item novo e volta para cá com ele escolhido. Sem receita, a folha
    /// treme e diz que não combina. Esc / B / clique em "[Esc] Cancelar" desmarca. <see cref="Hint"/> mostra a
    /// dica das teclas no jogo (o Ato 5 chama quando ela tem a barra e o arame).
    /// </summary>
    public sealed class InventoryMenu : MonoBehaviour
    {
        public static InventoryMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        // as mesmas cores do caderno (PauseMenu.Journal), em NotebookUI
        private static Color Cover => NotebookUI.Cover;
        private static Color Paper => NotebookUI.Paper;
        private static Color Ink => NotebookUI.Ink;
        private static Color RedInk => NotebookUI.RedInk;

        private const float RowHeight = 72f;
        // capa (.08–.92 da tela) e índice (.15–.815 da capa) com o canvas casando pela ALTURA (1080 unidades):
        // a altura visível do índice é fixa — não depende da janela nem do gravador de demo (que troca o modo do
        // canvas a cada quadro e faria o rect medido no Update mentir)
        // o índice mostra exatamente VisibleRows linhas inteiras (sem pedaço de linha cortado nas bordas da rolagem)
        private const int VisibleRows = 8;
        private const float CoverBottom = .08f, CoverTop = .92f, ListTop = .815f;
        private static float ListBottom => ListTop - VisibleRows * RowHeight / (1080f * (CoverTop - CoverBottom));
        private static float ViewHeight => VisibleRows * RowHeight;

        public const string CombineHint = "[I] Inventário   ·   [C] Combinar";

        private bool open;
        private Canvas canvas;
        private CanvasGroup group;
        private RawImage backdrop, preview;
        private Texture2D backdropTex;
        private RectTransform viewport, list, closeRect, combineRect, useRect, photo, sheetRect;
        private TextMeshProUGUI countLabel, actLabel, titleLabel, explainLabel, descLabel, stampLabel;
        private TextMeshProUGUI footerHint, combineText, closeText, useText;
        private Image stampFrame, rule;
        private ItemStudio studio;
        private MenuTheme theme;
        private TMP_FontAsset font;
        private AudioSource pageTurn;
        private readonly GameplayFreeze freeze = new GameplayFreeze();
        private bool audioWasPaused;
        private float life, listHeight, scrollTarget;

        private sealed class Row { public JourneyItem item; public JourneyState state; public RectTransform rect; public Image bg; public TextMeshProUGUI name, tag; public float top, visTop; }
        private readonly List<Row> rows = new List<Row>();
        private int selected = -1;
        private Vector2 lastMouse;

        // combinar: a linha marcada (-1 = fora do modo), a tremida da folha quando não combina
        private int combineFrom = -1;
        private float shake;
        private bool busy;
        private string pendingSelect;

        // dica das teclas no jogo (fora do inventário), no mesmo visual de caderno
        private Canvas toastCanvas;
        private CanvasGroup toastGroup;
        private TextMeshProUGUI toastText;
        private float toastUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("InventoryMenu");
            DontDestroyOnLoad(go);
            go.AddComponent<InventoryMenu>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (open) { freeze.Unfreeze(); AudioListener.pause = audioWasPaused; }
            studio?.Dispose();
            if (backdropTex != null) Destroy(backdropTex);
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ entrada
        private void Update()
        {
            var kb = Keyboard.current; var gp = Gamepad.current; var ms = Mouse.current;
            float dt = Time.unscaledDeltaTime;
            TickToast(dt);
            if (!open)
            {
                bool want = (kb != null && kb.iKey.wasPressedThisFrame) || (gp != null && gp.selectButton.wasPressedThisFrame);
                if (want && CanOpen()) StartCoroutine(Open());
                return;
            }
            if (busy) return;
            life += dt;
            studio.Tick(dt, life, 40f);
            group.alpha = Mathf.MoveTowards(group.alpha, 1f, dt / 0.18f);
            scrollTarget = Mathf.Clamp(scrollTarget, 0f, Mathf.Max(0f, listHeight - ViewHeight));
            var lp = list.anchoredPosition;
            list.anchoredPosition = new Vector2(lp.x, Mathf.Lerp(lp.y, scrollTarget, 1f - Mathf.Exp(-dt * 14f)));

            // a folha treme quando os dois itens não combinam
            if (shake > 0f)
            {
                shake = Mathf.MoveTowards(shake, 0f, dt / 0.4f);
                sheetRect.anchoredPosition = new Vector2(Mathf.Sin(Time.unscaledTime * 55f) * 12f * shake * shake, 0f);
            }

            bool combining = combineFrom >= 0;
            bool back = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                        || (gp != null && gp.buttonEast.wasPressedThisFrame);
            bool close = (kb != null && (kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
                         || (gp != null && (gp.selectButton.wasPressedThisFrame || gp.startButton.wasPressedThisFrame))
                         || (back && !combining);
            bool combine = (kb != null && (kb.cKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                           || (gp != null && gp.buttonSouth.wasPressedThisFrame);
            Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            bool click = ms != null && ms.leftButton.wasPressedThisFrame;
            Vector2 mp = ms != null ? ms.position.ReadValue() : Vector2.zero;
            if (click && RectTransformUtility.RectangleContainsScreenPoint(closeRect, mp, uiCam))
            {
                if (combining) back = true; else close = true;
            }
            if (click && RectTransformUtility.RectangleContainsScreenPoint(combineRect, mp, uiCam)) combine = true;
            // (2026-12-21) USAR: F, X do controle ou clique em "[F] Usar" — só com um uso ligado pelo roteiro
            bool use = (kb != null && kb.fKey.wasPressedThisFrame) || (gp != null && gp.buttonWest.wasPressedThisFrame);
            if (click && useRect != null && useRect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(useRect, mp, uiCam)) use = true;
            if (use && !combining && TryUse()) return;
            if (close) { StartCoroutine(Close()); return; }
            if (combining && back) { CancelCombine(); return; }
            if (rows.Count == 0) return;

            int move = 0;
            if (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) move = 1;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) move = -1;
            if (gp != null && gp.dpad.down.wasPressedThisFrame) move = 1;
            if (gp != null && gp.dpad.up.wasPressedThisFrame) move = -1;
            if (ms != null)
            {
                float wheel = ms.scroll.ReadValue().y;
                if (wheel < -0.1f) move = 1; else if (wheel > 0.1f) move = -1;
                if (((mp - lastMouse).sqrMagnitude > 4f || click)
                    && RectTransformUtility.RectangleContainsScreenPoint(viewport, mp, uiCam))
                {
                    lastMouse = mp;
                    for (int i = 0; i < rows.Count; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(rows[i].rect, mp, uiCam))
                        {
                            Select(i);
                            // no modo de combinar, clicar no outro item junta
                            if (click && combining && i == selected && Eligible(i)) combine = true;
                            break;
                        }
                }
            }
            if (move != 0) Select(Step(selected, move));
            if (combine) { if (combining) ConfirmCombine(); else BeginCombine(); }
        }

        private static bool CanOpen()
        {
            if (!GameSceneInfo.IsGameplayActive || PauseMenu.IsPaused || !PauseMenu.CanPause || ItemShowcase.IsShowing) return false;
            if (GameManager.Instance != null && GameManager.Instance.IsTransitioning) return false;
            if (GameOverManager.Instance != null && GameOverManager.Instance.IsActive) return false;
            if (Time.timeScale <= 0f) return false;
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return false;
            if (pc.CanMove) return true;
            // (2026-12-21) sentada numa cadeira, livre para levantar (o celular do Ato 1 fica na mesa dela): também abre —
            // nunca no meio de um diálogo nem com a cadeira travada pelo roteiro
            var ds = TheDelivery.Narrative.DialogueSystem.Instance;
            if (ds != null && ds.IsShowing) return false;
            foreach (var chair in FindObjectsByType<TheDelivery.Interaction.SittableChair>(FindObjectsSortMode.None))
                if (chair.IsSeated && chair.CanStandUp) return true;
            return false;
        }

        /// <summary>Abre por código (vitrine, demo/testes), com as mesmas travas da tecla I; <paramref name="selectId"/> já vem escolhido.</summary>
        public static bool TryOpen(string selectId = null)
        {
            if (Instance == null || Instance.open || !CanOpen()) return false;
            Instance.pendingSelect = selectId;
            Instance.StartCoroutine(Instance.Open());
            return true;
        }

        /// <summary>O mesmo que apertar C no inventário aberto: marca o item / junta com o marcado (demo/testes).</summary>
        public static void PressCombine()
        {
            if (!IsOpen || Instance.busy) return;
            if (Instance.combineFrom >= 0) Instance.ConfirmCombine(); else Instance.BeginCombine();
        }

        /// <summary>O mesmo que apertar F no inventário aberto: usa o item escolhido (demo/testes).</summary>
        public static bool PressUse() => IsOpen && !Instance.busy && Instance.combineFrom < 0 && Instance.TryUse();

        /// <summary>O item escolhido tem um "Usar" ligado: fecha o inventário e roda a ação (não equipa nada).</summary>
        private bool TryUse()
        {
            if (selected < 0 || selected >= rows.Count) return false;
            string id = rows[selected].item.Id;
            if (!JourneyItems.CanUse(id)) return false;
            StartCoroutine(UseRoutine(id));
            return true;
        }

        private IEnumerator UseRoutine(string id)
        {
            busy = true;
            Debug.Log($"[InventoryMenu] usar: {id}");
            // fecha de verdade (devolve o jogo) antes da ação: a ligação trava a Clear e mostra a tela do celular
            yield return Close();
            busy = false;
            JourneyItems.Use(id);
        }

        /// <summary>A dica das teclas está na tela (demo/testes).</summary>
        public static bool HintShowing => Instance != null && Instance.toastCanvas != null && Instance.toastCanvas.enabled && Instance.toastGroup.alpha > 0.9f;

        /// <summary>Dica curta das teclas no jogo (some sozinha e ao abrir o inventário).</summary>
        public static void Hint(string text, float seconds = 6f)
        {
            if (Instance == null || string.IsNullOrEmpty(text)) return;
            Instance.toastText.text = text;
            Instance.toastUntil = Time.unscaledTime + seconds;
            Instance.toastCanvas.enabled = true;
        }

        public static void RequestClose() { if (IsOpen) Instance.StartCoroutine(Instance.Close()); }

        /// <summary>Escolhe a linha do item <paramref name="id"/> (demo/testes).</summary>
        public static void SelectItem(string id)
        {
            if (!IsOpen) return;
            int i = Instance.rows.FindIndex(r => r.item.Id == id);
            if (i >= 0) Instance.Select(i);
        }

        private IEnumerator Open()
        {
            open = true;
            busy = false;
            toastUntil = 0f;   // a dica das teclas cumpriu o papel
            freeze.Freeze(freeCursor: true);
            group.alpha = 0f;
            yield return ScreenBlur.Capture(backdropTex, t => backdropTex = t);
            if (!open) yield break;
            backdrop.texture = backdropTex;
            backdrop.enabled = backdropTex != null;
            // como o caderno: o som do mundo para enquanto ela mexe na bolsa (a folha virando continua)
            audioWasPaused = AudioListener.pause;
            AudioListener.pause = true;
            canvas.enabled = true;
            Rebuild();
            studio.Rendering = true;
            lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            Debug.Log($"[InventoryMenu] aberto: {rows.Count} itens");
        }

        private IEnumerator Close()
        {
            if (!open) yield break;
            open = false;
            combineFrom = -1;
            canvas.enabled = false;
            studio.Rendering = false;
            studio.Clear();
            AudioListener.pause = audioWasPaused;
            // um quadro com tudo ainda travado: o Esc/Tab que fechou não abre a pausa/caderno no mesmo quadro
            yield return null;
            freeze.Unfreeze();
        }

        // ------------------------------------------------------------------ conteúdo
        private void Rebuild()
        {
            foreach (Transform c in list) Destroy(c.gameObject);
            rows.Clear();
            combineFrom = -1;
            shake = 0f;
            sheetRect.anchoredPosition = Vector2.zero;
            float y = 0f;
            foreach (var item in JourneyItems.All)
            {
                var st = JourneyItems.StateOf(item.Id);
                if (st == JourneyState.NotFound) continue;
                rows.Add(MakeRow(item, st, y, y));
                y += RowHeight;
            }
            listHeight = y;
            list.sizeDelta = new Vector2(0f, y);
            list.anchoredPosition = Vector2.zero;
            scrollTarget = 0f;
            countLabel.text = rows.Count == 0 ? "" : rows.Count == 1 ? "1 item guardado" : $"{rows.Count} itens guardados";
            selected = -1;
            if (rows.Count > 0)
            {
                // começa no item pedido (o que acabou de ser combinado) ou no último que ainda está com ela
                int start = pendingSelect != null ? rows.FindIndex(r => r.item.Id == pendingSelect) : -1;
                if (start < 0) start = rows.FindLastIndex(r => Held(r.state));
                Select(start >= 0 ? start : rows.Count - 1, playSound: false);
                list.anchoredPosition = new Vector2(0f, scrollTarget);
            }
            else ShowEmpty();
            pendingSelect = null;
            RefreshFooter();
        }

        private Row MakeRow(JourneyItem item, JourneyState st, float top, float visTop)
        {
            var bg = Img(item.Id, list, Color.clear);
            TopRow(bg.rectTransform, top, RowHeight);
            bool gone = st == JourneyState.Consumed || st == JourneyState.Broken;
            var name = Txt(bg.transform, item.Name, font, gone ? new Color(Paper.r, Paper.g, Paper.b, 0.45f) : Paper, 32);
            Place(name.rectTransform, .035f, .04f, .70f, .96f);
            if (gone) name.fontStyle = FontStyles.Strikethrough;
            var tag = Txt(bg.transform, JourneyItems.Label(st).ToLowerInvariant(), font, new Color(Paper.r, Paper.g, Paper.b, gone ? 0.35f : 0.6f), 21);
            Place(tag.rectTransform, .70f, .04f, .965f, .96f);
            tag.alignment = TextAlignmentOptions.MidlineRight;
            return new Row { item = item, state = st, rect = bg.rectTransform, bg = bg, name = name, tag = tag, top = top, visTop = visTop };
        }

        private void Select(int i, bool playSound = true)
        {
            if (i < 0 || i >= rows.Count || i == selected || !Eligible(i)) return;
            if (playSound && selected >= 0 && pageTurn != null && pageTurn.clip != null) pageTurn.Play();
            if (selected >= 0 && selected < rows.Count) Paint(rows[selected], false);
            selected = i;
            var r = rows[i];
            Paint(r, true);

            bool gone = r.state == JourneyState.Consumed || r.state == JourneyState.Broken;
            // a linha vermelha do alto da folha só aparece ao combinar ("Barra de ferro  +  Arame") ou num aviso
            actLabel.text = combineFrom >= 0 ? rows[combineFrom].item.Name + "  +  " + r.item.Name : "";
            titleLabel.text = r.item.Name;
            explainLabel.text = JourneyItems.Explain(r.item, r.state);
            descLabel.text = r.item.Description;
            rule.enabled = true;
            photo.gameObject.SetActive(true);
            stampLabel.gameObject.SetActive(true);
            NotebookUI.InkStamp(stampLabel, stampFrame, JourneyItems.Label(r.state), NotebookUI.StampInk(r.state), r.item.Id);

            var prefab = Resources.Load<GameObject>("ItemShowcase/" + JourneyItems.ModelFor(r.item));
            if (prefab != null) studio.Show(prefab, 20f); else studio.Clear();
            // foto de item usado: desbotada, puxando para o sépia
            preview.color = gone ? new Color(0.74f, 0.70f, 0.63f, 0.9f) : Color.white;
            life = 0f;

            // mantém a linha (e o título do ato, se for a primeira do grupo) dentro do índice
            float view = ViewHeight;
            float target = scrollTarget;
            if (r.visTop < target) target = r.visTop;
            if (r.top + RowHeight > target + view) target = r.top + RowHeight - view;
            scrollTarget = Mathf.Clamp(target, 0f, Mathf.Max(0f, listHeight - view));
            RefreshFooter();
        }

        private void Paint(Row r, bool on)
        {
            // o item marcado para combinar fica com a tinta vermelha mais clara e um "+" na frente
            bool marked = combineFrom >= 0 && combineFrom < rows.Count && rows[combineFrom] == r;
            r.bg.color = on ? RedInk : marked ? NotebookUI.Fade(RedInk, 0.22f) : Color.clear;
            r.name.text = marked ? "+ " + r.item.Name : r.item.Name;
            bool gone = r.state == JourneyState.Consumed || r.state == JourneyState.Broken;
            r.name.color = new Color(Paper.r, Paper.g, Paper.b, on ? (gone ? 0.75f : 1f) : (gone ? 0.45f : 1f));
            r.tag.color = new Color(Paper.r, Paper.g, Paper.b, on ? 0.85f : (gone ? 0.35f : 0.6f));
        }

        // ------------------------------------------------------------------ combinar
        private static bool Held(JourneyState s) => s == JourneyState.Carried || s == JourneyState.Equippable;

        /// <summary>Linha que pode ser escolhida agora (no modo de combinar, só os outros itens que ela ainda tem).</summary>
        private bool Eligible(int i) => combineFrom < 0 || (i != combineFrom && Held(rows[i].state));

        private int Step(int from, int dir)
        {
            for (int i = from + dir; i >= 0 && i < rows.Count; i += dir)
                if (Eligible(i)) return i;
            return from;
        }

        private void BeginCombine()
        {
            if (selected < 0 || selected >= rows.Count) return;
            var r = rows[selected];
            if (!Held(r.state)) { Refuse("Esse não dá mais para usar."); return; }
            int other = rows.FindIndex(x => x != r && Held(x.state));
            if (other < 0) { Refuse("Não tem com o que juntar isso. Ainda."); return; }
            combineFrom = selected;
            Debug.Log($"[InventoryMenu] combinar: {r.item.Id} + ?");
            int from = selected;
            // vai para o outro item mais perto (para baixo primeiro); a linha marcada fica com o "+"
            if (pageTurn != null && pageTurn.clip != null) pageTurn.Play();
            int next = Step(from, 1);
            if (next == from) next = Step(from, -1);
            selected = -1;
            Paint(r, false);
            Select(next);
        }

        private void ConfirmCombine()
        {
            if (combineFrom < 0 || selected < 0 || selected == combineFrom) return;
            var a = rows[combineFrom].item; var b = rows[selected].item;
            var recipe = JourneyItems.RecipeFor(a.Id, b.Id);
            if (recipe == null || !JourneyItems.InHand(a.Id) || !JourneyItems.InHand(b.Id))
            {
                Debug.Log($"[InventoryMenu] {a.Id} + {b.Id}: não combina");
                CancelCombine();
                Refuse($"{a.Name} e {b.Name}... não combinam.");
                return;
            }
            StartCoroutine(CombineRoutine(a.Id, b.Id, recipe.Result));
        }

        private void CancelCombine()
        {
            if (combineFrom < 0) return;
            int from = combineFrom, cur = selected;
            combineFrom = -1;
            if (from < rows.Count) Paint(rows[from], false);
            // volta para o item que estava marcado
            selected = -1;
            if (cur >= 0 && cur < rows.Count) Paint(rows[cur], false);
            Select(from, playSound: false);
        }

        /// <summary>Não combina: a folha treme e a linha vermelha diz por quê (até trocar de item).</summary>
        private void Refuse(string why)
        {
            actLabel.text = why;
            shake = 1f;
            RefreshFooter();
        }

        private IEnumerator CombineRoutine(string a, string b, string result)
        {
            busy = true;
            combineFrom = -1;
            // fecha de verdade (devolve o jogo) antes de a vitrine congelar de novo: uma tela de cada vez
            yield return Close();
            busy = false;
            JourneyItems.Combine(a, b);
            ItemShowcase.ReturnToInventory(result);
        }

        private void RefreshFooter()
        {
            if (footerHint == null) return;
            bool combining = combineFrom >= 0;
            footerHint.text = combining ? "Juntar com qual item?" : "Setas para selecionar";
            combineText.text = combining ? "[C] Juntar" : "[C] Combinar";
            closeText.text = combining ? "[Esc] Cancelar" : "[I] Fechar";
            bool can = combining || (selected >= 0 && selected < rows.Count && Held(rows[selected].state)
                                     && rows.FindIndex(x => x != rows[selected] && Held(x.state)) >= 0);
            combineText.color = NotebookUI.Fade(Paper, can ? 1f : 0.35f);
            // "[F] Usar" só aparece quando o item escolhido tem um uso ligado agora (o celular do Ato 1 → ligar para a Marina)
            if (useRect != null)
                useRect.gameObject.SetActive(!combining && selected >= 0 && selected < rows.Count && JourneyItems.CanUse(rows[selected].item.Id));
        }

        private void TickToast(float dt)
        {
            if (toastCanvas == null || !toastCanvas.enabled) return;
            bool show = !open && Time.unscaledTime < toastUntil && GameSceneInfo.IsGameplayActive;
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, show ? 1f : 0f, dt / 0.35f);
            if (!show && toastGroup.alpha <= 0f) toastCanvas.enabled = false;
        }

        private void ShowEmpty()
        {
            actLabel.text = "";
            titleLabel.text = "Nenhum item guardado";
            explainLabel.text = "O que a Clear pegar pelo caminho fica guardado aqui, com o que ainda dá para usar.";
            descLabel.text = "";
            rule.enabled = true;
            photo.gameObject.SetActive(false);
            stampLabel.gameObject.SetActive(false);
            studio.Clear();
        }

        // ------------------------------------------------------------------ montagem
        private void Build()
        {
            theme = MenuTheme.Load();
            font = theme != null ? theme.typewriterFont : null;
            studio = new ItemStudio(transform, new Vector3(0f, -5200f, 0f), 768, "InventoryStudio");

            var cgo = new GameObject("InventoryCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 960;
            canvas.enabled = false;
            var sc = cgo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 1f;
            group = cgo.GetComponent<CanvasGroup>();
            group.interactable = false; group.blocksRaycasts = false;
            var root = cgo.transform;

            // fundo: o quadro do jogo desfocado + o mesmo véu do menu de pausa
            backdrop = new GameObject("QuadroDesfocado", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            backdrop.transform.SetParent(root, false);
            backdrop.raycastTarget = false;
            Place(backdrop.rectTransform, 0f, 0f, 1f, 1f);
            var dim = Img("Veu", root, new Color(0f, 0f, 0f, 0.72f));
            Place(dim.rectTransform, 0f, 0f, 1f, 1f);

            pageTurn = gameObject.AddComponent<AudioSource>();
            pageTurn.playOnAwake = false;
            pageTurn.ignoreListenerPause = true;
            pageTurn.spatialBlend = 0f;
            pageTurn.clip = Resources.Load<AudioClip>("JournalPageTurn");
            pageTurn.volume = 0.55f;

            // capa do caderno (as mesmas proporções do caderno de anotações)
            var cover = Img("Caderno", root, Cover);
            Place(cover.rectTransform, .05f, CoverBottom, .95f, CoverTop);
            var c = cover.rectTransform;
            var title = Txt(c, "Itens da jornada", font, Paper, 43);
            Place(title.rectTransform, .032f, .875f, .36f, .97f);
            countLabel = Txt(c, "", font, new Color(Paper.r, Paper.g, Paper.b, 0.5f), 23);
            Place(countLabel.rectTransform, .032f, .83f, .36f, .875f);

            var vp = Img("Indice", c, Color.clear);
            Place(vp.rectTransform, .025f, ListBottom, .36f, ListTop);
            vp.gameObject.AddComponent<RectMask2D>();
            viewport = vp.rectTransform;
            list = new GameObject("Itens", typeof(RectTransform)).GetComponent<RectTransform>();
            list.SetParent(viewport, false);
            list.anchorMin = new Vector2(0f, 1f); list.anchorMax = Vector2.one; list.pivot = new Vector2(0.5f, 1f);
            list.sizeDelta = Vector2.zero; list.anchoredPosition = Vector2.zero;

            // folha de papel
            var sheet = Img("Folha", c, Paper);
            Place(sheet.rectTransform, .385f, .145f, .975f, .95f);
            var s = sheet.rectTransform;
            sheetRect = s;
            actLabel = Txt(s, "", font, RedInk, 28);
            Place(actLabel.rectTransform, .065f, .84f, .58f, .94f);
            titleLabel = Txt(s, "", font, Ink, 54);
            Place(titleLabel.rectTransform, .065f, .66f, .58f, .84f);
            rule = Img("Linha", s, RedInk);
            Place(rule.rectTransform, .065f, .65f, .58f, .654f);
            explainLabel = Txt(s, "", font, Ink, 34);
            explainLabel.alignment = TextAlignmentOptions.TopLeft;
            Place(explainLabel.rectTransform, .065f, .37f, .58f, .615f);
            descLabel = Txt(s, "", font, new Color(Ink.r, Ink.g, Ink.b, 0.72f), 30);
            descLabel.alignment = TextAlignmentOptions.TopLeft;
            Place(descLabel.rectTransform, .065f, .07f, .58f, .34f);

            BuildPhoto(s);
            BuildStamp(s);

            // rodapé da capa, como no caderno: dica à esquerda, "[C] Combinar" e "[I] Fechar" à direita (clicáveis)
            footerHint = Txt(c, "Setas para selecionar", font, Paper, 25);
            Place(footerHint.rectTransform, .032f, .03f, .30f, .12f);
            var useBtn = Img("Usar", c, Color.clear);
            Place(useBtn.rectTransform, .30f, .025f, .455f, .125f);
            useRect = useBtn.rectTransform;
            useText = Txt(useBtn.transform, "[F] Usar", font, Paper, 29);
            useText.alignment = TextAlignmentOptions.MidlineRight;
            Place(useText.rectTransform, 0f, 0f, 1f, 1f);
            useBtn.gameObject.SetActive(false);
            var comb = Img("Combinar", c, Color.clear);
            Place(comb.rectTransform, .47f, .025f, .71f, .125f);
            combineRect = comb.rectTransform;
            combineText = Txt(comb.transform, "[C] Combinar", font, Paper, 29);
            combineText.alignment = TextAlignmentOptions.MidlineRight;
            Place(combineText.rectTransform, 0f, 0f, 1f, 1f);
            var close = Img("Fechar", c, Color.clear);
            Place(close.rectTransform, .73f, .025f, .965f, .125f);
            closeRect = close.rectTransform;
            closeText = Txt(close.transform, "[I] Fechar", font, Paper, 29);
            closeText.alignment = TextAlignmentOptions.MidlineRight;
            Place(closeText.rectTransform, 0f, 0f, 1f, 1f);

            BuildToast();
        }

        /// <summary>A dica das teclas no jogo: uma tira da capa do caderno no alto da tela, texto datilografado.</summary>
        private void BuildToast()
        {
            var tgo = new GameObject("InventoryHintCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            tgo.transform.SetParent(transform, false);
            toastCanvas = tgo.GetComponent<Canvas>();
            toastCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            toastCanvas.sortingOrder = 48;   // acima do HUD e dos pensamentos, abaixo da vitrine e do inventário
            toastCanvas.enabled = false;
            var sc = tgo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 1f;
            toastGroup = tgo.GetComponent<CanvasGroup>();
            toastGroup.alpha = 0f; toastGroup.interactable = false; toastGroup.blocksRaycasts = false;
            var strip = Img("Dica", tgo.transform, NotebookUI.Fade(Cover, 0.94f));
            var r = strip.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.885f);
            r.sizeDelta = new Vector2(640f, 66f);
            var edge = Img("Linha", strip.transform, RedInk);
            Place(edge.rectTransform, .04f, .1f, .96f, .14f);
            toastText = Txt(strip.transform, CombineHint, font, Paper, 28);
            toastText.alignment = TextAlignmentOptions.Center;
            Place(toastText.rectTransform, .04f, .16f, .96f, .96f);
        }

        private void BuildPhoto(RectTransform sheet) =>
            photo = NotebookUI.Photo(sheet, new Vector2(.785f, .615f), 384f, 436f, 2.2f, studio.Texture, out preview);

        private void BuildStamp(RectTransform sheet) =>
            stampLabel = NotebookUI.Stamp(sheet, new Vector2(.775f, .215f), new Vector2(340f, 88f), out stampFrame);

        // ------------------------------------------------------------------ helpers (os mesmos do caderno)
        private static TextMeshProUGUI Txt(Transform parent, string text, TMP_FontAsset f, Color color, int size) => NotebookUI.Txt(parent, text, f, color, size);

        private static Image Img(string name, Transform parent, Color color) => NotebookUI.Img(name, parent, color);

        private static void Place(RectTransform rect, float left, float bottom, float right, float top) => NotebookUI.Place(rect, left, bottom, right, top);

        private static void TopRow(RectTransform r, float top, float h)
        {
            r.anchorMin = new Vector2(0f, 1f); r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, -top);
            r.sizeDelta = new Vector2(0f, h);
        }
    }
}
