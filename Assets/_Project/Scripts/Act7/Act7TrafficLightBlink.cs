using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Semáforo em modo alerta noturno (~4h da manhã): pisca a lente âmbar e projeta
    /// pulsos suaves de luz amarela quente no cruzamento molhado de chuva.
    /// Usa rampa analógica curta (lâmpada incandescente) em vez de corte seco digital.
    /// </summary>
    public sealed class Act7TrafficLightBlink : MonoBehaviour
    {
        [SerializeField] private Light amberSpotLight;
        [SerializeField] private Renderer[] amberLenses;
        [SerializeField] private Color amberEmission = new Color(1.0f, 0.62f, 0.06f) * 9.5f;
        [SerializeField] private float onDuration = 0.76f;
        [SerializeField] private float offDuration = 0.56f;
        [SerializeField] private float rampSpeed = 11f;

        private float baseLightIntensity;
        private float currentLevel = 1f;
        private MaterialPropertyBlock mpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            if (amberSpotLight != null)
                baseLightIntensity = amberSpotLight.intensity;
            mpb = new MaterialPropertyBlock();
            Apply(1f);
        }

        private void Update()
        {
            float period = Mathf.Max(0.2f, onDuration + offDuration);
            bool lit = Mathf.Repeat(Time.time, period) < onDuration;
            float target = lit ? 1f : 0.04f;
            currentLevel = Mathf.MoveTowards(currentLevel, target, Time.deltaTime * rampSpeed);
            Apply(currentLevel);
        }

        private void Apply(float level)
        {
            if (amberSpotLight != null)
                amberSpotLight.intensity = baseLightIntensity * level;

            if (amberLenses != null)
            {
                Color em = amberEmission * level;
                for (int i = 0; i < amberLenses.Length; i++)
                {
                    var r = amberLenses[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(EmissionColorId, em);
                    r.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
