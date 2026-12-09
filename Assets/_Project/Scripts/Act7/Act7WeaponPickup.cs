using System;
using TheDelivery.Interaction;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>"Pegar o revólver" no armário de armas do arsenal. O diretor chama <see cref="PlayerGun.Equip"/> no evento.</summary>
    public sealed class Act7WeaponPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Pegar o revólver";
        [SerializeField] private GameObject worldModel;
        [SerializeField] private AudioClip shotClip;
        [SerializeField] private AudioClip handlingClip;

        public GameObject WorldModel => worldModel;
        public AudioClip ShotClip => shotClip;
        public AudioClip HandlingClip => handlingClip;
        public bool Taken { get; private set; }
        public bool Available { get; set; }
        public event Action PickedUp;

        public string InteractionPrompt => prompt;
        public bool CanInteract => Available && !Taken;

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract) return;
            Take();
        }

        public void Take()
        {
            Taken = true;
            if (worldModel != null) worldModel.SetActive(false);
            PickedUp?.Invoke();
        }

        public void ResetPickup()
        {
            Taken = false;
            if (worldModel != null) worldModel.SetActive(true);
        }
    }
}
