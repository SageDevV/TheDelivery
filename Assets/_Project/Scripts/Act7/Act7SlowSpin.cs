using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>Gira devagar em torno do eixo Y (ventilador de teto do bar do Ato 7), com um leve tranco de motor velho.</summary>
    public sealed class Act7SlowSpin : MonoBehaviour
    {
        [SerializeField] private float degreesPerSecond = 95f;
        private void Update()
        {
            float wobble = 1f + Mathf.Sin(Time.time * 2.3f) * 0.08f;
            transform.Rotate(0f, degreesPerSecond * wobble * Time.deltaTime, 0f, Space.World);
        }
    }
}
