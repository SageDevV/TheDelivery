using System.Collections;
using TheDelivery.Act5;
using TheDelivery.Act6;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Items;
using TheDelivery.Interaction;
using TheDelivery.Persistence;
using TheDelivery.Player;
using TheDelivery.UI;
using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>Beats do Ato 6 (A Estrada). Ordem do enum = ordem da história.</summary>
    public enum Act6Beat
    {
        None = 0,
        Drive = 1,     // dirigindo na estrada costeira (≤ 4 min de gasolina)
        OutOfGas = 2,  // o motor engasga e morre na ponte caída; ela desce
        Condo = 3,     // Residencial Mirante: fusível → disjuntor → portão; o morador (gasolina perto da torre); carregar o celular
        Station = 4,   // estação da torre: sinal → liga para a polícia → o LENIN intercepta; bilhete: o galão está na vila velha
        Village = 5,   // vila abandonada: a camionete dele; o galão no galpão; o Lenin caça
        Escape = 6     // de volta ao carro: abastece, dá partida e foge (o Lenin na beira da estrada)
    }

    /// <summary>
    /// "Maestro" do Ato 6 — A Estrada. ROTEIRO NOVO (2026-12-01, pedido do usuário):
    ///   1. CONDOMÍNIO — o carro morre na ponte caída. Portão sem energia; fusível na gaveta da guarita → disjuntor → luz.
    ///      Um MORADOR (casa 7) sai na varanda e conversa cara a cara: deixou um galão de gasolina perto da estação da torre
    ///      e diz que lá em cima o celular às vezes pega. A Clear CARREGA O CELULAR na tomada da guarita (vira lanterna).
    ///   2. ESTAÇÃO DA TORRE — perto da torre pega sinal: ela liga 190; a atendente some na estática e quem fica na linha é
    ///      o LENIN ("vem buscar, eu te espero na vila"). No lugar do galão, um BILHETE: "o galão está na vila velha".
    ///   3. VILA ABANDONADA — a camionete dele parada na entrada (motor estalando, ainda quente). O galão no galpão de redes.
    ///      O Lenin caça (AntagonistAI, esconderijos nos armários); pegar o galão faz barulho.
    ///   4. FUGA — de volta à ponte: abastece o carro, dá partida e sai; os faróis pegam o Lenin parado na beira da estrada.
    ///      Cartela do Ato 7 (a delegacia).
    /// </summary>
    public sealed class Act6Director : BeatDirector<Act6Beat>
    {
        [SerializeField] private Act6Beat startBeat = Act6Beat.Drive;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private DrivableCar car;
        [SerializeField] private RoadPath road;
        [Tooltip("Onde o carro costuma parar (perto do condomínio): retomada e fuga partem daqui.")]
        [SerializeField] private Transform bridgeStop;
        [Tooltip("Passando por aqui (perto do condomínio), a gasolina entra nos últimos segundos: o motor engasga e morre sozinho. Sem barreira.")]
        [SerializeField] private Transform fuelOutPoint;
        [SerializeField] private float fuelOutLeft = 9f;
        [SerializeField] private Transform condoZone, villageZone, stationZone;
        [SerializeField] private float zoneRadius = 14f;
        [Tooltip("Placas da estrada: ao passar perto, a Clear lê em voz baixa (pensamento).")]
        [SerializeField] private Transform[] signs;
        [SerializeField] private string[] signThoughts;

        [Header("Retomada (carregar jogo / tecla de depuração): onde cada beat começa a pé")]
        [SerializeField] private Transform condoEntry, stationEntry, villageEntry, carEntry;

        [Header("Condomínio")]
        [SerializeField] private Act6Usable guardLog, intercomUse, mapUse, moradorUse, chargeUse;
        [SerializeField] private Light[] condoLamps;
        [SerializeField] private Light moradoraLight, porchLight;
        [SerializeField] private GameObject moradora, morador;
        [Tooltip("O celular dela na bancada da guarita, ligado no carregador (aparece ao carregar).")]
        [SerializeField] private GameObject chargingPhone;
        [SerializeField] private float chargeSeconds = 9f;
        [SerializeField] private GameObject phoneModel;
        [Tooltip("Pontos opcionais no condomínio (obra parada da casa 3 e portão dos fundos) para pensamentos espaciais sutis.")]
        [SerializeField] private Transform condoHouse3Point, condoBackGatePoint;

        [Header("Estação")]
        [SerializeField] private Transform signalSpot;
        [SerializeField] private float signalRadius = 16f;
        [Tooltip("(2026-12-03) A escada da torre: o sinal só pega com a Clear LÁ EM CIMA, na plataforma dos 20 m.")]
        [SerializeField] private Act6TowerClimb towerClimb;
        [SerializeField] private Act6Usable mugUse, stationNoteUse;
        [SerializeField] private GameObject stationNote;
        [Tooltip("Pontos opcionais na estação (guarita do Seu Amaro e baia do gerador) para pensamentos espaciais sutis.")]
        [SerializeField] private Transform stationBoothPoint, stationGenPoint;

        [Header("Vila")]
        [SerializeField] private Act6Usable jerrycanUse;
        [SerializeField] private GameObject jerrycanInVillage;
        [SerializeField] private AntagonistAI lenin;
        [SerializeField] private Transform leninSpawn;
        [SerializeField] private float villageRadius = 75f;
        [SerializeField] private AudioSource truckTicking;
        [Tooltip("(2026-12-03) Segundos que ela tem para pegar o galão depois de achá-lo; passou disso, o Lenin acorda e começa a ronda. " +
                 "Se ela pegar antes, ele acorda do mesmo jeito (o barulho) e vem investigar o galpão.")]
        [SerializeField] private float leninGrace = 15f;
        [Tooltip("O galão como item: vai para o inventário e aparece NA MÃO (PlayerInventory.handAnchor), como nos outros atos.")]
        [SerializeField] private ItemData jerrycanItem;
        [Tooltip("(2026-12-03) A TEMPESTADE que começa quando ela chega na vila (chuva, relâmpagos, trovões; RainController do Ato 4).")]
        [SerializeField] private RainController storm;
        [SerializeField] private AudioClip stormWind;
        [Tooltip("Pontos de referência na vila (praça da igrejinha e galpão de redes) para pensamentos espaciais sutis.")]
        [SerializeField] private Transform chapelPlazaPoint, shedBeaconPoint;
        [Tooltip("(2026-12-06) Orquestrador de terror atmosférico da Vila (fio faiscando, sino, portões, rádio fantasma, aparição relâmpago e apagão do lampião).")]
        [SerializeField] private Act6VillageHorror villageHorror;

        [Header("Fuga")]
        [SerializeField] private Act6Usable fuelCapUse, driverDoorUse;
        [SerializeField] private GameObject jerrycanAtCar;
        [Tooltip("Onde o Lenin fica parado na beira da estrada quando os faróis passam por ele.")]
        [SerializeField] private Transform leninRoadside;
        [SerializeField] private float escapeDistance = 160f;

        [Header("Luzes da cidade (vistas do alto do morro)")]
        [SerializeField] private Light moon;
        [SerializeField] private GameObject cityLights;

        [Header("Som")]
        [SerializeField] private AudioClip rainCarLoop, engineDie, carRadioStatic, coastLoop, villageLoop, stationLoop, hillLoop;
        [Tooltip("Trilha da ESTRADA (ElevenLabs Music, melódica: piano + guitarra) — toca enquanto ela dirige, até a gasolina acabar.")]
        [SerializeField] private AudioClip driveMusicLoop;
        [Tooltip("Trilha do resto do ato (ElevenLabs Music, drone sombrio/industrial) — entra quando a gasolina acaba.")]
        [SerializeField] private AudioClip musicLoop;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;
        [Header("Perseguição na vila (mesmo ChaseMusic dos Atos 4/5/7) — 2026-12-10")]
        [Tooltip("ChaseMusic da cena. Aqui ela toca BAIXA: a motosserra é o som prioritário da perseguição.")]
        [SerializeField] private ChaseMusic chaseMusic;
        [Tooltip("Quanto sobra da trilha drone enquanto a perseguição toca.")]
        [SerializeField, Range(0f, 1f)] private float chaseDroneDuck = 0.25f;
        [Tooltip("Com o Lenin a esta distância (m) ou menos, a música de perseguição cai até chaseNearGain — a motosserra manda.")]
        [SerializeField] private float chaseSawNear = 6f;
        [Tooltip("A partir desta distância (m) a música de perseguição toca no volume cheio (que já é baixo).")]
        [SerializeField] private float chaseSawFar = 26f;
        [SerializeField, Range(0f, 1f)] private float chaseNearGain = 0.45f;
        private float chaseDuck = 1f;
        [SerializeField] private AudioClip keysPickup, phoneTap, chargePlug, dialRing, callStatic, callDrop, canPickup, fuelPour, carStarter;
        [SerializeField] private AudioClip[] flickerClips;
        [Tooltip("Diálogos SÓ EM TEXTO (2026-12-01): nenhuma fala gravada no Ato 6.")]
        [SerializeField] private string[] moradorText;
        [SerializeField] private string[] operatorText;
        [SerializeField] private string[] leninText;

        private bool[] signRead;
        private bool stowAsked, outletHint;
        private bool fuelOutTriggered, moradorOut, talking, talked, charging, phoneCharged, calling, called, noteRead, hasGas, refueled, inCar;
        private AudioSource musicSrc, driveMusicSrc; private float ambMusic, ambDriveMusic; private bool droneStarted;
        private AudioSource rainSrc, carRadioSrc, coastSrc, villageSrc, stationSrc, hillSrc, sfx, phoneSpeaker, stormWindSrc;
        private bool stormOn, villageRequested; private float baseFog = -1f;
        private Color baseAmbient, baseFogColor; private bool ambientCached;
        private float baseMoonIntensity = -1f;
        private float baseRunSpeed = -1f;
        private Act6Mist mist;
        private Coroutine silhouetteRoutine, ambushRoutine;
        private Vector3 spawnPos;
        private PhoneFlashlight flashlight;

        public bool Talked => talked;
        public bool PhoneCharged => phoneCharged;
        public bool Called => called;
        public bool NoteRead => noteRead;
        public bool HasGas => hasGas;
        public bool Refueled => refueled;
        public bool InCar => inCar;
        public bool Charging => charging;

        // ------------------------------------------------------------------ ciclo
        private void Start()
        {
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
            if (playerController != null) baseRunSpeed = playerController.RunSpeed;
            baseAmbient = RenderSettings.ambientLight;
            baseFogColor = RenderSettings.fogColor;
            if (moon != null) baseMoonIntensity = moon.intensity;
            ambientCached = true;
            mist = FindAnyObjectByType<Act6Mist>();
            spawnPos = playerController != null ? playerController.transform.position : Vector3.zero;
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; }
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "StandUpPrompt") t.gameObject.SetActive(false);
            signRead = new bool[signs != null ? signs.Length : 0];

            rainSrc = Loop(rainCarLoop, 0f); carRadioSrc = Loop(carRadioStatic, 0f); coastSrc = Loop(coastLoop, 0f);
            villageSrc = Loop(villageLoop, 0f); stationSrc = Loop(stationLoop, 0f); hillSrc = Loop(hillLoop, 0f);
            stormWindSrc = Loop(stormWind, 0f);
            musicSrc = Loop(musicLoop, 0f); if (musicSrc != null) { musicSrc.priority = 40; musicSrc.Stop(); }
            driveMusicSrc = Loop(driveMusicLoop, 0f); if (driveMusicSrc != null) driveMusicSrc.priority = 40;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.spatialBlend = 0f;
            // o alto-falante do celular (2D, faixa estreita de telefone)
            var ps = new GameObject("AltoFalanteDoCelular"); ps.transform.SetParent(transform, false);
            phoneSpeaker = ps.AddComponent<AudioSource>(); phoneSpeaker.playOnAwake = false; phoneSpeaker.spatialBlend = 0f;
            ps.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3400f;
            ps.AddComponent<AudioHighPassFilter>().cutoffFrequency = 350f;

            Hook(guardLog, OnLog); Hook(intercomUse, OnIntercom); Hook(mapUse, OnMap); Hook(moradorUse, OnMorador); Hook(chargeUse, OnCharge);
            Hook(mugUse, OnMug); Hook(stationNoteUse, OnStationNote); Hook(jerrycanUse, OnJerrycan);
            Hook(fuelCapUse, OnFuelCap); Hook(driverDoorUse, OnDriverDoor);
            SetUsable(moradorUse, false); SetUsable(chargeUse, false);   // (rodada 5) a tomada só libera depois da conversa com o morador
            SetUsable(stationNoteUse, false);
            SetUsable(jerrycanUse, false); SetUsable(fuelCapUse, false); SetUsable(driverDoorUse, false);
            if (chargingPhone != null) chargingPhone.SetActive(false);
            if (jerrycanAtCar != null) jerrycanAtCar.SetActive(false);
            if (stationNote != null) stationNote.SetActive(false);
            // (rodada 3) o morador já está no quintal da casa 7, varrendo (Act6Morador); a varanda acende quando ela chega
            if (porchLight != null) porchLight.enabled = false;
            // o condomínio tem luz (ninguém invade nada: ela entra pelo portão aberto)
            foreach (var l in condoLamps ?? new Light[0]) if (l != null) l.enabled = true;
            if (car != null && car.FuelSeconds < 600f) car.FuelSeconds = 900f;   // o tanque não acaba antes do condomínio
            if (cam != null) { cam.farClipPlane = Mathf.Min(cam.farClipPlane, 1800f); cam.layerCullSpherical = true; }
            if (cityLights != null)
            {
                cityLights.SetActive(true);
                // as janelas são emissivas (vistas de cima da torre): garante a palavra-chave da emissão no material
                foreach (var r in cityLights.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_EmissionColor") && r.sharedMaterial.GetColor("_EmissionColor").maxColorComponent > 0.01f)
                        r.sharedMaterial.EnableKeyword("_EMISSION");
            }
            if (lenin != null) { lenin.SuspendForDirector(); lenin.gameObject.SetActive(false); }

            AdvanceToBeat(startBeat);
        }

        private void OnDisable()
        {
            if (ambientCached)
            {
                RenderSettings.ambientLight = baseAmbient;
                RenderSettings.fogColor = baseFogColor;
                if (Camera.main != null) Camera.main.backgroundColor = baseFogColor;
            }
            if (moon != null && baseMoonIntensity >= 0f) moon.intensity = baseMoonIntensity;
            if (baseFog > 0f) RenderSettings.fogDensity = baseFog;
            if (playerController != null && baseRunSpeed > 0f) playerController.RunSpeed = baseRunSpeed;
            if (mist != null) mist.SetRuntimeMultiplier(1f);
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            HandleDebugKeys();
#endif
            Ambience();
            PhoneState();
            // (2026-12-03) chegou na vila pela trilha sem terminar a estação (sem ligar / sem ler o bilhete): a vila começa do
            // mesmo jeito (tempestade, galão, Lenin) — antes o beat ficava preso na estação esperando o bilhete
            // (a troca de beat é adiada um quadro: pedir de novo a cada quadro a cancelava — pede UMA vez)
            if (CurrentBeat == Act6Beat.Station && !calling && !villageRequested && villageZone != null && Near(villageZone, villageRadius * 0.85f))
            { villageRequested = true; AdvanceToBeat(Act6Beat.Village); }
            if (CurrentBeat != Act6Beat.Station) villageRequested = false;
        }

        /// <summary>(2026-12-03) o celular na mão: barras de sinal (0 fora da estação; 1 chegando na estação — o sinal
        /// voltando; 2 lá em cima da torre) e GUARDADO enquanto ela sobe/desce a escada (as duas mãos nos degraus).</summary>
        private void PhoneState()
        {
            if (flashlight == null) return;
            int bars = phoneCharged ? 0 : -1;
            bool atTower = towerClimb != null && (towerClimb.Climbing || towerClimb.OnTop);
            if (CurrentBeat == Act6Beat.Station && (Near(stationZone, 60f) || atTower))
                bars = towerClimb != null && (towerClimb.OnTop || (towerClimb.Climbing && towerClimb.Height > 17f)) ? 2 : 1;
            if (flashlight.SignalBars != bars) flashlight.SignalBars = bars;
            bool climbing = towerClimb != null && towerClimb.Climbing;
            if (flashlight.Stowed != climbing) flashlight.Stowed = climbing;
        }

        /// <summary>Ela ergue o celular e olha a tela por um instante (as barras de sinal), depois baixa.</summary>
        private IEnumerator PhoneGlance(float hold)
        {
            if (flashlight == null) yield break;
            for (float t = 0f; t < 0.45f; t += Time.deltaTime) { flashlight.Inspect = t / 0.45f; yield return null; }
            flashlight.Inspect = 1f;
            yield return new WaitForSeconds(hold);
            for (float t = 0f; t < 0.45f; t += Time.deltaTime) { flashlight.Inspect = 1f - t / 0.45f; yield return null; }
            flashlight.Inspect = 0f;
        }

        private AudioSource Loop(AudioClip c, float vol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = c; s.loop = true; s.volume = vol; s.spatialBlend = 0f; s.playOnAwake = false;
            if (c != null) s.Play();
            return s;
        }

        private static void Hook(Act6Usable u, System.Action<Act6Usable> h) { if (u != null) u.Used += h; }
        private static void SetUsable(Act6Usable u, bool on) { if (u != null) u.Usable = on; }

        protected override IEnumerator CreateBeatRoutine(Act6Beat beat) => beat switch
        {
            Act6Beat.Drive => BeatDrive(),
            Act6Beat.OutOfGas => BeatOutOfGas(),
            Act6Beat.Condo => BeatCondo(),
            Act6Beat.Station => BeatStation(),
            Act6Beat.Village => BeatVillage(),
            Act6Beat.Escape => BeatEscape(),
            _ => null,
        };

        protected override void OnBeatExit(Act6Beat next)
        {
            if (CurrentBeat == Act6Beat.Village && next != Act6Beat.Village)
            {
                if (silhouetteRoutine != null) { StopCoroutine(silhouetteRoutine); silhouetteRoutine = null; }
                if (ambushRoutine != null) { StopCoroutine(ambushRoutine); ambushRoutine = null; }
                villageHorror?.SetStormActive(false, null, null);
                villageHorror?.SetCarryingGas(false);
                StowLenin();
            }
        }

        private static void Think(string s) => ThoughtSystem.Instance?.Show(s);
        private static void ThinkNow(string s) => ThoughtSystem.Instance?.ShowImmediate(s);
        private Vector3 P => playerController.transform.position;
        private bool Near(Transform t, float r) => t != null && DirectorUtility.IsWithinRadiusXZ(P, t.position, r);
        private void Play(AudioClip c, float v = 1f) { if (c != null) sfx.PlayOneShot(c, v); }
        private static void PlayAt(AudioClip c, Vector3 p, float v = 1f) { if (c != null) AudioSource.PlayClipAtPoint(c, p, v); }

        private bool NearCarRest => car != null && bridgeStop != null &&
                                    DirectorUtility.IsWithinRadiusXZ(car.transform.position, bridgeStop.position, 45f);

        /// <summary>Tempo de leitura de uma linha de diálogo (texto puro, sem voz).</summary>
        private static float ReadTime(string line) => Mathf.Clamp(1.4f + (line?.Length ?? 0) * 0.055f, 2.4f, 8f);

        /// <summary>Fala da Clear DENTRO de um diálogo: mostra o pensamento (assim que a legenda anterior sair) e espera
        /// ele terminar, para a próxima legenda nunca entrar por cima.</summary>
        private static IEnumerator SayClear(string s)
        {
            var ts = ThoughtSystem.Instance;
            if (ts == null || string.IsNullOrEmpty(s)) yield break;
            ts.Interrupt();
            ts.Show(s, Mathf.Clamp(1.2f + s.Length * 0.05f, 2.2f, 7f));
            float t0 = Time.time;
            yield return null;
            while (ts != null && ts.IsShowing && Time.time - t0 < 14f) yield return null;
        }

        private float ambCoast, ambVillage, ambStation, ambHill, ambRain, ambRadio;
        private void Ambience()
        {
            if (playerController == null) return;
            bool driving = car != null && car.Driver != null;
            float d(Transform t) => t == null ? 9999f : Vector2.Distance(new Vector2(P.x, P.z), new Vector2(t.position.x, t.position.z));
            float tRain = driving ? (stormOn ? 0.9f : 0.55f) : 0f;
            float tRadio = driving && car.EngineOn ? 0.12f : 0f;
            float tVillage = CurrentBeat >= Act6Beat.Condo ? Mathf.InverseLerp(140f, 50f, d(villageZone)) * 0.75f : 0f;
            float tStation = CurrentBeat >= Act6Beat.Condo ? Mathf.InverseLerp(160f, 40f, d(stationZone)) * 0.45f : 0f;
            float tHill = CurrentBeat >= Act6Beat.Condo ? Mathf.InverseLerp(120f, 30f, d(stationZone)) * 0.6f : 0f;
            // (2026-12-03) na escada/plataforma da torre o vento aperta com a altura
            if (towerClimb != null && (towerClimb.Climbing || towerClimb.OnTop)) tHill = Mathf.Max(tHill, Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(2f, 20f, towerClimb.Height)));
            float tCoast = (driving ? 0.12f : 0.45f) * (1f - Mathf.Max(tVillage, tStation) * 0.8f);
            float k = Time.deltaTime * 0.5f;
            ambRain = Mathf.MoveTowards(ambRain, tRain, k); ambRadio = Mathf.MoveTowards(ambRadio, tRadio, k);
            ambCoast = Mathf.MoveTowards(ambCoast, tCoast, k); ambVillage = Mathf.MoveTowards(ambVillage, tVillage, k);
            ambStation = Mathf.MoveTowards(ambStation, tStation, k); ambHill = Mathf.MoveTowards(ambHill, tHill, k * 0.5f);
            if (rainSrc) rainSrc.volume = ambRain; if (carRadioSrc) carRadioSrc.volume = ambRadio; if (coastSrc) coastSrc.volume = ambCoast;
            if (villageSrc) villageSrc.volume = ambVillage; if (stationSrc) stationSrc.volume = ambStation; if (hillSrc) hillSrc.volume = ambHill;
            // (2026-12-03/06) a tempestade: rajadas de vento por baixo da chuva; dentro da vila oprime a lua, escurece o fog e engrossa a névoa
            if (stormWindSrc) stormWindSrc.volume = Mathf.MoveTowards(stormWindSrc.volume, stormOn && !driving ? 0.4f * (0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 0.25f, 3.1f)) : (stormOn ? 0.15f : 0f), Time.deltaTime * 0.3f);
            bool inVillageStorm = stormOn && villageZone != null && d(villageZone) < villageRadius;
            if (stormOn && baseFog > 0f && (towerClimb == null || !towerClimb.Climbing))
            {
                float targetFog = baseFog * (inVillageStorm ? 1.82f : 1.35f);
                RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, targetFog, Time.deltaTime * 0.0032f);
            }
            if (ambientCached)
            {
                Color targetAmb = inVillageStorm ? baseAmbient * 0.34f : baseAmbient;
                RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, targetAmb, Time.deltaTime * 0.85f);
                Color targetFogCol = inVillageStorm ? new Color(0.015f, 0.019f, 0.026f) : baseFogColor;
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFogCol, Time.deltaTime * 0.65f);
                if (Camera.main != null) Camera.main.backgroundColor = RenderSettings.fogColor;
            }
            if (moon != null && baseMoonIntensity >= 0f)
            {
                float targetMoon = inVillageStorm ? baseMoonIntensity * 0.32f : baseMoonIntensity;
                moon.intensity = Mathf.MoveTowards(moon.intensity, targetMoon, Time.deltaTime * 0.04f);
            }
            if (mist != null)
                mist.SetRuntimeMultiplier(inVillageStorm ? 1.75f : 1f);
            // trilha: entra devagar, fica baixa sob os efeitos e abaixa mais em diálogo e ligação
            // (2026-12-02) duas trilhas: a melódica na estrada; quando a gasolina acaba ela some e entra a drone (do começo)
            bool roadPart = CurrentBeat <= Act6Beat.Drive && (car == null || !car.OutOfFuel);
            float tDrive = roadPart ? musicVolume * (calling ? 0.35f : 0.85f) : 0f;
            ambDriveMusic = Mathf.MoveTowards(ambDriveMusic, tDrive, Time.deltaTime * (roadPart ? 0.08f : 0.12f));
            if (driveMusicSrc) { driveMusicSrc.volume = ambDriveMusic; if (!roadPart && ambDriveMusic <= 0f && driveMusicSrc.isPlaying) driveMusicSrc.Stop(); }
            if (!roadPart && !droneStarted && musicSrc != null && musicSrc.clip != null) { droneStarted = true; musicSrc.time = 0f; musicSrc.Play(); }
            float tMusic = roadPart ? 0f : musicVolume * (talking || calling ? 0.35f : driving ? 0.7f : 1f);
            ambMusic = Mathf.MoveTowards(ambMusic, tMusic, Time.deltaTime * 0.08f);
            ChaseMix();
            if (musicSrc) musicSrc.volume = ambMusic * chaseDuck;
        }

        /// <summary>
        /// Perseguição na vila (2026-12-10): o ChaseMusic (Atos 4/5/7) entra quando o Lenin passa a Chase/Attack. Aqui ela fica
        /// por BAIXO da motosserra: volume base baixo, prioridade de voz abaixo da serra, e cai ainda mais quanto mais perto ele
        /// está (a serra é o que tem de ser ouvido). A drone do ato abaixa enquanto a perseguição vale e volta devagar depois.
        /// Fora da vila a perseguição fica bloqueada (estrada, ligação, fuga com ele na beira da estrada).
        /// </summary>
        private void ChaseMix()
        {
            if (chaseMusic == null) { chaseDuck = 1f; return; }
            chaseMusic.Suppressed = CurrentBeat != Act6Beat.Village || inCar;
            float gain = 1f;
            if (lenin != null && lenin.gameObject.activeInHierarchy && playerController != null)
            {
                float d = Vector3.Distance(lenin.transform.position, playerController.transform.position);
                gain = Mathf.Lerp(chaseNearGain, 1f, Mathf.InverseLerp(chaseSawNear, chaseSawFar, d));
            }
            chaseMusic.ExternalGain = gain;
            bool engaged = chaseMusic.Active;
            chaseDuck = Mathf.MoveTowards(chaseDuck, engaged ? chaseDroneDuck : 1f, Time.deltaTime / (engaged ? 0.8f : 4f));
        }

        /// <summary>Retomada: se o beat começou com a Clear ainda no ponto inicial (carregar jogo / tecla), leva ao início a pé.</summary>
        private IEnumerator ResumeAt(Transform entry)
        {
            if (playerController == null) yield break;
            if (car != null && car.Driver != null) { car.ScriptedInput = Vector2.zero; yield return car.ExitDriver(); }
            playerController.CanMove = true;
            bool atStart = Vector3.Distance(P, spawnPos) <= 40f;
            if (entry != null && atStart)
            {
                var cc = playerController.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                playerController.transform.SetPositionAndRotation(entry.position + Vector3.up * 0.1f, entry.rotation);
                if (cc) cc.enabled = true;
            }
            // Garante que o carro nunca fique abandonado 2 km atrás no início da estrada se pulou/carregou direto num beat avançado
            if (car != null && !NearCarRest && (atStart || Vector3.Distance(car.transform.position, spawnPos) < 250f || car.transform.position.y < -5f))
                ParkAtBridge(force: true);
        }

        private void ParkAtBridge(bool force = false)
        {
            if (car == null || bridgeStop == null) return;
            if (!car.gameObject.activeSelf) car.gameObject.SetActive(true);
            if (!force && NearCarRest && car.transform.position.y > -5f) return;
            Vector3 spot = bridgeStop.position - bridgeStop.forward * 6f;
            car.TeleportAndPark(spot, bridgeStop.rotation);
            Debug.Log($"[Act6] Carro estacionado para retomada/fuga em {car.transform.position:F2}.");
        }

        private void Checkpoint(string id) { if (GameManager.Instance != null) SaveManager.SaveCheckpoint("act6-" + id, includePose: false); }

        /// <summary>Celular carregado: a lanterna do Ato 5 (F liga/desliga, bateria fraca que engasga).</summary>
        private void GivePhone()
        {
            phoneCharged = true;
            if (flashlight == null && Camera.main != null)
                flashlight = PhoneFlashlight.Create(Camera.main, phoneModel, playerController, phoneTap, flickerClips);
            if (flashlight != null) { flashlight.LowBattery = true; flashlight.On = true; }
        }

        // ------------------------------------------------------------------ Beat 1: a estrada
        private IEnumerator BeatDrive()
        {
            if (car == null) { AdvanceToBeat(Act6Beat.OutOfGas); yield break; }
            if (car.Driver == null) car.SeatDriver(playerController);
            if (!car.EngineOn) car.StartEngine();
            float t0 = Time.time;
            bool said1 = false, said2 = false, phoneDead = false, reserve = false;
            while (!car.OutOfFuel)
            {
                float t = Time.time - t0;
                if (!said1 && t > 2.5f) { said1 = true; Think("Eu saí... eu saí de lá."); }
                if (!said2 && t > 14f) { said2 = true; Think("Preciso chegar na cidade. Na polícia."); }
                if (!phoneDead && t > 55f) { phoneDead = true; Think("O celular... sem bateria. Se eu achasse uma tomada..."); }
                if (fuelOutPoint != null)
                {
                    float dist = Vector3.Distance(car.transform.position, fuelOutPoint.position);
                    if (!reserve && dist < 650f) { reserve = true; Think("A luz da gasolina acendeu... está na reserva."); }
                    // a gasolina acaba AQUI, perto do condomínio: engasga e morre sozinha (sem barreira na pista)
                    if (!fuelOutTriggered && dist < 16f) { fuelOutTriggered = true; if (car.FuelSecondsLeft > fuelOutLeft) car.FuelSeconds = car.FuelSeconds - car.FuelSecondsLeft + fuelOutLeft; }
                }
                for (int i = 0; i < signRead.Length; i++)
                    if (!signRead[i] && signs[i] != null && i < signThoughts.Length &&
                        DirectorUtility.IsWithinRadiusXZ(car.transform.position, signs[i].position, 28f))
                    { signRead[i] = true; Think(signThoughts[i]); }
                yield return null;
            }
            AdvanceToBeat(Act6Beat.OutOfGas);
        }

        // ------------------------------------------------------------------ Beat 2: a pane
        private IEnumerator BeatOutOfGas()
        {
            if (car != null && car.Driver != null)
            {
                bool died = false;
                while (car.EngineOn)
                {
                    if (!died && car.FuelSecondsLeft < 6.5f) { died = true; Play(engineDie, 0.9f); }
                    yield return null;
                }
                if (!died) Play(engineDie, 0.9f);
                Think("Não, não, não...");
                while (car.Speed > 0.3f) yield return null;
                yield return new WaitForSeconds(1.2f);
                Think("Estava na reserva desde o começo... ele sabia.");
                yield return new WaitUntil(() => ThoughtSystem.Instance == null || !ThoughtSystem.Instance.IsShowing);
                yield return car.ExitDriver();
            }
            yield return new WaitForSeconds(0.8f);
            Think("Sem gasolina. Sem celular. No meio do nada.");
            Think("Ali... uma entrada de terra. Um condomínio. Tem luz numa casa.");
            AdvanceToBeat(Act6Beat.Condo);
        }

        // ------------------------------------------------------------------ Beat 3: o condomínio
        private IEnumerator BeatCondo()
        {
            yield return ResumeAt(condoEntry);
            Checkpoint("condo");
            bool near = false, nudged = false, sawHouse3 = false, sawBackGate = false;
            float since = -1f;
            while (!(talked && phoneCharged))
            {
                if (!near && Near(condoZone, 70f)) { near = true; Think("Residencial Mirante... o portão está aberto. Tem luz."); }
                if (!sawHouse3 && Near(condoHouse3Point, 6.5f)) { sawHouse3 = true; Think("Casa 3... obra parada. Tudo trancado."); }
                if (!sawBackGate && !talked && Near(condoBackGatePoint, 5.5f)) { sawBackGate = true; Think("Um portãozinho nos fundos... dá direto na mata."); }
                if (!moradorOut && Near(condoZone, 30f)) MoradorComesOut();
                // (rodada 5) ela chega perto do lote: ele para de varrer, leva a vassoura até a mureta e volta de frente;
                // só então dá para falar com ele
                if (moradorOut && !talked && !talking && morador != null)
                {
                    var mor = morador.GetComponentInChildren<Act6Morador>();
                    if (mor != null)
                    {
                        if (!stowAsked && Near(morador.transform, 9f)) { stowAsked = true; mor.StowBroom(playerController != null ? playerController.transform : Camera.main.transform); }
                        if (moradorUse != null && !moradorUse.Usable && mor.ReadyToTalk) SetUsable(moradorUse, true);
                    }
                    else if (moradorUse != null && !moradorUse.Usable) SetUsable(moradorUse, true);
                }
                // (rodada 5) antes da conversa a tomada não funciona; se ela chegar perto, pensa nisso uma vez
                if (!talked && !outletHint && chargeUse != null && Near(chargeUse.transform, 1.8f)) { outletHint = true; Think("Uma tomada... mas sem ninguém por aqui, de que adianta? Preciso achar alguém primeiro."); }
                if (talked && !phoneCharged && !charging)
                {
                    if (since < 0f) since = Time.time;
                    if (!nudged && Time.time - since > 25f) { nudged = true; Think("A tomada da guarita. O celular primeiro."); }
                }
                yield return null;
            }
            Think("A trilha dos fundos sobe até a torre. O galão... e o sinal.");
            while (!Near(stationZone, 90f)) yield return null;
            AdvanceToBeat(Act6Beat.Station);
        }

        private void OnLog(Act6Usable u)
        {
            ThinkNow("\"Ocorrências\"... \"luz caiu de novo\"... \"a estrada, ninguém passa\".");
            Think("\"Casa 3: obra parada, chave com o síndico.\"");
        }

        /// <summary>Ela chega perto da casa 7: a varanda acende e dá para ver o morador varrendo o quintal.</summary>
        private void MoradorComesOut()
        {
            if (moradorOut) return;
            moradorOut = true;
            if (porchLight != null) StartCoroutine(LampOn(porchLight, 0.3f));
            Think("Tem alguém no quintal da casa 7... varrendo, a essa hora.");
        }

        private void OnIntercom(Act6Usable u)
        {
            if (!talked) ThinkNow("O interfone... ninguém atende. Mas tem luz na casa 7.");
            else ThinkNow("Ele já disse tudo o que sabia.");
        }

        private void OnMorador(Act6Usable u)
        {
            if (talking || talked) return;
            StartCoroutine(MoradorTalk(u));
        }

        private IEnumerator MoradorTalk(Act6Usable u)
        {
            talking = true; u.Usable = false;
            if (playerController != null) playerController.CanMove = false;
            var mor = morador != null ? morador.GetComponentInChildren<Act6Morador>() : null;
            // ele fica parado, de frente para ela, em pose neutra (sem gesto)
            if (mor != null) mor.BeginTalk(playerController != null ? playerController.transform : Camera.main.transform);
            // (rodada 5) a câmera vai ao rosto dele e fecha devagar (zoom suave); volta ao normal no fim
            Vector3 face = mor != null ? mor.FacePoint : (morador != null ? morador.transform.position + Vector3.up * 1.6f : P + playerController.transform.forward);
            // a câmera que renderiza é a da cabeça da Clear (a "main" pode ser outra)
            var cam = playerController != null ? playerController.GetComponentInChildren<Camera>() : null;
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            float fov0 = cam != null ? cam.fieldOfView : 60f;
            Debug.Log($"[Act6] conversa: câmera {(cam != null ? cam.name : "nenhuma")} fov {fov0:0}");
            yield return LookAt(face, 0.9f);
            // (2026-12-13) close de cinema do diálogo presencial (mesmo de todos os atos), no lugar do zoom
            var faceCam = cam != null ? DialogueFaceCamera.For(cam) : null;
            Transform morRoot = mor != null ? mor.transform : (morador != null ? morador.transform : null);
            // altura dos olhos: a cabeça dele pende um pouco e a regra de cabeça baixa filmava de baixo
            if (faceCam != null && morRoot != null) faceCam.Focus(morRoot, false, false);
            var faceFollow = StartCoroutine(KeepOnFace(mor));
            ThoughtSystem.Instance?.Interrupt();
            string[] clear = {
                "Por favor, me ajuda... um homem me sequestrou. Meu carro ficou sem gasolina na estrada, aqui perto. Eu preciso de um telefone!",
                null,
                "Gasolina... onde?",
                "A polícia. Se eu conseguir sinal...",
                null };
            for (int i = 0; i < (moradorText?.Length ?? 0); i++)
            {
                string line = moradorText[i];
                float len = ReadTime(line);
                if (faceCam != null) faceCam.SetListening(false, line != null && line.Contains("..."));
                Act6Subtitles.Show("Morador", line, len + 0.4f);
                yield return new WaitForSeconds(len + 0.35f);
                if (i < clear.Length && clear[i] != null)
                {
                    if (faceCam != null) faceCam.SetListening(true);   // plano de reação enquanto a Clear fala
                    yield return SayClear(clear[i]);
                }
            }
            Act6Subtitles.Hide();
            StopCoroutine(faceFollow);
            if (faceCam != null)
            {
                faceCam.Release();
                float t0 = Time.time;
                while (faceCam.Busy && Time.time - t0 < 3f) yield return null;
            }
            if (playerController != null) playerController.CanMove = true;
            talked = true; talking = false;
            SetUsable(chargeUse, true);   // (rodada 5) agora a tomada da guarita libera
            // ele pega a vassoura de novo e volta a varrer (a varanda fica acesa)
            yield return new WaitForSeconds(1.2f);
            if (mor != null) mor.EndTalk();
            if (!phoneCharged) ThinkNow(charging ? "O celular está carregando na guarita." : "A guarita. A tomada... o celular.");
        }

        private void OnCharge(Act6Usable u)
        {
            if (phoneCharged) return;
            if (!charging) { StartCoroutine(ChargeRoutine(u)); return; }
        }

        private IEnumerator ChargeRoutine(Act6Usable u)
        {
            charging = true; u.Usable = false;
            if (chargingPhone != null) chargingPhone.SetActive(true);
            Play(chargePlug, 0.8f);
            ThinkNow("Vamos... liga.");
            float t0 = Time.time;
            yield return new WaitForSeconds(chargeSeconds * 0.5f);
            Think("A tela acendeu. Bateria... três por cento.");
            while (Time.time - t0 < chargeSeconds) yield return null;
            u.Prompt = "Pegar o celular"; u.Usable = true;
            Think("Nove por cento. Dá para uma ligação.");
            // espera ela pegar (Used chama OnCharge de novo → cai aqui pelo flag)
            u.Used -= OnCharge; bool got = false;
            void Take(Act6Usable x) { got = true; }
            u.Used += Take;
            while (!got) yield return null;
            u.Used -= Take; u.Usable = false;
            TheDelivery.Items.JourneyItems.Pick("phone", chargingPhone != null ? chargingPhone : phoneModel, "Celular");
            if (chargingPhone != null) chargingPhone.SetActive(false);
            Play(phoneTap, 0.7f);
            charging = false;
            GivePhone();
            ThinkNow("Sem sinal aqui embaixo. Mas a lanterna funciona.");
            Think("(F liga e desliga a lanterna.)");
        }

        private void OnMap(Act6Usable u)
        {
            ThinkNow("Um mapa feito à mão... o condomínio. A torre. A vila.");
            Think("\"Ela vem por aqui.\"");
            Think("Ele desenhou o meu caminho. Ele sabe para onde eu vou.");
        }

        // ------------------------------------------------------------------ Beat 4: a estação da torre
        private IEnumerator BeatStation()
        {
            yield return ResumeAt(stationEntry);
            if (!talked) talked = true;
            if (!phoneCharged) GivePhone();
            Checkpoint("station");
            Think("A estação da torre. O portão... arrombado.");
            // (2026-12-03) chegando: ela olha o celular — UMA barra, o sinal voltando
            yield return new WaitForSeconds(2.5f);
            StartCoroutine(PhoneGlance(3.2f));
            ThinkNow("Uma barra... o sinal tá voltando.");
            yield return new WaitForSeconds(3.6f);
            Think("Lá em cima da torre deve pegar melhor.");
            // (2026-12-03) sem atalho: o sinal só pega com ela em cima da torre (sem a escada, cai no raio antigo)
            bool saidMid = false, saidTop = false, boothSeen = false, genSeen = false;
            while (towerClimb != null ? !towerClimb.OnTop : !Near(signalSpot, signalRadius))
            {
                if (!boothSeen && stationBoothPoint != null && Near(stationBoothPoint, 4.2f))
                { boothSeen = true; Think("A guarita do Seu Amaro... tudo largado."); }
                if (!genSeen && stationGenPoint != null && Near(stationGenPoint, 4.5f))
                { genSeen = true; Think("O gerador... nenhum galão aqui. Só uma mancha de óleo no chão."); }
                if (towerClimb != null && towerClimb.Climbing && !saidMid && towerClimb.Height > 9f) { saidMid = true; Think("Não olha pra baixo... não olha pra baixo."); }
                yield return null;
            }
            if (towerClimb != null && !saidTop)
            {
                saidTop = true; yield return new WaitForSeconds(0.8f);
                // lá em cima: DUAS barras
                StartCoroutine(PhoneGlance(2.6f));
                yield return new WaitForSeconds(3.4f);
                ThinkNow("A cidade... dá pra ver daqui. Tão longe.");
                yield return new WaitForSeconds(3.2f);
            }
            yield return CallRoutine();
            if (towerClimb != null) Think("Preciso descer.");
            while (!noteRead) yield return null;
            Think("A vila velha. A trilha desce para lá.");
            while (!Near(villageZone, villageRadius)) yield return null;
            AdvanceToBeat(Act6Beat.Village);
        }

        private IEnumerator CallRoutine()
        {
            calling = true;
            if (playerController != null) playerController.CanMove = false;
            yield return SayClear("Duas barras! Liga... liga!");
            Play(phoneTap, 0.7f);
            Act6Subtitles.Show("", "<size=80%>Ligando para 190...</size>", 3.2f);
            if (dialRing != null) { phoneSpeaker.clip = dialRing; phoneSpeaker.loop = true; phoneSpeaker.volume = 0.6f; phoneSpeaker.Play(); }
            yield return new WaitForSeconds(4.2f);
            phoneSpeaker.Stop(); phoneSpeaker.loop = false;
            // a atendente
            for (int i = 0; i < (operatorText?.Length ?? 0); i++)
            {
                float len = ReadTime(operatorText[i]);
                Act6Subtitles.Show("Atendente (190)", operatorText[i], len + 0.4f);
                yield return new WaitForSeconds(len + 0.3f);
                if (i == 0)
                {
                    yield return SayClear("Eu fui sequestrada! Estou na estação da torre, no Morro do Facho, perto do Residencial Mirante!");
                    // a linha começa a chiar
                    if (callStatic != null) { phoneSpeaker.clip = callStatic; phoneSpeaker.loop = true; phoneSpeaker.volume = 0.18f; phoneSpeaker.Play(); }
                }
            }
            if (phoneSpeaker.isPlaying) phoneSpeaker.volume = 0.32f;
            yield return SayClear("Alô? Alô! Morro do Facho! A torre!");
            if (phoneSpeaker.loop) { phoneSpeaker.Stop(); phoneSpeaker.loop = false; }
            yield return new WaitForSeconds(0.9f);
            // o silêncio... e ele
            string[] after = { "...Não. Essa voz.", "Como você entrou na ligação?", "...", null };
            for (int i = 0; i < (leninText?.Length ?? 0); i++)
            {
                float len = ReadTime(leninText[i]);
                Act6Subtitles.Show("Lenin", leninText[i], len + 0.4f);
                yield return new WaitForSeconds(len + 0.4f);
                if (i < after.Length && after[i] != null && after[i] != "...") yield return SayClear(after[i]);
            }
            Play(callDrop, 0.8f);
            Act6Subtitles.Show("", "<size=80%>Chamada encerrada</size>", 2.2f);
            yield return new WaitForSeconds(2.2f);
            Act6Subtitles.Hide();
            if (playerController != null) playerController.CanMove = true;
            calling = false; called = true;
            if (stationNote != null) stationNote.SetActive(true);
            SetUsable(stationNoteUse, true);
            ThinkNow("Ele estava esperando a minha ligação.");
            Think("O galão... o morador disse que deixou perto do gerador.");
        }

        private void OnMug(Act6Usable u)
        {
            ThinkNow("A caneca do vigia... fria.");
            Think("Faz dias que ninguém sobe aqui.");
        }

        private void OnStationNote(Act6Usable u)
        {
            if (!called) return;
            noteRead = true; u.Usable = false;
            ThinkNow("Um bilhete no gerador... \"O galão está na vila velha.\"");
            Think("Essa letra... não é do vigia.");
        }

        // ------------------------------------------------------------------ Beat 5: a vila abandonada
        private IEnumerator BeatVillage()
        {
            yield return ResumeAt(villageEntry);
            if (!phoneCharged) GivePhone();
            called = noteRead = true;
            Checkpoint("village");
            SetUsable(jerrycanUse, !hasGas);
            if (truckTicking != null && !truckTicking.isPlaying) truckTicking.Play();
            StartStorm();
            villageHorror?.SetStormActive(true, playerController != null ? playerController.transform : null, lenin != null ? lenin.transform : null);
            Think("A vila velha... abandonada faz anos.");
            // a lanterna denuncia: o Lenin vê a luz de longe (PlayerLight). Ela apaga ao entrar; F acende de novo.
            if (flashlight != null && flashlight.On) { flashlight.On = false; Think("Se ele estiver aqui, vê a luz. Melhor apagar."); }
            bool truckSeen = false, plazaSeen = false, shedSeen = false;
            float t0 = Time.time, foundAt = -1f;
            while (!hasGas)
            {
                if (!truckSeen && truckTicking != null && Near(truckTicking.transform, 14f))
                { truckSeen = true; ThinkNow("Uma camionete. O capô ainda está quente..."); Think("Tem alguém aqui."); }
                // (2026-12-06) Aparição relâmpago: ao descer a rua rumo à praça, 1 clarão revela a silhueta muda do Lenin diante da capela; no seguinte ele sumiu
                if (villageHorror != null && !villageHorror.SilhouetteTeaseDone && lenin != null && !lenin.gameObject.activeSelf
                    && chapelPlazaPoint != null && Near(chapelPlazaPoint, 29f) && !Near(chapelPlazaPoint, 12.5f))
                {
                    silhouetteRoutine = StartCoroutine(SilhouetteTeaseWrapper());
                }
                if (!plazaSeen && chapelPlazaPoint != null && Near(chapelPlazaPoint, 11f))
                { plazaSeen = true; Think("São Bento... não sobrou ninguém aqui."); }
                if (!shedSeen && foundAt < 0f && shedBeaconPoint != null && Near(shedBeaconPoint, 19f))
                { shedSeen = true; Think("Tem um lampião aceso ali... no galpão de redes."); }
                // (2026-12-03) achou o galão: tem 15 s para pegar; passou disso, ele acorda e começa a ronda
                if (foundAt < 0f && jerrycanInVillage != null && Near(jerrycanInVillage.transform, 8f))
                { foundAt = Time.time; ThinkNow("O galão... ali, no galpão."); }
                bool teasing = villageHorror != null && villageHorror.IsTeasingSilhouette;
                if (!teasing && lenin != null && !lenin.gameObject.activeSelf && foundAt >= 0f && Time.time - foundAt > leninGrace)
                { WakeLenin(); ThinkNow("Passos... lá fora. Tem alguém andando na vila."); }
                // e se ela nem achar o galão, ele aparece do mesmo jeito
                if (!teasing && lenin != null && !lenin.gameObject.activeSelf && Time.time - t0 > 90f) WakeLenin();
                yield return null;
            }
            if (ambushRoutine != null) yield return ambushRoutine;
            else if (lenin != null && !lenin.gameObject.activeSelf) WakeLenin();
            Think("Agora o carro. A trilha volta pelo condomínio até a estrada.");
            while (!(car != null && Near(car.transform, 14f))) yield return null;
            AdvanceToBeat(Act6Beat.Escape);
        }

        private IEnumerator SilhouetteTeaseWrapper()
        {
            if (villageHorror == null) yield break;
            yield return villageHorror.PlaySilhouetteTease(lenin, storm, playerController != null ? playerController.transform : null);
            if (!hasGas && CurrentBeat == Act6Beat.Village)
                ThinkNow("Espera... tinha alguém parado ali na praça?!");
            silhouetteRoutine = null;
        }

        /// <summary>(2026-12-03) a TEMPESTADE: chuva forte, relâmpagos e trovões a partir da chegada na vila.</summary>
        private void StartStorm()
        {
            if (stormOn) return;
            stormOn = true;
            if (baseFog < 0f) baseFog = RenderSettings.fogDensity;
            if (storm != null) { storm.SetRaining(true); storm.FlashNow(); }
            if (stormWindSrc != null && !stormWindSrc.isPlaying) stormWindSrc.Play();
        }

        /// <summary>O galão NA MÃO (inventário + visual no handAnchor, como os itens dos outros atos).</summary>
        private void HoldJerrycan(bool hold)
        {
            if (jerrycanItem == null || playerController == null) return;
            var inv = playerController.GetComponentInChildren<PlayerInventory>(true) ?? FindAnyObjectByType<PlayerInventory>();
            if (inv == null) return;
            if (hold) inv.Add(jerrycanItem); else inv.Remove(jerrycanItem);
        }

        private void WakeLenin(Transform overrideSpawn = null)
        {
            if (lenin == null) return;
            var saw = lenin.GetComponent<Act6LeninChainsaw>();
            if (saw != null) saw.SilentMode = false;
            var sack = lenin.GetComponent<Act6LeninHeadSack>();
            if (sack != null) sack.SetSackVisible(CurrentBeat == Act6Beat.Village);
            var pat = lenin.GetComponent<PatrolBehavior>();
            if (pat != null) pat.enabled = true;
            var vis = lenin.GetComponent<AIVision>();
            if (vis != null) vis.enabled = true;
            var hear = lenin.GetComponent<AIHearing>();
            if (hear != null) hear.enabled = true;
            var ag = lenin.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (ag != null && !ag.enabled) ag.enabled = true;
            lenin.enabled = true;
            if (lenin.gameObject.activeSelf) return;
            Transform sp = overrideSpawn != null ? overrideSpawn : leninSpawn;
            Vector3 targetPos = sp != null ? sp.position : lenin.transform.position;
            Quaternion targetRot = sp != null ? sp.rotation : lenin.transform.rotation;
            if (UnityEngine.AI.NavMesh.SamplePosition(targetPos, out var navHit, 5f, UnityEngine.AI.NavMesh.AllAreas))
                targetPos = navHit.position;
            lenin.transform.SetPositionAndRotation(targetPos, targetRot);
            lenin.gameObject.SetActive(true);
            if (ag != null && ag.isActiveAndEnabled) ag.Warp(targetPos);
            lenin.ResumeFromDirector();
        }

        private void StowLenin()
        {
            if (lenin == null || !lenin.gameObject.activeSelf) return;
            lenin.SuspendForDirector();
            lenin.gameObject.SetActive(false);
        }

        private void OnJerrycan(Act6Usable u)
        {
            if (hasGas) return;
            hasGas = true; u.Usable = false;
            TheDelivery.Items.JourneyItems.Pick("jerrycan", jerrycanInVillage != null ? jerrycanInVillage : jerrycanItem != null ? jerrycanItem.HeldPrefab : u.gameObject,
                jerrycanItem != null ? jerrycanItem.DisplayName : "Galão de gasolina");
            if (jerrycanInVillage != null) jerrycanInVillage.SetActive(false);
            HoldJerrycan(true);
            Play(canPickup, 0.9f);
            // peso do galão cheio: reduz velocidade de corrida na fuga e ativa ofego/batimento
            if (playerController != null && baseRunSpeed > 0f)
                playerController.RunSpeed = baseRunSpeed * 0.86f;
            villageHorror?.SetCarryingGas(true);
            // o lampião da isca apaga na hora — escuridão total (dilema da lanterna!)
            villageHorror?.SnuffBaitLantern();
            if (silhouetteRoutine != null) { StopCoroutine(silhouetteRoutine); silhouetteRoutine = null; }
            if (villageHorror != null && villageHorror.IsTeasingSilhouette && lenin != null) lenin.gameObject.SetActive(false);
            ThinkNow("Cheio. Está pesado... o lampião apagou!");
            ambushRoutine = StartCoroutine(AmbushWakeRoutine(u.transform.position));
        }

        private IEnumerator AmbushWakeRoutine(Vector3 shedPos)
        {
            // 1,35 s só de chuva no breu após apagar o lampião, então clarão + rugido da motosserra na esquina!
            bool alreadyAwake = lenin != null && lenin.gameObject.activeSelf;
            if (!alreadyAwake)
                yield return new WaitForSeconds(1.35f);

            Transform sp = villageHorror != null && villageHorror.AmbushSpawnPoint != null ? villageHorror.AmbushSpawnPoint : leninSpawn;
            if (lenin != null && !lenin.gameObject.activeSelf)
                WakeLenin(sp);
            if (storm != null) storm.FlashNow();
            if (lenin != null && lenin.gameObject.activeSelf)
            {
                lenin.GetComponent<Act6LeninChainsaw>()?.TriggerDramaticRev(1.30f);
                lenin.InvestigateFromDirector(shedPos);
            }
            ThinkNow("Uma motosserra?! Ele estava esperando! Esconde!");
            ambushRoutine = null;
        }

        // ------------------------------------------------------------------ Beat 6: a fuga
        private IEnumerator BeatEscape()
        {
            if (car != null && car.Driver != null) { car.ScriptedInput = Vector2.zero; yield return car.ExitDriver(); }
            if (playerController != null) playerController.CanMove = true;
            if (!hasGas) { hasGas = true; if (jerrycanInVillage != null) jerrycanInVillage.SetActive(false); }
            TheDelivery.Items.JourneyItems.Grant("jerrycan");   // retomada/salto: o galão já está com ela
            HoldJerrycan(true);
            if (!stormOn) StartStorm();

            // Retomada / Seleção de Atos / Salto de debug: se a Clear não chegou a pé ao lado do carro na região da ponte,
            // estaciona o carro de forma segura na estrada e coloca a Clear em CarEntry olhando direto para ele.
            bool carStillAtStart = car != null && Vector3.Distance(car.transform.position, spawnPos) < 250f;
            bool arrivedAtCar = car != null && !carStillAtStart && Near(car.transform, 30f) && car.transform.position.y > -5f && Vector3.Distance(P, spawnPos) >= 40f;
            if (!arrivedAtCar)
            {
                bool needsPark = car != null && (!NearCarRest || carStillAtStart || car.transform.position.y < -5f);
                ParkAtBridge(force: needsPark);
                if (carEntry != null && playerController != null)
                {
                    Vector3 pos = carEntry.position + Vector3.up * 0.1f;
                    if (Physics.Raycast(carEntry.position + Vector3.up * 3f, Vector3.down, out var gh, 10f, ~0, QueryTriggerInteraction.Ignore))
                        pos = gh.point + Vector3.up * 0.08f;
                    Quaternion rot = carEntry.rotation;
                    if (car != null)
                    {
                        Vector3 toCar = car.transform.position - pos; toCar.y = 0f;
                        if (toCar.sqrMagnitude > 0.25f) rot = Quaternion.LookRotation(toCar.normalized);
                    }
                    var cc = playerController.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
                    playerController.transform.SetPositionAndRotation(pos, rot);
                    if (cc) cc.enabled = true;
                    playerController.SyncCameraState(0f, playerController.StandEyeHeight);
                }
            }
            Checkpoint("escape");
            SetUsable(fuelCapUse, true);
            Think("O carro. A tampa do tanque...");
            while (!refueled) yield return null;
            SetUsable(driverDoorUse, true);
            Think("Entra. Entra no carro!");
            while (!inCar) yield return null;
            // os faróis vão passar por ele, parado na beira da estrada
            if (lenin != null && leninRoadside != null)
            {
                var pat = lenin.GetComponent<PatrolBehavior>(); if (pat != null) pat.enabled = false;
                var ag = lenin.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (ag != null) ag.enabled = false;
                var sack = lenin.GetComponent<Act6LeninHeadSack>(); if (sack != null) sack.SetSackVisible(false);
                lenin.transform.SetPositionAndRotation(leninRoadside.position, leninRoadside.rotation);
                lenin.gameObject.SetActive(true);
                lenin.SuspendForDirector();
            }
            ThinkNow("Pegou! Vai... vai!");
            // ela dirige: estrada em frente, rumo à cidade. Os faróis passam pelo Lenin parado na beira da pista.
            Vector3 start = car != null ? car.transform.position : P;
            float t0 = Time.time; bool saw = false;
            while (car != null && Vector3.Distance(car.transform.position, start) < escapeDistance && Time.time - t0 < 45f)
            {
                if (!saw && lenin != null && leninRoadside != null && Vector3.Distance(car.transform.position, leninRoadside.position) < 26f)
                { saw = true; ThinkNow("Ele... parado ali. Só olhando."); }
                yield return null;
            }
            yield return Act6Subtitles.FadeBlack(1f, 2.5f);
            if (playerController != null) playerController.CanMove = false;
            if (car != null) car.ScriptedInput = Vector2.zero;
            if (GameManager.Instance != null)
            {
                SaveManager.CompleteAct(GameAct.ActHighway);
                ReleaseBeatRoutine();
                GameManager.Instance.GoToAct(GameAct.ActFinal, GameScene.Finale);
            }
            else
            {
                ReleaseBeatRoutine();
            }
        }

        private void OnFuelCap(Act6Usable u)
        {
            if (refueled || !hasGas) return;
            u.Usable = false;
            StartCoroutine(RefuelRoutine());
        }

        private IEnumerator RefuelRoutine()
        {
            if (playerController != null)
            {
                playerController.CanMove = false;
                if (baseRunSpeed > 0f) playerController.RunSpeed = baseRunSpeed;
            }
            villageHorror?.SetCarryingGas(false);
            HoldJerrycan(false);
            if (jerrycanAtCar != null)
            {
                jerrycanAtCar.SetActive(true);
                // assenta no chão de onde o carro parou (o carro muda de lugar no jogo)
                var jt = jerrycanAtCar.transform;
                if (Physics.Raycast(jt.position + Vector3.up * 1.5f, Vector3.down, out var gh, 4f, ~0, QueryTriggerInteraction.Ignore) && !gh.collider.transform.IsChildOf(car != null ? car.transform : jt))
                    jt.position = new Vector3(jt.position.x, gh.point.y, jt.position.z);
            }
            ThinkNow("Rápido... rápido.");
            Play(fuelPour, 1f);
            yield return new WaitForSeconds(fuelPour != null ? fuelPour.length : 5f);
            if (jerrycanAtCar != null) jerrycanAtCar.SetActive(false);
            if (playerController != null) playerController.CanMove = true;
            refueled = true;
        }

        private bool boardingCar;
        private void OnDriverDoor(Act6Usable u)
        {
            if (!refueled || inCar || boardingCar) return;
            boardingCar = true;
            u.Usable = false;
            StartCoroutine(BoardEscapeCarRoutine());
        }

        private IEnumerator BoardEscapeCarRoutine()
        {
            if (car != null)
            {
                yield return car.BoardForEscape(playerController, flashlight, () =>
                {
                    if (storm != null) storm.SetRaining(false);   // ao fechar a porta: chuva passa a soar abafada no teto
                });
            }
            else if (flashlight != null)
            {
                flashlight.On = false; flashlight.gameObject.SetActive(false);
            }
            if (storm != null) storm.SetRaining(false);
            inCar = true;
        }

        // ------------------------------------------------------------------ utilidades
        private IEnumerator FovTo(Camera c, float fov, float seconds)
        {
            float f0 = c.fieldOfView;
            for (float t = 0f; t < seconds; t += Time.deltaTime) { c.fieldOfView = Mathf.Lerp(f0, fov, Mathf.SmoothStep(0f, 1f, t / seconds)); yield return null; }
            c.fieldOfView = fov;
        }

        /// <summary>Durante a conversa o olhar acompanha o rosto dele (ele respira/mexe a cabeça no Idle).</summary>
        private IEnumerator KeepOnFace(Act6Morador mor)
        {
            if (mor == null || playerController == null) yield break;
            var body = playerController.transform; var head = playerController.CameraHolder;
            while (true)
            {
                Vector3 target = mor.FacePoint, flat = target - body.position; flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f)
                {
                    float pitch = -Mathf.Atan2(target.y - head.position.y, flat.magnitude) * Mathf.Rad2Deg;
                    body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(flat), Time.deltaTime * 3f);
                    head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(pitch, 0f, 0f), Time.deltaTime * 3f);
                    playerController.SyncCameraState(pitch, playerController.StandEyeHeight);
                }
                yield return null;
            }
        }

        private IEnumerator LookAt(Vector3 target, float seconds)
        {
            if (playerController == null) yield break;
            var body = playerController.transform; var head = playerController.CameraHolder;
            Vector3 flat = target - body.position; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) yield break;
            Quaternion b0 = body.rotation, b1 = Quaternion.LookRotation(flat);
            float pitch = -Mathf.Atan2(target.y - head.position.y, flat.magnitude) * Mathf.Rad2Deg;
            Quaternion h0 = head.localRotation, h1 = Quaternion.Euler(pitch, 0f, 0f);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                body.rotation = Quaternion.Slerp(b0, b1, k); head.localRotation = Quaternion.Slerp(h0, h1, k);
                yield return null;
            }
            body.rotation = b1; head.localRotation = h1;
            playerController.SyncCameraState(pitch, playerController.StandEyeHeight);
        }

        private static IEnumerator Slide(Transform t, Vector3 to, float seconds, bool easeOut)
        {
            Vector3 from = t.localPosition;
            for (float e = 0f; e < seconds; e += Time.deltaTime)
            {
                float k = e / seconds; k = easeOut ? 1f - (1f - k) * (1f - k) : Mathf.SmoothStep(0f, 1f, k);
                t.localPosition = Vector3.Lerp(from, to, k); yield return null;
            }
            t.localPosition = to;
        }

        private static IEnumerator Turn(Transform t, Quaternion to, float seconds)
        {
            Quaternion from = t.localRotation;
            for (float e = 0f; e < seconds; e += Time.deltaTime) { t.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, e / seconds)); yield return null; }
            t.localRotation = to;
        }

        private static IEnumerator LampOn(Light l, float delay)
        {
            yield return new WaitForSeconds(delay);
            float target = l.intensity > 0f ? l.intensity : 1f;
            l.enabled = true;
            for (int i = 0; i < 3; i++) { l.intensity = target; yield return new WaitForSeconds(Random.Range(0.05f, 0.15f)); l.intensity = 0f; yield return new WaitForSeconds(Random.Range(0.05f, 0.2f)); }
            l.intensity = target;
        }

        private static IEnumerator LampOff(Light l, float seconds)
        {
            float from = l.intensity;
            for (float e = 0f; e < seconds; e += Time.deltaTime) { l.intensity = Mathf.Lerp(from, 0f, e / seconds); yield return null; }
            l.enabled = false; l.intensity = from;
        }
    }
}
