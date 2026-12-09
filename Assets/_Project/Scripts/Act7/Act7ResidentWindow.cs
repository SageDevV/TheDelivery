using System;
using System.Collections;
using TheDelivery.Interaction;
using TheDelivery.Items;
using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Janela gradeada com cortina iluminada no Cortiço (Zona 2 — Beat 6).
    /// A moradora assustada não abre a porta às 4h da manhã, mas avisa que um homem
    /// todo carbonizado, a cara preta e rachada em carne viva, entrou no pátio e dá a pista exata do pé-de-cabra
    /// usado para forçar a porta de aço emperrada do bar.
    /// </summary>
    public sealed class Act7ResidentWindow : MonoBehaviour, IInteractable
    {
        [Header("Diálogos")]
        [SerializeField] private DialogueData firstDialogue;
        [SerializeField] private DialogueData reminderDialogue;
        [SerializeField] private DialogueData hasCrowbarDialogue;

        [Header("Referências")]
        [SerializeField] private ItemData crowbarItem;
        [SerializeField] private Transform curtainVisual;
        [SerializeField] private Light interiorWindowLight;
        [SerializeField] private AudioSource windowAudio;
        [SerializeField] private AudioClip knockClip;

        public bool HasSpokenOnce { get; private set; }
        public event Action FirstDialogueStarted;

        private bool speakingCooldown;

        public string InteractionPrompt => HasSpokenOnce ? "Falar com a moradora" : "Bater na janela";
        public bool CanInteract => !speakingCooldown && (DialogueSystem.Instance == null || !DialogueSystem.Instance.IsShowing);

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract)
                return;

            if (windowAudio != null && knockClip != null)
                windowAudio.PlayOneShot(knockClip, 0.72f);

            StartCoroutine(CurtainTwitchRoutine());

            PlayerInventory inv = source != null ? source.GetComponentInParent<PlayerInventory>() : null;
            bool hasCrowbar = inv != null && crowbarItem != null && inv.Contains(crowbarItem);

            DialogueData chosen;
            if (!HasSpokenOnce)
            {
                HasSpokenOnce = true;
                chosen = firstDialogue;
                FirstDialogueStarted?.Invoke();
            }
            else if (hasCrowbar && hasCrowbarDialogue != null)
            {
                chosen = hasCrowbarDialogue;
            }
            else
            {
                chosen = reminderDialogue != null ? reminderDialogue : firstDialogue;
            }

            if (chosen != null && DialogueSystem.Instance != null)
            {
                DialogueSystem.Instance.Show(chosen);
            }
            else
            {
                ThoughtSystem.Instance?.ShowImmediate(hasCrowbar
                    ? "Ela sussurrou pra ir rápido pra porta de aço do bar."
                    : "A moradora disse que o dono do bar deixou um pé-de-cabra lá no recuo do beco oeste.");
            }
        }

        private IEnumerator CurtainTwitchRoutine()
        {
            speakingCooldown = true;
            if (curtainVisual != null)
            {
                Vector3 basePos = curtainVisual.localPosition;
                for (float t = 0f; t < 0.7f; t += Time.deltaTime)
                {
                    float offset = Mathf.Sin(t * Mathf.PI / 0.7f) * 0.14f;
                    curtainVisual.localPosition = basePos + new Vector3(offset, 0f, 0f);
                    yield return null;
                }
                curtainVisual.localPosition = basePos;
            }
            yield return new WaitForSeconds(0.45f);
            speakingCooldown = false;
        }
    }
}
