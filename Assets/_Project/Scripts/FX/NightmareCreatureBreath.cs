using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// A respiração pesada da criatura (2026-12-24). Sai da cabeça dela, em 3D: de longe um ronco lento, de perto um ofego
    /// na nuca. Os dois loops se cruzam pela distância; atrás de uma parede o som abafa. O peito enche e esvazia junto com o
    /// som que está tocando. Fica no objeto da criatura que persegue: quando ela sai de cena (ataque, agarrão), cala.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class NightmareCreatureBreath : MonoBehaviour
    {
        [SerializeField] private NightmareDirector director;
        [SerializeField] private NightmareMaze maze;
        [SerializeField] private Transform listener, head, chest;
        [SerializeField] private AudioClip farLoop, nearLoop;
        [Range(0f, 1f)] [SerializeField] private float farVolume = 1f, nearVolume = 1f;
        [Tooltip("Metros: até aqui só se ouve o ofego; a partir do segundo, só o ronco.")]
        [SerializeField] private Vector2 cross = new Vector2(5f, 10f);
        [Tooltip("Distância (m) em que a respiração some.")] [SerializeField] private float maxDistance = 32f;
        [Tooltip("Quanto o peito enche (fração).")] [SerializeField] private float heave = 0.05f;

        private AudioSource far, near;
        private AudioLowPassFilter muffle;
        private Transform mouth;
        private float[] farEnv, nearEnv;
        private float open = 1f, gain, air;
        private Vector3 chestRest;
        /// <summary>Volume de cada loop agora (para o teste).</summary>
        public Vector2 Levels => new Vector2(far != null ? far.volume : 0f, near != null ? near.volume : 0f);

        private void Awake()
        {
            mouth = new GameObject("Respiracao").transform; mouth.SetParent(transform, false);
            far = Source(farLoop); near = Source(nearLoop); muffle = mouth.gameObject.AddComponent<AudioLowPassFilter>(); muffle.cutoffFrequency = 22000f;
            if (chest != null) chestRest = chest.localScale; farEnv = Envelope(farLoop); nearEnv = Envelope(nearLoop);
        }

        private AudioSource Source(AudioClip c)
        {
            var s = mouth.gameObject.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.playOnAwake = false; s.volume = 0f; s.spatialBlend = 1f; s.spread = 50f; s.dopplerLevel = 0f; s.priority = 16;
            s.rolloffMode = AudioRolloffMode.Custom; s.minDistance = 1f; s.maxDistance = maxDistance;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.18f, 1f, 0f, -1f), new Keyframe(0.45f, 0.86f, -1f, -1f), new Keyframe(1f, 0f, -0.4f, 0f)));
            return s;
        }

        private void OnEnable() { gain = 0f; if (far.clip) { far.Play(); far.time = Random.value * far.clip.length * 0.9f; } if (near.clip) near.Play(); }

        private void Update()
        {
            if (listener == null) return;
            var beat = director != null ? director.CurrentBeat : NightmareBeat.TheChase; bool on = beat == NightmareBeat.TheGrowl || beat == NightmareBeat.TheChase;
            gain = Mathf.MoveTowards(gain, on ? 1f : 0f, Time.deltaTime / (on ? 1.2f : 0.5f));
            float d = Vector3.Distance(listener.position, transform.position), k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cross.x, cross.y, d)), g = gain * JumpscareAudio.ProceduralGain;
            far.volume = farVolume * g * Mathf.Sqrt(k); near.volume = nearVolume * g * Mathf.Sqrt(1f - k);
            bool sees = maze == null || maze.Sees(transform.position, listener.position); open = Mathf.MoveTowards(open, sees ? 1f : 0f, Time.deltaTime * 2.5f); muffle.cutoffFrequency = Mathf.Lerp(2400f, 22000f, open * open);
            float e = Mathf.Lerp(Read(nearEnv, near), Read(farEnv, far), k); air = Mathf.Lerp(air, e, 1f - Mathf.Exp(-7f * Time.deltaTime));
        }

        private void LateUpdate()
        {
            if (head != null) mouth.position = head.position;
            if (chest != null) chest.localScale = chestRest * (1f + heave * air);   // o clipe não anima escala: não acumula
        }

        private static float Read(float[] env, AudioSource s) => env == null || env.Length == 0 || s.clip == null ? 0f : env[Mathf.Min(env.Length - 1, (int)(s.time / s.clip.length * env.Length))];

        /// <summary>Volume do som a cada 1/20 s, de 0 a 1.</summary>
        private static float[] Envelope(AudioClip c)
        {
            if (c == null) return null; var d = new float[c.samples * c.channels]; if (!c.GetData(d, 0)) return null; int step = c.frequency * c.channels / 20, n = d.Length / step; var e = new float[n]; float top = 1e-4f;
            for (int i = 0; i < n; i++) { float s = 0f; for (int j = 0; j < step; j += 4) s += d[i * step + j] * d[i * step + j]; e[i] = Mathf.Sqrt(s / (step / 4)); top = Mathf.Max(top, e[i]); }
            for (int i = 0; i < n; i++) e[i] /= top; return e;
        }
    }
}
