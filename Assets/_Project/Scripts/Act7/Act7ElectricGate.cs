using System;
using System.Collections;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Portão elétrico deslizante de grade do Depósito / Ferro-Velho (Zona 3 — Beat 7).
    /// Quando o código <c>0413</c> é confirmado no <see cref="Act7GateKeypad"/>, o motor
    /// industrial ronca alto por ~7,5 s com giroflex âmbar girando enquanto o portão desliza
    /// lentamente — atraindo o Lenin para o clímax de perseguição rumo à Delegacia!
    /// </summary>
    public sealed class Act7ElectricGate : MonoBehaviour
    {
        [Header("Movimento")]
        [SerializeField] private Transform gateLeaf;
        [SerializeField] private Vector3 openLocalOffset = new Vector3(-4.6f, 0f, 0f);
        [SerializeField] private float openDuration = 7.5f;
        [SerializeField, Range(0.25f, 0.9f)] private float passableProgress = 0.56f;

        [Header("Bloqueio e NavMesh")]
        [SerializeField] private Collider blockingCollider;
        [SerializeField] private NavMeshObstacle navObstacle;

        [Header("Giroflex de Alerta Âmbar")]
        [SerializeField] private Light warningBeaconLight;
        [SerializeField] private Transform beaconSpinner;
        [SerializeField] private Renderer beaconLensRenderer;

        [Header("Áudio e Alerta ao Lenin")]
        [SerializeField] private AudioSource motorAudio;
        [SerializeField] private AudioClip motorSlideClip;
        [SerializeField] private float noiseBurstRadius = 56f;
        [SerializeField] private Act7SlumStalkerController stalkerController;

        public bool IsOpening { get; private set; }
        public bool IsOpen { get; private set; }
        public event Action OpeningStarted;
        public event Action FullyOpened;

        private Vector3 closedLocalPos;
        private bool closedCaptured;
        private MaterialPropertyBlock mpb;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            CaptureClosed();
            SetBeaconActive(false);
        }

        private void CaptureClosed()
        {
            if (closedCaptured || gateLeaf == null) return;
            closedLocalPos = gateLeaf.localPosition;
            closedCaptured = true;
        }

        public void StartOpening()
        {
            if (IsOpening || IsOpen)
                return;
            StartCoroutine(OpenRoutine());
        }

        public void ForceOpenInstant()
        {
            CaptureClosed();
            IsOpening = false;
            IsOpen = true;
            if (gateLeaf != null) gateLeaf.localPosition = closedLocalPos + openLocalOffset;
            if (blockingCollider != null) blockingCollider.enabled = false;
            if (navObstacle != null) navObstacle.enabled = false;
            SetBeaconActive(false);
        }

        private IEnumerator OpenRoutine()
        {
            CaptureClosed();
            IsOpening = true;
            OpeningStarted?.Invoke();

            SetBeaconActive(true);

            if (motorAudio != null && motorSlideClip != null)
            {
                motorAudio.clip = motorSlideClip;
                motorAudio.loop = false;
                motorAudio.Play();
            }

            // Clímax sonoro: o motor acorda todo o pátio e chama o Lenin diretamente para o portão!
            var noise = FindAnyObjectByType<PlayerNoise>();
            if (noise != null)
                noise.EmitBurst(noiseBurstRadius, openDuration);

            if (stalkerController != null)
                stalkerController.TriggerGateClimaxChase(transform.position);

            ThoughtSystem.Instance?.ShowImmediate("Tá abrindo devagar demais... ele ouviu o motor! Aguenta!");

            Vector3 start = closedLocalPos;
            Vector3 end = closedLocalPos + openLocalOffset;
            bool clearedPassage = false;
            float dur = Mathf.Max(1.0f, openDuration);

            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / dur);
                // Leve resistência mecânica no arranque + tremor nos trilhos
                float k = Mathf.SmoothStep(0f, 1f, u);
                float rattle = Mathf.Sin(t * 36f) * 0.008f;
                if (gateLeaf != null)
                    gateLeaf.localPosition = Vector3.Lerp(start, end, k) + new Vector3(0f, rattle, 0f);

                if (beaconSpinner != null)
                    beaconSpinner.Rotate(0f, 340f * Time.deltaTime, 0f, Space.Self);
                if (warningBeaconLight != null)
                    warningBeaconLight.intensity = 10f + Mathf.Sin(t * 14f) * 6f;

                if (!clearedPassage && u >= passableProgress)
                {
                    clearedPassage = true;
                    if (blockingCollider != null) blockingCollider.enabled = false;
                    if (navObstacle != null) navObstacle.enabled = false;
                    ThoughtSystem.Instance?.ShowImmediate("Dá pra passar! Corre pra delegacia!");
                }

                yield return null;
            }

            if (gateLeaf != null) gateLeaf.localPosition = end;
            if (blockingCollider != null) blockingCollider.enabled = false;
            if (navObstacle != null) navObstacle.enabled = false;

            SetBeaconActive(false);
            IsOpening = false;
            IsOpen = true;
            FullyOpened?.Invoke();
        }

        private void SetBeaconActive(bool active)
        {
            if (warningBeaconLight != null)
            {
                warningBeaconLight.enabled = active;
                if (active) warningBeaconLight.intensity = 12f;
            }
            if (beaconLensRenderer != null)
            {
                Color c = active ? new Color(1.0f, 0.56f, 0.08f) : new Color(0.24f, 0.14f, 0.04f);
                mpb.SetColor("_BaseColor", c);
                mpb.SetColor("_EmissionColor", active ? c * 4.5f : Color.black);
                beaconLensRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
