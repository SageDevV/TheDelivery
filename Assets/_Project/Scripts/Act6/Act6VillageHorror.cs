using System.Collections;
using TheDelivery.AI;
using TheDelivery.FX;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.Act6
{
    /// <summary>
    /// Orquestrador de terror atmosférico e eventos sinistros da Vila de São Bento (Ato 6 — Beat Vila).
    /// Controla:
    ///  1. Fio elétrico caído faiscando na poça com luz azul intermitente e estalos reais (FlickerBuzz);
    ///  2. Sino da igrejinha balançando e badalando abafado ao vento quando a Clear cruza a praça;
    ///  3. Portões de madeira rangendo e varais balançando na tempestade (silhuetas falsas);
    ///  4. Rádio abandonado na Venda soltando chiado/respiração curta quando ela passa perto;
    ///  5. Farol da camionete do Lenin falhando uma vez na chegada;
    ///  6. Aparição relâmpago (silhueta silenciosa do Lenin revelada em 1 clarão e sumindo no seguinte);
    ///  7. Apagão do lampião da isca ao pegar o galão (dilema da lanterna + fumaça) e pulso de tensão/ofego.
    /// </summary>
    public sealed class Act6VillageHorror : MonoBehaviour
    {
        [Header("Fio elétrico caído (faíscas na poça)")]
        [SerializeField] private Light sparkLight;
        [SerializeField] private ParticleSystem sparkParticles;
        [SerializeField] private AudioSource sparkSource;
        [SerializeField] private AudioClip[] sparkClips;

        [Header("Sino da igrejinha e portões/varais ao vento")]
        [SerializeField] private Transform chapelBell;
        [SerializeField] private AudioSource bellSource;
        [SerializeField] private AudioClip bellClip;
        [SerializeField] private Transform[] creakingGates;
        [SerializeField] private Transform[] swayingClotheslines;
        [SerializeField] private AudioClip gateCreakClip;

        [Header("Rádio fantasma na Venda e camionete")]
        [SerializeField] private AudioSource vendaRadioSource;
        [SerializeField] private AudioClip radioSquelchClip;
        [SerializeField] private AudioClip radioBreathClip;
        [SerializeField] private Light truckFlickerLight;
        [SerializeField] private AudioSource truckClickSource;

        [Header("Aparição relâmpago (silhueta do Lenin)")]
        [SerializeField] private Transform silhouettePoint;
        [SerializeField] private Transform ambushSpawnPoint;
        [SerializeField] private AudioClip shadowStingClip;

        [Header("Lampião da isca (apaga ao pegar o galão)")]
        [SerializeField] private Light baitLanternLight;
        [SerializeField] private GameObject baitLanternFlame;
        [SerializeField] private FlickeringLight baitLanternFlicker;
        [SerializeField] private ParticleSystem baitLanternSmoke;
        [SerializeField] private AudioSource baitLanternSource;
        [SerializeField] private AudioClip lanternSnuffClip;

        [Header("Tensão ao carregar o galão e ambiência sinistra")]
        [SerializeField] private AudioClip pantingClip;
        [SerializeField] private AudioClip heartbeatClip;
        [SerializeField] private AudioClip ominousDroneClip;
        [SerializeField] private AudioClip phantomStepsClip;
        [SerializeField] private AudioClip woodGroanClip;
        [SerializeField] private AudioClip distantDogClip;
        [SerializeField] private Transform[] swayingHangingProps;

        public Transform AmbushSpawnPoint => ambushSpawnPoint;
        public bool SilhouetteTeaseDone { get; private set; }
        public bool IsTeasingSilhouette { get; private set; }

        private bool stormActive;
        private bool carryingGas;
        private Transform player;
        private Transform leninRef;

        private float nextSparkAt;
        private float nextGateCreakAt;
        private float nextBellAt;
        private float nextPhantomStepsAt;
        private float nextGroanAt;
        private float nextDogAt;
        private bool bellFirstDone;
        private bool radioEventDone;
        private bool truckFlickerDone;

        private Quaternion bellRestRot;
        private float bellSwingAmp;
        private float bellSwingPhase;
        private Quaternion[] gateRestRots;
        private Quaternion[] lineRestRots;
        private Quaternion[] hangingRestRots;

        private AudioSource pantingSrc;
        private AudioSource heartSrc;
        private AudioSource droneSrc;
        private Coroutine sparkRoutine;

        private void Awake()
        {
            if (chapelBell != null) bellRestRot = chapelBell.localRotation;
            if (creakingGates != null && creakingGates.Length > 0)
            {
                gateRestRots = new Quaternion[creakingGates.Length];
                for (int i = 0; i < creakingGates.Length; i++)
                    if (creakingGates[i] != null) gateRestRots[i] = creakingGates[i].localRotation;
            }
            if (swayingClotheslines != null && swayingClotheslines.Length > 0)
            {
                lineRestRots = new Quaternion[swayingClotheslines.Length];
                for (int i = 0; i < swayingClotheslines.Length; i++)
                    if (swayingClotheslines[i] != null) lineRestRots[i] = swayingClotheslines[i].localRotation;
            }
            if (swayingHangingProps != null && swayingHangingProps.Length > 0)
            {
                hangingRestRots = new Quaternion[swayingHangingProps.Length];
                for (int i = 0; i < swayingHangingProps.Length; i++)
                    if (swayingHangingProps[i] != null) hangingRestRots[i] = swayingHangingProps[i].localRotation;
            }
            if (sparkLight != null) sparkLight.enabled = false;
            if (truckFlickerLight != null) truckFlickerLight.enabled = false;

            if (ominousDroneClip != null)
            {
                droneSrc = gameObject.AddComponent<AudioSource>();
                droneSrc.clip = ominousDroneClip;
                droneSrc.loop = true;
                droneSrc.spatialBlend = 0f;
                droneSrc.volume = 0f;
                droneSrc.priority = 48;
                droneSrc.playOnAwake = false;
            }

            if (pantingClip != null)
            {
                pantingSrc = gameObject.AddComponent<AudioSource>();
                pantingSrc.clip = pantingClip;
                pantingSrc.loop = true;
                pantingSrc.spatialBlend = 0f;
                pantingSrc.volume = 0f;
                pantingSrc.playOnAwake = false;
            }
            if (heartbeatClip != null)
            {
                heartSrc = gameObject.AddComponent<AudioSource>();
                heartSrc.clip = heartbeatClip;
                heartSrc.loop = true;
                heartSrc.spatialBlend = 0f;
                heartSrc.volume = 0f;
                heartSrc.playOnAwake = false;
            }
        }

        public void SetStormActive(bool active, Transform playerTransform, Transform leninTransform)
        {
            stormActive = active;
            player = playerTransform;
            leninRef = leninTransform;
            if (active)
            {
                nextSparkAt = Time.time + Random.Range(2.0f, 4.5f);
                nextGateCreakAt = Time.time + Random.Range(6f, 12f);
                nextBellAt = Time.time + Random.Range(28f, 48f);
                nextPhantomStepsAt = Time.time + Random.Range(14f, 24f);
                nextGroanAt = Time.time + Random.Range(18f, 32f);
                nextDogAt = Time.time + Random.Range(26f, 46f);
            }
            else
            {
                if (sparkLight != null) sparkLight.enabled = false;
                if (pantingSrc != null && pantingSrc.isPlaying) pantingSrc.Stop();
                if (heartSrc != null && heartSrc.isPlaying) heartSrc.Stop();
                if (droneSrc != null && droneSrc.isPlaying) droneSrc.Stop();
            }
        }

        public void SetCarryingGas(bool carrying)
        {
            carryingGas = carrying;
        }

        private void Update()
        {
            if (!stormActive) return;

            float t = Time.time;

            // 1. Faíscas elétricas intermitentes no fio caído na poça
            if (sparkLight != null && t >= nextSparkAt)
            {
                nextSparkAt = t + Random.Range(3.2f, 8.8f);
                if (sparkRoutine != null) StopCoroutine(sparkRoutine);
                sparkRoutine = StartCoroutine(SparkBurstRoutine());
            }

            // 2. Oscilação física do sino da igrejinha ao vento
            if (chapelBell != null)
            {
                if (bellSwingAmp > 0.05f)
                {
                    bellSwingPhase += Time.deltaTime * 4.4f;
                    bellSwingAmp = Mathf.MoveTowards(bellSwingAmp, 0f, Time.deltaTime * 2.2f);
                    float ang = Mathf.Sin(bellSwingPhase) * bellSwingAmp;
                    chapelBell.localRotation = bellRestRot * Quaternion.Euler(ang, 0f, 0f);
                }
                else
                {
                    float idleWind = Mathf.Sin(t * 1.4f) * 1.1f;
                    chapelBell.localRotation = bellRestRot * Quaternion.Euler(idleWind, 0f, 0f);
                }
            }

            // 3. Portões de madeira balançando nas rajadas + rangido ocasional quando a Clear está por perto
            if (creakingGates != null && gateRestRots != null)
            {
                float gust = Mathf.PerlinNoise(t * 0.42f, 1.9f);
                for (int i = 0; i < creakingGates.Length; i++)
                {
                    Transform g = creakingGates[i];
                    if (g == null) continue;
                    float sway = Mathf.Sin(t * (1.15f + i * 0.23f) + i * 1.7f) * (2.5f + gust * 6.5f);
                    g.localRotation = gateRestRots[i] * Quaternion.Euler(0f, sway, 0f);
                }
                if (player != null && gateCreakClip != null && t >= nextGateCreakAt)
                {
                    nextGateCreakAt = t + Random.Range(11f, 22f);
                    Transform nearest = null;
                    float bestD = 15f;
                    for (int i = 0; i < creakingGates.Length; i++)
                    {
                        if (creakingGates[i] == null) continue;
                        float d = Vector3.Distance(player.position, creakingGates[i].position);
                        if (d < bestD) { bestD = d; nearest = creakingGates[i]; }
                    }
                    if (nearest != null)
                        AudioSource.PlayClipAtPoint(gateCreakClip, nearest.position, 0.42f);
                }
            }

            // 4. Varais balançando ao vento (silhuetas falsas nos quintais escuros)
            if (swayingClotheslines != null && lineRestRots != null)
            {
                for (int i = 0; i < swayingClotheslines.Length; i++)
                {
                    Transform cl = swayingClotheslines[i];
                    if (cl == null) continue;
                    float roll = Mathf.Sin(t * (1.6f + i * 0.19f) + i * 2.3f) * 3.8f;
                    cl.localRotation = lineRestRots[i] * Quaternion.Euler(roll, 0f, 0f);
                }
            }

            // 4b. Sacos pendurados no galpão e espantalho na beira da viela balançando na tempestade
            if (swayingHangingProps != null && hangingRestRots != null)
            {
                float gust = Mathf.PerlinNoise(t * 0.55f, 4.7f);
                for (int i = 0; i < swayingHangingProps.Length; i++)
                {
                    Transform hp = swayingHangingProps[i];
                    if (hp == null) continue;
                    float sx = Mathf.Sin(t * (1.25f + i * 0.27f) + i * 1.9f) * (3.2f + gust * 5.8f);
                    float sz = Mathf.Cos(t * (0.95f + i * 0.21f) + i * 2.5f) * (2.4f + gust * 4.2f);
                    hp.localRotation = hangingRestRots[i] * Quaternion.Euler(sx, 0f, sz);
                }
            }

            // 5. Gatilhos por proximidade da Clear (sino, rádio fantasma da Venda, farol falhando na camionete)
            if (player != null)
            {
                // Sub-drone opressivo contínuo dentro da vila
                if (droneSrc != null)
                {
                    float dVill = Vector3.Distance(player.position, transform.position);
                    float targetDrone = dVill < 72f ? Mathf.Lerp(0.16f, 0.05f, Mathf.InverseLerp(32f, 72f, dVill)) : 0f;
                    droneSrc.volume = Mathf.MoveTowards(droneSrc.volume, targetDrone, Time.deltaTime * 0.08f);
                    if (droneSrc.volume > 0.005f && !droneSrc.isPlaying) droneSrc.Play();
                    else if (droneSrc.volume <= 0.005f && droneSrc.isPlaying) droneSrc.Stop();
                }

                // Passos fantasma distantes atrás das casas (só antes do Lenin acordar — paranoia pura!)
                if (phantomStepsClip != null && t >= nextPhantomStepsAt)
                {
                    nextPhantomStepsAt = t + Random.Range(24f, 44f);
                    bool leninSleeping = leninRef == null || !leninRef.gameObject.activeInHierarchy;
                    if (leninSleeping && Vector3.Distance(player.position, transform.position) < 58f)
                    {
                        float ang = Random.Range(0f, Mathf.PI * 2f);
                        Vector3 pos = player.position + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * Random.Range(16f, 24f);
                        AudioSource.PlayClipAtPoint(phantomStepsClip, pos, 0.34f);
                    }
                }

                // Rangido estrutural sombrio de madeira/telhado ao vento
                if (woodGroanClip != null && t >= nextGroanAt)
                {
                    nextGroanAt = t + Random.Range(22f, 42f);
                    if (Vector3.Distance(player.position, transform.position) < 62f)
                    {
                        float ang = Random.Range(0f, Mathf.PI * 2f);
                        Vector3 pos = player.position + new Vector3(Mathf.Cos(ang), 1.5f, Mathf.Sin(ang)) * Random.Range(14f, 26f);
                        AudioSource.PlayClipAtPoint(woodGroanClip, pos, 0.26f);
                    }
                }

                // Latido/uivo solitário distante na borda da mata
                if (distantDogClip != null && t >= nextDogAt)
                {
                    nextDogAt = t + Random.Range(38f, 70f);
                    if (Vector3.Distance(player.position, transform.position) < 68f)
                    {
                        float ang = Random.Range(0f, Mathf.PI * 2f);
                        Vector3 pos = player.position + new Vector3(Mathf.Cos(ang), 0.5f, Mathf.Sin(ang)) * Random.Range(28f, 42f);
                        AudioSource.PlayClipAtPoint(distantDogClip, pos, 0.25f);
                    }
                }
                if (!bellFirstDone && chapelBell != null && Vector3.Distance(player.position, chapelBell.position) < 18f)
                {
                    bellFirstDone = true;
                    RingChapelBell(0.95f);
                    nextBellAt = t + Random.Range(32f, 55f);
                }
                else if (bellFirstDone && chapelBell != null && t >= nextBellAt && Vector3.Distance(player.position, chapelBell.position) < 42f)
                {
                    nextBellAt = t + Random.Range(36f, 65f);
                    RingChapelBell(0.62f);
                }

                if (!radioEventDone && vendaRadioSource != null && Vector3.Distance(player.position, vendaRadioSource.transform.position) < 10.5f)
                {
                    radioEventDone = true;
                    StartCoroutine(VendaRadioBurstRoutine());
                }

                if (!truckFlickerDone && truckFlickerLight != null && Vector3.Distance(player.position, truckFlickerLight.transform.position) < 15.5f)
                {
                    truckFlickerDone = true;
                    StartCoroutine(TruckHeadlightFlickerRoutine());
                }

                UpdateTensionAudio(Time.deltaTime);
            }
        }

        private void RingChapelBell(float volume)
        {
            bellSwingAmp = 10.5f;
            if (bellSource != null && bellClip != null)
            {
                bellSource.pitch = Random.Range(0.95f, 1.03f);
                bellSource.PlayOneShot(bellClip, volume);
            }
        }

        private IEnumerator SparkBurstRoutine()
        {
            if (sparkLight == null) yield break;
            if (sparkSource != null && sparkClips != null && sparkClips.Length > 0)
            {
                sparkSource.pitch = Random.Range(0.92f, 1.18f);
                sparkSource.PlayOneShot(sparkClips[Random.Range(0, sparkClips.Length)], Random.Range(0.45f, 0.72f));
            }
            int pulses = Random.Range(2, 5);
            for (int i = 0; i < pulses; i++)
            {
                sparkLight.enabled = true;
                sparkLight.intensity = Random.Range(2.4f, 4.4f);
                if (sparkParticles != null) sparkParticles.Emit(Random.Range(8, 16));
                yield return new WaitForSeconds(Random.Range(0.04f, 0.09f));
                sparkLight.enabled = false;
                yield return new WaitForSeconds(Random.Range(0.05f, 0.14f));
            }
            sparkLight.enabled = false;
            sparkRoutine = null;
        }

        private IEnumerator VendaRadioBurstRoutine()
        {
            if (vendaRadioSource == null) yield break;
            if (radioSquelchClip != null)
                vendaRadioSource.PlayOneShot(radioSquelchClip, 0.65f);
            yield return new WaitForSeconds(0.28f);
            if (radioBreathClip != null)
            {
                vendaRadioSource.clip = radioBreathClip;
                vendaRadioSource.loop = false;
                vendaRadioSource.volume = 0.55f;
                vendaRadioSource.pitch = 0.94f;
                vendaRadioSource.Play();
                yield return new WaitForSeconds(2.4f);
                vendaRadioSource.Stop();
            }
            if (radioSquelchClip != null)
                vendaRadioSource.PlayOneShot(radioSquelchClip, 0.45f);
        }

        private IEnumerator TruckHeadlightFlickerRoutine()
        {
            if (truckFlickerLight == null) yield break;
            if (truckClickSource != null && sparkClips != null && sparkClips.Length > 0)
                truckClickSource.PlayOneShot(sparkClips[0], 0.4f);
            for (int i = 0; i < 2; i++)
            {
                truckFlickerLight.enabled = true;
                truckFlickerLight.intensity = i == 0 ? 18f : 11f;
                yield return new WaitForSeconds(i == 0 ? 0.14f : 0.08f);
                truckFlickerLight.enabled = false;
                yield return new WaitForSeconds(0.11f);
            }
            truckFlickerLight.enabled = false;
        }

        /// <summary>
        /// Aparição relâmpago: coloca o Lenin imóvel e MUDO em silhouettePoint durante 1 clarão de relâmpago,
        /// e o faz sumir antes do segundo clarão — puro horror psicológico antes da caçada começar.
        /// </summary>
        public IEnumerator PlaySilhouetteTease(AntagonistAI lenin, RainController storm, Transform playerTransform)
        {
            if (SilhouetteTeaseDone || IsTeasingSilhouette || lenin == null || silhouettePoint == null || lenin.gameObject.activeSelf)
                yield break;

            SilhouetteTeaseDone = true;
            IsTeasingSilhouette = true;

            var agent = lenin.GetComponent<NavMeshAgent>();
            var patrol = lenin.GetComponent<PatrolBehavior>();
            var vision = lenin.GetComponent<AIVision>();
            var hearing = lenin.GetComponent<AIHearing>();
            var saw = lenin.GetComponent<Act6LeninChainsaw>();
            var sack = lenin.GetComponent<Act6LeninHeadSack>();
            var anim = lenin.GetComponentInChildren<Animator>(true);

            bool prevAi = lenin.enabled;
            bool prevPatrol = patrol != null && patrol.enabled;
            bool prevVision = vision != null && vision.enabled;
            bool prevHearing = hearing != null && hearing.enabled;

            lenin.enabled = false;
            if (patrol != null) { patrol.PausePatrol(); patrol.enabled = false; }
            if (vision != null) vision.enabled = false;
            if (hearing != null) hearing.enabled = false;
            if (saw != null) saw.SilentMode = true;
            if (agent != null) agent.enabled = false;

            Vector3 dir = playerTransform != null ? (playerTransform.position - silhouettePoint.position) : silhouettePoint.forward;
            dir.y = 0f;
            Quaternion look = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized) : silhouettePoint.rotation;

            lenin.transform.SetPositionAndRotation(silhouettePoint.position, look);
            lenin.gameObject.SetActive(true);
            if (anim != null)
            {
                anim.SetFloat("Speed", 0f);
                anim.SetBool("IsChasing", false);
                anim.Update(0f);
            }
            if (saw != null) saw.ApplyPoseForPreview(0f, 0f, 0f);
            if (sack != null) { sack.SetSackVisible(true); sack.SyncToHead(); }

            if (storm != null) storm.FlashNow();
            if (shadowStingClip != null)
                AudioSource.PlayClipAtPoint(shadowStingClip, silhouettePoint.position, 0.55f);

            // Permanece visível só durante o 1º clarão do relâmpago (~0,62 s) e desaparece no escuro!
            yield return new WaitForSeconds(0.62f);

            lenin.gameObject.SetActive(false);
            if (agent != null) agent.enabled = true;
            if (saw != null) saw.SilentMode = false;
            if (patrol != null) patrol.enabled = prevPatrol;
            if (vision != null) vision.enabled = prevVision;
            if (hearing != null) hearing.enabled = prevHearing;
            lenin.enabled = prevAi;

            yield return new WaitForSeconds(0.55f);
            if (storm != null) storm.FlashNow();
            IsTeasingSilhouette = false;
        }

        /// <summary>Apaga o lampião da isca no galpão com piscada violenta + fumaça subindo (dilema da lanterna).</summary>
        public void SnuffBaitLantern()
        {
            StartCoroutine(SnuffLanternRoutine());
        }

        private IEnumerator SnuffLanternRoutine()
        {
            if (baitLanternFlicker != null) baitLanternFlicker.enabled = false;
            if (baitLanternSource != null && lanternSnuffClip != null)
                baitLanternSource.PlayOneShot(lanternSnuffClip, 0.72f);

            if (baitLanternLight != null)
            {
                float orig = baitLanternLight.intensity;
                for (int i = 0; i < 3; i++)
                {
                    baitLanternLight.intensity = orig * (i == 0 ? 1.55f : 0.75f);
                    yield return new WaitForSeconds(0.055f);
                    baitLanternLight.intensity = 0.05f;
                    yield return new WaitForSeconds(0.05f);
                }
                baitLanternLight.intensity = 0f;
                baitLanternLight.enabled = false;
            }
            if (baitLanternFlame != null) baitLanternFlame.SetActive(false);
            if (baitLanternSmoke != null) baitLanternSmoke.Play();
        }

        private void UpdateTensionAudio(float dt)
        {
            float distLenin = 999f;
            if (leninRef != null && leninRef.gameObject.activeInHierarchy && player != null)
                distLenin = Vector3.Distance(player.position, leninRef.position);

            if (pantingSrc != null)
            {
                float target = carryingGas ? Mathf.Lerp(0.14f, 0.34f, Mathf.InverseLerp(26f, 9f, distLenin)) : 0f;
                pantingSrc.volume = Mathf.MoveTowards(pantingSrc.volume, target, dt * 0.25f);
                if (pantingSrc.volume > 0.01f && !pantingSrc.isPlaying) pantingSrc.Play();
                else if (pantingSrc.volume <= 0.01f && pantingSrc.isPlaying) pantingSrc.Stop();
            }

            if (heartSrc != null)
            {
                float target = (leninRef != null && leninRef.gameObject.activeInHierarchy)
                    ? Mathf.InverseLerp(22f, 6.5f, distLenin) * 0.42f
                    : 0f;
                heartSrc.volume = Mathf.MoveTowards(heartSrc.volume, target, dt * 0.4f);
                heartSrc.pitch = Mathf.Lerp(0.95f, 1.32f, Mathf.InverseLerp(20f, 6f, distLenin));
                if (heartSrc.volume > 0.01f && !heartSrc.isPlaying) heartSrc.Play();
                else if (heartSrc.volume <= 0.01f && heartSrc.isPlaying) heartSrc.Stop();
            }
        }
    }
}
