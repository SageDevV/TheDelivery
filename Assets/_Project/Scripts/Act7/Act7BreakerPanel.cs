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

        [Header("Ângulos da Alavanca (ligado = para cima, desligado = para baixo)")]
        [SerializeField] private float onEulerX = -38f;
        [SerializeField] private float offEulerX = 40f;
        [Tooltip("Duração do curso da alavanca ao ser acionada (s).")]
        [SerializeField] private float leverTravelTime = 0.28f;

        public bool IsAlleyPowerCut { get; private set; }
        public event Action AlleyPowerCut;

        private bool firstCutAnnouncementDone;
        private MaterialPropertyBlock mpb;
        private float[] leverFrom, leverTo, leverT;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (circuits != null)
            {
                int n = circuits.Length;
                leverFrom = new float[n]; leverTo = new float[n]; leverT = new float[n];
                for (int i = 0; i < n; i++)
                {
                    leverTo[i] = leverFrom[i] = circuits[i].isOn ? onEulerX : offEulerX;
                    leverT[i] = 1f;
                    SetLeverAngle(i, leverTo[i]);
                    ApplyCircuitState(i, playSound: false);
                }
            }
        }

        /// <summary>Curso da alavanca: desce (desligar) ou sobe (religar) com um tranco no fim de curso.</summary>
        private void Update()
        {
            if (circuits == null || leverT == null) return;
            for (int i = 0; i < circuits.Length; i++)
            {
                if (leverT[i] >= 1f) continue;
                leverT[i] = Mathf.Min(1f, leverT[i] + Time.deltaTime / Mathf.Max(0.05f, leverTravelTime));
                float t = leverT[i];
                // começa devagar (mola segurando), estala no meio e bate no batente com um leve repique
                float k = t < 0.85f ? Mathf.SmoothStep(0f, 1.06f, t / 0.85f) : Mathf.Lerp(1.06f, 1f, (t - 0.85f) / 0.15f);
                SetLeverAngle(i, Mathf.LerpUnclamped(leverFrom[i], leverTo[i], k));
            }
        }

        private void SetLeverAngle(int index, float eulerX)
        {
            Transform p = circuits[index].leverPivot;
            if (p == null) return;
            Vector3 e = p.localEulerAngles;
            p.localEulerAngles = new Vector3(eulerX, e.y, e.z);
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
                float target = slot.isOn ? onEulerX : offEulerX;
                if (playSound && leverT != null && Application.isPlaying)
                {
                    // anima a partir do ângulo atual (pode inverter no meio do curso)
                    float cur = slot.leverPivot.localEulerAngles.x;
                    if (cur > 180f) cur -= 360f;
                    leverFrom[index] = cur; leverTo[index] = target; leverT[index] = 0f;
                }
                else
                {
                    if (leverT != null) { leverFrom[index] = leverTo[index] = target; leverT[index] = 1f; }
                    SetLeverAngle(index, target);
                }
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
