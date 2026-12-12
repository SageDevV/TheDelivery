using System;
using System.Collections;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Cabo de alta tensão caído dentro da poça alagada da Viela (Zona 1 — Beat 5).
    /// Enquanto energizado, emite arco elétrico animado, faíscas, luz estroboscópica azul-branca
    /// e zumbido 3D (ElevenLabs v3).
    ///
    /// Primeiro contato com a água energizada: choque forte com repulsão, flash e aviso (dá chance
    /// ao jogador recuar e procurar o quadro de disjuntores). Insistir na água energizada causa
    /// eletrocussão fatal via <see cref="GameOverManager"/>.
    /// </summary>
    public sealed class Act7LiveWireHazard : MonoBehaviour
    {
        [Header("Estado")]
        [SerializeField] private bool energized = true;
        [SerializeField] private int shocksToKill = 2;
        [SerializeField] private float shockCooldown = 1.65f;

        [Header("Visuais do arco elétrico")]
        [SerializeField] private Transform wireOrigin;
        [SerializeField] private Transform wireTip;
        [SerializeField] private LineRenderer arcLine;
        [SerializeField] private ParticleSystem sparksFX;
        [SerializeField] private Light sparkLight;
        [SerializeField] private Renderer puddleGlowRenderer;
        [SerializeField] private float lightBaseIntensity = 12f;

        [Header("Colisões e NavMesh")]
        [SerializeField] private Collider hazardTrigger;
        [SerializeField] private NavMeshObstacle navObstacle;

        [Header("Áudio")]
        [SerializeField] private AudioSource buzzSource;
        [SerializeField] private AudioClip shockBurstClip;

        public bool IsEnergized => energized;
        public event Action<bool> EnergizedChanged;

        private int shockCount;
        private float lastShockTime = -10f;
        private float nextArcJitter;
        private float nextRipple;
        private Color baseGlowColor;
        private MaterialPropertyBlock mpb;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (arcLine != null)
            {
                arcLine.positionCount = 7;
                arcLine.useWorldSpace = true;
            }
            ApplyVisualState(immediate: true);
        }

        private void Update()
        {
            if (!energized)
                return;

            float t = Time.time;

            // Pulso irregular de arco elétrico na água molhada
            float crackle = Mathf.PerlinNoise(t * 21f, 3.1f);
            bool burst = Mathf.Sin(t * 17.3f) * Mathf.Sin(t * 7.9f) > 0.62f;

            if (sparkLight != null)
            {
                sparkLight.enabled = true;
                sparkLight.intensity = lightBaseIntensity * (0.28f + crackle * 0.95f + (burst ? 1.15f : 0f));
            }

            if (arcLine != null && wireOrigin != null && wireTip != null && t >= nextArcJitter)
            {
                nextArcJitter = t + 0.045f;
                Vector3 a = wireOrigin.position;
                Vector3 b = wireTip.position;
                int count = arcLine.positionCount;
                for (int i = 0; i < count; i++)
                {
                    float u = i / (float)(count - 1);
                    Vector3 p = Vector3.Lerp(a, b, u);
                    // 2026-12-10: o arco agora é curto (cobre exposto → água): sobe um pouco e cai, com tremor forte
                    p.y += Mathf.Sin(u * Mathf.PI) * 0.06f * (0.6f + crackle);
                    if (i > 0 && i < count - 1)
                    {
                        float amp = Mathf.Lerp(0.02f, 0.07f, u) * (burst ? 1.8f : 1f);
                        p += new Vector3(
                            (UnityEngine.Random.value - 0.5f) * amp,
                            (UnityEngine.Random.value - 0.5f) * amp * 0.6f,
                            (UnityEngine.Random.value - 0.5f) * amp);
                    }
                    arcLine.SetPosition(i, p);
                }
            }

            // descarga na água: anel na superfície (mesmo sistema de anéis do Ato 5)
            if (burst && wireTip != null && t >= nextRipple)
            {
                nextRipple = t + 0.22f;
                TheDelivery.Act5.WaterRipples.Add(wireTip.position, 0.9f);
            }
            if (arcLine != null) arcLine.enabled = crackle > 0.32f || burst;   // o arco pisca, não é uma linha fixa

            if (puddleGlowRenderer != null)
            {
                float e = Mathf.Clamp01(0.45f + crackle * 0.40f + (burst ? 0.35f : 0f));
                mpb.SetColor("_BaseColor", new Color(0.45f, 0.80f, 1.0f, e));
                puddleGlowRenderer.SetPropertyBlock(mpb);
            }
        }

        /// <summary>Liga ou corta a energia do cabo caído na poça.</summary>
        public void SetEnergized(bool value)
        {
            if (energized == value)
                return;

            energized = value;
            ApplyVisualState(immediate: false);
            EnergizedChanged?.Invoke(energized);
        }

        private void ApplyVisualState(bool immediate)
        {
            if (hazardTrigger != null)
                hazardTrigger.enabled = energized;

            if (navObstacle != null)
                navObstacle.enabled = energized;

            if (sparkLight != null)
            {
                sparkLight.enabled = energized;
                if (!energized) sparkLight.intensity = 0f;
            }

            if (sparksFX != null)
            {
                if (energized)
                {
                    if (!sparksFX.isPlaying) sparksFX.Play();
                }
                else
                {
                    if (!immediate) sparksFX.Emit(14); // último estalo ao cortar a força
                    sparksFX.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (puddleGlowRenderer != null)
            {
                puddleGlowRenderer.enabled = energized;
                if (!energized)
                {
                    mpb.SetColor("_BaseColor", Color.clear);
                    puddleGlowRenderer.SetPropertyBlock(mpb);
                }
            }

            if (buzzSource != null)
            {
                if (energized)
                {
                    if (buzzSource.clip != null && !buzzSource.isPlaying)
                        buzzSource.Play();
                }
                else
                {
                    buzzSource.Stop();
                }
            }

            // O cabo físico é uma malha própria (fica caído na água); sem energia o arco some
            if (arcLine != null) arcLine.enabled = energized;
        }

        private void OnTriggerEnter(Collider other) => HandlePlayerContact(other);
        private void OnTriggerStay(Collider other) => HandlePlayerContact(other);

        private void HandlePlayerContact(Collider other)
        {
            if (!energized || other == null || !other.CompareTag("Player"))
                return;

            if (Time.time - lastShockTime < shockCooldown)
                return;

            var pc = other.GetComponentInParent<PlayerController>();
            if (pc == null)
                return;

            lastShockTime = Time.time;
            shockCount++;

            if (sparksFX != null)
                sparksFX.Emit(24);

            if (buzzSource != null && shockBurstClip != null)
                buzzSource.PlayOneShot(shockBurstClip, 1f);

            var concussion = FindAnyObjectByType<Act7ConcussionFX>();
            if (concussion != null)
            {
                concussion.TriggerImpactFlash(0.68f, 0.04f, 0.24f);
                concussion.TriggerImpactOpticalShock(0.72f, 0.34f, -0.22f, 0.38f);
            }

            if (shockCount >= shocksToKill)
            {
                ThoughtSystem.Instance?.ShowImmediate("AAAH—!");
                if (GameOverManager.Instance != null)
                    GameOverManager.Instance.TriggerGameOver(this);
                return;
            }

            // Primeiro toque: empurra Clear de volta para o seco e orienta sobre o disjuntor
            StartCoroutine(PushBackPlayerRoutine(pc));
            ThoughtSystem.Instance?.ShowImmediate("Ai! O cabo tá energizando a poça... preciso cortar a força desse poste!");
        }

        private IEnumerator PushBackPlayerRoutine(PlayerController pc)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc == null || !cc.enabled)
                yield break;

            Vector3 away = pc.transform.position - transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = -pc.transform.forward;
            away.Normalize();

            bool prevCanMove = pc.CanMove;
            pc.CanMove = false;
            float dur = 0.26f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = 1f - (t / dur);
                cc.Move(away * (5.8f * k * Time.deltaTime));
                yield return null;
            }
            pc.CanMove = prevCanMove;
        }
    }
}
