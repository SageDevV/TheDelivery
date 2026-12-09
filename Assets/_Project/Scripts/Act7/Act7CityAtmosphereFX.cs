using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Dá vida atmosférica sutil à cidade noturna (~4h da manhã):
    /// - Balizas vermelhas de aviação pulsando lentamente no topo dos arranha-céus distantes.
    /// - Giroflex azul e vermelho distante da delegacia/viatura ao fundo da avenida na neblina.
    /// - Leve oscilação elétrica de letreiro comercial noturno (bar / farmácia).
    /// </summary>
    public sealed class Act7CityAtmosphereFX : MonoBehaviour
    {
        [Header("Balizas vermelhas de topo de prédio")]
        [SerializeField] private Renderer[] rooftopAviationBeacons;

        [Header("Giroflex distante na delegacia (fim da avenida)")]
        [SerializeField] private Light distantPoliceBlueLight;
        [SerializeField] private Light distantPoliceRedLight;
        [SerializeField] private Renderer distantPoliceBlueLens;
        [SerializeField] private Renderer distantPoliceRedLens;
        [SerializeField] private float policeLightPeakIntensity = 36f;

        [Header("Letreiro comercial oscilando levemente")]
        [SerializeField] private Renderer[] flickeringSignRenderers;
        [SerializeField] private Light flickeringSignLight;
        [SerializeField] private Color flickeringSignBaseEmission = new Color(1.0f, 0.24f, 0.14f) * 2.8f;

        private float baseSignLightIntensity;
        private MaterialPropertyBlock mpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (flickeringSignLight != null)
                baseSignLightIntensity = flickeringSignLight.intensity;
        }

        private void Update()
        {
            float t = Time.time;

            // 1. Balizas vermelhas de aviação no topo das torres distantes (pulso lento ~0,42 Hz)
            if (rooftopAviationBeacons != null && rooftopAviationBeacons.Length > 0)
            {
                for (int i = 0; i < rooftopAviationBeacons.Length; i++)
                {
                    var r = rooftopAviationBeacons[i];
                    if (r == null) continue;
                    float wave = Mathf.Sin((t * 2.6f) + i * 1.35f);
                    float pulse = Mathf.SmoothStep(0.08f, 1.0f, Mathf.InverseLerp(-0.25f, 0.70f, wave));
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(EmissionColorId, new Color(1.0f, 0.10f, 0.06f) * (pulse * 9.0f));
                    r.SetPropertyBlock(mpb);
                }
            }

            // 2. Giroflex alternado azul/vermelho distante na delegacia (duplo-flash rápido realista!)
            float cycle = Mathf.Repeat(t * 2.25f, 1f);
            bool blueHalf = cycle < 0.5f;
            float sub = blueHalf ? (cycle * 2f) : ((cycle - 0.5f) * 2f);
            // Dois estrobos curtos por lado (0..0.22 e 0.36..0.58)
            float strobe = (sub < 0.24f || (sub > 0.36f && sub < 0.62f)) ? 1f : 0.06f;
            float blueLevel = blueHalf ? strobe : 0.04f;
            float redLevel = blueHalf ? 0.04f : strobe;

            if (distantPoliceBlueLight != null)
                distantPoliceBlueLight.intensity = policeLightPeakIntensity * blueLevel;
            if (distantPoliceRedLight != null)
                distantPoliceRedLight.intensity = policeLightPeakIntensity * 0.85f * redLevel;

            if (distantPoliceBlueLens != null)
            {
                distantPoliceBlueLens.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionColorId, new Color(0.18f, 0.52f, 1.0f) * (blueLevel * 14f));
                distantPoliceBlueLens.SetPropertyBlock(mpb);
            }
            if (distantPoliceRedLens != null)
            {
                distantPoliceRedLens.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionColorId, new Color(1.0f, 0.12f, 0.08f) * (redLevel * 12f));
                distantPoliceRedLens.SetPropertyBlock(mpb);
            }

            // 3. Letreiro comercial noturno com leve falha elétrica orgânica
            if (flickeringSignLight != null || (flickeringSignRenderers != null && flickeringSignRenderers.Length > 0))
            {
                float n = Mathf.PerlinNoise(t * 8.5f, 4.2f);
                float buzz = n < 0.16f ? 0.22f : (n < 0.24f ? 0.62f : 1.0f);
                if (flickeringSignLight != null)
                    flickeringSignLight.intensity = baseSignLightIntensity * buzz;
                if (flickeringSignRenderers != null)
                {
                    Color em = flickeringSignBaseEmission * buzz;
                    for (int i = 0; i < flickeringSignRenderers.Length; i++)
                    {
                        var r = flickeringSignRenderers[i];
                        if (r == null) continue;
                        r.GetPropertyBlock(mpb);
                        mpb.SetColor(EmissionColorId, em);
                        r.SetPropertyBlock(mpb);
                    }
                }
            }
        }
    }
}
