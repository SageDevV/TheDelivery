using System;
using System.Collections.Generic;
using TheDelivery.Core;
using TheDelivery.Narrative;
using TheDelivery.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.UI
{
    /// <summary>
    /// SELEÇÃO DE ATOS (submenu da tela de início). Monta por código, no mesmo "comprovante de
    /// entrega" dos menus (<see cref="MenuTheme"/> + <see cref="MenuItemStyle"/>, como o
    /// PauseMenu): carimbo "ATOS", legenda e uma linha "[ ] ATO N — NOME" para cada ato do
    /// <see cref="GameActCatalog"/>, mais "VOLTAR".
    ///
    /// A CADA ABERTURA o estado vem do <see cref="SaveManager"/> (progressão linear: liberado =
    /// o ato anterior foi concluído). Ato bloqueado: <c>interactable = false</c>, cadeado de
    /// máquina de escrever "[#]" e a marca "BLOQUEADO" em tinta; a navegação por
    /// teclado/controle (vertical automática) pula os bloqueados. Esc / B do controle = voltar.
    ///
    /// Quem decide o que acontece ao escolher é o <see cref="MainMenuController"/>
    /// (<see cref="ActChosen"/> / <see cref="BackRequested"/>).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class ActSelectUI : MonoBehaviour
    {
        [Header("Textos")]
        [SerializeField] private string titleText = "ATOS";
        [SerializeField] private string subtitleText = "ESCOLHA UM ATO JÁ CONCLUÍDO — <color=#{ink}>OS OUTROS SEGUEM LACRADOS</color>";
        [SerializeField] private string lockedTag = "BLOQUEADO";
        [Tooltip("Legenda no modo dev (GameManager.devUnlockAllActs).")]
        [SerializeField] private string devSubtitleText = "<color=#{ink}>MODO DEV</color> — TODOS OS ATOS LIBERADOS PARA TESTE";
        [SerializeField] private string backText = "Voltar";
        [Tooltip("Caixa do item bloqueado (cadeado de máquina de escrever).")]
        [SerializeField] private string lockedBox = "[#]";

        /// <summary>O jogador escolheu um ato liberado (do início).</summary>
        public event Action<GameAct> ActChosen;
        /// <summary>O jogador escolheu iniciar um ato liberado a partir de um beat específico.</summary>
        public event Action<GameAct, int> ActBeatChosen;
        /// <summary>"Voltar" (botão, Esc ou B do controle).</summary>
        public event Action BackRequested;

        private readonly List<(GameAct act, Button button, TMP_Text box, TMP_Text tag, MenuItemStyle style)> items =
            new List<(GameAct, Button, TMP_Text, TMP_Text, MenuItemStyle)>();
        private RectTransform actsColumn;
        private RectTransform act6BeatsColumn;
        private Button act6FirstBeatButton;
        private RectTransform act7BeatsColumn;
        private Button act7FirstBeatButton;
        private Button backButton;
        private MenuTheme theme;
        private bool built;

        /// <summary>Abre o painel com o estado de desbloqueio ATUAL e foca o último ato liberado.</summary>
        public void Open()
        {
            if (!built) Build();
            gameObject.SetActive(true);
            ShowActsList();
            Refresh();

            // Foco no ato liberado mais avançado (o "próximo" a jogar); senão, em Voltar.
            Button focus = backButton;
            for (int i = items.Count - 1; i >= 0; i--)
                if (items[i].button.interactable) { focus = items[i].button; break; }
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(focus.gameObject);
        }

        public void Close()
        {
            ShowActsList();
            gameObject.SetActive(false);
        }

        /// <summary>Relê o SaveManager e aplica o estado visual/funcional de cada ato.</summary>
        public void Refresh()
        {
            var log = new System.Text.StringBuilder("[ActSelectUI] ");
            foreach (var it in items)
            {
                bool unlocked = SaveManager.IsActUnlocked(it.act);
                it.button.interactable = unlocked;
                it.tag.gameObject.SetActive(!unlocked);
                if (it.style != null) it.style.SetLockedBox(lockedBox); // aplica "[#]" se bloqueado
                log.Append($"{it.act}={(unlocked ? "liberado" : "bloqueado")}  ");
            }
            Debug.Log(log.ToString(), this);
        }

        private void Update()
        {
            // Voltar por Esc (teclado) ou B/Círculo (controle).
            bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                        (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
            if (!back)
                return;

            if (act6BeatsColumn != null && act6BeatsColumn.gameObject.activeSelf)
                CloseAct6BeatSelect();
            else if (act7BeatsColumn != null && act7BeatsColumn.gameObject.activeSelf)
                CloseAct7BeatSelect();
            else
                BackRequested?.Invoke();
        }

        // --- Montagem ---------------------------------------------------------

        private void Build()
        {
            built = true;
            theme = MenuTheme.Load();
            if (theme == null)
            {
                Debug.LogWarning("[ActSelectUI] Resources/MenuTheme não encontrado; usando a fonte padrão.", this);
                theme = ScriptableObject.CreateInstance<MenuTheme>();
            }

            int count = GameActCatalog.Story.Count;
            float itemH = theme.itemHeight * 0.72f; // lista longa: linhas um pouco mais baixas que as do menu

            var column = CreateColumn("Column", count + 1, itemH);
            actsColumn = column;

            CreateStamp(column, titleText);
            CreateSubtitle(column, SaveManager.DevUnlockAll ? devSubtitleText : subtitleText);

            foreach (GameActCatalog.ActInfo info in GameActCatalog.Story)
            {
                GameAct act = info.Act;
                Button b = CreateItem($"Act_{act}", column, $"{info.Number} — {info.Title}", itemH, () => Choose(act),
                                      out TMP_Text box, out TMP_Text tag, out MenuItemStyle style);
                items.Add((act, b, box, tag, style));
            }

            backButton = CreateItem("BackButton", column, backText, itemH, () => BackRequested?.Invoke(),
                                    out _, out TMP_Text backTag, out _);
            backTag.gameObject.SetActive(false);

            BuildAct6BeatSelect(itemH);
            BuildAct7BeatSelect(itemH);
            ShowActsList();
        }

        private RectTransform CreateColumn(string name, int rowCount, float itemH)
        {
            var column = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            column.SetParent(transform, false);
            column.anchorMin = column.anchorMax = new Vector2(0f, 0.5f);
            column.pivot = new Vector2(0f, 0.5f);
            column.anchoredPosition = new Vector2(theme.leftMargin, 0f);
            column.sizeDelta = new Vector2(theme.itemWidth + 260f, theme.itemHeight + theme.subtitleHeight + itemH * rowCount + theme.spacing * 0.6f * (rowCount + 1));
            var layout = column.GetComponent<VerticalLayoutGroup>();
            layout.spacing = theme.spacing * 0.6f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return column;
        }

        /// <summary>Submenu do Ato 6: permite começar do início ou pular direto para um trecho (ex.: Beat Vila).</summary>
        private void BuildAct6BeatSelect(float itemH)
        {
            var beats = new (string label, Act6Beat beat)[]
            {
                ("Do Início — A Estrada", Act6Beat.Drive),
                ("Condomínio — Residencial Mirante", Act6Beat.Condo),
                ("Estação — Morro do Facho", Act6Beat.Station),
                ("Vila — Vila Velha de São Bento", Act6Beat.Village),
                ("Fuga — De Volta ao Carro", Act6Beat.Escape),
            };

            act6BeatsColumn = CreateColumn("Act6BeatsColumn", beats.Length + 1, itemH);
            CreateStamp(act6BeatsColumn, "ATO 6");
            CreateSubtitle(act6BeatsColumn, "A ESTRADA — <color=#{ink}>ESCOLHA O BEAT PARA INICIAR</color>");

            for (int i = 0; i < beats.Length; i++)
            {
                Act6Beat beat = beats[i].beat;
                Button b = CreateItem($"Act6Beat_{beat}", act6BeatsColumn, beats[i].label, itemH, () => ChooseAct6Beat(beat),
                                      out _, out TMP_Text tag, out _, reserveTagSpace: false);
                tag.gameObject.SetActive(false);
                if (i == 0) act6FirstBeatButton = b;
            }

            CreateItem("Act6BeatsBack", act6BeatsColumn, backText, itemH, CloseAct6BeatSelect,
                       out _, out TMP_Text bTag, out _, reserveTagSpace: false);
            bTag.gameObject.SetActive(false);
        }

        /// <summary>Submenu do Ato 7: permite iniciar na direção noturna ou pular direto para o impacto, despertar ou zonas da periferia até a delegacia.</summary>
        private void BuildAct7BeatSelect(float itemH)
        {
            var beats = new (string label, Act7Beat beat)[]
            {
                ("Do Início — Direção Noturna", Act7Beat.NightDriveCutscene),
                ("O Impacto — Emboscada na Esquina", Act7Beat.SideImpact),
                ("Despertar — Carro em Chamas", Act7Beat.PostCrashWake),
                ("Pós-Colisão — Interseção", Act7Beat.AftermathHook),
                ("Zona 1 — Viela Alagada", Act7Beat.SlumAlleyPower),
                ("Zona 2 — Cortiço e Bar", Act7Beat.SlumCourtyardStalk),
                ("Zona 3 — Depósito / Portão 0413", Act7Beat.ScrapyardGateEscape),
                ("Chegada — Delegacia (4º DP)", Act7Beat.PrecinctArrival),
                ("O Revólver do Agente (confronto final)", Act7Beat.PrecinctArmory),
            };

            act7BeatsColumn = CreateColumn("Act7BeatsColumn", beats.Length + 1, itemH);
            CreateStamp(act7BeatsColumn, "ATO 7");
            CreateSubtitle(act7BeatsColumn, "O IMPACTO — <color=#{ink}>ESCOLHA O BEAT PARA INICIAR</color>");

            for (int i = 0; i < beats.Length; i++)
            {
                Act7Beat beat = beats[i].beat;
                Button b = CreateItem($"Act7Beat_{beat}", act7BeatsColumn, beats[i].label, itemH, () => ChooseAct7Beat(beat),
                                      out _, out TMP_Text tag, out _, reserveTagSpace: false);
                tag.gameObject.SetActive(false);
                if (i == 0) act7FirstBeatButton = b;
            }

            CreateItem("Act7BeatsBack", act7BeatsColumn, backText, itemH, CloseAct7BeatSelect,
                       out _, out TMP_Text bTag, out _, reserveTagSpace: false);
            bTag.gameObject.SetActive(false);
        }

        private void ShowActsList()
        {
            if (actsColumn != null) actsColumn.gameObject.SetActive(true);
            if (act6BeatsColumn != null) act6BeatsColumn.gameObject.SetActive(false);
            if (act7BeatsColumn != null) act7BeatsColumn.gameObject.SetActive(false);
        }

        private void OpenAct6BeatSelect()
        {
            if (actsColumn != null) actsColumn.gameObject.SetActive(false);
            if (act6BeatsColumn != null) act6BeatsColumn.gameObject.SetActive(true);
            if (act7BeatsColumn != null) act7BeatsColumn.gameObject.SetActive(false);
            if (act6FirstBeatButton != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(act6FirstBeatButton.gameObject);
        }

        private void CloseAct6BeatSelect()
        {
            ShowActsList();
            FocusActButton(GameAct.ActHighway);
        }

        private void OpenAct7BeatSelect()
        {
            if (actsColumn != null) actsColumn.gameObject.SetActive(false);
            if (act6BeatsColumn != null) act6BeatsColumn.gameObject.SetActive(false);
            if (act7BeatsColumn != null) act7BeatsColumn.gameObject.SetActive(true);
            if (act7FirstBeatButton != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(act7FirstBeatButton.gameObject);
        }

        private void CloseAct7BeatSelect()
        {
            ShowActsList();
            FocusActButton(GameAct.ActFinal);
        }

        private void FocusActButton(GameAct act)
        {
            if (EventSystem.current == null) return;
            foreach (var it in items)
            {
                if (it.act == act && it.button.interactable)
                {
                    EventSystem.current.SetSelectedGameObject(it.button.gameObject);
                    return;
                }
            }
            if (backButton != null)
                EventSystem.current.SetSelectedGameObject(backButton.gameObject);
        }

        private void Choose(GameAct act)
        {
            if (!SaveManager.IsActUnlocked(act))
                return; // defesa: um clique não pode furar o cadeado
            if (act == GameAct.ActHighway && act6BeatsColumn != null)
            {
                OpenAct6BeatSelect();
                return;
            }
            if (act == GameAct.ActFinal && act7BeatsColumn != null)
            {
                OpenAct7BeatSelect();
                return;
            }
            ActChosen?.Invoke(act);
        }

        private void ChooseAct6Beat(Act6Beat beat)
        {
            if (!SaveManager.IsActUnlocked(GameAct.ActHighway))
                return;
            if (ActBeatChosen != null)
                ActBeatChosen.Invoke(GameAct.ActHighway, (int)beat);
            else
                ActChosen?.Invoke(GameAct.ActHighway);
        }

        private void ChooseAct7Beat(Act7Beat beat)
        {
            if (!SaveManager.IsActUnlocked(GameAct.ActFinal))
                return;
            if (ActBeatChosen != null)
                ActBeatChosen.Invoke(GameAct.ActFinal, (int)beat);
            else
                ActChosen?.Invoke(GameAct.ActFinal);
        }

        private void CreateStamp(Transform parent, string textContent)
        {
            TextMeshProUGUI title = CreateText("Title", parent, textContent, theme.stampFont, theme.ink);
            title.enableAutoSizing = true;
            title.fontSizeMin = 8f;
            title.fontSizeMax = 200f;
            title.characterSpacing = 4f;
            title.margin = new Vector4(18f, 6f, 18f, 6f);
            title.alignment = TextAlignmentOptions.Center;
            title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, theme.stampTilt);
            var le = title.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = theme.itemHeight;
            le.preferredWidth = theme.itemWidth * 0.55f;

            if (theme.stampFrame == null)
                return;
            var frameGo = new GameObject("StampFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frameGo.transform.SetParent(title.transform, false);
            var frame = frameGo.GetComponent<Image>();
            frame.sprite = theme.stampFrame;
            frame.type = Image.Type.Sliced;
            frame.color = theme.ink;
            frame.raycastTarget = false;
            var fr = frame.rectTransform;
            fr.SetAsFirstSibling();
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = Vector2.one;
            fr.offsetMin = new Vector2(-4f, -4f);
            fr.offsetMax = new Vector2(4f, 4f);
        }

        private void CreateSubtitle(Transform parent, string text)
        {
            TextMeshProUGUI sub = CreateText("Subtitle", parent, text.Replace("{ink}", theme.inkHex), theme.typewriterFont, theme.faint);
            sub.fontSize = 17f;
            sub.characterSpacing = 2f;
            sub.alignment = TextAlignmentOptions.MidlineLeft;
            sub.textWrappingMode = TextWrappingModes.NoWrap;
            sub.gameObject.AddComponent<LayoutElement>().preferredHeight = theme.subtitleHeight;
        }

        /// <summary>Linha de formulário "[ ] TEXTO" + marca "BLOQUEADO" à direita (escondida se liberado).</summary>
        private Button CreateItem(string name, Transform parent, string label, float height, UnityEngine.Events.UnityAction onClick,
                                  out TMP_Text box, out TMP_Text tag, out MenuItemStyle style, bool reserveTagSpace = true)
        {
            var hitGo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hitGo.transform.SetParent(parent, false);
            var hit = hitGo.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            hitGo.AddComponent<LayoutElement>().preferredHeight = height;

            var button = hitGo.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.Vertical }; // pula os bloqueados
            button.onClick.AddListener(onClick);

            float fontSize = 28f;
            float rightPad = reserveTagSpace ? -200f : -12f;
            var boxText = CreateText("Box", hitGo.transform, "[ ]", theme.typewriterFont, theme.typewriter);
            boxText.fontSize = fontSize;
            boxText.alignment = TextAlignmentOptions.MidlineLeft;
            boxText.richText = true;
            var br = boxText.rectTransform;
            br.anchorMin = new Vector2(0f, 0f);
            br.anchorMax = new Vector2(0f, 1f);
            br.pivot = new Vector2(0f, 0.5f);
            br.anchoredPosition = Vector2.zero;
            br.sizeDelta = new Vector2(theme.boxWidth, 0f);

            var text = CreateText("Label", hitGo.transform, label.ToUpperInvariant(), theme.typewriterFont, theme.typewriter);
            text.fontSize = fontSize;
            text.characterSpacing = 1f;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var lr = text.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = new Vector2(theme.boxWidth + 6f, 0f);
            lr.offsetMax = new Vector2(rightPad, 0f);

            var tagText = CreateText("Locked", hitGo.transform, lockedTag, theme.typewriterFont, theme.ink);
            tagText.fontSize = 18f;
            tagText.characterSpacing = 3f;
            tagText.alignment = TextAlignmentOptions.MidlineRight;
            var tr = tagText.rectTransform;
            tr.anchorMin = new Vector2(1f, 0f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(1f, 0.5f);
            tr.sizeDelta = new Vector2(190f, 0f);
            tr.anchoredPosition = Vector2.zero;
            tr.localRotation = Quaternion.Euler(0f, 0f, theme.stampTilt);

            var lineGo = new GameObject("Underline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            lineGo.transform.SetParent(hitGo.transform, false);
            var line = lineGo.GetComponent<Image>();
            line.color = theme.ink;
            line.raycastTarget = false;
            var ur = line.rectTransform;
            ur.anchorMin = new Vector2(0f, 0f);
            ur.anchorMax = new Vector2(1f, 0f);
            ur.pivot = new Vector2(0f, 0.5f);
            ur.offsetMin = new Vector2(theme.boxWidth + 6f, 8f);
            ur.offsetMax = new Vector2(rightPad, 10f);
            ur.localScale = new Vector3(0f, 1f, 1f);

            style = hitGo.AddComponent<MenuItemStyle>();
            style.Configure(boxText, text, ur, theme.ink, theme.typewriter);

            box = boxText;
            tag = tagText;
            return button;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string content, TMP_FontAsset font, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = content;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }
    }
}
