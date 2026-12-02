using System;
using TheDelivery.Interaction;
using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>Interativo genérico do Ato 6 (2026-12-01): prompt + evento. Quem decide o que acontece é o
    /// <see cref="Narrative.Act6Director"/> (assina <see cref="Used"/>). <see cref="Usable"/> liga/desliga por roteiro.</summary>
    public sealed class Act6Usable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Usar";
        [SerializeField] private bool usable = true;
        [Tooltip("Desliga sozinho depois do primeiro uso.")]
        [SerializeField] private bool once = false;
        public event Action<Act6Usable> Used;

        public string Prompt { get => prompt; set => prompt = value; }
        public bool Usable { get => usable; set => usable = value; }
        public int TimesUsed { get; private set; }

        public string InteractionPrompt => prompt;
        public bool CanInteract => isActiveAndEnabled && usable;

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract) return;
            TimesUsed++;
            if (once) usable = false;
            Used?.Invoke(this);
        }

        /// <summary>Uso por roteiro (demos).</summary>
        public void UseByScript() => Interact(null);
    }
}
