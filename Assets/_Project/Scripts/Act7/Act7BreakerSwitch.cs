using TheDelivery.Interaction;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Chave individual de um disjuntor dentro do <see cref="Act7BreakerPanel"/>.
    /// Fica em um filho com BoxCollider na layer Interactable para permitir mirar e acionar
    /// cada circuito separadamente (CIRC. 1, CIRC. 2, CIRC. 3).
    /// </summary>
    public sealed class Act7BreakerSwitch : MonoBehaviour, IInteractable
    {
        [SerializeField] private Act7BreakerPanel panel;
        [SerializeField] private int circuitIndex;
        [SerializeField] private string circuitLabel = "CIRC. 1";

        public string InteractionPrompt
        {
            get
            {
                if (panel == null) return $"Acionar {circuitLabel}";
                return panel.IsCircuitOn(circuitIndex)
                    ? $"Desligar {circuitLabel}"
                    : $"Religar {circuitLabel}";
            }
        }

        public bool CanInteract => panel != null && panel.CanToggleCircuit(circuitIndex);

        public void Interact(PlayerInteraction source)
        {
            if (panel != null)
                panel.ToggleCircuit(circuitIndex);
        }
    }
}
