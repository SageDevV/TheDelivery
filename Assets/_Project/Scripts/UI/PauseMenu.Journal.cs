using System.Collections.Generic;
using TheDelivery.Core;
using TheDelivery.Narrative;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.UI
{
    public sealed partial class PauseMenu
    {
        private GameObject pauseColumn, journalPanel;
        private ScrollRect journalScroll;
        private TextMeshProUGUI journalAct, journalTitle, journalBody;
        private readonly List<Button> journalRows = new List<Button>();
        private readonly List<int> collectedRows = new List<int>();
        private int selectedRow = -1;
        private AudioSource pageTurn;
        private const float RowHeight = 72f;
        private static readonly Color Paper = new Color32(232, 224, 204, 255);
        private static readonly Color Ink = new Color32(44, 37, 32, 255);
        private static readonly Color RedInk = new Color32(119, 44, 35, 255);

        private void OpenJournal()
        {
            if (journalPanel == null) BuildJournal();
            journalPanel.SetActive(true);
            var entries = LoreCatalog.Instance.Entries;
            collectedRows.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                bool found = entries[i].IsCollected;
                journalRows[i].gameObject.SetActive(found);
                if (found) collectedRows.Add(i);
            }

            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (collectedRows.Count == 0)
            {
                selectedRow = -1;
                journalAct.text = "";
                journalTitle.text = "Nenhuma anotação guardada";
                journalBody.text = "Aproxime-se de uma anotação e aperte a tecla de interação para guardá-la aqui.";
                return;
            }

            SelectJournalRow(collectedRows.Contains(selectedRow) ? selectedRow : collectedRows[0], playSound: false);
        }

        private void BrowseJournal(Keyboard keyboard)
        {
            int index = collectedRows.IndexOf(selectedRow);
            if (index < 0) return;
            if (keyboard.downArrowKey.wasPressedThisFrame && index + 1 < collectedRows.Count)
                SelectJournalRow(collectedRows[index + 1]);
            else if (keyboard.upArrowKey.wasPressedThisFrame && index > 0)
                SelectJournalRow(collectedRows[index - 1]);
        }

        private void SelectJournalRow(int row, bool playSound = true)
        {
            if (playSound && row != selectedRow) pageTurn.Play();
            if (selectedRow >= 0) journalRows[selectedRow].image.color = Color.clear;
            selectedRow = row;
            journalRows[row].image.color = RedInk;
            var entry = LoreCatalog.Instance.Entries[row];
            journalAct.text = GameActCatalog.TryGet(entry.act, out var act) ? act.Number + "  /  " + act.Title : "";
            journalTitle.text = entry.title;
            journalBody.text = entry.body;

            // Mantém a seleção por teclado visível mesmo depois de rolar o índice com o mouse.
            Canvas.ForceUpdateCanvases();
            float top = collectedRows.IndexOf(row) * RowHeight;
            float height = journalScroll.viewport.rect.height;
            float offset = journalScroll.content.anchoredPosition.y;
            float bottom = Mathf.Max(0f, journalScroll.content.rect.height - height);
            offset = Mathf.Clamp(offset, top + Mathf.Min(0f, RowHeight - height), top);
            journalScroll.StopMovement();
            journalScroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(offset, 0f, bottom));
        }

        private void BuildJournal()
        {
            var theme = MenuTheme.Load();
            var font = theme != null ? theme.typewriterFont : null;
            var cover = CreateImage("Caderno", root.transform, new Color32(36, 31, 31, 255));
            journalPanel = cover.gameObject;
            pageTurn = journalPanel.AddComponent<AudioSource>();
            pageTurn.playOnAwake = false;
            pageTurn.ignoreListenerPause = true;
            pageTurn.clip = Resources.Load<AudioClip>("JournalPageTurn");
            pageTurn.volume = 0.55f;
            Place(cover.rectTransform, .05f, .08f, .95f, .92f);
            var contents = cover.rectTransform;
            var indexTitle = JournalText(contents, "Anotações guardadas", font, Paper, 43);
            Place(indexTitle.rectTransform, .032f, .84f, .36f, .97f);

            var viewport = CreateImage("Índice", contents, Color.clear);
            Place(viewport.rectTransform, .025f, .15f, .36f, .82f);
            viewport.gameObject.AddComponent<RectMask2D>();
            journalScroll = viewport.gameObject.AddComponent<ScrollRect>();
            journalScroll.viewport = viewport.rectTransform;
            journalScroll.horizontal = false;
            journalScroll.movementType = ScrollRect.MovementType.Clamped;
            journalScroll.scrollSensitivity = RowHeight;
            var list = new GameObject("Documentos", typeof(RectTransform), typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            list.SetParent(viewport.transform, false);
            list.anchorMin = new Vector2(0, 1);
            list.anchorMax = list.pivot = Vector2.one;
            list.sizeDelta = Vector2.zero;
            list.anchoredPosition = Vector2.zero;
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            list.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            journalScroll.content = list;

            foreach (var entry in LoreCatalog.Instance.Entries)
            {
                var hit = CreateImage(entry.id, list, Color.clear);
                hit.gameObject.AddComponent<LayoutElement>().preferredHeight = RowHeight;
                var button = hit.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                int row = journalRows.Count;
                button.onClick.AddListener(() => SelectJournalRow(row));
                journalRows.Add(button);
                var label = JournalText(hit.transform, entry.title, font, Paper, 32);
                Place(label.rectTransform, .035f, .04f, .97f, .96f);
            }

            var paper = CreateImage("Folha", contents, Paper);
            Place(paper.rectTransform, .385f, .145f, .975f, .95f);
            journalAct = JournalText(paper.transform, "", font, RedInk, 28);
            Place(journalAct.rectTransform, .065f, .81f, .935f, .94f);
            journalTitle = JournalText(paper.transform, "", font, Ink, 54);
            Place(journalTitle.rectTransform, .065f, .59f, .935f, .81f);
            var rule = CreateImage("Linha", paper.transform, RedInk);
            Place(rule.rectTransform, .065f, .58f, .935f, .584f);
            journalBody = JournalText(paper.transform, "", font, Ink, 40);
            journalBody.alignment = TextAlignmentOptions.TopLeft;
            Place(journalBody.rectTransform, .065f, .065f, .935f, .52f);

            var hint = JournalText(contents, "Setas para selecionar", font, Paper, 25);
            Place(hint.rectTransform, .032f, .03f, .56f, .12f);
            var close = CreateImage("Fechar", contents, Color.clear);
            Place(close.rectTransform, .72f, .025f, .965f, .125f);
            var closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = close;
            closeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            closeButton.onClick.AddListener(Resume);
            var closeText = JournalText(close.transform, "[Tab] Fechar", font, Paper, 29);
            closeText.alignment = TextAlignmentOptions.MidlineRight;
            Stretch(closeText.rectTransform);
        }

        private static TextMeshProUGUI JournalText(Transform parent, string text, TMP_FontAsset font, Color color, int size)
        {
            var label = CreateText("Texto", parent, text, font, color);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.richText = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .6f;
            label.fontSizeMax = size;
            return label;
        }

        private static void Place(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
