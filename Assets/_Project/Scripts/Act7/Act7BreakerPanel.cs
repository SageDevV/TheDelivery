using System;
using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Quadro de 3 disjuntores na oficina precária da Zona 1 (Beat 5).
    /// Cada chave controla um circuito visual real (luz da oficina, poste/cabo da viela ou placa externa).
    /// Desligar o circuito correto (CIRC. 2) desenergiza o <see cref="Act7LiveWireHazard"/> na poça —
    /// mas também apaga o único poste da viela, mergulhando a passagem no escuro!
    /// </summary>
    public sealed class Act7BreakerPanel : MonoBehaviour
    {
        [Serializable]
        public sealed class CircuitSlot
        {
            public string label = "CIRC. 1";
            public bool isOn = true;
            public bool controlsAlleyWire;
            public Transform leverPivot;
            public Renderer ledRenderer;
            public Light[] controlledLights;
            public Renderer[] emissiveFixtures;
        }

        [Header("Circuitos")]
        [SerializeField] private CircuitSlot[] circuits;

        [Header("Conexões do Puzzle")]
        [SerializeField] private Act7LiveWireHazard liveWireHazard;
        [SerializeField] private AudioSource panelAudio;
        [SerializeField] private AudioClip switchClunkClip;
        [SerializeField] private AudioClip distantMetalCrashClip;

        [Header("Ângulos da Alavanca")]
        [SerializeField] private float onEulerX = -28f;
        [SerializeField] private float offEulerX = 32f;

        public bool IsAlleyPowerCut { get; private set; }
        public event Action AlleyPowerCut;

        private bool firstCutAnnouncementDone;
        private MaterialPropertyBlock mpb;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (circuits != null)
            {
                for (int i = 0; i < circuits.Length; i++)
                    ApplyCircuitState(i, playSound: false);
            }
        }

        public bool IsCircuitOn(int index)
        {
            if (circuits == null || index < 0 || index >= circuits.Length)
                return false;
            return circuits[index].isOn;
        }

        public bool CanToggleCircuit(int index)
        {
            if (circuits == null || index < 0 || index >= circuits.Length)
                return false;
            // Uma vez cortado o circuito do beco, trava desligado para o jogador não re-energizar sem querer
            if (circuits[index].controlsAlleyWire && !circuits[index].isOn)
                return false;
            return true;
        }

        public void ToggleCircuit(int index)
        {
            if (!CanToggleCircuit(index))
                return;

            circuits[index].isOn = !circuits[index].isOn;
            ApplyCircuitState(index, playSound: true);

            CircuitSlot slot = circuits[index];
            if (slot.controlsAlleyWire && !slot.isOn)
            {
                IsAlleyPowerCut = true;
                AlleyPowerCut?.Invoke();

                if (!firstCutAnnouncementDone)
                {
                    firstCutAnnouncementDone = true;
                    ThoughtSystem.Instance?.ShowImmediate("O cabo apagou... mas a viela inteira ficou no breu. Melhor acender o isqueiro.");
                    if (distantMetalCrashClip != null && panelAudio != null)
                        panelAudio.PlayOneShot(distantMetalCrashClip, 0.35f);
                }
            }
            else if (!slot.controlsAlleyWire)
            {
                ThoughtSystem.Instance?.Show(slot.isOn
                    ? $"{slot.label} voltou... não era esse."
                    : $"{slot.label} apagou outra coisa... o cabo lá fora continua estalando.");
            }
        }

        /// <summary>Força estado já resolvido (usado em saltos de debug ou carregamento de checkpoint adiante).</summary>
        public void ForceAlleyPowerCut()
        {
            if (circuits == null) return;
            for (int i = 0; i < circuits.Length; i++)
            {
                if (circuits[i].controlsAlleyWire)
                {
                    circuits[i].isOn = false;
                    ApplyCircuitState(i, playSound: false);
                }
            }
            IsAlleyPowerCut = true;
            firstCutAnnouncementDone = true;
        }

        private void ApplyCircuitState(int index, bool playSound)
        {
            CircuitSlot slot = circuits[index];

            if (slot.leverPivot != null)
            {
                Vector3 e = slot.leverPivot.localEulerAngles;
                slot.leverPivot.localEulerAngles = new Vector3(slot.isOn ? onEulerX : offEulerX, e.y, e.z);
            }

            if (slot.ledRenderer != null)
            {
                Color c = slot.isOn ? new Color(0.15f, 0.95f, 0.30f) : new Color(0.85f, 0.12f, 0.10f);
                mpb.SetColor("_BaseColor", c);
                mpb.SetColor("_EmissionColor", c * (slot.isOn ? 2.2f : 0.65f));
                slot.ledRenderer.SetPropertyBlock(mpb);
            }

            if (slot.controlledLights != null)
            {
                foreach (Light l in slot.controlledLights)
                    if (l != null) l.enabled = slot.isOn;
            }

            if (slot.emissiveFixtures != null)
            {
                foreach (Renderer r in slot.emissiveFixtures)
                {
                    if (r == null) continue;
                    mpb.SetColor("_EmissionColor", slot.isOn ? new Color(2.4f, 1.9f, 1.2f) : Color.black);
                    r.SetPropertyBlock(mpb);
                }
            }

            if (slot.controlsAlleyWire && liveWireHazard != null)
                liveWireHazard.SetEnergized(slot.isOn);

            if (playSound && panelAudio != null && switchClunkClip != null)
                panelAudio.PlayOneShot(switchClunkClip, 0.95f);
        }
    }
}
