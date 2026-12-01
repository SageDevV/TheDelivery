using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>A luz vermelha da torre de rádio: pisca devagar (o farol que guia a Clear o ato inteiro).</summary>
    public sealed class BlinkingLight : MonoBehaviour
    {
        public Light lamp;
        public Renderer bulb;
        public float period = 1.6f, onFraction = 0.45f;
        private Material mat;
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        private void Start() { if (bulb != null) mat = bulb.material; }

        private void Update()
        {
            bool on = (Time.time % period) < period * onFraction;
            if (lamp != null) lamp.enabled = on;
            if (mat != null) mat.SetColor(Emission, on ? new Color(1f, 0.05f, 0.03f) * 12f : Color.black);
        }
    }
}
