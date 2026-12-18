using System;
using System.Collections;
using TheDelivery.Interaction;
using TheDelivery.Items;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Porta de aço ondulada emperrada do Bar & Sinuca no Cortiço (Zona 2 — Beat 6).
    /// Exige o item <c>PeDeCabra</c> no <see cref="PlayerInventory"/> e precisa ser forçada
    /// em 3 etapas ruidosas (35 cm → 78 cm → 124 cm → 188 cm).
    ///
    /// Cada alavancada emite um rangido metálico alto (ElevenLabs v3), dispara um pico de
    /// <see cref="PlayerNoise"/> e alerta diretamente o Lenin (<see cref="Act7SlumStalkerController"/>)
    /// para convergir até a frente do bar — criando o ciclo de tensão forçar → esconder → voltar.
    /// </summary>
    public sealed class Act7JammedShutter : MonoBehaviour, IInteractable
    {
        private const int TotalStages = 3;

        [Header("Requisito")]
        [SerializeField] private ItemData requiredCrowbar;

        [Header("Movimento da Porta de Aço")]
        [SerializeField] private Transform shutterLeaf;
        [SerializeField] private float[] stageLocalY = { 0.35f, 0.78f, 1.24f, 1.92f };
        [SerializeField] private float liftDuration = 1.45f;

        [Header("Bloqueio e NavMesh")]
        [SerializeField] private Collider blockingCollider;
        [SerializeField] private NavMeshObstacle navObstacle;

        [Header("Áudio e Alerta ao Lenin")]
        [SerializeField] private AudioSource shutterAudio;
        [SerializeField] private AudioClip metalPryClip;
        [SerializeField] private AudioClip rattleLockedClip;
        [SerializeField] private float noiseBurstRadius = 36f;
        [SerializeField] private float noiseBurstDuration = 3.2f;
        [SerializeField] private Act7SlumStalkerController stalkerController;

        public int CurrentStage { get; private set; }
        public bool IsFullyOpen => CurrentStage >= TotalStages;
        public event Action<int> StagePried;
        public event Action FullyOpened;

        private bool isPrying;
        private Vector3 baseLocalPos;
        private bool baseCaptured;

        private void Awake()
        {
            CaptureBase();
            ApplyStageHeightInstant(0);
        }

        private void CaptureBase()
        {
            if (baseCaptured || shutterLeaf == null) return;
            baseLocalPos = shutterLeaf.localPosition;
            baseCaptured = true;
        }

        public string InteractionPrompt
        {
            get
            {
                if (IsFullyOpen) return string.Empty;
                return $"Forçar porta de aço ({CurrentStage + 1}/{TotalStages})";
            }
        }

        public bool CanInteract => !isPrying && !IsFullyOpen;

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract)
                return;

            PlayerInventory inv = source != null ? source.GetComponentInParent<PlayerInventory>() : null;
            if (requiredCrowbar != null && (inv == null || !inv.Contains(requiredCrowbar)))
            {
                if (shutterAudio != null && rattleLockedClip != null)
                    shutterAudio.PlayOneShot(rattleLockedClip, 0.75f);
                ThoughtSystem.Instance?.ShowImmediate("Tá emperrada demais na mão... preciso de um pé-de-cabra pra fazer alavanca.");
                return;
            }

            StartCoroutine(PryStageRoutine(source));
        }

        private IEnumerator PryStageRoutine(PlayerInteraction source)
        {
            isPrying = true;
            int nextStage = Mathf.Min(TotalStages, CurrentStage + 1);

            // Ruído alto no momento da alavancada: aciona AIHearing + notifica o stalker
            if (shutterAudio != null && metalPryClip != null)
                shutterAudio.PlayOneShot(metalPryClip, 1.0f);

            PlayerNoise noise = source != null ? source.GetComponentInParent<PlayerNoise>() : FindAnyObjectByType<PlayerNoise>();
            if (noise != null)
                noise.EmitBurst(noiseBurstRadius, noiseBurstDuration);

            if (stalkerController != null)
                stalkerController.NotifyLoudNoise(transform.position);

            // Anima a folha subindo com leve tremor metálico
            CaptureBase();
            float y0 = GetStageY(CurrentStage);
            float y1 = GetStageY(nextStage);
            float dur = Mathf.Max(0.25f, liftDuration);

            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / dur);
                float eased = Mathf.SmoothStep(0f, 1f, u);
                float shudder = Mathf.Sin(t * 48f) * 0.018f * (1f - u * 0.5f);
                if (shutterLeaf != null)
                {
                    shutterLeaf.localPosition = new Vector3(
                        baseLocalPos.x + shudder,
                        Mathf.Lerp(y0, y1, eased),
                        baseLocalPos.z);
                }
                yield return null;
            }

            CurrentStage = nextStage;
            ApplyStageHeightInstant(CurrentStage);
            StagePried?.Invoke(CurrentStage);

            if (CurrentStage == 1)
            {
                ThoughtSystem.Instance?.ShowImmediate("Que barulho infernal! Ele vai ouvir — melhor me esconder!");
            }
            else if (CurrentStage == 2)
            {
                ThoughtSystem.Instance?.ShowImmediate("Só mais uma vez e eu passo por baixo!");
            }
            else if (CurrentStage >= TotalStages)
            {
                if (blockingCollider != null) blockingCollider.enabled = false;
                if (navObstacle != null) navObstacle.enabled = false;
                ThoughtSystem.Instance?.ShowImmediate("Abriu! Passa por dentro do bar agora!");
                TheDelivery.Items.JourneyItems.Consume("crowbar");
                FullyOpened?.Invoke();
            }

            isPrying = false;
        }

        /// <summary>Força a porta de aço já totalmente aberta (para saltos de debug ou checkpoints adiante).</summary>
        public void ForceOpenInstant()
        {
            CaptureBase();
            CurrentStage = TotalStages;
            isPrying = false;
            ApplyStageHeightInstant(TotalStages);
            if (blockingCollider != null) blockingCollider.enabled = false;
            if (navObstacle != null) navObstacle.enabled = false;
        }

        private float GetStageY(int stage)
        {
            if (stageLocalY == null || stageLocalY.Length == 0)
                return baseLocalPos.y + stage * 0.55f;
            int idx = Mathf.Clamp(stage, 0, stageLocalY.Length - 1);
            return stageLocalY[idx];
        }

        private void ApplyStageHeightInstant(int stage)
        {
            if (shutterLeaf == null) return;
            shutterLeaf.localPosition = new Vector3(baseLocalPos.x, GetStageY(stage), baseLocalPos.z);
        }
    }
}
