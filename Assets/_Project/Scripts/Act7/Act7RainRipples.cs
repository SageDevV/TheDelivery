using TheDelivery.Act5;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Ato 7 (2026-12-10): a chuva batendo na poça da viela alagada. Reaproveita os anéis do Ato 5 (<see cref="WaterRipples"/>,
    /// shader TheDelivery/ShipWater) — cada gota que cai na superfície abre um anel pequeno em um ponto aleatório.
    /// Fraco o bastante para não roubar os 24 anéis dos passos da Clear (que são mais fortes e mais frequentes perto dela).
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class Act7RainRipples : MonoBehaviour
    {
        [SerializeField] private float dropsPerSecond = 4.5f;
        [SerializeField] private Vector2 amplitude = new Vector2(0.18f, 0.4f);
        private Renderer rend;
        private float acc;

        private void Awake() => rend = GetComponent<Renderer>();

        private void Update()
        {
            acc += Time.deltaTime * dropsPerSecond;
            var b = rend.bounds;
            while (acc >= 1f)
            {
                acc -= 1f;
                var p = new Vector3(Random.Range(b.min.x + 0.2f, b.max.x - 0.2f), b.max.y, Random.Range(b.min.z + 0.2f, b.max.z - 0.2f));
                WaterRipples.Add(p, Random.Range(amplitude.x, amplitude.y));
            }
        }
    }
}
