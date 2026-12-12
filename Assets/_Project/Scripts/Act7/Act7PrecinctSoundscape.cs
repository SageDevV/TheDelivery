using System.Collections;
using TheDelivery.FX;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — som da Delegacia (2026-12-12, "mais realismo e tensão"). Tudo com takes do ElevenLabs reaproveitados.
    /// <list type="bullet">
    /// <item>Room tone das fluorescentes + ar-condicionado: segue a energia (cai nas piscadas, morre no apagão).</item>
    /// <item>Rádio da mesa do policial: rajadas de squelch e chiado (SEM vozes), de tempos em tempos, só com energia.</item>
    /// <item>Lá dentro, a chuva e a cidade ficam abafadas (passa-baixa); com a porta de aço fechada, bem mais.</item>
    /// </list>
    /// </summary>
    public sealed class Act7PrecinctSoundscape : MonoBehaviour
    {
        [SerializeField] private Act7PrecinctInterior interior;

        [Header("Room tone")]
        [SerializeField] private AudioClip roomTone;
        [SerializeField] private float roomToneVolume = 0.42f;
        [SerializeField] private Vector3 roomTonePos = new Vector3(50f, 2.4f, 418f);

        [Header("Rádio da mesa (sem vozes)")]
        [SerializeField] private AudioClip[] radioBursts;
        [SerializeField] private float radioVolume = 0.42f;
        [SerializeField] private Vector3 radioOffsetFromCop = new Vector3(0.55f, 1.0f, 0.25f);
        [SerializeField] private Vector2 radioIdleInterval = new Vector2(9f, 19f);

        [Header("Abafamento do lado de fora")]
        [Tooltip("Interior coberto (saguão + corredor + fundos).")]
        [SerializeField] private Bounds inside = new Bounds(new Vector3(50f, 3f, 420.6f), new Vector3(28.4f, 8f, 16.4f));
        [Tooltip("Z da porta de aço: ao sul dela fica a antessala (entre a porta de vidro e a de aço).")]
        [SerializeField] private float securityDoorZ = 414.6f;
        [SerializeField] private float cutoffVestibule = 3200f;
        [SerializeField] private float cutoffDoorOpen = 2300f;
        [SerializeField] private float cutoffDoorClosed = 620f;

        /// <summary>Rajadas automáticas do rádio (a cutscene desliga nos silêncios e dispara as suas).</summary>
        public bool RadioIdle { get; set; } = true;

        private AudioSource toneSrc, radioSrc;
        private AudioLowPassFilter rainLp, cityLp;
        private float cutoff = 22000f, nextRadio;
        private int lastBurst = -1;

        private void Start()
        {
            if (interior == null) interior = GetComponent<Act7PrecinctInterior>();
            if (roomTone != null)
            {
                toneSrc = Make("DelegaciaRoomTone", roomTonePos, 1f, 7f, 17f);
                toneSrc.clip = roomTone; toneSrc.loop = true; toneSrc.volume = 0f; toneSrc.priority = 90;
                toneSrc.time = Random.Range(0f, roomTone.length * 0.9f);
                toneSrc.Play();
            }
            Vector3 radioPos = interior != null && interior.CopRoot != null ? interior.CopRoot.position + radioOffsetFromCop : new Vector3(50.5f, 1.5f, 419f);
            radioSrc = Make("RadioDaMesa", radioPos, 1f, 1.2f, 15f);
            nextRadio = Time.time + Random.Range(3f, 7f);
        }

        private void Update()
        {
            float main = interior != null ? interior.MainLevel : 1f;
            if (toneSrc != null) toneSrc.volume = roomToneVolume * main;
            if (radioSrc != null && main < 0.2f && radioSrc.isPlaying) radioSrc.Stop();   // sem energia o rádio morre no meio
            if (RadioIdle && main > 0.9f && Time.time >= nextRadio && IsListenerNear(radioSrc, 16f))
            {
                RadioBurst(Random.Range(0.75f, 1f));
            }
            UpdateMuffle();
        }

        /// <summary>Uma rajada do rádio da mesa (squelch + chiado). Sem energia, nada.</summary>
        public void RadioBurst(float volume01 = 1f)
        {
            nextRadio = Time.time + Random.Range(radioIdleInterval.x, radioIdleInterval.y);
            if (radioSrc == null || radioBursts == null || radioBursts.Length == 0) return;
            if (interior != null && interior.MainLevel < 0.5f) return;
            int i = Random.Range(0, radioBursts.Length);
            if (radioBursts.Length > 1 && i == lastBurst) i = (i + 1) % radioBursts.Length;
            lastBurst = i;
            if (radioBursts[i] == null) return;
            radioSrc.pitch = Random.Range(0.97f, 1.03f);
            radioSrc.PlayOneShot(radioBursts[i], radioVolume * volume01);
        }

        // ------------------------------------------------------------------ chuva / cidade abafadas lá dentro

        private void UpdateMuffle()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position;
            float target = 22000f;
            if (inside.Contains(p))
            {
                if (p.z < securityDoorZ) target = cutoffVestibule;
                else
                {
                    float open = interior != null && interior.SecurityDoor != null ? interior.SecurityDoor.Open01 : 1f;
                    target = Mathf.Lerp(cutoffDoorClosed, cutoffDoorOpen, Mathf.Sqrt(open));
                }
            }
            // anda em escala logarítmica (a porta fechando "corta" a rua de forma audível, sem degrau)
            float lc = Mathf.Log(cutoff), lt = Mathf.Log(target);
            cutoff = Mathf.Exp(Mathf.MoveTowards(lc, lt, Time.deltaTime * 2.2f));
            if (rainLp == null || cityLp == null) Hook();
            Set(rainLp); Set(cityLp);
        }

        private void Set(AudioLowPassFilter f)
        {
            if (f == null) return;
            bool on = cutoff < 20000f;
            if (f.enabled != on) f.enabled = on;
            f.cutoffFrequency = cutoff;
        }

        private float nextHook;
        private void Hook()
        {
            if (Time.time < nextHook) return;
            nextHook = Time.time + 2f;
            if (rainLp == null)
            {
                var rc = FindAnyObjectByType<RainController>();
                if (rc != null && rc.ClipSource != null) rainLp = Filter(rc.ClipSource);
            }
            if (cityLp == null)
            {
                var dir = FindAnyObjectByType<TheDelivery.Narrative.Act7Director>();
                if (dir != null && dir.CityBedSource != null) cityLp = Filter(dir.CityBedSource);
            }
        }

        private static AudioLowPassFilter Filter(AudioSource s)
        {
            var f = s.GetComponent<AudioLowPassFilter>();
            if (f == null) { f = s.gameObject.AddComponent<AudioLowPassFilter>(); f.enabled = false; }
            f.lowpassResonanceQ = 1f;
            return f;
        }

        private void OnDisable()
        {
            if (rainLp != null) rainLp.enabled = false;
            if (cityLp != null) cityLp.enabled = false;
            cutoff = 22000f;
        }

        private static bool IsListenerNear(AudioSource s, float r)
        {
            var cam = Camera.main;
            return s != null && cam != null && (cam.transform.position - s.transform.position).sqrMagnitude < r * r;
        }

        private AudioSource Make(string n, Vector3 pos, float spatial, float min, float max)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = spatial; s.minDistance = min; s.maxDistance = max;
            s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0f;
            return s;
        }
    }
}
