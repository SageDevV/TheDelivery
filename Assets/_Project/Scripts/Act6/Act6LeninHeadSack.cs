using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>
    /// Saco de estopa amarrado com corda na cabeça do Lenin (inspirado no Dr. Salvador de RE4),
    /// usado EXCLUSIVAMENTE no Lenin do Beat Vila (Ato 6). Mantém o saco em escala 1:1 acoplado
    /// ao osso Head (imune à escala do rig), acompanha todas as animações (Idle/Walking/Running/Sneak/Capture)
    /// e sincroniza a layer de renderização com o corpo durante o jumpscare.
    /// </summary>
    public sealed class Act6LeninHeadSack : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Transform sackRoot;
        [Tooltip("Rotação relativa do osso Head para a orientação canônica do saco (+Z frente, +Y cima).")]
        [SerializeField] private Quaternion boneToSackRot = Quaternion.identity;
        [Tooltip("Deslocamento local em metros (no espaço canônico do saco) a partir do pivô do osso Head.")]
        [SerializeField] private Vector3 headLocalOffset = new Vector3(0f, 0.02f, 0.01f);

        private Transform headBone;
        private Renderer bodySampleRenderer;
        private Renderer[] sackRenderers;
        private int lastBodyLayer = -1;

        private void Awake()
        {
            Resolve();
        }

        private void OnEnable()
        {
            Resolve();
            SyncToHead();
        }

        private void LateUpdate()
        {
            SyncToHead();
            SyncRenderLayer();
        }

        /// <summary>Mostra ou oculta o saco (ligado no Beat Vila, desligado na beira da estrada do Beat Fuga).</summary>
        public void SetSackVisible(bool visible)
        {
            if (sackRoot != null && sackRoot.gameObject.activeSelf != visible)
                sackRoot.gameObject.SetActive(visible);
        }

        /// <summary>Atualiza imediatamente posição e rotação do saco para o osso Head atual (usado também em previews no Editor).</summary>
        public void SyncToHead()
        {
            if (sackRoot == null || !sackRoot.gameObject.activeSelf) return;
            if (headBone == null) Resolve();
            if (headBone == null) return;

            Quaternion sackRot = headBone.rotation * boneToSackRot;
            Vector3 sackPos = headBone.position + sackRot * headLocalOffset;
            sackRoot.SetPositionAndRotation(sackPos, sackRot);
        }

        private void Resolve()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (animator != null && animator.isHuman)
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            if (sackRoot != null && sackRenderers == null)
                sackRenderers = sackRoot.GetComponentsInChildren<Renderer>(true);
            if (animator != null && bodySampleRenderer == null)
                bodySampleRenderer = animator.GetComponentInChildren<Renderer>(true);
        }

        private void SyncRenderLayer()
        {
            if (bodySampleRenderer == null || sackRenderers == null) return;
            int layer = bodySampleRenderer.gameObject.layer;
            if (layer == lastBodyLayer) return;
            lastBodyLayer = layer;
            foreach (var r in sackRenderers)
                if (r != null) r.gameObject.layer = layer;
        }
    }
}
