using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// O olho no meio do crânio da criatura (2026-12-25). A testa é lisa até <see cref="Wake"/>: a pele incha, a fenda se descola aos trancos,
    /// o globo aparece virado para dentro, desce, procura e trava em quem ele quer. Daí em diante acompanha o alvo com sacadas curtas.
    /// As pálpebras são formas da própria pele (Blender/stalker_eye.py); o globo é o shader RitualEye. Quem chama <see cref="Tick"/> é o NightmareRitual, depois do Animator.
    /// </summary>
    public sealed class StalkerEye : MonoBehaviour
    {
        [SerializeField] private SkinnedMeshRenderer skin;
        [Tooltip("Ossos: o centro do globo, a frente (a um raio de distância) e o alto.")] [SerializeField] private Transform centre; [SerializeField] private Transform front, top;
        [SerializeField] private Renderer ball; [SerializeField] private Light glow;
        [Tooltip("Quanto ele consegue virar, em graus.")] [SerializeField] private float reach = 38f;

        private static readonly string[] Names = { "Incha", "Cima50", "Cima100", "Baixo50", "Baixo100" }; private readonly int[] shape = { -1, -1, -1, -1, -1 };
        private static readonly int PupilId = Shader.PropertyToID("_Pupil"), PowerId = Shader.PropertyToID("_Power"), HighId = Shader.PropertyToID("_LidHigh"), LowId = Shader.PropertyToID("_LidLow"), XId = Shader.PropertyToID("_HeadX"), UId = Shader.PropertyToID("_HeadU"), NId = Shader.PropertyToID("_HeadN");
        private Material mat; private float age = -1f, glowPower, blinkAt, dartAt, pupil, pinch, power; private Vector2 gaze, jitter; private bool ready;

        /// <summary>Segundos (de verdade) desde que começou a abrir; negativo = testa lisa.</summary>
        public float Age => age;
        public bool Awake_ => age >= 0f;
        /// <summary>O instante em que ele acha o alvo e trava.</summary>
        public const float Lock = 1.62f;
        /// <summary>Quantos graus o alvo está fora do alcance do globo no último quadro (0 = ele olha mesmo para o alvo).</summary>
        public float Miss { get; private set; }
        public Transform Ball => ball.transform;
        /// <summary>Para onde a testa está virada.</summary>
        public Vector3 Facing => (front.position - centre.position).normalized; public Vector3 Centre => centre.position;

        private void Prepare()
        {
            if (ready) return; ready = true; mat = ball.material; if (glow != null) glowPower = glow.intensity; var m = skin.sharedMesh; for (int i = 0; i < m.blendShapeCount; i++) { string n = m.GetBlendShapeName(i); for (int k = 0; k < Names.Length; k++) if (n == Names[k] || n.EndsWith("." + Names[k])) shape[k] = i; }
            for (int k = 0; k < Names.Length; k++) if (shape[k] < 0) Debug.LogError("[Olho] falta a forma " + Names[k] + " na malha " + m.name);
        }
        private void OnDestroy() { if (mat != null) Destroy(mat); }

        /// <summary>Testa lisa, sem sinal nenhum do que há embaixo.</summary>
        public void Hide() { Prepare(); age = -1f; power = pinch = 0f; ball.enabled = false; if (glow != null) glow.enabled = false; Lids(0f, 0f, 0f); }
        public void Wake() { Prepare(); age = 0f; gaze = new Vector2(0f, 34f); jitter = Vector2.zero; pupil = 0.85f; blinkAt = 3.4f; dartAt = 2.3f; ball.enabled = true; }
        /// <summary>A pupila fecha de susto ou de esforço e volta.</summary>
        public void Pinch(float k = 1f) => pinch = Mathf.Max(pinch, k);

        private static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        private void Shape(int k, float v) { if (shape[k] >= 0) skin.SetBlendShapeWeight(shape[k], v * 100f); }
        private void Lids(float swell, float up, float low) { Shape(0, swell); Shape(1, up < 0.5f ? 2f * up : 2f - 2f * up); Shape(2, up < 0.5f ? 0f : 2f * up - 1f); Shape(3, low < 0.5f ? 2f * low : 2f - 2f * low); Shape(4, low < 0.5f ? 0f : 2f * low - 1f); }

        /// <summary>force: 0 só olha, 1 telecinese (a íris acende, a estática aparece no fundo da pupila).</summary>
        public void Tick(float dt, Vector3 target, float force)
        {
            if (age < 0f) { Lids(0f, 0f, 0f); return; } if (dt <= 0f) return; age += dt; float t = age; power = Mathf.MoveTowards(power, force, dt * (force > power ? 7f : 3.5f)); pinch = Mathf.MoveTowards(pinch, 0f, dt * 2.6f);
            Vector3 c = centre.position, n = front.position - c; float r = n.magnitude; n /= r; Vector3 u = top.position - c; u = (u - n * Vector3.Dot(u, n)).normalized; Vector3 x = Vector3.Cross(u, n);
            // para onde: virado para dentro, desce, erra para um lado, erra para o outro, acha
            Vector3 to = (target - c).normalized; float yaw = Mathf.Atan2(Vector3.Dot(to, x), Vector3.Dot(to, n)) * Mathf.Rad2Deg, pitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(to, u), -1f, 1f)) * Mathf.Rad2Deg; Vector2 aim = new Vector2(yaw, pitch); Miss = Mathf.Max(0f, aim.magnitude - reach); aim = Vector2.ClampMagnitude(aim, reach);
            Vector2 want = t < 1.06f ? new Vector2(3f * Mathf.Sin(t * 19f), 34f) : t < 1.26f ? new Vector2(-6f, -4f) : t < 1.44f ? new Vector2(27f, 6f) : t < Lock ? new Vector2(-24f, -12f) : aim + jitter; float fast = t < 1.06f ? 200f : t < Lock ? 420f : 520f;
            if (t > dartAt) { dartAt = t + Random.Range(0.35f, 1.3f); jitter = Random.insideUnitCircle * (1.5f - 0.7f * power); } gaze = Vector2.MoveTowards(gaze, want, dt * Mathf.Max(fast * Mathf.Clamp01((want - gaze).magnitude / 7f + 0.12f), 14f));
            // pálpebras: incha, descola um dedo, prende, arrebenta para o arregalado, assenta
            float swell = S(0f, 0.62f, t) * (1f - 0.10f * (0.5f + 0.5f * Mathf.Sin(t * 47f)) * (1f - S(0.45f, 0.60f, t))), open = 0.17f * S(0.62f, 0.72f, t) + 0.05f * Mathf.Sin(t * 61f) * S(0.62f, 0.72f, t) * (1f - S(0.92f, 0.98f, t)) + 0.86f * S(0.95f, 1.07f, t) - 0.27f * S(1.15f, 1.60f, t); open += (0.20f + 0.035f * Mathf.PerlinNoise(t * 21f, 3.1f)) * power + 0.12f * Mathf.Exp(-Mathf.Pow((t - Lock - 0.06f) * 7f, 2f));
            float shut = 0f; if (t > blinkAt) { float b = (t - blinkAt) / 0.17f; shut = b < 1f ? Mathf.Sin(b * Mathf.PI) : 0f; if (b >= 1f) blinkAt = t + (power > 0.5f ? 99f : Random.Range(2.2f, 5f)); } if (power > 0.5f) shut = 0f;
            float up = Mathf.Clamp((open + gaze.y * 0.0065f) * (1f - shut), 0f, 1.08f), low = Mathf.Clamp((open * 0.95f - gaze.y * 0.0075f) * (1f - shut * 0.8f), 0f, 1.08f); if (t < 0.6f) up = low = 0f; Lids(swell, up, low);
            // pupila: escancarada no escuro, um ponto quando acha
            float p = t < Lock ? 0.85f : Mathf.Lerp(0.16f, 0.36f, S(Lock + 0.35f, Lock + 1.6f, t)); p = Mathf.Lerp(p, 0.50f + 0.10f * Mathf.PerlinNoise(t * 5f, 8f), power) * (1f - 0.65f * pinch); pupil = Mathf.MoveTowards(pupil, p, dt * (p < pupil ? 6.5f : 1.8f));
            var b_ = ball.transform; b_.position = c - n * (r * (1f - Mathf.Clamp01(swell)) * 0.19f); b_.rotation = Quaternion.LookRotation(n, u) * Quaternion.Euler(-gaze.y, gaze.x, 0f); var ls = b_.parent.lossyScale; b_.localScale = new Vector3(r / ls.x, r / ls.y, r / ls.z) * Mathf.Lerp(0.86f, 0.985f, S(0.85f, 1f, swell));
            float live = 0.05f * S(1.0f, 1.3f, t) + 0.22f * Mathf.Exp(-Mathf.Pow((t - Lock) * 3.2f, 2f)); mat.SetFloat(PupilId, pupil); mat.SetFloat(PowerId, Mathf.Max(power, live)); mat.SetFloat(HighId, 0.646f * up); mat.SetFloat(LowId, -0.332f * low); mat.SetVector(XId, x); mat.SetVector(UId, u); mat.SetVector(NId, n);
            if (glow != null) { float g = Mathf.Max(power, live * 0.16f) * Mathf.Clamp01(up * 1.4f); glow.enabled = g > 0.02f; glow.transform.position = c + n * (r * 4.5f); glow.intensity = glowPower * g * (0.8f + 0.35f * Mathf.PerlinNoise(t * 17f, 1.7f)); }
        }
    }
}
