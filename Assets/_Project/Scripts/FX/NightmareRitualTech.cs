using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// A aparelhagem da ordem na sala do ritual (tecnomancia analógica): racks com válvulas, osciloscópio, ponteiros e gravadores de rolo, e a
    /// estática que corre pelos cabos até o símbolo. Quem manda é a sala (NightmareWake); aqui só se traduz isso em calor, giro e sinal.
    /// As válvulas têm inércia: esquentam devagar e morrem depois das telas.
    /// </summary>
    public sealed class NightmareRitualTech : MonoBehaviour
    {
        [Tooltip("Rolos de fita, em pares por rack.")] [SerializeField] private Transform[] reels = new Transform[0];
        [Tooltip("A luz quente das válvulas, uma por rack.")] [SerializeField] private Light[] warm = new Light[0];
        [Tooltip("Graus por segundo: na calma e na fúria.")] [SerializeField] private Vector2 spin = new Vector2(64f, 1150f);
        [Tooltip("O receptáculo: recebe a mesma energia.")] [SerializeField] private NightmareCocoon cocoon;
        [Tooltip("O reflexo gravado da sala, com as telas ligadas: some com elas.")] [SerializeField] private ReflectionProbe room;
        private static readonly int TechId = Shader.PropertyToID("_RitualTech"), HeatId = Shader.PropertyToID("_RitualHeat");
        public NightmareCocoon Cocoon => cocoon;
        private float heat, signal, speed; private float[] power;

        private void Awake() { power = new float[warm.Length]; for (int i = 0; i < warm.Length; i++) { power[i] = warm[i].intensity; warm[i].enabled = false; } Clear(); }
        private void OnDisable() => Clear();
        private static void Clear() { Shader.SetGlobalVector(TechId, Vector4.zero); Shader.SetGlobalFloat(HeatId, 0f); }

        /// <summary>Ligada (0..1), fúria do ritual e o quanto a criatura puxa.</summary>
        public void Set(float on, float rage, float pull)
        {
            if (power == null) return; if (cocoon != null) cocoon.Set(on, rage, pull); float dt = Time.deltaTime; heat = Mathf.MoveTowards(heat, on, dt / (on > heat ? 1.8f : 1.1f)); float want = on * Mathf.Clamp01(0.16f + 0.55f * pull + 0.95f * rage); signal = want < signal ? Mathf.MoveTowards(signal, want, dt * 6f) : Mathf.MoveTowards(signal, want, dt * 1.1f);
            // na calma a fita anda; puxada, volta de ré; na fúria, dispara
            float go = on * Mathf.Lerp(Mathf.Lerp(spin.x, -spin.y * 0.45f, pull), spin.y, rage); speed = Mathf.MoveTowards(speed, go, dt * (on < 0.05f ? 420f : 900f)); foreach (var r in reels) r.Rotate(0f, 0f, speed * dt, Space.Self);
            for (int i = 0; i < warm.Length; i++) { warm[i].enabled = heat > 0.02f; warm[i].intensity = power[i] * heat * (0.86f + 0.14f * Mathf.PerlinNoise(Time.time * 9f, i * 3.3f)) * (1f + 0.6f * rage * Mathf.PerlinNoise(Time.time * 21f, i * 7.7f)); }
            if (room != null) room.intensity = Mathf.Lerp(0.10f, 1f, on) * (1f + 0.7f * rage * on);
            Shader.SetGlobalVector(TechId, new Vector4(on, rage, pull, signal)); Shader.SetGlobalFloat(HeatId, heat);
        }
    }
}
