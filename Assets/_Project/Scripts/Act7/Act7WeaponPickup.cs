using System;
using TheDelivery.Interaction;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>"Pegar o revólver" do agente morto (cai da mão dele no chão, ver Act7PrecinctAmbush.DropCop2Gun). O diretor chama <see cref="PlayerGun.Equip"/> no evento.
    /// Também carrega o que a arma em 1ª pessoa usa: o modelo .38 com peças móveis, as mãos da Clear, os materiais do clarão
    /// e da fumaça e os sons (2026-12-12).</summary>
    public sealed class Act7WeaponPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Pegar o revólver";
        [SerializeField] private GameObject worldModel;
        [SerializeField] private AudioClip shotClip;
        [SerializeField] private AudioClip handlingClip;

        [Header("Arma em 1ª pessoa (2026-12-12)")]
        [SerializeField] private GameObject viewModel;          // Models/Act7/Act7Revolver38.fbx (Frame, Crane>Cylinder, Hammer, Trigger, Casing, empties)
        [SerializeField] private Material viewMaterial;
        [SerializeField] private GameObject rightHandModel;     // Models/Clear/ClearRightHand.fbx (mão com manga, forma "WheelGrip")
        [SerializeField] private GameObject leftHandModel;
        [SerializeField] private Material handMaterial;         // Models/Clear/Clear_Mat.mat (pele + moletom da Clear)
        [SerializeField] private Material flareMaterial;        // aditivo, brilho radial (clarão/faísca)
        [SerializeField] private Material flameMaterial;        // aditivo, chama (línguas do clarão)
        [SerializeField] private Material smokeMaterial;        // fumaça (tiro, poeira do impacto)
        [SerializeField] private AudioClip dryFireClip;         // estalo seco / tambor fechando
        [SerializeField] private AudioClip[] casingTinkClips;   // estojo batendo no chão

        [Tooltip("2026-12-12: corpo do revólver refeito na Meshy (troca a malha do filho \"Frame\"; tambor, cão e gatilho continuam os originais).")]
        [SerializeField] private Mesh frameMesh;
        [SerializeField] private Material frameMaterial;
        public Mesh FrameMesh => frameMesh;
        public Material FrameMaterial => frameMaterial;
        /// <summary>Troca a malha/material do "Frame" de um modelo do .38 pela versão Meshy, se houver.</summary>
        public static void ApplyFrame(Transform model, Mesh mesh, Material mat)
        {
            if (model == null || mesh == null) return;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                if (mf.name == "Frame") { mf.sharedMesh = mesh; var r = mf.GetComponent<MeshRenderer>(); if (r != null && mat != null) r.sharedMaterial = mat; }
        }
        public GameObject WorldModel => worldModel;
        public AudioClip ShotClip => shotClip;
        public AudioClip HandlingClip => handlingClip;
        public GameObject ViewModel => viewModel;
        public Material ViewMaterial => viewMaterial;
        public GameObject RightHandModel => rightHandModel;
        public GameObject LeftHandModel => leftHandModel;
        public Material HandMaterial => handMaterial;
        public Material FlareMaterial => flareMaterial;
        public Material FlameMaterial => flameMaterial;
        public Material SmokeMaterial => smokeMaterial;
        public AudioClip DryFireClip => dryFireClip;
        public AudioClip[] CasingTinkClips => casingTinkClips;
        public bool Taken { get; private set; }
        public bool Available { get; set; }
        public event Action PickedUp;

        public string InteractionPrompt => prompt;
        public bool CanInteract => Available && !Taken;

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract) return;
            TheDelivery.Items.JourneyItems.Pick("revolver", worldModel != null ? worldModel : gameObject, "Revólver .38");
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
