using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// O abismo no fim do corredor do pesadelo: luar frio na beira, pedaços do corredor à deriva (alguns com a lâmpada
    /// ainda acesa) e névoa caindo pela borda. Só existe perto do fim; apaga com o mundo vermelho do agarrão.
    /// </summary>
    public sealed class NightmareAbyss : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Piece
        {
            public Transform body;
            public Light lamp;
            public Renderer tubes;
            [Tooltip("0 = firme; 1 = falhando.")] [Range(0f, 1f)] public float flicker;
            [HideInInspector] public Vector3 at;
            [HideInInspector] public Quaternion rot;
            [HideInInspector] public float power;
        }

        [SerializeField] private NightmareDirector director;
        [SerializeField] private GameObject content;
        [SerializeField] private Light moon;
        [SerializeField] private Piece[] pieces;
        [Tooltip("Distância da beira em que o abismo liga.")]
        [SerializeField] private float wakeDistance = 75f;
        [SerializeField] private float driftMeters = 0.22f;
        [SerializeField] private float driftDegrees = 1.6f;

        private float moonPower;
        private Transform eye;

        private void Awake()
        {
            if (moon != null) moonPower = moon.intensity;
            foreach (var p in pieces)
            {
                p.at = p.body.localPosition; p.rot = p.body.localRotation;
                if (p.lamp != null) p.power = p.lamp.intensity;
            }
            if (content != null) content.SetActive(false);
        }

        private void LateUpdate()
        {
            if (eye == null) { var c = Camera.main; if (c == null) return; eye = c.transform; }
            float far = eye.position.z - transform.position.z;
            bool on = far < wakeDistance && (director == null || !director.RedWorldActive);
            // o conteúdo não desliga no mundo vermelho: quem esconde e devolve os renderers é o próprio agarrão
            if (content != null && far < wakeDistance && !content.activeSelf)
            {
                content.SetActive(true);
                foreach (var ps in content.GetComponentsInChildren<ParticleSystem>()) ps.Play();
            }
            if (content == null || !content.activeSelf) return;

            if (moon != null)
            {
                moon.enabled = on;
                moon.intensity = moonPower * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(wakeDistance, wakeDistance * 0.45f, far));
            }

            float t = Time.time;
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                float a = t * (0.21f + 0.03f * (i % 4)) + i * 1.7f;
                p.body.localPosition = p.at + new Vector3(Mathf.Sin(a * 0.7f) * 0.6f, Mathf.Sin(a), Mathf.Cos(a * 0.6f) * 0.5f) * driftMeters;
                p.body.localRotation = p.rot * Quaternion.Euler(Mathf.Sin(a * 0.8f) * driftDegrees, Mathf.Cos(a * 0.5f) * driftDegrees, Mathf.Sin(a * 0.6f + 1f) * driftDegrees);
                if (p.lamp == null) continue;
                float n = Mathf.PerlinNoise(t * 9f, i * 7.3f);
                float k = p.flicker <= 0f ? 1f : n < 0.32f * p.flicker + 0.12f ? 0.06f : Mathf.Lerp(1f, 0.75f + 0.25f * n, p.flicker);
                p.lamp.enabled = on;
                p.lamp.intensity = p.power * k;
                if (p.tubes != null && on) p.tubes.enabled = k > 0.3f;
            }
        }
    }
}
