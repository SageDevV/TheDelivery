using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// INCÊNDIO MULTICAMADA DA CAMIONETE CAPOTADA DO KILLER (Ato 7):
    /// <list type="bullet">
    /// <item>Controla os sistemas de partículas de chamas, núcleo quente, fumaça preta oleosa e faíscas.</item>
    /// <item>Três luzes dinâmicas (<see cref="mainFireLight"/> com sombras macias + <see cref="groundFillLight"/> no asfalto
    /// molhado + <see cref="cabInteriorLight"/> revelando o interior vazio da cabine quando a porta empenada cede).</item>
    /// <item>Roda traseira girando em desaceleração realista no ar após o capotamento + farol rachado em curto.</item>
    /// <item>Áudio 3D em loop do fogo (<c>Act7_CarFire_RoarLoop</c> + camada de crepitação) e chiado de radiador/metal quente.</item>
    /// </list>
    /// </summary>
    public sealed class Act7VehicleFireFX : MonoBehaviour
    {
        [Header("Partículas do incêndio")]
        [SerializeField] private ParticleSystem[] fireParticles;

        [Header("Luzes das chamas")]
        [SerializeField] private Light mainFireLight;
        [SerializeField] private Light groundFillLight;
        [Tooltip("Luz quente discreta dentro da cabine capotada para silhuetar o banco vazio quando a porta abre.")]
        [SerializeField] private Light cabInteriorLight;
        [SerializeField] private float mainBaseIntensity = 38f;
        [SerializeField] private float groundBaseIntensity = 16f;
        [SerializeField] private float cabBaseIntensity = 6.5f;
        [Range(0f, 1f)] [SerializeField] private float flickerAmount = 0.44f;
        [SerializeField] private float flickerSpeed = 7.2f;
        [SerializeField] private float positionJitter = 0.13f;

        [Header("Detalhes vivos dos destroços")]
        [Tooltip("Roda traseira que continua girando devagar no ar logo após o capotamento.")]
        [SerializeField] private Transform spinningWheel;
        [SerializeField] private Vector3 wheelSpinAxis = Vector3.right;
        [SerializeField] private float initialWheelSpeed = 165f;
        [SerializeField] private float wheelDeceleration = 5.2f;
        [Tooltip("Farol rachado da camionete ainda aceso/piscando junto ao asfalto.")]
        [SerializeField] private Light crackedHeadlight;
        [SerializeField] private Renderer emberBedRenderer;

        [Header("Fogo no asfalto (poça de combustível)")]
        [Tooltip("Âncora das chamas/brasas da poça. Filha da camionete, mas a cada quadro é assentada no CHÃO " +
                 "(só o rumo da camionete): com ela capotada, a posição local ficava ~1,3 m acima do asfalto.")]
        [SerializeField] private Transform groundFireAnchor;
        [Tooltip("Ponto (espaço local da camionete) sobre o qual a poça fica.")]
        [SerializeField] private Vector3 groundFireLocalPoint = new Vector3(0f, 0f, 1.10f);
        [SerializeField] private float groundFireLift = 0.03f;

        [Header("Áudio 3D (100% clipes reais — zero sintetizador)")]
        [SerializeField] private AudioClip fireRoarClip;
        [SerializeField] private AudioClip fireCrackleLayerClip;
        [SerializeField] private AudioClip steamHissClip;
        [Range(0f, 1f)] [SerializeField] private float fireRoarVolume = 0.74f;
        [Range(0f, 1f)] [SerializeField] private float crackleVolume = 0.30f;
        [Range(0f, 1f)] [SerializeField] private float steamHissVolume = 0.34f;

        public bool IsBurning { get; private set; }

        private AudioSource roarSource;
        private AudioSource crackleSource;
        private AudioSource steamSource;

        private Vector3 mainLightHome;
        private Vector3 fillLightHome;
        private float seed;
        private float lick;
        private float nextLick;
        private float wheelSpeed;
        private float crackedBaseIntensity;
        private MaterialPropertyBlock emberProps;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            seed = Random.Range(1f, 97f);
            if (mainFireLight != null) mainLightHome = mainFireLight.transform.localPosition;
            if (groundFillLight != null) fillLightHome = groundFillLight.transform.localPosition;
            if (crackedHeadlight != null) crackedBaseIntensity = crackedHeadlight.intensity;
            emberProps = new MaterialPropertyBlock();

            roarSource = Make3DSource("FireRoarAudio", 3.0f, 42f);
            crackleSource = Make3DSource("FireCrackleAudio", 2.2f, 28f);
            steamSource = Make3DSource("SteamHissAudio", 1.8f, 22f);

            SetBurning(false, immediate: true);
        }

        private AudioSource Make3DSource(string n, float minDist, float maxDist)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            return src;
        }

        /// <summary>Liga ou desliga o incêndio, as luzes, os sons 3D e o giro residual da roda.</summary>
        public void SetBurning(bool burning, bool immediate = false, bool resetWheelSpin = true)
        {
            IsBurning = burning;
            if (burning && resetWheelSpin)
                wheelSpeed = initialWheelSpeed;
            else if (!burning)
                wheelSpeed = 0f;

            if (fireParticles != null)
            {
                foreach (var ps in fireParticles)
                {
                    if (ps == null) continue;
                    if (burning)
                    {
                        ps.gameObject.SetActive(true);
                        if (immediate)
                        {
                            ps.Clear(true);
                            ps.Simulate(3.2f, true, true);
                        }
                        if (!ps.isPlaying) ps.Play(true);
                    }
                    else
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        ps.gameObject.SetActive(false);
                    }
                }
            }

            if (mainFireLight != null)
            {
                mainFireLight.enabled = burning;
                if (burning) mainFireLight.intensity = mainBaseIntensity;
            }
            if (groundFillLight != null)
            {
                groundFillLight.enabled = burning;
                if (burning) groundFillLight.intensity = groundBaseIntensity;
            }
            if (cabInteriorLight != null)
            {
                cabInteriorLight.enabled = burning;
                if (burning) cabInteriorLight.intensity = cabBaseIntensity;
            }
            if (crackedHeadlight != null)
            {
                crackedHeadlight.enabled = burning;
                if (burning) crackedHeadlight.intensity = crackedBaseIntensity;
            }
            if (emberBedRenderer != null)
                emberBedRenderer.gameObject.SetActive(burning);

            ToggleLoop(roarSource, fireRoarClip, burning, fireRoarVolume);
            bool playCrackle = burning && fireCrackleLayerClip != null && fireCrackleLayerClip != fireRoarClip;
            ToggleLoop(crackleSource, fireCrackleLayerClip, playCrackle, crackleVolume);
            ToggleLoop(steamSource, steamHissClip, burning, steamHissVolume);
        }

        private static void ToggleLoop(AudioSource src, AudioClip clip, bool on, float vol)
        {
            if (src == null) return;
            if (!on || clip == null)
            {
                if (src.isPlaying) src.Stop();
                return;
            }
            if (src.clip != clip) src.clip = clip;
            src.volume = vol;
            if (!src.isPlaying)
            {
                src.time = Random.Range(0f, Mathf.Max(0f, clip.length - 0.25f));
                src.Play();
            }
        }

        private readonly RaycastHit[] groundHits = new RaycastHit[12];

        private void LateUpdate()
        {
            if (!IsBurning || groundFireAnchor == null) return;
            Transform truck = groundFireAnchor.parent;
            if (truck == null) return;
            Vector3 p = truck.TransformPoint(groundFireLocalPoint);
            float gy = 0f, best = float.MinValue;
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 0.5f, p.z), Vector3.down, groundHits, 8f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = groundHits[i];
                if (h.collider.transform.IsChildOf(truck) || h.normal.y < 0.6f) continue;
                if (h.point.y > best) { best = h.point.y; gy = h.point.y; }
            }
            groundFireAnchor.position = new Vector3(p.x, gy + groundFireLift, p.z);
            Vector3 fwd = Vector3.ProjectOnPlane(truck.forward, Vector3.up);
            if (fwd.sqrMagnitude > 1e-4f) groundFireAnchor.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
        }

        private void Update()
        {
            if (!IsBurning)
                return;

            float dt = Time.deltaTime;
            float t = Time.time * flickerSpeed + seed;
            float n = Mathf.PerlinNoise(t, seed) * 0.62f + Mathf.PerlinNoise(t * 2.8f, seed + 11.3f) * 0.38f;

            if (Time.time >= nextLick)
            {
                lick = Random.Range(0.24f, 0.62f);
                nextLick = Time.time + Random.Range(0.28f, 1.55f);
            }
            lick = Mathf.MoveTowards(lick, 0f, dt * 2.5f);

            float k = Mathf.Max(0.32f, 1f - flickerAmount + flickerAmount * 2f * n + lick);
            // Tons quentes de incêndio automotivo (laranja-avermelhado profundo até âmbar — nunca verde-amarelado)
            Color flameCol = Color.Lerp(new Color(1f, 0.26f, 0.05f), new Color(1f, 0.56f, 0.16f), n);

            if (mainFireLight != null)
            {
                mainFireLight.intensity = mainBaseIntensity * k;
                mainFireLight.color = flameCol;
                mainFireLight.transform.localPosition = mainLightHome + new Vector3(
                    (Mathf.PerlinNoise(t * 0.85f, seed + 3.1f) - 0.5f) * 2f * positionJitter,
                    (n - 0.5f) * 2f * positionJitter,
                    (Mathf.PerlinNoise(seed + 5.7f, t * 0.85f) - 0.5f) * 2f * positionJitter);
            }

            if (groundFillLight != null)
            {
                groundFillLight.intensity = groundBaseIntensity * (0.72f + 0.45f * n + 0.52f * lick);
                groundFillLight.color = Color.Lerp(new Color(1f, 0.22f, 0.04f), new Color(1f, 0.46f, 0.12f), n);
                groundFillLight.transform.localPosition = fillLightHome + new Vector3(
                    (Mathf.PerlinNoise(t * 0.65f, seed + 19f) - 0.5f) * positionJitter,
                    0f,
                    (Mathf.PerlinNoise(seed + 23f, t * 0.65f) - 0.5f) * positionJitter);
            }

            if (cabInteriorLight != null)
            {
                float cabN = Mathf.PerlinNoise(t * 1.15f, seed + 31.7f);
                cabInteriorLight.intensity = cabBaseIntensity * (0.65f + 0.55f * cabN + 0.35f * lick);
                cabInteriorLight.color = Color.Lerp(new Color(1f, 0.30f, 0.07f), new Color(1f, 0.54f, 0.18f), cabN);
            }

            if (emberBedRenderer != null && emberBedRenderer.gameObject.activeSelf)
            {
                emberBedRenderer.GetPropertyBlock(emberProps);
                float glow = 1.4f + 1.1f * n + 0.8f * lick;
                emberProps.SetColor(EmissionColorId, new Color(1f, 0.24f, 0.04f) * glow);
                emberBedRenderer.SetPropertyBlock(emberProps);
            }

            if (crackedHeadlight != null && crackedHeadlight.enabled)
            {
                float sparkNoise = Mathf.PerlinNoise(Time.time * 19f, seed + 41f);
                float shortCircuit = sparkNoise > 0.26f ? 1f : (sparkNoise > 0.14f ? 0.35f : 0.06f);
                crackedHeadlight.intensity = crackedBaseIntensity * shortCircuit;
            }

            if (spinningWheel != null && wheelSpeed > 0.15f)
            {
                spinningWheel.Rotate(wheelSpinAxis, wheelSpeed * dt, Space.Self);
                wheelSpeed = Mathf.MoveTowards(wheelSpeed, 0f, wheelDeceleration * dt);
            }
        }
    }
}
