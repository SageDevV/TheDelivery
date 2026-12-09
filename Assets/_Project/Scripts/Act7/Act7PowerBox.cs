using System;
using TheDelivery.Interaction;
using TheDelivery.Items;
using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Caixa de força industrial do portão do Depósito / Ferro-Velho (Zona 3 — Beat 7).
    /// Exige o <c>FusivelIndustrial</c> para religar a energia do <see cref="Act7GateKeypad"/>.
    /// </summary>
    public sealed class Act7PowerBox : MonoBehaviour, IInteractable
    {
        [Header("Requisito")]
        [SerializeField] private ItemData requiredFuse;

        [Header("Visuais e Ligações")]
        [SerializeField] private GameObject insertedFuseVisual;
        [SerializeField] private Renderer statusLedRenderer;
        [SerializeField] private Light statusLight;
        [SerializeField] private Act7GateKeypad linkedKeypad;

        [Header("Áudio")]
        [SerializeField] private AudioSource boxAudio;
        [SerializeField] private AudioClip insertFuseClip;

        public bool IsPowered { get; private set; }
        public event Action PowerRestored;

        private MaterialPropertyBlock mpb;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            ApplyVisualState();
        }

        public string InteractionPrompt => IsPowered ? string.Empty : "Encaixar fusível na caixa de força";
        public bool CanInteract => !IsPowered;

        public void Interact(PlayerInteraction source)
        {
            if (IsPowered)
                return;

            PlayerInventory inv = source != null ? source.GetComponentInParent<PlayerInventory>() : null;
            if (requiredFuse != null && (inv == null || !inv.Contains(requiredFuse)))
            {
                ThoughtSystem.Instance?.ShowImmediate("Tá faltando um fusível industrial aqui... sem energia o teclado do portão não acende.");
                return;
            }

            if (inv != null && requiredFuse != null)
                inv.Remove(requiredFuse);

            RestorePower(playSound: true, announce: true);
        }

        public void ForcePoweredInstant()
        {
            RestorePower(playSound: false, announce: false);
        }

        private void RestorePower(bool playSound, bool announce)
        {
            IsPowered = true;
            ApplyVisualState();

            if (linkedKeypad != null)
                linkedKeypad.SetPowered(true);

            if (playSound && boxAudio != null && insertFuseClip != null)
            {
                boxAudio.pitch = 1.15f;
                boxAudio.PlayOneShot(insertFuseClip, 0.9f);
            }

            if (announce)
                ThoughtSystem.Instance?.ShowImmediate("A energia voltou! Agora preciso do código do portão... talvez na guarita do vigia.");

            PowerRestored?.Invoke();
        }

        private void ApplyVisualState()
        {
            if (insertedFuseVisual != null)
                insertedFuseVisual.SetActive(IsPowered);

            Color ledColor = IsPowered ? new Color(0.18f, 0.95f, 0.35f) : new Color(0.95f, 0.16f, 0.12f);
            if (statusLedRenderer != null)
            {
                mpb.SetColor("_BaseColor", ledColor);
                mpb.SetColor("_EmissionColor", ledColor * (IsPowered ? 2.6f : 1.1f));
                statusLedRenderer.SetPropertyBlock(mpb);
            }

            if (statusLight != null)
            {
                statusLight.color = ledColor;
                statusLight.intensity = IsPowered ? 4.2f : 1.8f;
            }
        }
    }
}
