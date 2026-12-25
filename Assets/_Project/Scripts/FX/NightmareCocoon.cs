using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// O Casulo: o receptáculo do Deus da ordem, suspenso sobre o Receptor (pedido de 2026-12-25). Não há corpo dentro dele: o que chega pelos cabos é a
    /// consciência das vítimas. Com energia ele pulsa um vermelho claro. Quem dá a energia é a aparelhagem (NightmareRitualTech); no fim, o ritual marca as
    /// batidas (<see cref="Throb"/>). O desenho está no RitualCocoon.shader.
    /// </summary>
    public sealed class NightmareCocoon : MonoBehaviour
    {
        [Tooltip("O clarão no chão e o que acende os cabos no alto.")] [SerializeField] private Light low, high;
        [Tooltip("Segundos entre batidas: na calma e com a energia no máximo.")] [SerializeField] private Vector2 period = new Vector2(2.7f, 0.95f);
        [Tooltip("Força do pulso com as TVs só ligadas, com a criatura puxando e na fúria.")] [SerializeField] private Vector3 power = new Vector3(0.58f, 0.80f, 1f);

        [Header("Sons (ElevenLabs, 25/12/2026)")]
        [Tooltip("Fica no corpo do casulo: batidas, fita e a energia chegando.")] [SerializeField] private AudioSource body;
        [Tooltip("Anda: vem de uma TV, passa pela antena e entra no casulo.")] [SerializeField] private AudioSource soul;
        [Tooltip("A batida: um pulso elétrico só; a segunda, menor, é o mesmo som mais baixo.")] [SerializeField] private AudioClip[] pulses = new AudioClip[0];
        [Tooltip("A fita esticando.")] [SerializeField] private AudioClip[] creaks = new AudioClip[0];
        [Tooltip("As consciências passando: sopro sem palavras no meio da estática.")] [SerializeField] private AudioClip[] souls = new AudioClip[0];
        [Tooltip("A energia que sobe pelos cabos.")] [SerializeField] private AudioClip surge;
        [SerializeField] private float pulseVolume = 0.95f, creakVolume = 0.55f, soulVolume = 0.50f, surgeVolume = 0.85f;

        /// <summary>O ritual filma de perto e com câmera própria: o som deixa de depender de onde a Clear estava.</summary>
        public bool Near { get => near; set { near = value; if (body != null) body.spatialBlend = value ? 0f : 1f; if (soul != null) soul.spatialBlend = value ? 0f : 1f; } }
        /// <summary>O ritual está marcando as batidas.</summary>
        public bool Driven { get; set; }
        /// <summary>O quanto ele está aceso agora (0 a pouco mais de 1).</summary>
        public float Glow { get; private set; }

        private static readonly int BeatId = Shader.PropertyToID("_Beat"), InId = Shader.PropertyToID("_CocoonIn");
        private float energy, age = 99f, next = 1.2f, force, breath, lowPower, highPower; private Vector3 want;
        private bool near, hit = true, sub = true; private int pulseAt, creakAt, soulAt; private float nextCreak = 5f, nextSoul = 7f, soulAge = 99f, soulSide = 1f; private Vector3 soulFrom, soulRing;

        private void Awake()
        {
            lowPower = low.intensity; highPower = high.intensity; low.enabled = high.enabled = false;
            foreach (var set in new[] { pulses, creaks, souls }) foreach (var c in set) JumpscareAudio.Preload(c); JumpscareAudio.Preload(surge);   // sem isto a primeira batida sai atrasada
        }
        private void OnDisable() { Shader.SetGlobalVector(BeatId, Vector4.zero); }

        /// <summary>A energia que chega pelos cabos: telas ligadas, fúria do ritual e o quanto a criatura puxa.</summary>
        public void Set(float on, float rage, float pull) => want = new Vector3(on, rage, pull);

        /// <summary>Uma batida agora.</summary>
        public void Throb(float k) { hit = false; sub = age < 0.9f; force = Mathf.Max(k, force * Mathf.Exp(-age * 2.5f)); age = 0f; next = 0f; }

        /// <summary>Volta a ser só um vulto escuro pendurado.</summary>
        public void Quiet() { Driven = false; energy = 0f; age = 99f; force = 0f; Hush(); Near = false; }

        /// <summary>Cala tudo agora.</summary>
        public void Hush() { hit = sub = true; nextCreak = 5f; nextSoul = 7f; soulAge = 99f; if (body != null) body.Stop(); if (soul != null) soul.Stop(); }

        /// <summary>A fita estica.</summary>
        public void Creak(float v = 1f) => One(creaks, ref creakAt, creakVolume * v);

        /// <summary>A energia sobe pelos cabos e entra nele; logo atrás vem a primeira consciência.</summary>
        public void Surge() { if (body != null && surge != null) body.PlayOneShot(surge, surgeVolume); nextSoul = 2.2f; }

        private void One(AudioClip[] set, ref int at, float v) { if (body == null || set.Length == 0) return; var c = set[at++ % set.Length]; if (c != null) body.PlayOneShot(c, v); }

        private void LateUpdate()
        {
            float dt = Time.deltaTime, on = want.x, to = on * Mathf.Max(power.x, Mathf.Lerp(power.x, power.y, want.z), Mathf.Lerp(power.x, power.z, want.y)); energy = Mathf.MoveTowards(energy, to, dt * (to > energy ? 0.55f : 0.16f));   // guarda carga: morre bem depois das telas
            age += dt; next += dt; float wait = Mathf.Lerp(period.x, period.y, Mathf.InverseLerp(power.x, 1f, energy)); if (!Driven && energy > 0.05f && next > wait) Throb(energy);
            Sounds(dt);
            breath += dt * Mathf.Lerp(0.9f, 3.4f, energy); float beat = Curve(age - 0.26f) * force; Glow = beat + energy * 0.10f; bool lit = Glow > 0.004f; low.enabled = high.enabled = lit; low.intensity = lowPower * Glow; high.intensity = highPower * (Curve(age - 0.10f) * force + energy * 0.10f);
            Shader.SetGlobalVector(BeatId, new Vector4(force, age, Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(breath) + 0.45f * Curve(age - 0.2f) * force), energy * 0.085f)); Shader.SetGlobalMatrix(InId, transform.worldToLocalMatrix);
        }
        private void Sounds(float dt)
        {
            if (!hit && age >= 0.10f) { hit = true; One(pulses, ref pulseAt, pulseVolume * (near ? 0.74f : 1f) * Mathf.Clamp(force, 0.3f, 1.15f)); }   // junto com o clarão, que nasce em cima
            if (!sub && age >= 0.52f) { sub = true; pulseAt--; One(pulses, ref pulseAt, pulseVolume * 0.38f * Mathf.Clamp01(force)); }
            if (energy > 0.05f && !near) { nextCreak -= dt; if (nextCreak < 0f) { nextCreak = Random.Range(9f, 16f); Creak(Random.Range(0.6f, 1f)); } }
            if (soul == null || souls.Length == 0) return; if (energy > 0.05f && (!near || Driven)) nextSoul -= dt;
            if (nextSoul < 0f && energy > 0.05f)
            {
                var c = souls[soulAt++ % souls.Length]; if (c == null) return; nextSoul = c.length + (near ? 0.4f : Random.Range(6f, 12f)); soulAge = 0f; soulSide = -soulSide; float a = Random.value * Mathf.PI * 2f; var o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                soulFrom = transform.position + o * 6f + Vector3.down * 5f; soulRing = transform.position + o * 1.7f; soul.clip = c; soul.loop = false; soul.volume = soulVolume * (near ? 1f : 0.8f); soul.Play();
            }
            if (soulAge > 60f || soul.clip == null) return; soulAge += dt; float t = Mathf.Clamp01(soulAge / soul.clip.length), up = Mathf.SmoothStep(0f, 1f, t / 0.7f), into = Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.3f);
            soul.transform.position = Vector3.Lerp(Vector3.Lerp(soulFrom, soulRing, up), transform.position + Vector3.down * 1.4f, into); soul.panStereo = near ? soulSide * Mathf.Lerp(0.75f, 0f, t) : 0f;
        }
        /// <summary>A mesma curva do shader: sobe de estalo, cai, e volta numa segunda batida menor.</summary>
        private static float Curve(float t) { if (t < 0f) return 0f; float e = (t - 0.42f) * 7f; return (1f - Mathf.Exp(-t * 16f)) * (Mathf.Exp(-t * 2.5f) + 0.45f * Mathf.Exp(-e * e)); }
    }
}
