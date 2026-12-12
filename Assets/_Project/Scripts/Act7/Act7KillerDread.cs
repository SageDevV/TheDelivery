using System.Collections.Generic;
using TheDelivery.AI;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — a PRESENÇA do Lenin carbonizado (2026-12-11). Ele não é só um corpo andando: o escuro anda com ele.
    ///   • As luzes da rua/pátio num raio de ~11 m falham, gaguejam e quase apagam quando ele passa (voltam depois).
    ///   • A chama do isqueiro da Clear se encolhe e engasga (Act7Lighter lê <see cref="Level"/>).
    ///   • A imagem fecha: vinheta preta, exposição cai, cor some (volume global próprio, abaixo do da concussão).
    ///   • O corpo ainda fumega: fumaça preta subindo do tronco, brasas fracas nas rachaduras e uma névoa escura
    ///     rasteira em volta dos pés — a silhueta se dissolve no breu.
    /// O nível sobe com a proximidade, com a perseguição e quando ela consegue vê-lo; desce devagar (o medo demora a passar).
    /// </summary>
    public sealed class Act7KillerDread : MonoBehaviour
    {
        /// <summary>Medo atual (0..1), lido por outros efeitos (isqueiro).</summary>
        public static float Level { get; private set; }

        [SerializeField] private AntagonistAI ai;
        [SerializeField] private Animator body;
        [SerializeField] private Material smokeMat;
        [SerializeField] private Material emberMat;

        [Header("Som (ElevenLabs)")]
        [Tooltip("Drone grave em loop: sobe com o medo (Level).")]
        [SerializeField] private AudioClip droneClip;
        [Tooltip("Crepitar de brasa em loop, 3D no peito dele.")]
        [SerializeField] private AudioClip crackleClip;
        [SerializeField] private float droneMax = 0.85f;
        [SerializeField] private float crackleMax = 0.6f;

        [Header("Alcance")]
        [SerializeField] private float dreadFar = 24f;
        [SerializeField] private float dreadNear = 3.5f;
        [SerializeField] private float lightRadius = 11f;
        [SerializeField] private float lightKillRadius = 3.8f;

        [Header("Tela")]
        [SerializeField] private float maxVignette = 0.42f;
        [SerializeField] private float minExposure = -0.9f;
        [SerializeField] private float minSaturation = -55f;

        /// <summary>Na entrada iluminada da Delegacia ele recua: lá a luz vence, nada é apagado.</summary>
        public bool Suppressed { get => suppressed || hardOff; set => suppressed = value; }
        private bool suppressed;

        /// <summary>Cutscene da Delegacia (2026-12-11): sem filtro de ruído, vinheta, luzes morrendo nem drone/crepitar,
        /// mesmo com ele visível. Ligar zera o medo na hora (sem a descida lenta).</summary>
        public bool HardOff
        {
            get => hardOff;
            set
            {
                hardOff = value;
                if (!value) return;
                level = 0f; Level = 0f;
                if (volume != null) volume.weight = 0f;
                if (drone != null) { drone.volume = 0f; if (drone.isPlaying) drone.Stop(); }
                if (crackle != null) { crackle.volume = 0f; if (crackle.isPlaying) crackle.Stop(); }
            }
        }
        private bool hardOff;

        private sealed class Dimmed { public Light light; public float baseIntensity; public float seed; }

        private readonly List<Light> candidates = new List<Light>();
        private readonly Dictionary<Light, Dimmed> dimmed = new Dictionary<Light, Dimmed>();
        private readonly List<Light> releaseBuf = new List<Light>();
        private Transform playerCam;
        private Transform playerRoot;
        private Transform chest;
        private Volume volume;
        private VolumeProfile profile;
        private Vignette vignette;
        private ColorAdjustments color;
        private FilmGrain grain;
        private Light emberGlow;
        private AudioSource drone, crackle;
        private float level, scanTimer, seed;
        private int obstacleMask;

        private void Awake()
        {
            if (ai == null) ai = GetComponent<AntagonistAI>();
            if (body == null) body = GetComponentInChildren<Animator>(true);
            seed = Random.value * 100f;
            obstacleMask = (1 << 0);
            int ext = LayerMask.NameToLayer("Exterior"); if (ext >= 0) obstacleMask |= 1 << ext;
            int gen = LayerMask.NameToLayer("GeneralObjects"); if (gen >= 0) obstacleMask |= 1 << gen;
            BuildBodyFX();
            BuildAudio();
        }

        private void OnEnable() => scanTimer = 0f;

        private void OnDisable()
        {
            RestoreAll();
            level = 0f; Level = 0f;
            if (volume != null) volume.weight = 0f;
        }

        private void OnDestroy()
        {
            if (profile != null) Destroy(profile);
            if (volume != null) Destroy(volume.gameObject);
        }

        // ------------------------------------------------------------------ medo

        private void Update()
        {
            if (playerCam == null) FindPlayerCamera();
            float target = 0f;
            if (playerCam != null && !Suppressed)
            {
                Vector3 me = transform.position + Vector3.up * 1.3f;
                float d = Vector3.Distance(playerCam.position, me);
                float prox = 1f - Mathf.Clamp01((d - dreadNear) / (dreadFar - dreadNear));
                prox = prox * prox * (3f - 2f * prox);
                target = prox * 0.72f;
                var st = ai != null ? ai.CurrentState : AntagonistAI.AIState.Patrol;
                if (st == AntagonistAI.AIState.Chase || st == AntagonistAI.AIState.Attack) target += 0.30f + 0.25f * prox;
                else if (st == AntagonistAI.AIState.Search || st == AntagonistAI.AIState.Suspicious) target += 0.10f * prox;
                // ela está olhando para ele e nada no meio: o golpe é maior
                Vector3 to = me - playerCam.position;
                if (d < dreadFar && Vector3.Dot(playerCam.forward, to.normalized) > 0.55f &&
                    !Physics.Raycast(playerCam.position, to.normalized, d - 0.6f, obstacleMask, QueryTriggerInteraction.Ignore))
                    target += 0.22f * prox;
                var hiding = PlayerHiding.Instance;
                if (hiding != null && hiding.IsHidden) target *= 0.85f;   // escondida o pavor fica, só abafa um pouco
                target = Mathf.Clamp01(target);
            }
            // sobe rápido, desce devagar
            float rate = target > level ? 1.6f : 0.28f;
            level = Mathf.MoveTowards(level, target, rate * Time.deltaTime);
            Level = level;

            ApplyScreen();
            ApplyLights();
            ApplyEmberGlow();
            ApplyAudio();
        }

        private void FindPlayerCamera()
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerRoot = pc.transform;
            Camera cam = pc != null ? pc.GetComponentInChildren<Camera>() : null;
            if (cam == null) cam = Camera.main;
            if (cam != null) playerCam = cam.transform;
        }

        // ------------------------------------------------------------------ tela

        private void ApplyScreen()
        {
            if (volume == null)
            {
                if (level <= 0.001f) return;
                var go = new GameObject("Act7KillerDreadVolume");
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 18f;   // abaixo da concussão (20): o choque da batida manda
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "Act7KillerDread (Runtime)";
                vignette = profile.Add<Vignette>(true);
                vignette.color.Override(new Color(0.02f, 0.0f, 0.0f));
                vignette.smoothness.Override(0.75f);
                vignette.intensity.Override(maxVignette);
                color = profile.Add<ColorAdjustments>(true);
                color.postExposure.Override(minExposure);
                color.saturation.Override(minSaturation);
                color.colorFilter.Override(new Color(0.86f, 0.88f, 0.94f));
                grain = profile.Add<FilmGrain>(true);
                grain.type.Override(FilmGrainLookup.Medium3);
                grain.intensity.Override(0.55f);
                grain.response.Override(0.6f);
                volume.profile = profile;
            }
            // pulso lento, como pressão nos ouvidos
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 1.7f) * level;
            volume.weight = Mathf.Clamp01(level * pulse);
        }

        // ------------------------------------------------------------------ luzes que morrem

        private void ApplyLights()
        {
            scanTimer -= Time.deltaTime;
            if (scanTimer <= 0f) { scanTimer = 2.5f; RefreshCandidates(); }

            Vector3 me = transform.position;
            float r2 = lightRadius * lightRadius;
            float active = Suppressed ? 0f : 1f;
            for (int i = 0; i < candidates.Count; i++)
            {
                var l = candidates[i];
                if (l == null) continue;
                Vector3 lp = l.transform.position;
                float dx = lp.x - me.x, dz = lp.z - me.z;
                float h2 = dx * dx + dz * dz;
                bool inRange = active > 0f && h2 < r2;
                dimmed.TryGetValue(l, out var dm);
                if (!inRange && dm == null) continue;
                if (dm == null)
                {
                    dm = new Dimmed { light = l, baseIntensity = l.intensity, seed = Random.value * 50f };
                    dimmed.Add(l, dm);
                }
                float h = Mathf.Sqrt(h2);
                float k = inRange ? 1f - Mathf.Clamp01((h - lightKillRadius) / (lightRadius - lightKillRadius)) : 0f;
                float mult;
                if (k <= 0.001f) mult = 1f;
                else
                {
                    // gagueja: quedas curtas e irregulares; perto dele, quase apagada
                    float t = Time.time;
                    float n = Mathf.PerlinNoise(dm.seed + t * 7.5f, dm.seed);
                    float stutter = n > 0.62f ? 0.05f : (n < 0.18f ? 1.0f : 0.55f);
                    mult = Mathf.Lerp(1f, Mathf.Lerp(stutter, 0.04f, k * k), Mathf.Clamp01(k * 1.4f));
                }
                l.intensity = dm.baseIntensity * mult;
            }
            // devolve quem saiu do alcance e já voltou ao normal
            releaseBuf.Clear();
            foreach (var kv in dimmed)
            {
                var l = kv.Key;
                if (l == null) { releaseBuf.Add(l); continue; }
                Vector3 lp = l.transform.position;
                float dx = lp.x - me.x, dz = lp.z - me.z;
                if (Suppressed || dx * dx + dz * dz >= r2) { l.intensity = kv.Value.baseIntensity; releaseBuf.Add(l); }
            }
            foreach (var l in releaseBuf) dimmed.Remove(l);
        }

        private void RefreshCandidates()
        {
            candidates.Clear();
            var all = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Vector3 me = transform.position;
            float scan = (lightRadius + 40f) * (lightRadius + 40f);
            foreach (var l in all)
            {
                if (l == null || !l.enabled) continue;
                if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                if (l.transform.IsChildOf(transform)) continue;                       // a própria brasa
                if (playerCam != null && l.transform.IsChildOf(playerCam)) continue;          // isqueiro (na câmera)
                if (playerRoot != null && l.transform.IsChildOf(playerRoot)) continue;        // luzes do corpo dela
                Vector3 d = l.transform.position - me;
                if (d.x * d.x + d.z * d.z > scan) continue;
                if (AnimatedByScript(l)) continue;                                    // giroflex, piscas: têm dono
                candidates.Add(l);
            }
        }

        private static bool AnimatedByScript(Light l)
        {
            foreach (var mb in l.GetComponents<MonoBehaviour>())
                if (mb != null && !(mb is UniversalAdditionalLightData)) return true;
            if (l.transform.parent != null)
                foreach (var mb in l.transform.parent.GetComponents<MonoBehaviour>())
                    if (mb != null && mb.GetType().Name.Contains("Light")) return true;
            return false;
        }

        private void RestoreAll()
        {
            foreach (var kv in dimmed)
                if (kv.Key != null) kv.Key.intensity = kv.Value.baseIntensity;
            dimmed.Clear();
        }

        // ------------------------------------------------------------------ corpo que fumega

        private void BuildBodyFX()
        {
            chest = body != null && body.isHuman ? (body.GetBoneTransform(HumanBodyBones.Chest) ?? body.GetBoneTransform(HumanBodyBones.Spine)) : null;
            Transform hips = body != null && body.isHuman ? body.GetBoneTransform(HumanBodyBones.Hips) : null;
            var fx = new GameObject("PresencaSombria").transform;
            fx.SetParent(transform, false);

            if (smokeMat != null)
            {
                // fumaça preta subindo do tronco (fica para trás quando ele anda: rastro)
                MakePS("FumacaCorpo", chest, new Vector3(0f, 1.3f, 0f), fx, smokeMat, 9f, new Vector2(2.2f, 3.4f), new Vector2(0.18f, 0.45f),
                       new Vector2(0.35f, 0.75f), new Color(0.05f, 0.045f, 0.045f, 0.62f), new Color(0.10f, 0.09f, 0.085f, 0.45f), -0.05f, 0.30f, 1.9f);
                // névoa escura rasteira em volta dos pés
                MakePS("NevoaPes", null, new Vector3(0f, 0.15f, 0f), fx, smokeMat, 5f, new Vector2(3.0f, 4.2f), new Vector2(0.05f, 0.18f),
                       new Vector2(1.1f, 1.9f), new Color(0.02f, 0.02f, 0.025f, 0.38f), new Color(0.05f, 0.05f, 0.055f, 0.30f), 0.0f, 0.55f, 2.6f, flat: true);
            }
            if (emberMat != null)
            {
                MakePS("BrasasRachaduras", chest, new Vector3(0f, 1.25f, 0f), fx, emberMat, 16f, new Vector2(0.5f, 1.2f), new Vector2(0.1f, 0.5f),
                       new Vector2(0.02f, 0.05f), new Color(1f, 0.38f, 0.08f), new Color(0.85f, 0.18f, 0.04f), -0.12f, 0.24f, 1f);
                if (hips != null)
                    MakePS("BrasasQuadril", hips, Vector3.zero, fx, emberMat, 4f, new Vector2(0.4f, 0.9f), new Vector2(0.05f, 0.3f),
                           new Vector2(0.01f, 0.025f), new Color(1f, 0.32f, 0.06f), new Color(0.8f, 0.15f, 0.03f), -0.1f, 0.2f, 1f);
            }
            // brasa no peito: um vermelho surdo que respira — no breu, é a primeira coisa que se vê dele
            var g = new GameObject("BrasaPeito");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0f, 1.35f, 0.45f);
            emberGlow = g.AddComponent<Light>();
            emberGlow.type = LightType.Point; emberGlow.color = new Color(1f, 0.25f, 0.06f);
            emberGlow.range = 3.2f; emberGlow.intensity = 1.0f; emberGlow.shadows = LightShadows.None;   // alcança o próprio corpo e o chão: no breu, um vulto avermelhado que se aproxima
        }

        // ------------------------------------------------------------------ som

        private void BuildAudio()
        {
            if (droneClip != null)
            {
                // meio 2D: dá para sentir de onde vem, mas ocupa a cabeça dela quando ele está perto
                drone = gameObject.AddComponent<AudioSource>();
                drone.clip = droneClip; drone.loop = true; drone.playOnAwake = false; drone.volume = 0f;
                drone.spatialBlend = 0.35f; drone.rolloffMode = AudioRolloffMode.Linear; drone.minDistance = 4f; drone.maxDistance = 40f;
                drone.dopplerLevel = 0f; drone.priority = 40;
            }
            if (crackleClip != null)
            {
                var g = new GameObject("CrepitarBrasa");
                g.transform.SetParent(chest != null ? chest : transform, false);
                if (chest == null) g.transform.localPosition = new Vector3(0f, 1.3f, 0f);
                crackle = g.AddComponent<AudioSource>();
                crackle.clip = crackleClip; crackle.loop = true; crackle.playOnAwake = false; crackle.volume = 0f;
                crackle.spatialBlend = 1f; crackle.rolloffMode = AudioRolloffMode.Linear; crackle.minDistance = 1.2f; crackle.maxDistance = 11f;
                crackle.dopplerLevel = 0f; crackle.priority = 60;
            }
        }

        private void ApplyAudio()
        {
            float dt = Time.deltaTime;
            if (drone != null)
            {
                // curva: quase nada longe, cresce rápido nos últimos metros
                float target = Suppressed ? 0f : droneMax * Mathf.Pow(level, 1.25f);
                drone.volume = Mathf.MoveTowards(drone.volume, target, dt * (Suppressed ? 0.8f : 0.6f));
                drone.pitch = 1f - 0.08f * level;   // mais grave quando ele está em cima dela
                Toggle(drone);
            }
            if (crackle != null)
            {
                float target = Suppressed ? 0f : crackleMax * (0.6f + 0.4f * level);
                crackle.volume = Mathf.MoveTowards(crackle.volume, target, dt * 1.5f);
                Toggle(crackle);
            }
        }

        private static void Toggle(AudioSource s)
        {
            if (s.volume > 0.001f) { if (!s.isPlaying) { s.time = Random.value * s.clip.length * 0.9f; s.Play(); } }
            else if (s.isPlaying) s.Stop();
        }

        private void ApplyEmberGlow()
        {
            if (emberGlow == null) return;
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.15f + seed);
            float n = Mathf.PerlinNoise(seed, Time.time * 3f);
            emberGlow.intensity = 0.55f + 1.6f * breath * (0.7f + 0.6f * n);
        }

        private static void MakePS(string name, Transform bone, Vector3 fallbackLocal, Transform fallbackParent, Material mat, float rate,
                                   Vector2 life, Vector2 speed, Vector2 size, Color c0, Color c1, float gravity, float radius, float growTo, bool flat = false)
        {
            var go = new GameObject(name);
            if (bone != null) { go.transform.SetParent(bone, false); }
            else { go.transform.SetParent(fallbackParent, false); go.transform.localPosition = fallbackLocal; }
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = true; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.maxParticles = 120;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = flat ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
            sh.radius = radius;
            if (flat) { sh.rotation = Vector3.zero; }
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, growTo));
            var rol = ps.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.6f; noise.scrollSpeed = 0.3f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = flat ? 2f : 0f;
            ps.Play();
        }
    }
}
