using System;
using System.Collections;
using TheDelivery.Interaction;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — porta de giro da Delegacia (porta dupla de vidro da entrada e porta de aço da antessala).
    /// Uma ou mais dobradiças giram juntas de 0 (fechada) até <see cref="openYaw"/> de cada uma.
    /// O roteiro controla o que o jogador pode fazer: <see cref="AllowOpen"/> / <see cref="AllowClose"/>.
    /// A folha tem collider sólido: fechada, bloqueia a passagem.
    /// </summary>
    public sealed class Act7SwingDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform[] hinges;
        [Tooltip("Ângulo Y de cada dobradiça com a porta FECHADA (a folha do Blender vem espelhada em X: a de aço fecha em 180°).")]
        [SerializeField] private float[] closedYaw = { 0f };
        [Tooltip("Quanto cada dobradiça gira ao abrir, somado ao fechado (mesma ordem de hinges).")]
        [SerializeField] private float[] openYaw = { -100f };
        [SerializeField] private float duration = 0.9f;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;
        [SerializeField] private float volume = 0.9f;
        [SerializeField] private string promptOpen = "Abrir a porta";
        [SerializeField] private string promptClose = "Fechar a porta";
        [SerializeField] private bool allowOpen = true;
        [SerializeField] private bool allowClose = true;

        /// <summary>0 = fechada, 1 = aberta.</summary>
        public float Open01 { get; private set; }
        public bool IsClosed => Open01 <= 0.001f && routine == null;
        public bool IsOpen => Open01 >= 0.999f && routine == null;
        public bool AllowOpen { get => allowOpen; set => allowOpen = value; }
        public bool AllowClose { get => allowClose; set => allowClose = value; }
        public bool Moving => routine != null;

        /// <summary>Ao terminar de abrir (true) ou fechar (false) pela interação ou por <see cref="AnimateTo"/>.</summary>
        public event Action<bool> StateChanged;

        private Coroutine routine;
        private float target;

        public string InteractionPrompt => target > 0.5f ? promptClose : promptOpen;
        public bool CanInteract => routine == null && (target > 0.5f ? allowClose : allowOpen);

        private void Awake() => Apply();

        private float jolt;
        private Coroutine joltRoutine;

        /// <summary>Tranco na folha (soco do outro lado): balança alguns graus e assenta de volta no batente.</summary>
        public void Jolt(float degrees, float secs = 0.45f)
        {
            if (!isActiveAndEnabled || routine != null) return;
            if (joltRoutine != null) StopCoroutine(joltRoutine);
            joltRoutine = StartCoroutine(JoltRoutine(degrees, Mathf.Max(0.05f, secs)));
        }

        private IEnumerator JoltRoutine(float deg, float secs)
        {
            for (float t = 0f; t < secs; t += Time.deltaTime)
            {
                float k = t / secs;
                jolt = deg * Mathf.Exp(-5f * k) * Mathf.Cos(k * 22f);
                Apply();
                yield return null;
            }
            jolt = 0f;
            Apply();
            joltRoutine = null;
        }

        public void Interact(PlayerInteraction source)
        {
            if (!CanInteract) return;
            AnimateTo(target > 0.5f ? 0f : 1f);
        }

        /// <summary>Sem animação nem som (troca de beat, checkpoint).</summary>
        public void SetImmediate(float open01)
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            Open01 = target = Mathf.Clamp01(open01);
            Apply();
        }

        public void AnimateTo(float open01)
        {
            open01 = Mathf.Clamp01(open01);
            if (routine != null) StopCoroutine(routine);
            target = open01;
            var clip = open01 > Open01 ? openClip : closeClip;
            if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, volume);
            if (!isActiveAndEnabled) { SetImmediate(open01); StateChanged?.Invoke(open01 > 0.5f); return; }
            routine = StartCoroutine(Animate(open01));
        }

        private IEnumerator Animate(float to)
        {
            float from = Open01;
            float secs = Mathf.Max(0.05f, duration * Mathf.Abs(to - from));
            for (float t = 0f; t < secs; t += Time.deltaTime)
            {
                Open01 = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / secs));
                Apply();
                yield return null;
            }
            Open01 = to;
            Apply();
            routine = null;
            StateChanged?.Invoke(to > 0.5f);
        }

        private void Apply()
        {
            if (hinges == null) return;
            for (int i = 0; i < hinges.Length; i++)
            {
                if (hinges[i] == null) continue;
                float yaw = openYaw != null && openYaw.Length > 0 ? openYaw[Mathf.Min(i, openYaw.Length - 1)] : -100f;
                float baseYaw = closedYaw != null && closedYaw.Length > 0 ? closedYaw[Mathf.Min(i, closedYaw.Length - 1)] : 0f;
                hinges[i].localRotation = Quaternion.Euler(0f, baseYaw + yaw * Open01 + jolt, 0f);
            }
        }
    }
}
