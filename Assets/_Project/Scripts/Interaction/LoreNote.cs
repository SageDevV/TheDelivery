using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.Interaction
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class LoreNote : MonoBehaviour, IInteractable
    {
        [SerializeField] private string noteId;
        public LoreCatalog.Entry Entry { get; private set; }
        private void Awake() => Entry = LoreCatalog.Instance.Find(noteId);
        public string InteractionPrompt => "Ler anotação";
        public bool CanInteract => isActiveAndEnabled && Entry != null;

        public void Interact(PlayerInteraction source) => source.ReadNote(this);
    }
}
