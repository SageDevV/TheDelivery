using System;
using TheDelivery.Interaction;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>"Falar com o policial" no balcão da delegacia. Só responde quando o diretor libera (Beat 9).</summary>
    public sealed class Act7PrecinctCopTalk : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Falar com o policial";
        public event Action Talked;
        public bool Available { get; set; }

        public string InteractionPrompt => prompt;
        public bool CanInteract => Available;

        public void Interact(PlayerInteraction source)
        {
            if (!Available) return;
            Available = false;
            Talked?.Invoke();
        }
    }
}
