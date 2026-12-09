using System;
using System.Collections;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Teclado numérico do portão do Depósito / Ferro-Velho (Zona 3 — Beat 7).
    /// Só aceita código depois que o fusível restaura a energia (<see cref="SetPowered"/>).
    ///
    /// Tensão real de survival horror: abrir o teclado trava movimento/câmera e exibe a UI
    /// clicável + entrada direta pelos números 0-9 do teclado, MAS NÃO congela o tempo —
    /// o Lenin continua patrulhando/se aproximando enquanto Clear digita <c>0413</c>!
    /// </summary>
    public sealed class Act7GateKeypad : MonoBehaviour, IInteractable
    {
        /// <summary>True enquanto algum teclado numérico estiver aberto (bloqueia debug keys 1-9).</summary>
        public static bool AnyOpen { get; private set; }

        [Header("Configuração")]
        [SerializeField] private string correctCode = "0413";
        [SerializeField] private bool startsPowered = false;

        [Header("Ligações")]
        [SerializeField] private Act7ElectricGate linkedGate;
        [SerializeField] private Renderer screenLedRenderer;
        [SerializeField] private Light keypadLight;

        [Header("Áudio")]
        [SerializeField] private AudioSource keypadAudio;
        [SerializeField] private AudioClip keyBeepClip;
        [SerializeField] private AudioClip unlockClip;

        public bool IsPowered { get; private set; }
        public bool IsUnlocked { get; private set; }
        public event Action Unlocked;

        private bool isOpen;
        private string buffer = string.Empty;
        private bool validating;

        private PlayerController activePlayer;
        private PlayerInteraction activeInteraction;
        private Canvas uiCanvas;
        private TMP_Text displayText;
        private TMP_Text statusText;
        private MaterialPropertyBlock mpb;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            IsPowered = startsPowered;
            ApplyWorldLed();
        }

        private void OnDisable()
        {
            if (isOpen)
                CloseKeypad(restoreControls: true);
        }

        private void OnDestroy()
        {
            if (isOpen)
                AnyOpen = false;
            if (uiCanvas != null)
                Destroy(uiCanvas.gameObject);
        }

        public string InteractionPrompt
        {
            get
            {
                if (IsUnlocked) return string.Empty;
                return IsPowered ? "Digitar código do portão" : "Examinar teclado (sem energia)";
            }
        }

        public bool CanInteract => !IsUnlocked && !isOpen;

        public void SetPowered(bool powered)
        {
            IsPowered = powered;
            ApplyWorldLed();
        }

        public void ForceUnlockedInstant()
        {
            IsPowered = true;
            IsUnlocked = true;
            if (isOpen) CloseKeypad(restoreControls: true);
            ApplyWorldLed();
        }

        public void Interact(PlayerInteraction source)
        {
            if (IsUnlocked || isOpen)
                return;

            if (!IsPowered)
            {
                ThoughtSystem.Instance?.ShowImmediate("O teclado tá apagado... preciso ligar a caixa de força com um fusível primeiro.");
                return;
            }

            activeInteraction = source;
            activePlayer = source != null ? source.GetComponentInParent<PlayerController>() : FindAnyObjectByType<PlayerController>();
            OpenKeypad();
        }

        private void Update()
        {
            if (!isOpen)
                return;

            // Se morreu ou entrou em pausa, fecha limpo
            if ((GameOverManager.Instance != null && GameOverManager.Instance.IsActive) || PauseMenu.IsPaused)
            {
                CloseKeypad(restoreControls: false);
                return;
            }

            if (validating)
                return;

            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
            {
                CloseKeypad(restoreControls: true);
                return;
            }

            if (kb.backspaceKey.wasPressedThisFrame)
            {
                Backspace();
                return;
            }

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                SubmitCode();
                return;
            }

            for (int d = 0; d <= 9; d++)
            {
                Key topKey = d == 0 ? Key.Digit0 : (Key)((int)Key.Digit1 + (d - 1));
                Key numKey = Key.Numpad0 + d;
                if (kb[topKey].wasPressedThisFrame || kb[numKey].wasPressedThisFrame)
                {
                    AppendDigit((char)('0' + d));
                    return;
                }
            }
        }

        private void OpenKeypad()
        {
            EnsureUI();
            isOpen = true;
            AnyOpen = true;
            validating = false;
            buffer = string.Empty;
            UpdateDisplay("----", "DIGITE O CÓDIGO DE 4 DÍGITOS  (ESC PARA SAIR)", new Color(0.85f, 0.90f, 0.85f));

            if (activePlayer != null) activePlayer.CanMove = false;
            if (activeInteraction != null) activeInteraction.InteractionEnabled = false;
            PauseMenu.CanPause = false;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (uiCanvas != null) uiCanvas.gameObject.SetActive(true);
        }

        private void CloseKeypad(bool restoreControls)
        {
            isOpen = false;
            AnyOpen = false;
            validating = false;

            if (uiCanvas != null) uiCanvas.gameObject.SetActive(false);
            PauseMenu.CanPause = true;

            if (restoreControls && (GameOverManager.Instance == null || !GameOverManager.Instance.IsActive))
            {
                if (activePlayer != null) activePlayer.CanMove = true;
                if (activeInteraction != null) activeInteraction.InteractionEnabled = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void AppendDigit(char digit)
        {
            if (validating || buffer.Length >= correctCode.Length)
                return;

            buffer += digit;
            PlayKeyBeep(1.0f + (digit - '0') * 0.018f);
            UpdateDisplay(FormatBuffer(), "DIGITE O CÓDIGO  (ENTER CONFIRMA · ESC SAI)", new Color(0.85f, 0.95f, 0.86f));

            if (buffer.Length == correctCode.Length)
                SubmitCode();
        }

        private void Backspace()
        {
            if (validating || buffer.Length == 0)
                return;
            buffer = buffer.Substring(0, buffer.Length - 1);
            PlayKeyBeep(0.86f);
            UpdateDisplay(FormatBuffer(), "DIGITE O CÓDIGO  (ENTER CONFIRMA · ESC SAI)", new Color(0.85f, 0.90f, 0.85f));
        }

        private void ClearBuffer()
        {
            if (validating) return;
            buffer = string.Empty;
            PlayKeyBeep(0.82f);
            UpdateDisplay("----", "LIMPO — DIGITE 4 DÍGITOS", new Color(0.85f, 0.90f, 0.85f));
        }

        private void SubmitCode()
        {
            if (validating || buffer.Length == 0)
                return;
            StartCoroutine(ValidateRoutine());
        }

        private IEnumerator ValidateRoutine()
        {
            validating = true;
            if (buffer == correctCode)
            {
                IsUnlocked = true;
                ApplyWorldLed();
                UpdateDisplay(correctCode, "ACESSO LIBERADO — ABRINDO PORTÃO", new Color(0.28f, 1.0f, 0.45f));

                if (keypadAudio != null && unlockClip != null)
                {
                    keypadAudio.pitch = 1.0f;
                    keypadAudio.PlayOneShot(unlockClip, 1.0f);
                }

                yield return new WaitForSeconds(0.55f);
                CloseKeypad(restoreControls: true);
                Unlocked?.Invoke();

                if (linkedGate != null)
                    linkedGate.StartOpening();
            }
            else
            {
                UpdateDisplay("ERRO", "CÓDIGO INVÁLIDO", new Color(1.0f, 0.28f, 0.22f));
                PlayKeyBeep(0.58f);

                // Erro faz bipe audível — alerta moderado
                var noise = activePlayer != null ? activePlayer.GetComponent<PlayerNoise>() : null;
                if (noise != null) noise.EmitBurst(14f, 1.4f);

                yield return new WaitForSeconds(0.75f);
                buffer = string.Empty;
                validating = false;
                if (isOpen)
                    UpdateDisplay("----", "TENTE NOVAMENTE  (VEJA O PEDIDO NA GUARITA)", new Color(0.88f, 0.86f, 0.80f));
            }
        }

        private string FormatBuffer()
        {
            return buffer.PadRight(correctCode.Length, '-');
        }

        private void PlayKeyBeep(float pitch)
        {
            if (keypadAudio != null && keyBeepClip != null)
            {
                keypadAudio.pitch = pitch;
                keypadAudio.PlayOneShot(keyBeepClip, 0.85f);
            }
        }

        private void UpdateDisplay(string code, string status, Color color)
        {
            if (displayText != null)
            {
                displayText.text = code;
                displayText.color = color;
            }
            if (statusText != null)
            {
                statusText.text = status;
                statusText.color = color;
            }
        }

        private void ApplyWorldLed()
        {
            Color c = IsUnlocked
                ? new Color(0.20f, 1.0f, 0.42f)
                : (IsPowered ? new Color(1.0f, 0.72f, 0.18f) : new Color(0.18f, 0.04f, 0.04f));
            float em = IsUnlocked ? 3.2f : (IsPowered ? 2.2f : 0.2f);

            if (screenLedRenderer != null)
            {
                mpb.SetColor("_BaseColor", c);
                mpb.SetColor("_EmissionColor", c * em);
                screenLedRenderer.SetPropertyBlock(mpb);
            }

            if (keypadLight != null)
            {
                keypadLight.enabled = IsPowered || IsUnlocked;
                keypadLight.color = c;
                keypadLight.intensity = IsUnlocked ? 4.5f : 2.6f;
            }
        }

        // ---- UI procedural industrial minimalista (estética do jogo) ----

        private void EnsureUI()
        {
            if (uiCanvas != null)
                return;

            MenuTheme theme = MenuTheme.Load();
            TMP_FontAsset font = theme != null ? theme.typewriterFont : null;

            var cGo = new GameObject("Act7_KeypadUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            uiCanvas = cGo.GetComponent<Canvas>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            uiCanvas.sortingOrder = 55;

            var scaler = cGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Fundo semi-transparente escuro (deixa ver o cenário atrás se algo se mexer!)
            var backdrop = MakePanel("Backdrop", cGo.transform, new Color(0.02f, 0.025f, 0.03f, 0.58f));
            Stretch(backdrop);

            var box = MakePanel("KeypadBox", cGo.transform, new Color(0.08f, 0.09f, 0.10f, 0.96f));
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(460f, 620f);

            var border = box.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(0.32f, 0.36f, 0.34f, 0.85f);
            border.effectDistance = new Vector2(3f, -3f);

            var title = MakeText("Header", box, "PORTÃO NORTE — LOTE 04", font, 20f, new Color(0.75f, 0.78f, 0.74f));
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            title.rectTransform.sizeDelta = new Vector2(-36f, 34f);

            // Visor LCD verde-âmbar escuro
            var lcd = MakePanel("LCD", box, new Color(0.03f, 0.06f, 0.045f, 1f));
            lcd.anchorMin = new Vector2(0f, 1f);
            lcd.anchorMax = new Vector2(1f, 1f);
            lcd.pivot = new Vector2(0.5f, 1f);
            lcd.anchoredPosition = new Vector2(0f, -64f);
            lcd.sizeDelta = new Vector2(-56f, 88f);

            displayText = MakeText("CodeDisplay", lcd, "----", font, 52f, new Color(0.75f, 0.96f, 0.78f));
            displayText.characterSpacing = 14f;
            Stretch(displayText.rectTransform);

            statusText = MakeText("StatusText", box, "DIGITE O CÓDIGO DE 4 DÍGITOS", font, 15f, new Color(0.78f, 0.82f, 0.78f));
            statusText.rectTransform.anchorMin = new Vector2(0f, 1f);
            statusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            statusText.rectTransform.pivot = new Vector2(0.5f, 1f);
            statusText.rectTransform.anchoredPosition = new Vector2(0f, -162f);
            statusText.rectTransform.sizeDelta = new Vector2(-40f, 28f);

            // Grade 3×4 de teclas (1..9, LIMPAR, 0, OK)
            var gridGo = new GameObject("KeysGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            var gridRt = gridGo.GetComponent<RectTransform>();
            gridRt.SetParent(box, false);
            gridRt.anchorMin = new Vector2(0.5f, 0.5f);
            gridRt.anchorMax = new Vector2(0.5f, 0.5f);
            gridRt.pivot = new Vector2(0.5f, 0.5f);
            gridRt.anchoredPosition = new Vector2(0f, -66f);
            gridRt.sizeDelta = new Vector2(360f, 340f);

            var grid = gridGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(108f, 72f);
            grid.spacing = new Vector2(18f, 14f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;

            string[] labels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "CLR", "0", "OK" };
            foreach (string lbl in labels)
            {
                string captured = lbl;
                MakeKeyButton(gridRt, captured, font, () =>
                {
                    if (captured == "CLR") ClearBuffer();
                    else if (captured == "OK") SubmitCode();
                    else AppendDigit(captured[0]);
                });
            }

            // Botão SAIR no rodapé
            var exitBtn = MakeKeyButton(box, "SAIR (ESC)", font, () => CloseKeypad(restoreControls: true));
            var eRt = exitBtn.GetComponent<RectTransform>();
            eRt.anchorMin = new Vector2(0.5f, 0f);
            eRt.anchorMax = new Vector2(0.5f, 0f);
            eRt.pivot = new Vector2(0.5f, 0f);
            eRt.anchoredPosition = new Vector2(0f, 18f);
            eRt.sizeDelta = new Vector2(220f, 44f);

            cGo.SetActive(false);
        }

        private static RectTransform MakePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go.GetComponent<RectTransform>();
        }

        private static TextMeshProUGUI MakeText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            return t;
        }

        private static Button MakeKeyButton(Transform parent, string label, TMP_FontAsset font, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Key_" + label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = label == "OK"
                ? new Color(0.14f, 0.30f, 0.18f, 1f)
                : (label == "CLR" ? new Color(0.30f, 0.14f, 0.14f, 1f) : new Color(0.16f, 0.18f, 0.20f, 1f));

            var btn = go.GetComponent<Button>();
            var cb = btn.colors;
            cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            var t = MakeText("Label", go.transform, label, font, label.Length > 2 ? 20f : 30f, new Color(0.92f, 0.94f, 0.90f));
            t.fontStyle = FontStyles.Bold;
            Stretch(t.rectTransform);
            return btn;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
