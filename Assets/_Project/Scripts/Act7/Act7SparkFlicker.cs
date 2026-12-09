using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Fio energizado caído no asfalto molhado: estouros irregulares de faísca (partículas + clarão azulado + zumbido).
    /// Só visual/sonoro — a barreira física fica num colisor ao lado (o poste caído fecha a avenida atrás da Clear).
    /// </summary>
    public sealed class Act7SparkFlicker : MonoBehaviour
    {
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private Light flash;
        [SerializeField] private AudioSource buzz;
        [SerializeField] private float baseIntensity = 6f;

        private float nextBurst, burstEnd, seed;

        public void Init(ParticleSystem ps, Light l, AudioSource a, float intensity)
        {
            sparks = ps; flash = l; buzz = a; baseIntensity = intensity;
        }

        private void OnEnable()
        {
            seed = Random.value * 100f;
            nextBurst = Time.time + Random.Range(0.2f, 1.2f);
            if (buzz != null && buzz.clip != null && !buzz.isPlaying) { buzz.time = Random.value * buzz.clip.length; buzz.Play(); }
        }

        private void Update()
        {
            float t = Time.time;
            if (t >= nextBurst)
            {
                burstEnd = t + Random.Range(0.08f, 0.35f);
                nextBurst = t + Random.Range(0.6f, 2.8f);
                if (sparks != null) sparks.Emit(Random.Range(18, 45));
            }
            bool on = t < burstEnd;
            if (flash != null)
            {
                float k = on ? 0.6f + Mathf.PerlinNoise(seed, t * 40f) : 0.04f;
                flash.intensity = baseIntensity * k;
            }
            if (buzz != null) buzz.volume = on ? 0.9f : 0.45f;
        }
    }
}
