using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// O ELEVADOR DO PESADELO (2026-12-23): a cabine onde o Prólogo começa. Só a peça de cena — quem conduz é o
    /// <c>NightmareDirector</c> (NightmareDirector.Elevator.cs).
    /// <list type="bullet">
    /// <item><b>Descida:</b> portas fechadas; o poço corre por fora do visor (a textura do plano anda conforme <see cref="Speed"/>, 1
    /// repetição = 1 andar de 3 m), a claridade de cada andar sobe pela cabine e o LED conta os andares pela distância real.</item>
    /// <item><b>Destroços:</b> <see cref="SetWrecked"/> abre as portas (uma folha emperrada), pendura o difusor, espalha cacos e deixa a
    /// lâmpada falhando. É também o estado de quem começa o ato em qualquer beat depois deste.</item>
    /// </list>
    /// Montado por NightmareElevatorSetup. A cabine fica na camada de luz 3 durante a descida, para as luminárias do
    /// corredor (que não têm sombra no preenchimento) não a iluminarem através da parede.
    /// </summary>
    public sealed class NightmareElevator : MonoBehaviour
    {
        public const float FloorHeight = 3f;

        [Header("Peças")]
        [SerializeField] private Transform[] leaves;          // cabine +x, cabine -x, pavimento +x, pavimento -x (x local)
        [SerializeField] private Transform hangingLamp;
        [SerializeField] private GameObject debris;
        [SerializeField] private Renderer shaft;
        [SerializeField] private Renderer[] outer;            // batente e folhas do pavimento
        [SerializeField] private Renderer[] digits;           // seta, dezena, unidade
        [SerializeField] private Renderer[] glowing;          // difusores e tubos
        [SerializeField] private Light lamp;
        [SerializeField] private Light fill;
        [SerializeField] private Light passing;               // claridade do andar que passa
        [SerializeField] private ReflectionProbe probe;
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private Transform standPoint;
        [SerializeField] private float leafTravel = 0.53f;
        [SerializeField] private NightmareElevatorFallFx fx;
        [Tooltip("Quanto a névoa do corredor leva para tomar a cabine (s).")]
        [SerializeField] private float fogInDuration = 10f;

        [Header("Sons (2D)")]
        [SerializeField] private AudioClip rideLoop;
        [SerializeField] private AudioClip[] buzz;
        [SerializeField] private AudioClip lampDies;
        [SerializeField] private AudioClip floorPass;
        [SerializeField] private AudioClip lampFailLoop;

        private static readonly int StId = Shader.PropertyToID("_BaseMap_ST"), EmissionId = Shader.PropertyToID("_EmissionColor");
        private const int Minus = 10, Arrow = 11, Blank = 12;

        private Vector3[] leafHome;
        private Quaternion[] leafRot;
        private Vector3 lampHome;
        private Quaternion lampRot;
        private MaterialPropertyBlock block;
        private Color glowEmission, shaftEmission;
        private Vector4 shaftSt;
        private float lampIntensity, fillIntensity, passIntensity, travelled, startFloor = 12f, flickerClock;
        private Renderer[] all;
        private AudioSource rideA, rideB, sfx;
        private AudioSource lampVoice;
        private int lastFloor; private float nextSpit;
        private float fogIn = -1f;                            // 0..1: quanto a névoa já entrou; negativo = ainda não
        private static readonly int FogGateId = Shader.PropertyToID("_FogGate");
        private const float FogReach = 2.9f;                  // da parede do fundo até passar do espelho traseiro
        private bool ready;

        public NightmareElevatorFallFx Fx => fx;

        /// <summary>Velocidade de descida (m/s).</summary>
        public float Speed { get; set; }
        /// <summary>Quanto a lâmpada falha: 0 firme, 1 quase apagada.</summary>
        public float Flicker { get; set; }
        /// <summary>Volume e tom do som de descida.</summary>
        public float RideVolume { get; set; }
        public float RidePitch { get; set; } = 1f;
        public bool Riding { get; private set; }
        public Transform StandPoint => standPoint;
        public int Floor => Mathf.CeilToInt(startFloor - travelled / FloorHeight - 0.35f);

        private void Awake() => Prepare();

        private void Prepare()
        {
            if (ready) return;
            ready = true;
            block = new MaterialPropertyBlock();
            all = GetComponentsInChildren<Renderer>(true);
            leafHome = new Vector3[leaves.Length]; leafRot = new Quaternion[leaves.Length];
            for (int i = 0; i < leaves.Length; i++) { leafHome[i] = leaves[i].localPosition; leafRot[i] = leaves[i].localRotation; }
            lampHome = hangingLamp.localPosition; lampRot = hangingLamp.localRotation;
            glowEmission = glowing[0].sharedMaterial.GetColor(EmissionId);
            shaftEmission = shaft.sharedMaterial.GetColor(EmissionId);
            shaftSt = shaft.sharedMaterial.GetVector(StId);
            lampIntensity = lamp.intensity; fillIntensity = fill.intensity; passIntensity = passing.intensity;
            rideA = Source(); rideB = Source(); sfx = Source(); lampVoice = Source();
            fx.Prepare();
        }

        private AudioSource Source() { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0f; return s; }

        private void OnDisable() => Shader.SetGlobalVector(FogGateId, Vector4.zero);

        // --- estados -------------------------------------------------------

        /// <summary>Cabine inteira, portas fechadas, descendo a partir do andar <paramref name="fromFloor"/>.</summary>
        public void SetRiding(int fromFloor)
        {
            Prepare();
            Riding = true; crashed = false; startFloor = fromFloor; travelled = 0f; fogIn = -1f; lastFloor = fromFloor; Flicker = 0f; RideVolume = 0f; RidePitch = 1f;
            for (int i = 0; i < leaves.Length; i++) leaves[i].SetLocalPositionAndRotation(leafHome[i], leafRot[i]);
            hangingLamp.SetLocalPositionAndRotation(lampHome, lampRot);
            debris.SetActive(false); shaft.gameObject.SetActive(true); passing.enabled = true;
            SetLayers(4u, 5u); OuterShadows(false); fx.Riding();
            if (probe != null) probe.intensity = 1f;
            if (rideLoop != null) { rideA.clip = rideB.clip = rideLoop; rideA.time = 0f; rideA.Play(); }
        }

        /// <summary>Depois da batida: portas abertas para o corredor, cabine destruída.</summary>
        /// <param name="fogInside">true: a névoa já tomou a cabine (começo em outro beat); false: ela espera <see cref="LetFogIn"/>.</param>
        public void SetWrecked(bool fogInside = true)
        {
            Prepare();
            Riding = false; crashed = false; Speed = 0f; fogIn = fogInside ? 1f : -1f; nextSpit = 3f; Flicker = 0.55f; RideVolume = 0f;
            rideA.Stop(); rideB.Stop();
            // uma folha da cabine emperra no meio do caminho, torta; a do pavimento do mesmo lado quase abre
            float[] open = { 1f, 0.70f, 1f, 0.80f };
            for (int i = 0; i < leaves.Length; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                leaves[i].localPosition = leafHome[i] + new Vector3(side * leafTravel * open[i], 0f, 0f);
                leaves[i].localRotation = leafRot[i] * Quaternion.Euler(0f, 0f, i == 1 ? 1.6f : i == 3 ? -0.7f : 0f);
            }
            hangingLamp.localRotation = lampRot * Quaternion.Euler(64f, 0f, 5f);
            debris.SetActive(true); shaft.gameObject.SetActive(false); passing.enabled = false;
            SetLayers(6u, 7u); OuterShadows(true); fx.Emergency = true; fx.Wrecked();
            if (lampFailLoop != null && !lampVoice.isPlaying) { lampVoice.clip = lampFailLoop; lampVoice.loop = true; lampVoice.volume = 0f; lampVoice.Play(); }
            if (probe != null) probe.intensity = 0.3f;
            SetDigits(3);
        }

        public void BurstSparks(int count) { if (sparks != null) sparks.Emit(count); fx.Glow(count); }
        /// <summary>O primeiro golpe, com as portas ainda fechadas: folhas amassadas, difusor arrancado, cacos, luz morrendo.</summary>
        public void Impact()
        {
            crashed = true; Speed = 0f; RideVolume = 0f; Flicker = 0.93f;
            rideA.Stop(); rideB.Stop();
            travelled = (Mathf.Floor(travelled / FloorHeight) + 0.65f) * FloorHeight;   // parou no concreto: nenhum andar no visor
            leaves[0].localPosition = leafHome[0] + new Vector3(0.045f, -0.012f, 0.02f); leaves[0].localRotation = leafRot[0] * Quaternion.Euler(1.2f, 0f, -1.5f);
            leaves[1].localPosition = leafHome[1] + new Vector3(-0.025f, -0.006f, 0.01f); leaves[1].localRotation = leafRot[1] * Quaternion.Euler(0.6f, 0f, 1.1f);
            debris.SetActive(true); lampFall = 0f;
            BurstSparks(220); fx.Impact();
        }
        /// <summary>A cabine quica e assenta: segundo golpe, menor.</summary>
        public void Bounce() { Flicker = 0.98f; BurstSparks(80); fx.Bounce(); RaiseDust(); }
        private bool crashed; private float lampFall;

        /// <summary>A névoa rasteira do corredor passa a soleira e toma o piso da cabine.</summary>
        public void LetFogIn() { if (fogIn < 0f) fogIn = 0f; }

        // na descida, a luz do andar vem de fora: folha do pavimento e batente ficam atrás do plano do poço e não podem tapá-la
        private void OuterShadows(bool on)
        {
            foreach (var r in outer) if (r != null) r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        public void RaiseDust() { if (dust != null) dust.Play(); }

        private void SetLayers(uint renderers, uint lights)
        {
            foreach (var r in all) if (r != null) r.renderingLayerMask = renderers;
            foreach (var l in GetComponentsInChildren<Light>(true))
                if (l.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalLightData d)) d.renderingLayers = lights;
        }

        // --- quadro a quadro -----------------------------------------------

        private void Update()
        {
            if (!ready) return;
            float dt = Time.deltaTime;
            float level = LampLevel(dt);
            lamp.intensity = lampIntensity * level; fill.intensity = fillIntensity * level;
            block.Clear(); block.SetColor(EmissionId, glowEmission * Mathf.Max(level, 0.004f));
            foreach (var g in glowing) g.SetPropertyBlock(block);
            if (!Riding) { fx.Tick(Vector3.zero, 0f, false); FogAndWreck(dt, level); return; }
            Shader.SetGlobalVector(FogGateId, new Vector4(transform.position.z, 0f, 0.9f, 1f));

            travelled += Speed * dt;
            // o poço SOBE por fora do visor; em queda a repetição estica e vira risco
            float smear = Mathf.InverseLerp(8f, 26f, Speed), v = travelled / FloorHeight;
            var st = shaftSt; st.y = Mathf.Lerp(shaftSt.y, shaftSt.y * 0.45f, smear); st.w = -Mathf.Repeat(v, 1f);
            block.Clear(); block.SetVector(StId, st); block.SetColor(EmissionId, shaftEmission * Mathf.Lerp(1f, 1.8f, smear));
            shaft.SetPropertyBlock(block);

            // o visor do andar (0,95–1,85 m em cada 3 m) passando pelo da porta: a luz entra de baixo para cima e varre a cabine
            float h = Mathf.Repeat(v + 0.35f, 1f), through = Mathf.Pow(Mathf.Sin(h * Mathf.PI), 4f);
            passing.intensity = passIntensity * through * Mathf.Lerp(1f, 1.7f, smear); passing.enabled = through > 0.01f;
            var p = new Vector3(0f, Mathf.Lerp(-0.5f, 3.3f, h), 0.55f);
            passing.transform.localPosition = p; passing.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 1.3f, -0.9f) - p);
            fx.Tick(p, through, true);
            Rattle();

            int floor = Floor;
            if (floor != lastFloor) { if (Speed < 4f && floorPass != null) sfx.PlayOneShot(floorPass, 1f); lastFloor = floor; }
            // no fim da queda o visor enlouquece
            if (fx.Fall > 0.6f && Random.value < 0.35f) for (int i = 0; i < 3; i++) Cell(digits[i], Random.Range(0, 13)); else SetDigits(floor);
            RideAudio();
            // a lâmpada falhando também se ouve na descida
            if (lampFailLoop != null)
            {
                if (!lampVoice.isPlaying) { lampVoice.clip = lampFailLoop; lampVoice.loop = true; lampVoice.Play(); }
                lampVoice.volume = Mathf.MoveTowards(lampVoice.volume, Flicker > 0.05f && !crashed ? 0.6f * level : 0f, dt * 8f);
            }
        }

        // as folhas chacoalham e abrem uma fresta; o difusor solta de um lado
        private void Rattle()
        {
            if (crashed)
            {   // o difusor despenca de um lado e balança
                lampFall += Time.deltaTime;
                float a = Mathf.Min(1f, lampFall / 0.16f);
                hangingLamp.localRotation = lampRot * Quaternion.Euler(64f * a * a + 16f * Mathf.Exp(-lampFall * 2.5f) * Mathf.Sin(lampFall * 11f), 0f, 5f * a);
                return;
            }
            float f = fx.Fall;
            if (f <= 0f) return;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f, n = Mathf.PerlinNoise(Time.time * 23f, i * 9f), m = Mathf.PerlinNoise(Time.time * 19f, 4f + i * 9f) - 0.5f;
                leaves[i].localPosition = leafHome[i] + new Vector3(side * 0.012f * n * f, 0.004f * m * f, 0.006f * m * f);
                leaves[i].localRotation = leafRot[i] * Quaternion.Euler(0f, 0f, 0.5f * m * f);
            }
            float drop = Mathf.SmoothStep(0f, 1f, (f - 0.35f) / 0.2f);
            hangingLamp.localRotation = lampRot * Quaternion.Euler(drop * (9f + 7f * Mathf.Sin(Time.time * 21f)), 0f, drop * 2f);
        }

        private void FogAndWreck(float dt, float level)
        {
            if (fogIn >= 0f && fogIn < 1f) fogIn = Mathf.Min(1f, fogIn + dt / fogInDuration);
            // corre no começo e se acomoda no fundo
            float reach = fogIn < 0f ? 0f : FogReach * (1f - (1f - fogIn) * (1f - fogIn));
            Shader.SetGlobalVector(FogGateId, new Vector4(transform.position.z, reach, 0.9f, 1f));
            float near = 0f;
            var cam = Camera.main;
            if (cam != null) near = Mathf.InverseLerp(9f, 1.5f, Vector3.Distance(cam.transform.position, lamp.transform.position));
            lampVoice.volume = Flicker < 1f ? 0.55f * near * (0.35f + 0.65f * level) : 0f;
            if (Flicker < 1f && Time.time > nextSpit) { nextSpit = Time.time + Random.Range(2.2f, 5.5f); if (near > 0f) BurstSparks(Random.Range(5, 16)); }
        }

        private float LampLevel(float dt)
        {
            if (Flicker <= 0.001f) return 1f;
            flickerClock += dt;
            float n = Mathf.PerlinNoise(flickerClock * 9f, 0.37f), fast = Mathf.PerlinNoise(flickerClock * 31f, 4.1f);
            bool wasOn = last > 0.3f;
            last = n < Flicker * 0.85f ? 0.03f : Mathf.Lerp(1f, 0.55f + 0.45f * fast, Flicker);
            if (lampFailLoop == null && !wasOn && last > 0.3f && buzz != null && buzz.Length > 0) sfx.PlayOneShot(buzz[Random.Range(0, buzz.Length)], 0.22f);
            return last;
        }
        private float last = 1f;

        private void SetDigits(int floor)
        {
            if (digits == null || digits.Length < 3) return;
            int a = Mathf.Abs(floor);
            Cell(digits[0], floor < 0 ? Minus : Riding ? Arrow : Blank);
            Cell(digits[1], a >= 10 ? a / 10 % 10 : Blank);
            Cell(digits[2], a % 10);
        }

        private MaterialPropertyBlock cellBlock;
        private void Cell(Renderer r, int i)
        {
            cellBlock ??= new MaterialPropertyBlock();
            cellBlock.SetVector(StId, new Vector4(0.25f, 0.25f, i % 4 * 0.25f, (3 - i / 4) * 0.25f));
            r.SetPropertyBlock(cellBlock);
        }

        // duas vozes cruzadas: o clipe tem 6,8 s e a emenda de um loop seco se ouve
        private void RideAudio()
        {
            if (rideLoop == null) return;
            const float fade = 1.1f;
            var (cur, next) = rideB.isPlaying && (!rideA.isPlaying || rideB.time < rideA.time) ? (rideB, rideA) : (rideA, rideB);
            if (cur.isPlaying && cur.time > rideLoop.length - fade && !next.isPlaying) { next.time = 0.05f; next.Play(); }
            foreach (var s in new[] { rideA, rideB })
            {
                float env = Mathf.Clamp01(Mathf.Min(s.time / fade + (s == rideA && travelled < 2f ? 1f : 0f), (rideLoop.length - s.time) / fade));
                s.volume = RideVolume * Mathf.Sin(env * Mathf.PI * 0.5f); s.pitch = RidePitch;
            }
        }

        /// <summary>A lâmpada desiste de vez (quando ela já se afastou da cabine).</summary>
        public void KillLamp()
        {
            Flicker = 1.3f;   // acima de 1: o ruído nunca passa do corte e a luz não volta
            if (lampDies != null) AudioSource.PlayClipAtPoint(lampDies, lamp.transform.position, 0.7f);
        }
    }
}
