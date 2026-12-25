using System.Collections;
using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// O final do pesadelo (2026-12-24). A porta que encerra a fuga bate e a criatura fica do outro lado; o corredor das que
    /// CHORAM (paradas, olhando para o chão; algumas pedem ajuda); a sala do pentagrama, com um único ponto de luz e as TVs no
    /// chuvisco; a última porta, que dá na beira. Elas não atacam: quem passa por elas só ouve. O <see cref="NightmareDirector"/>
    /// conduz (beat TheWake); aqui ficam luz, vozes e TVs. Montado pelo NightmareWakeSetup.
    /// </summary>
    public sealed class NightmareWake : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Mourner
        {
            public Transform body; [Tooltip("Choro em laço (nem todas).")] public AudioSource cry;
            [Tooltip("Cochicha em vez de chorar: o corpo não soluça.")] public bool whispers; [Tooltip("Gemido sem palavra, uma vez, quando ela passa rente (nem todas).")] public AudioClip plea; public AudioSource mouth;
            [System.NonSerialized] public bool said; [System.NonSerialized] public float level;
            [System.NonSerialized] public Animator anim; [System.NonSerialized] public Vector3 home, off, vel; [System.NonSerialized] public Quaternion face, rest; [System.NonSerialized] public float pace, still, turn;
        }

        [SerializeField] private NightmareDirector director;
        [SerializeField] private Transform player;
        [SerializeField] private NightmareMazeDoor entry, exit;
        [SerializeField] private Mourner[] mourners = new Mourner[0];
        [Tooltip("Calhas do corredor, na ordem do caminho.")] [SerializeField] private Transform[] lamps = new Transform[0];
        [SerializeField] private AudioClip[] lampBuzz = new AudioClip[0];
        [Header("Sala")]
        [SerializeField] private Transform centre;
        [SerializeField] private Light spot;
        [SerializeField] private NightmareTvWall tvs; [SerializeField] private NightmareRitualTech tech;
        [SerializeField] private Light[] glows = new Light[0];
        [SerializeField] private AudioSource[] statics = new AudioSource[0];
        [SerializeField] private AudioSource hum;
        [Tooltip("A luzinha da última porta: só acende depois do pentagrama.")] [SerializeField] private GameObject[] exitLamp = new GameObject[0];
        [Header("A porta que encerra a fuga")]
        [Tooltip("Pancadas da criatura do outro lado: segundos depois de a porta bater.")] [SerializeField] private float[] pounds = { 0.55f, 1.05f, 1.75f, 3.1f };
        [SerializeField] private float darkness = 4.4f;
        [Tooltip("A entrada desaba depois das pancadas.")] [SerializeField] private NightmareCollapse collapse; [Tooltip("Segundos depois de a porta bater.")] [SerializeField] private float collapseAt = 2.35f;
        /// <summary>O ritual manda na sala daqui em diante (NightmareRitual).</summary>
        public bool Ritual { get; private set; }
        private float rage, pull, ambienceRitual; private bool wave = true;
        public NightmareCocoon Cocoon => tech != null ? tech.Cocoon : null; public NightmareCollapse Collapse => collapse; public NightmareTvWall Tvs => tvs; public Light Spot => spot; public GameObject[] ExitLamp => exitLamp;
        public void Handover() { StopAllCoroutines(); Ritual = true; revealed = lit = true; if (!running) { running = true; clock = 0f; } if (spot != null) spot.enabled = true; foreach (var g in glows) g.enabled = true; foreach (var s in statics) if (s.clip != null && !s.isPlaying) s.Play(); if (hum != null && hum.clip != null && !hum.isPlaying) hum.Play(); }
        /// <summary>TVs ligadas, luz do teto, volume da sala, fúria do chuvisco, imagem puxada, trilha.</summary>
        public void Room(float tv, float light, float quiet, float fury, float pulled, float score) { tvWant = tv; dim = light; roomQuiet = quiet; rage = fury; pull = pulled; ambienceRitual = score; }
        /// <summary>Apaga ou acende as TVs de uma vez (sem onda).</summary>
        public void Snap(float tv, bool inWave) { wave = inWave; if (!inWave) tvOn = tv; tvWant = tv; }

        [Header("A multidão")]
        [Tooltip("A fresta por onde se passa, da porta à sala (o robô de teste segue por ela).")] [SerializeField] private Vector3[] lane = new Vector3[0];
        [Tooltip("Meia largura do corredor em que os corpos podem ser empurrados.")] [SerializeField] private float halfWidth = 2.45f;
        [Tooltip("Quanto um corpo cede quando ela força a passagem (m).")] [SerializeField] private float give = 0.34f;
        public Vector3[] Lane => lane;
        /// <summary>0 = livre; 1 = espremida entre eles (o diretor encurta o passo).</summary>
        public float Squeeze { get; private set; }
        [Tooltip("A trilha do ato: some quando a porta bate (sobram as pancadas e o choro) e volta quando a última porta abre.")] [SerializeField] private AudioSource ambience;
        [SerializeField, Range(0f, 1f)] private float ambienceDark = 0.06f, ambienceLit = 0.16f;
        private float ambienceVolume = -1f; private bool ducking;
        private void Duck(float dt) { if (!ducking || ambience == null) return; float to = ambienceVolume * (Ritual ? ambienceRitual : Leaving ? 1f : lit ? ambienceLit : ambienceDark); ambience.volume = Mathf.MoveTowards(ambience.volume, to, ambienceVolume * dt / (Leaving ? 2.5f : 1.2f)); if (Leaving && !Ritual && ambience.volume >= to - 0.001f) ducking = false; }
        private Color sceneFog; private Camera eye;

                private Light[][] lampLights; private float[][] lampPower; private float[] glowPower, lampOn; private float spotPower, tvOn, tvWant, clock, nextPlea, roomQuiet = 1f;
        private bool running, lit, revealed; private float[] staticVolume, cryVolume; private float humVolume;

        public NightmareMazeDoor Entry => entry;
        public NightmareMazeDoor Exit => exit;
        public Transform Centre => centre;
        public Mourner[] Mourners => mourners;
        /// <summary>Metros depois da porta que encerra a fuga.</summary>
        public float Along => entry == null || player == null ? 0f : Vector3.Dot(player.position - entry.transform.position, entry.transform.forward);
        /// <summary>Ela já passou pela porta: a fuga acabou.</summary>
        public bool Crossed => entry != null && entry.IsOpenOrOpening && Along > 0.75f && Along < 6f;
        /// <summary>A última porta está abrindo.</summary>
        public bool Leaving => exit != null && exit.IsOpenOrOpening;
        public bool Revealed => revealed;
        private float RoomS => Vector3.Dot(centre.position - entry.transform.position, entry.transform.forward);

        private void Awake()
        {
            sceneFog = RenderSettings.fogColor; foreach (var m in mourners) if (m.body != null) { m.anim = m.body.GetComponentInChildren<Animator>(true); m.home = m.body.position; m.face = m.rest = m.body.rotation; }
            lampLights = new Light[lamps.Length][]; lampPower = new float[lamps.Length][]; lampOn = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++) { lampLights[i] = lamps[i].GetComponentsInChildren<Light>(true); lampPower[i] = new float[lampLights[i].Length]; for (int k = 0; k < lampLights[i].Length; k++) lampPower[i][k] = lampLights[i][k].intensity; }
            glowPower = new float[glows.Length]; for (int i = 0; i < glows.Length; i++) glowPower[i] = glows[i].intensity; spotPower = spot != null ? spot.intensity : 0f;
            staticVolume = new float[statics.Length]; for (int i = 0; i < statics.Length; i++) staticVolume[i] = statics[i].volume; cryVolume = new float[mourners.Length]; for (int i = 0; i < mourners.Length; i++) cryVolume[i] = mourners[i].cry != null ? mourners[i].cry.volume : 0f; humVolume = hum != null ? hum.volume : 0f;
        }

        private void Start() { Sleep(); }

        /// <summary>Tudo apagado e mudo: ninguém gasta nada ali enquanto a Clear está longe.</summary>
        private void Sleep()
        {
            if (Cocoon != null) Cocoon.Quiet(); running = lit = revealed = Ritual = false; rage = pull = 0f; wave = true; if (collapse != null) collapse.ResetAll(); tvOn = tvWant = 0f; foreach (var l in lampLights) foreach (var q in l) q.enabled = false; if (spot != null) spot.enabled = false; foreach (var g in glows) g.enabled = false;
            foreach (var o in exitLamp) if (o != null) o.SetActive(false); foreach (var m in mourners) { m.said = false; if (m.body != null) m.body.gameObject.SetActive(false); if (m.cry != null) m.cry.Stop(); } foreach (var s in statics) s.Stop(); if (hum != null) hum.Stop(); Screens(0f);
        }

        public void Begin()
        {
            if (running) return; running = true; if (ambience != null) { if (ambienceVolume < 0f) ambienceVolume = ambience.volume; ducking = true; } clock = 0f; nextPlea = 0f; roomQuiet = 1f; for (int i = 0; i < lampOn.Length; i++) lampOn[i] = 0f;
            foreach (var m in mourners) if (m.body != null) { m.off = m.vel = Vector3.zero; m.still = m.turn = 0f; m.face = m.rest; m.body.SetPositionAndRotation(m.home, m.rest); m.body.gameObject.SetActive(true); m.pace = Random.Range(0.86f, 1.12f); if (m.anim != null) { m.anim.Play(0, 0, Random.value); m.anim.speed = m.pace; } }
            StartCoroutine(Shut());
        }

        /// <summary>A porta bate atrás dela; do outro lado a criatura esmurra, cada vez mais longe uma da outra, e desiste.</summary>
        private IEnumerator Shut()
        {
            if (entry.IsOpenOrOpening) entry.Shut(); float t = 0f;
            if (collapse != null) collapse.Threaten(false);
            foreach (float at in pounds) { if (collapse != null && at > collapseAt - 0.3f) break; while (t < at) { t += Time.deltaTime; yield return null; } entry.Pound(at >= pounds[pounds.Length - 1] ? 0.45f : 1f); if (collapse != null) collapse.Threaten(true); }
            if (collapse != null) { while (t < collapseAt) { t += Time.deltaTime; yield return null; } entry.Pound(1f); collapse.Threaten(true); collapse.Begin(); float t2 = 0f; while (t2 < 1.3f) { t2 += Time.deltaTime; yield return null; } entry.Bury(); t = 0f; while (t < 3.6f) { t += Time.deltaTime; yield return null; } }
            else while (t < darkness) { t += Time.deltaTime; yield return null; }
            foreach (var m in mourners) if (m.cry != null && m.cry.clip != null) { m.cry.time = Random.value * m.cry.clip.length * 0.95f; m.cry.volume = 0f; m.level = 0f; m.cry.Play(); }
            yield return new WaitForSeconds(1.1f);   // primeiro ela só ouve
            lit = true; if (spot != null) { spot.enabled = true; } tvWant = 1f; foreach (var g in glows) g.enabled = true; foreach (var s in statics) if (s.clip != null) { s.time = Random.value * s.clip.length * 0.9f; s.Play(); } if (hum != null && hum.clip != null) hum.Play();
        }

        private void Update()
        {
            if (!running) return; float dt = Time.deltaTime; clock += dt; float s = Along, room = RoomS; Duck(dt); Crowd(dt, s);
            for (int i = 0; i < lamps.Length; i++)
            {
                float at = Vector3.Dot(lamps[i].position - entry.transform.position, entry.transform.forward); bool want = lit && s > at - 12f && s < at + 9.5f; float was = lampOn[i]; lampOn[i] = Mathf.MoveTowards(was, want ? 1f : 0f, dt / (want ? 0.55f : 0.35f));
                if (want && was <= 0f && lampBuzz.Length > 0) AudioSource.PlayClipAtPoint(lampBuzz[i % lampBuzz.Length], lamps[i].position, 0.8f);
                // pega no tranco; acesa, treme de leve
                float k = lampOn[i] >= 1f ? 0.86f + 0.14f * Mathf.PerlinNoise(Time.time * 7f, i * 9.3f) : Mathf.PerlinNoise(Time.time * 26f, i * 5.1f) < 0.42f + 0.25f * (1f - lampOn[i]) ? 0f : lampOn[i];
                for (int q = 0; q < lampLights[i].Length; q++) { lampLights[i][q].enabled = k > 0.01f; lampLights[i][q].intensity = lampPower[i][q] * k; }
            }
            // choram o tempo todo, também coladas nela; as de trás baixam; na sala, silêncio
            float hush = Mathf.Clamp01((room - 11f - s) / 6f); bool speaking = false;
            for (int i = 0; i < mourners.Length; i++) { var m = mourners[i]; if (m.mouth != null && m.mouth.isPlaying) speaking = true; if (m.cry == null || !m.cry.isPlaying) continue; float a = Vector3.Dot(m.body.position - entry.transform.position, entry.transform.forward); m.level = Mathf.MoveTowards(m.level, (a > s - 3f ? 1f : 0.4f) * hush, dt / 1.6f); m.cry.volume = cryVolume[i] * m.level; }
            if (lit && !speaking && Time.time > nextPlea) foreach (var m in mourners)
            {
                if (m.said || m.plea == null || m.mouth == null) continue; Vector3 v = m.body.position - player.position; v.y = 0f; if (v.sqrMagnitude > 9f) continue;
                m.said = true; m.mouth.PlayOneShot(m.plea); nextPlea = Time.time + m.plea.length + Random.Range(0.6f, 1.6f); break;
            }
            // a sala
            tvOn = Mathf.MoveTowards(tvOn, tvWant, dt / (tvWant > tvOn ? (wave ? 2.4f : 0.5f) : 0.22f)); Screens(tvOn);
            for (int i = 0; i < glows.Length; i++) { if (!glows[i].enabled) continue; float n = Mathf.PerlinNoise(Time.time * 15f, i * 3.7f); float strobe = rage > 0f && Mathf.PerlinNoise(Time.time * 21f, i * 11.3f) > 0.62f ? 1f + 2.2f * rage : 1f + 0.7f * rage; glows[i].intensity = glowPower[i] * tvOn * Mathf.Lerp(0.55f, 1.25f, n) * strobe; }
            for (int i = 0; i < statics.Length; i++) { statics[i].volume = Mathf.Min(1f, staticVolume[i] * tvOn * roomQuiet * (1f + 1.2f * rage)); statics[i].pitch = 1f + 0.10f * rage + 0.03f * Mathf.Sin(i * 2.1f); } if (hum != null) hum.volume = humVolume * roomQuiet * Mathf.Clamp01((s - (room - 26f)) / 14f);
            if (spot != null && spot.enabled) { float want = spotPower * dim * (0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 5f, 2.2f)); spot.intensity = Mathf.Lerp(spot.intensity, want, 1f - Mathf.Exp(-dt * 9f)); }
            if (lit && !revealed && !Ritual && s > room - 1.6f) { revealed = true; StartCoroutine(Reveal()); }
        }

        /// <summary>
        /// Ela entre os corpos. Encostou: o corpo cede, balança e volta; o passo dela encurta. Os mais próximos PARAM de chorar enquanto
        /// ela passa (o silêncio anda junto com ela) e, fora da vista, os que ficaram para trás se viram na direção dela e fecham a
        /// fresta, sempre olhando para o chão. Ninguém ataca.
        /// </summary>
        private void Crowd(float dt, float s)
        {
            if (eye == null) eye = Camera.main; Vector3 me = player.position, fwd = entry.transform.forward, side = entry.transform.right, o = entry.transform.position; float press = 0f;
            foreach (var m in mourners)
            {
                if (m.body == null) continue; Vector3 at = m.home + m.off, v = at - me; v.y = 0f; float d = v.magnitude; bool near = d < 1.35f;
                if (m.cry != null && !m.whispers && m.anim != null && d < 16f) { float q = Sob(Time.time * m.pace + m.home.x * 7.3f + m.home.z * 3.1f) * (1f - m.still); m.anim.transform.localRotation = Quaternion.Euler(q * 3.4f, 0f, q * 0.8f); m.anim.transform.localPosition = Vector3.down * (q * 0.022f); }   // soluça de sacudir o corpo
                float hold = Mathf.MoveTowards(m.still, near ? 1f : 0f, dt / (near ? 0.35f : 2.2f)); if (hold != m.still) { m.still = hold; if (m.anim != null) m.anim.speed = m.pace * (1f - hold); }
                if (d > 12f && m.vel == Vector3.zero) continue;
                bool seen = eye != null && Vector3.Dot(eye.transform.forward, (at - eye.transform.position).normalized) > 0.35f; bool behind = Vector3.Dot(at - me, fwd) < -0.9f;
                Vector3 want = Vector3.zero; if (d < 0.70f) { press += Mathf.Clamp01((0.78f - d) / 0.16f) + (m.vel.magnitude > 0.15f ? 0.35f : 0f); Vector3 aside = v - fwd * Vector3.Dot(v, fwd) * 0.8f; want = m.off + aside.normalized * (0.70f - d) * 1.6f; } else if (d < 1.1f) want = m.off; else if (behind && !seen && s < RoomS - 14f) { float u = Vector3.Dot(m.home - o, side), lu = LaneU(at, o, fwd, side); want = side * Mathf.Clamp(lu - u, -0.30f, 0.30f) * (Mathf.Abs(lu - u) < 1.1f ? 1f : 0f); if (d < 2.0f) want = m.off; }
                want = Vector3.ClampMagnitude(want, give); float hu = Vector3.Dot(m.home - o, side), wu = Mathf.Clamp(hu + Vector3.Dot(want, side), -halfWidth, halfWidth); want += side * (wu - hu - Vector3.Dot(want, side));
                Vector3 was = m.off; m.off = Vector3.SmoothDamp(m.off, want, ref m.vel, d < 0.78f ? 0.16f : 0.9f, 1.3f, dt); if (m.vel.sqrMagnitude < 1e-5f && (m.off - want).sqrMagnitude < 1e-5f) m.vel = Vector3.zero;
                if (behind && !seen && d > 1.0f && s < RoomS - 10f) m.face = Quaternion.LookRotation(-v); m.turn = Quaternion.Angle(m.body.rotation, m.face);
                if ((was - m.off).sqrMagnitude < 1e-9f && m.turn < 0.5f) continue; Vector3 lean = Vector3.ClampMagnitude(m.vel, 0.8f); Quaternion yaw = Quaternion.RotateTowards(Quaternion.Euler(0f, m.body.eulerAngles.y, 0f), m.face, seen ? 0f : 140f * dt);
                m.body.SetPositionAndRotation(m.home + m.off, Quaternion.AngleAxis(lean.magnitude * 9f, Vector3.Cross(Vector3.up, lean.sqrMagnitude > 1e-6f ? lean.normalized : fwd)) * yaw);
            }
            Squeeze = Mathf.MoveTowards(Squeeze, Mathf.Clamp01(press / 1.4f), dt * 2.5f);
        }
        /// <summary>Três ou quatro soluços curtos, uma puxada de ar comprida, e de novo.</summary>
        private static float Sob(float t) { float c = Mathf.Repeat(t, 3.6f); return c < 1.5f ? Mathf.Pow(Mathf.Abs(Mathf.Sin(c / 1.5f * Mathf.PI * 4f)), 2f) * (1f - 0.35f * c) : c < 2.7f ? -0.45f * Mathf.Sin((c - 1.5f) / 1.2f * Mathf.PI) : 0f; }
        private float LaneU(Vector3 p, Vector3 o, Vector3 fwd, Vector3 side) { if (lane.Length == 0) return 0f; float s = Vector3.Dot(p - o, fwd), best = 1e9f, u = 0f; for (int i = 0; i < lane.Length; i++) { float q = Mathf.Abs(Vector3.Dot(lane[i] - o, fwd) - s); if (q < best) { best = q; u = Vector3.Dot(lane[i] - o, side); } } return u; }
        /// <summary>O azul da névoa distante do sonho não existe aqui dentro: longe é preto.</summary>
        private void LateUpdate() { if (running && (!Leaving || Ritual)) RenderSettings.fogColor = new Color(0.006f, 0.007f, 0.008f); else if (fogged) RenderSettings.fogColor = sceneFog; fogged = running && (!Leaving || Ritual); }
        private bool fogged;

        private float dim = 1f;
        /// <summary>Ela pisa no pentagrama: as TVs morrem juntas, a luz cai, o casulo bate sozinho em cima dela, e a luzinha da última porta acende no fundo.</summary>
        private IEnumerator Reveal()
        {
            yield return new WaitForSeconds(0.9f); wave = false; tvWant = 0f; dim = 0.10f; roomQuiet = 0.35f; yield return new WaitForSeconds(0.45f); if (Cocoon != null) Cocoon.Throb(0.95f); yield return new WaitForSeconds(1.55f); if (Cocoon != null) Cocoon.Throb(0.6f); yield return new WaitForSeconds(0.9f);
            if (lampBuzz.Length > 0 && exitLamp.Length > 0) AudioSource.PlayClipAtPoint(lampBuzz[lampBuzz.Length - 1], exitLamp[0].transform.position, 1f);
            foreach (float w in new[] { 0.07f, 0.16f, 0.05f, 0.10f, 0.05f }) { foreach (var o in exitLamp) if (o != null) o.SetActive(!o.activeSelf); yield return new WaitForSeconds(w); }
            foreach (var o in exitLamp) if (o != null) o.SetActive(true); yield return new WaitForSeconds(1.1f); wave = true; tvOn = 0f; tvWant = 1f; dim = 0.55f; roomQuiet = 0.8f;
        }

        /// <summary>A última porta abriu: a sala morre atrás dela.</summary>
        public void Leave() { StopAllCoroutines(); foreach (var o in exitLamp) if (o != null) o.SetActive(false); tvWant = 0f; dim = 0f; roomQuiet = 0f; }

        /// <summary>Some com tudo (o mundo vermelho e a queda não têm sala).</summary>
        public void End() { StopAllCoroutines(); if (ducking && ambience != null) { ambience.volume = ambienceVolume; ducking = false; } if (running) Sleep(); dim = 1f; }

        private void Screens(float on) { if (tvs != null) tvs.Set(on, wave ? 1f : 0f, rage, pull); if (tech != null) tech.Set(on, rage, pull); }
    }
}
