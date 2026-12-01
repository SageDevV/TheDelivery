using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// BUZINAS DE FUNDO (2026-11-30). Antes a buzina estava DENTRO do loop de cidade (RoadCityDistant, 15 s) e tocava
    /// igual a cada 15 s — repetição artificial. Agora o loop é só o leito da cidade (RoadCityDistantBed) e as buzinas
    /// vêm daqui: sorteadas entre vários clipes, com intervalo longo e aleatório, tom, volume e direção variando, e às
    /// vezes um "toque duplo". No apartamento (<see cref="muffled"/>) passam por um passa-baixa e ficam mais baixas — a
    /// rua lá fora, através da parede. Com um <see cref="NightfallController"/>, ficam mais raras conforme a noite cai.
    /// </summary>
    public sealed class DistantHorns : MonoBehaviour
    {
        [SerializeField] private AudioClip[] clips;
        [Tooltip("Intervalo (s) entre buzinas, sorteado entre x e y.")]
        [SerializeField] private Vector2 interval = new Vector2(22f, 55f);
        [SerializeField] private Vector2 volume = new Vector2(0.22f, 0.55f);
        [SerializeField] private Vector2 pitch = new Vector2(0.88f, 1.12f);
        [Tooltip("Distância (m) da buzina em volta de quem ouve.")]
        [SerializeField] private Vector2 distance = new Vector2(25f, 70f);
        [Range(0f, 1f)] [SerializeField] private float doubleChance = 0.2f;
        [Tooltip("Dentro de casa: passa-baixa e volume menor.")]
        [SerializeField] private bool muffled;
        [SerializeField] private NightfallController nightfall;

        private AudioSource src;
        private AudioLowPassFilter lowPass;
        private float next;
        private int lastClip = -1;

        /// <summary>Quantas buzinas já tocaram (testes).</summary>
        public int Played { get; private set; }

        private void Awake()
        {
            var go = new GameObject("HornEmitter");
            go.transform.SetParent(transform, false);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = muffled ? 0.4f : 0.9f;
            src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 10f; src.maxDistance = 140f; src.dopplerLevel = 0f;
            if (muffled) { lowPass = go.AddComponent<AudioLowPassFilter>(); lowPass.cutoffFrequency = 1400f; }
            if (nightfall == null) nightfall = FindAnyObjectByType<NightfallController>();
            next = Time.time + Random.Range(interval.x * 0.4f, interval.y * 0.6f);
        }

        private void Update()
        {
            if (clips == null || clips.Length == 0 || Time.time < next || Time.timeScale <= 0f) return;
            float night = nightfall != null ? nightfall.Progress : 0f;
            next = Time.time + Random.Range(interval.x, interval.y) * (1f + night * 1.5f);   // mais rara à noite
            StartCoroutine(Honk());
        }

        private System.Collections.IEnumerator Honk()
        {
            var listener = FindAnyObjectByType<AudioListener>();
            Vector3 center = listener != null ? listener.transform.position : transform.position;
            float ang = Random.Range(0f, 360f);
            src.transform.position = center + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * Random.Range(distance.x, distance.y) + Vector3.up * 2f;
            int i = Random.Range(0, clips.Length);
            if (clips.Length > 1 && i == lastClip) i = (i + 1) % clips.Length;   // não repete o mesmo clipe em seguida
            lastClip = i;
            float vol = Random.Range(volume.x, volume.y) * (muffled ? 0.55f : 1f);
            src.pitch = Random.Range(pitch.x, pitch.y);
            src.PlayOneShot(clips[i], vol);
            Played++;
            if (Random.value < doubleChance)
            {
                yield return new WaitForSeconds(Random.Range(0.35f, 0.7f));
                src.PlayOneShot(clips[i], vol * Random.Range(0.8f, 1f));
            }
        }
    }
}
