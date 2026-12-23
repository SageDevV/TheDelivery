using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// Luminária do corredor do pesadelo (2026-12-23). A luz principal é um spot para baixo com sombra; este componente
    /// faz a claridade que sobe para o teto (<see cref="fill"/>) ACOMPANHAR a principal — apagar com o diretor, piscar com o
    /// <see cref="FlickeringLight"/>, ficar vermelha com o killer — e desliga a sombra das luminárias longe da câmera
    /// (o corredor tem 520 m: sem isso as sombras de todas dividiriam o mesmo mapa).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class CorridorLamp : MonoBehaviour
    {
        [SerializeField] private Light fill;
        [Range(0f, 1f)] [SerializeField] private float fillAmount = 0.2f;
        [Min(1f)] [SerializeField] private float shadowDistance = 26f;
        private Light main;
        private Transform cam;

        public void Configure(Light fillLight, float amount) { fill = fillLight; fillAmount = amount; }
        private void Awake() => main = GetComponent<Light>();

        private void LateUpdate()
        {
            if (fill != null)
            {
                if (fill.enabled != main.enabled) fill.enabled = main.enabled;
                fill.intensity = main.intensity * fillAmount;
                fill.color = main.color;
            }
            if (cam == null || !cam.gameObject.activeInHierarchy) { var c = Camera.main; if (c == null) return; cam = c.transform; }
            var want = (cam.position - transform.position).sqrMagnitude < shadowDistance * shadowDistance ? LightShadows.Soft : LightShadows.None;
            if (main.shadows != want) main.shadows = want;
        }
    }
}
