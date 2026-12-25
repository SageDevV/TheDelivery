using System.Collections;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace TheDelivery.FX
{
    /// <summary>
    /// Os DOIS sustos do trajeto do pesadelo (refeitos em 2026-12-24), só com a ENTIDADE DAS SOMBRAS:
    /// <list type="number">
    /// <item>caminhada, corredor repetido, já perto da porta: a lâmpada pisca e ela já está saltando de diante da porta.</item>
    /// <item>fuga, reta final: a lâmpada pisca e ela já está saindo de dentro da parede, ao lado da Clear.</item>
    /// </list>
    /// Ela é humana na forma, toda preta e sem rosto (pedido): só silhueta, por isso a luz volta estourada ATRÁS dela em vez de apagar.
    /// Ela aparece sem nenhum aviso, já no bote. O terror vem depois do golpe: na caminhada ela DERRUBA a Clear e fica em cima dela (câmera no
    /// chão, ~6 s sem controle, nada ameaça nesse tempo); na fuga ela GRUDA e a esfrega na parede oposta, com o controle na mão do jogador.
    /// Uma vez cada. Som próprio dela. Montado pelo NightmareScaresSetup.
    /// </summary>
    [DefaultExecutionOrder(900)]   // depois do Animator e do PlayerController
    public sealed class NightmareScares : MonoBehaviour
    {
        [SerializeField] private NightmareDirector director;
        [SerializeField] private NightmareMaze maze;
        [SerializeField] private PlayerController player;
        [SerializeField] private AudioClip hit;
        [Tooltip("Os ossos dela estalando enquanto se arma (opcional).")] [SerializeField] private AudioClip bones;
        [Tooltip("O fôlego dela depois do primeiro susto.")] [SerializeField] private AudioClip gasp;
        [Tooltip("Do baque no chão ao segundo golpe, no tempo do clipe Loom (impacto, coração, três estalos, dedos).")] [SerializeField] private AudioClip falling;
        [Tooltip("A parede oposta: baque e raspão.")] [SerializeField] private AudioClip dragging;
        [SerializeField] private AudioClip ring, breathing, getUp;

        [Header("A entidade")]
        [SerializeField] private GameObject entity;
        [SerializeField] private Animator animator;
        [SerializeField] private SkinnedMeshRenderer body;
        [SerializeField] private Transform head;
        [SerializeField] private ParticleSystem smoke;
        [Tooltip("O clarão atrás dela: a lâmpada volta estourada. É o que recorta a silhueta, porque nela a luz não pega.")] [SerializeField] private Light glare; [SerializeField] private float glarePower = 24f;
        [Tooltip("Metros da câmera ao osso da cabeça no fim do bote.")] [SerializeField] private float near = 0.32f;

        [Header("1 - Caminhada: diante da porta")]
        [SerializeField] private float firstS = 121.2f;
        [Header("2 - Fuga: sai da parede")]
        [SerializeField] private float secondS = 281.7f;
        [SerializeField] private float hallHalf = 1.635f;

        [Header("Câmera")]
        [SerializeField] private Volume pulse;
        [SerializeField] private RawImage engulf;

        private static readonly int FadeId = Shader.PropertyToID("_Fade"), CoverId = Shader.PropertyToID("_Cover"), OpenId = Shader.PropertyToID("_Open"), TimeId = Shader.PropertyToID("_T"), SmearId = Shader.PropertyToID("_Smear");
        private MaterialPropertyBlock mpb; private Material engulfMat; private Camera cam; private float baseFov, baseNear;
        private bool close, firstDone, secondDone, playing, hushing;
        // pose
        private enum Mode { Off, Strike, Down }
        private Mode mode; private float fade = 1f, reach, press; private Vector3 lastHead, smear; private bool haveLast; private Vector3 strikeFrom;
        // câmera: mola amortecida (recuo), não ruído
        private Vector3 kick, kickVel; private Quaternion eyeBase, eyeSet; private float pulseLevel, fovKick;

        public bool FirstDone => firstDone; public bool SecondDone => secondDone; public bool Playing => playing;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock(); if (entity) entity.SetActive(false); glare.enabled = false; if (pulse) pulse.weight = 0f;
            if (engulf) { engulfMat = new Material(engulf.material); engulf.material = engulfMat; engulf.enabled = false; }
            JumpscareAudio.Preload(hit); foreach (var c in new[] { gasp, falling, dragging, ring, breathing, getUp }) if (c != null) JumpscareAudio.Preload(c); if (bones != null) JumpscareAudio.Preload(bones);
        }

        private void Update()
        {
            if (director == null || maze == null || player == null) return;
            var beat = director.CurrentBeat;
            if (beat == NightmareBeat.Elevator) { firstDone = secondDone = false; return; }
            if (playing && beat != NightmareBeat.Corridor && beat != NightmareBeat.TheChase) { StopAllCoroutines(); Clear(); return; }
            if (playing) return;
            if (!firstDone && beat == NightmareBeat.Corridor && maze.PlayerS > firstS && maze.PlayerS < firstS + 2.2f && Looking(Way(), 0.8f)) FireFirst();
            if (!secondDone && beat == NightmareBeat.TheChase && maze.PlayerS > secondS && maze.PlayerS < secondS + 24f && maze.OffPath < 1.2f && Looking(Way(), 0.85f)) FireSecond();
        }

        public void FireFirst() { if (playing) return; firstDone = true; playing = true; StartCoroutine(First()); }
        public void FireSecond() { if (playing) return; secondDone = true; playing = true; StartCoroutine(Second()); }

        // ------------------------------------------------------------------ utilidades
        private Transform Eye => player.CameraHolder;
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        private bool Looking(Vector3 dir, float cos) => Vector3.Dot(Flat(Eye.forward).normalized, dir) > cos;
        /// <summary>O sentido do corredor em que os dois sustos acontecem (os dois são no eixo do elevador).</summary>
        private Vector3 Way() { var p = maze.Path; return Flat(p[p.Length - 1] - p[p.Length - 2]).normalized; }
        private Vector3 Axis(float ahead) { Vector3 w = Way(), o = maze.Path[maze.Path.Length - 1]; Vector3 p = o + w * (Vector3.Dot(Flat(player.transform.position - o), w) + ahead); p.y = maze.Path[0].y; return p; }

        /// <summary>O mundo emudece em <paramref name="time"/> s, até <paramref name="to"/>.</summary>
        private IEnumerator Hush(float to, float time) { hushing = true; float a = AudioListener.volume; for (float t = 0f; t < time && hushing; t += Time.deltaTime) { AudioListener.volume = Mathf.Lerp(a, to, t / time); yield return null; } if (hushing) AudioListener.volume = to; }
        private void Unhush() { if (!hushing) return; hushing = false; AudioListener.volume = 1f; }

        private void Show(string clip, float from)
        {
            entity.SetActive(true); fade = 1f; animator.speed = 1f; animator.transform.localPosition = Vector3.zero; animator.Play(clip, 0, from); animator.Update(0f); haveLast = false;
        }
        private void Hide() { if (dry != null) dry.Stop(); if (close && cam != null) cam.nearClipPlane = baseNear; close = false; mode = Mode.Off; entity.SetActive(false); glare.enabled = false; }

        // ------------------------------------------------------------------ os dois: a lâmpada pisca e ela já está em cima
        // Nenhum sinal antes (pedido de 2026-12-24): mostrar a entidade, calar o mundo ou apagar a luz com antecedência prepara o
        // jogador, e quem está preparado não se assusta. Do piscar ao grito passam ~0,25 s, menos que o tempo de reação.
        // O terror maior ("crie mais terror") vem DEPOIS do golpe: ela não atravessa mais a Clear, ela a pega.
        private const float Dark = 0.11f;
        private enum Grip { Fall, Haul }
        private IEnumerator First()
        {
            maze.Blackout(Dark, true); StartCoroutine(Hush(0.05f, 0.03f)); Cracks(0.7f, 1.52f); yield return null;   // a lâmpada morre primeiro
            Vector3 dir = Looking(Way(), 0.6f) ? Way() : Flat(Eye.forward).normalized; float far = 3.15f; if (Physics.Raycast(Eye.position, dir, out var wall, 4f, ~0, QueryTriggerInteraction.Ignore)) far = Mathf.Clamp(wall.distance - 0.45f, 1.2f, far);
            yield return Strike(Eye.position + dir * far, Vector3.zero, "Pounce", 1.32f, 0.27f, 0.47f, 1f, Grip.Fall);
            yield return Pinned(); yield return Rise(); playing = false;
        }

        private IEnumerator Second()
        {
            Vector3 right = Vector3.Cross(Vector3.up, Way()); maze.Blackout(Dark, true); StartCoroutine(Hush(0.05f, 0.03f)); Cracks(0.75f, 1.31f); yield return null;
            haulTo = -right; yield return Strike(Axis(5.4f) + right * (hallHalf + 0.42f), -right * 1.05f, "Emerge", 1.86f, 0.15f, 0.41f, 0.8f, Grip.Haul);
            yield return new WaitForSeconds(0.6f); playing = false;
        }

        private VolumetricAdditionalLight inFog; private float fogBase;
        /// <summary>Quanto o clarão acende a própria névoa: no bote é muito (fundo claro); no chão é pouco, para o teto e as paredes aparecerem atrás dela.</summary>
        private void FogGlow(float k) { if (inFog == null) { if (!glare.TryGetComponent(out inFog)) return; fogBase = inFog.Scattering; } inFog.Scattering = fogBase * k; }
        private AudioSource dry, ringing, scream;
        /// <summary>Uma voz que não obedece ao mundo emudecido (ossos, a queda, o zumbido).</summary>
        private AudioSource Voice(ref AudioSource s, AudioClip clip, float volume, float startAt = 0f) { if (clip == null) return null; if (s == null) { s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0f; s.ignoreListenerVolume = true; } s.Stop(); s.clip = clip; s.volume = volume; s.Play(); if (startAt > 0f) s.time = Mathf.Min(startAt, clip.length - 0.05f); return s; }
        private void Cracks(float volume, float startAt = 0f) => Voice(ref dry, bones, volume, startAt);
        private IEnumerator Fade(AudioSource s, float to, float time) { if (s == null) yield break; float a = s.volume; for (float t = 0f; t < time && s != null; t += Time.deltaTime) { s.volume = Mathf.Lerp(a, to, t / time); yield return null; } if (s == null) yield break; s.volume = to; if (to <= 0f) s.Stop(); }

        // ------------------------------------------------------------------ o bote, igual nos dois até as mãos baterem
        private Vector3 emerge, haulTo, haulTilt; private float emerged, fall, haul;
        /// <summary>O clipe começa em <paramref name="from"/> s e salta em <paramref name="leapAt"/> s; as mãos batem 0,15 s depois. Fall: ela derruba a Clear de costas
        /// e termina no instante em que a cabeça bate no chão. Haul: a Clear continua correndo (o controle não é tirado) com ela grudada, contra a parede oposta.</summary>
        private IEnumerator Strike(Vector3 at, Vector3 outOfWall, string clip, float length, float from, float leapAt, float force, Grip grip)
        {
            float leap = leapAt - from; bool falls = grip == Grip.Fall;
            Prompt(false); strikeFrom = Flat(at) + Vector3.up * maze.Path[0].y; emerge = outOfWall; emerged = 0f; reach = press = fall = haul = 0f; engulfClock = 0f; Show(clip, from / length); mode = Mode.Strike;
            FogGlow(1f); smoke.Play(); if (cam != null) { if (!close) baseNear = cam.nearClipPlane; close = true; cam.nearClipPlane = 0.08f; }
            glare.transform.position = strikeFrom + emerge * 1.45f - Flat(Eye.position - strikeFrom).normalized * 1.25f + Vector3.up * 2.15f; float lit = -1f, blind = -1f;
            const float fly = 0.15f; float hold = falls ? 0.50f : 1.06f, through = falls ? 0f : 0.13f; int beat = 0; bool hitWall = false; var cc = player.GetComponent<CharacterController>();
            for (float t = 0f; t < leap + fly + hold + through; t += Time.deltaTime)
            {
                float a = t - leap, u = Mathf.Clamp01(a / fly), h = a - fly; emerged = Mathf.SmoothStep(0f, 1f, t / leap);
                if (t >= Dark - 0.03f) { if (lit < 0f) lit = t; glare.enabled = Time.time > blind; glare.intensity = glarePower * (0.42f + 0.58f * Mathf.Exp(-(t - lit) * 5f)) * (0.86f + 0.14f * Mathf.PerlinNoise(Time.time * 31f, 7f)); }   // o tranco de luz
                reach = u * u * (2.2f - 1.2f * u); press = Mathf.Pow(Mathf.Clamp01(h / (falls ? 0.52f : 0.95f)), 1.35f);
                if (beat == 0 && a >= 0.03f) { beat++; Unhush(); scream = falls ? JumpscareAudio.Play(hit, 1f, JumpscareAudio.DefaultDuckTo, 0.35f, 0.7f) : JumpscareAudio.Play(hit); }   // o grito nasce com o salto
                if (beat == 1 && h >= -0.01f) { beat++; kickVel += new Vector3(-105f, 26f, 60f) * force; pulseLevel = 1f; fovKick = 1f; if (falls) Seize(); else maze.HoldCreature(1.6f); }  // as mãos batem na visão
                if (beat == 2 && h >= 0.14f) { beat++; kickVel += new Vector3(16f, -44f, -62f) * force; }                                 // e sacodem, no ritmo da cabeça dela
                if (beat == 3 && h >= 0.23f) { beat++; StartCoroutine(Fade(scream, 0.72f, 0.12f)); kickVel += new Vector3(-14f, 46f, 66f) * force; }
                if (beat == 4 && h >= 0.32f) { beat++; kickVel += new Vector3(12f, -40f, -58f) * force; }
                if (beat == 5 && !falls && h >= 0.94f) { beat++; kickVel += new Vector3(-30f, 60f, 74f) * force; }
                if (falls) Topple(Mathf.Clamp01((h - 0.10f) / 0.40f));
                else if (h > 0.08f)
                {
                    bool gone = h > hold; haul = Mathf.MoveTowards(haul, gone ? 0f : 1f, Time.deltaTime / (gone ? 0.2f : 0.16f)); if (!gone && cc != null && cc.enabled) { var side = cc.Move(haulTo * (5.6f * haul * Time.deltaTime)); if (!hitWall && ((side & CollisionFlags.Sides) != 0 && h > 0.2f || h > 0.36f)) { hitWall = true; blind = Time.time + 0.05f; maze.Blackout(0.06f, true); Voice(ref dry, dragging, 1f); StartCoroutine(Fade(scream, 0.5f, 0.03f)); kickVel += new Vector3(24f, -70f, 150f) * force; pulseLevel = 1f; fovKick = 1f; } }
                    float bump = hitWall && !gone ? 1f : 0f; haulTilt = new Vector3(-3f + 5f * bump * (Mathf.PerlinNoise(Time.time * 19f, 3f) - 0.5f), 7f + 4f * bump * (Mathf.PerlinNoise(Time.time * 15f, 9f) - 0.5f), 15f + 7f * bump * (Mathf.PerlinNoise(Time.time * 23f, 5f) - 0.5f)) * haul;   // a parede raspa: solavancos, não tremor
                    glare.transform.position = Vector3.Lerp(glare.transform.position, Eye.position + Eye.forward * 2.3f + Vector3.up * 0.5f, 1f - Mathf.Exp(-12f * Time.deltaTime));
                }
                float p = through > 0f ? Mathf.Clamp01((h - hold) / through) : 0f; if (p > 0f) { Engulf(p, 0f); reach = 1f + p * 0.55f; }
                yield return null;
            }
            haul = 0f; haulTilt = Vector3.zero; if (falls) { Topple(1f); yield break; }
            Engulf(1f, 0f); maze.Blackout(0.95f); StartCoroutine(Stagger(cc)); smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); Hide(); yield return new WaitForSeconds(0.16f * force);
            StartCoroutine(OpenUp(0.95f, true));
        }

        /// <summary>Solta, ela cambaleia da parede para o meio do corredor: ninguém fica preso atrás de um móvel com a criatura vindo.</summary>
        private IEnumerator Stagger(CharacterController cc) { for (float t = 0f; t < 0.5f; t += Time.deltaTime) { if (cc != null && cc.enabled) cc.Move(-haulTo * (3.6f * (1f - t / 0.5f) * Time.deltaTime)); yield return null; } }

        // ------------------------------------------------------------------ 1 - a queda: presa no chão, com ela em cima
        private bool seized, couldMove, couldLook; private float eyeHeight; private Vector3 floorEye, eye0, downDir; private Quaternion rot0;
        /// <summary>Ela está segurando a Clear (o jogador não anda nem olha).</summary>
        public bool Held => seized;
        private void Seize()
        {
            if (seized) return; seized = true; couldMove = player.CanMove; couldLook = player.CanLookOverride; player.CanMove = false; player.CanLookOverride = false; player.ScriptedMove = Vector2.zero; eyeHeight = player.EyeHeight;
            eye0 = Eye.position; rot0 = Eye.rotation; downDir = Flat(Eye.forward).normalized; float y = maze.Path[0].y, back = 0.75f; Vector3 low = Flat(eye0) + Vector3.up * (y + 0.45f);
            if (Physics.SphereCast(low, 0.18f, -downDir, out var h, 1f, ~0, QueryTriggerInteraction.Ignore)) back = Mathf.Clamp(h.distance - 0.1f, 0.1f, back);
            floorEye = Flat(eye0) - downDir * back + Vector3.up * (y + 0.26f);
        }
        private void Release(bool give) { if (!seized) return; seized = false; if (!give) return; player.SyncCameraState(1f, eyeHeight); player.CanLookOverride = couldLook; player.CanMove = couldMove; if (!couldMove) { Eye.localPosition = Vector3.up * eyeHeight; Eye.localRotation = Quaternion.identity; } }
        /// <summary>De pé (0) a de costas no chão (1): cai com o peso, a cabeça chega por último.</summary>
        private void Topple(float u)
        {
            fall = Mathf.SmoothStep(0f, 1f, u * 1.6f); if (u <= 0f) return; Vector3 p = Vector3.Lerp(eye0, floorEye, Mathf.Sin(u * Mathf.PI * 0.5f)); p.y = Mathf.Lerp(eye0.y, floorEye.y, Mathf.Pow(u, 1.9f));
            Eye.position = p; Eye.rotation = Quaternion.Slerp(rot0, Quaternion.LookRotation(downDir) * Quaternion.Euler(-66f * Mathf.Pow(u, 1.25f), 0f, 13f * Mathf.Sin(u * 3.1416f) + 6f * u), Mathf.Clamp01(u * 5f));
        }

        private Quaternion aim; private float pulseFloor;
        /// <summary>Visão preta no baque; o grito para seco. Quando volta, ela está de quatro em cima: a cabeça lisa torce em três estalos (a luz falha em cada um), a mão fecha
        /// sobre o rosto, a luz morre, e o segundo golpe vem dela já em cima. Os tempos são os do clipe "Loom" e do som Nightmare_ShadeDown.</summary>
        private IEnumerator Pinned()
        {
            Engulf(1f, 0f); StartCoroutine(Fade(scream, 0f, 0.02f)); StartCoroutine(Hush(0.03f, 0.02f)); Voice(ref dry, falling, 1f); Voice(ref ringing, ring, 0.34f); maze.Blackout(1.95f, true);
            kick = Vector3.zero; kickVel = new Vector3(70f, 20f, -90f); pulseLevel = 1f; pulseFloor = 0.55f; reach = press = fall = 0f; Eye.position = floorEye;
            Show("Loom", 0f); mode = Mode.Down; aim = Quaternion.LookRotation(downDir) * Quaternion.Euler(-56f, 0f, 9f); FogGlow(0.55f); glare.transform.position = floorEye + downDir * 1.55f + Vector3.up * 1.85f + Vector3.Cross(Vector3.up, downDir) * 0.6f; bool second = false; int beat = 0;
            const float shut = 1.84f, strike = 1.97f, end = 2.44f;
            for (float t = 0f; t < end; t += Time.deltaTime)
            {
                if (t < shut) Engulf(1f, Mathf.Clamp01((t - 0.13f) / 0.30f));
                bool gap = t > 0.31f && t < 0.365f || t > 0.73f && t < 0.785f || t > 1.13f && t < 1.20f || t > shut && t < strike; glare.enabled = !gap;
                glare.intensity = glarePower * (t < shut ? 0.95f * (0.72f + 0.28f * Mathf.PerlinNoise(Time.time * 13f, 2f)) : 0.45f + 0.55f * Mathf.Exp(-(t - strike) * 6f));
                if (t > 0.33f && beat == 0 || t > 0.75f && beat == 1 || t > 1.17f && beat == 2) { beat++; kickVel += new Vector3(-7f, beat % 2 == 0 ? 9f : -9f, 6f); }   // ela se encolhe a cada estalo
                if (!second && t >= strike) { second = true; Unhush(); scream = JumpscareAudio.Play(hit, 1f, JumpscareAudio.DefaultDuckTo, 0.4f, 0.45f); if (scream != null) scream.pitch = 0.86f; kickVel += new Vector3(-120f, -40f, 85f); pulseLevel = 1f; fovKick = 1f; }
                if (second && beat == 3 && t > strike + 0.13f) { beat++; kickVel += new Vector3(40f, 80f, -110f); }
                if (second && beat == 4 && t > strike + 0.23f) { beat++; kickVel += new Vector3(-30f, -76f, 100f); }
                float s = Mathf.Clamp01((t - strike) / 0.13f); reach = s * s * (3f - 2f * s); press = Mathf.Clamp01((t - strike - 0.13f) / 0.25f);
                if (t > end - 0.10f) Engulf(Mathf.Clamp01((t - end + 0.10f) / 0.09f), 0f);
                yield return null;
            }
            Engulf(1f, 0f); smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); mode = Mode.Off; Hide(); pulseFloor = 0f; StartCoroutine(Fade(scream, 0f, 0.12f));
        }

        /// <summary>O escuro dura o bastante para duvidar; o corredor volta vazio. Ela procura dos dois lados, ainda no chão, e se levanta.</summary>
        private IEnumerator Rise()
        {
            maze.Blackout(1.15f); var body0 = player.transform; Vector3 low = body0.InverseTransformPoint(floorEye); Eye.localPosition = low; Eye.localRotation = Quaternion.Euler(-58f, 0f, 9f); yield return new WaitForSeconds(0.62f);
            StartCoroutine(OpenUp(1.1f, false)); Say(gasp, 0.9f); bool cloth = false, breath = false;
            var k = new (float t, Vector3 p, Vector3 r)[] { (0f, low, new Vector3(-58f, 0f, 9f)), (0.35f, low, new Vector3(-55f, 3f, 8f)), (0.85f, low + new Vector3(0.02f, 0.05f, 0f), new Vector3(-20f, 31f, 14f)), (1.40f, low + new Vector3(0f, 0.12f, 0.06f), new Vector3(-10f, -29f, -3f)), (2.05f, new Vector3(0.10f, 0.64f, low.z * 0.55f), new Vector3(19f, -6f, 10f)), (2.40f, new Vector3(0.09f, 0.60f, low.z * 0.42f), new Vector3(24f, 1f, 11f)), (3.25f, new Vector3(0f, eyeHeight, 0f), new Vector3(1f, 0f, 0f)) };
            for (float t = 0f; t < k[^1].t; t += Time.deltaTime)
            {
                int i = 0; while (i < k.Length - 2 && t >= k[i + 1].t) i++; float u = Mathf.SmoothStep(0f, 1f, (t - k[i].t) / (k[i + 1].t - k[i].t));
                float w = 1f - Mathf.Clamp01(t / 3f); Eye.localPosition = Vector3.Lerp(k[i].p, k[i + 1].p, u); Eye.localRotation = Quaternion.Slerp(Quaternion.Euler(k[i].r), Quaternion.Euler(k[i + 1].r), u) * Quaternion.Euler(1.6f * w * Mathf.Sin(t * 5.1f), 1.1f * w * Mathf.Sin(t * 3.7f), 1.4f * w * Mathf.Sin(t * 4.3f));   // ainda tonta
                if (!cloth && t > 1.45f) { cloth = true; Say(getUp, 0.8f); } if (!breath && t > 1.25f) { breath = true; Say(breathing, 0.55f); StartCoroutine(Fade(ringing, 0f, 2.2f)); }
                yield return null;
            }
            Release(true); Prompt(true);
        }
        private void Say(AudioClip c, float volume) { if (c == null) return; var s = player.GetComponent<AudioSource>(); if (s == null) AudioSource.PlayClipAtPoint(c, Eye.position, volume); else s.PlayOneShot(c, volume); }

        /// <summary>O aviso de "[F]" e a barra de fôlego não dividem a tela com o golpe.</summary>
        private void Prompt(bool on) { StaminaBarUI.Hidden = !on; if (hand == null) hand = player.GetComponentInChildren<PlayerInteraction>(); if (hand == null || on == !muted) return; if (!on) { handWas = hand.InteractionEnabled; hand.InteractionEnabled = false; } else hand.InteractionEnabled = handWas; muted = !on; }
        private PlayerInteraction hand; private bool muted, handWas;

        private float engulfClock;
        private void Engulf(float cover, float open) { if (engulfMat == null) return; engulf.enabled = cover > 0f && open < 1f; engulfMat.SetFloat(CoverId, cover); engulfMat.SetFloat(OpenId, open); engulfMat.SetFloat(TimeId, engulfClock); }
        private IEnumerator OpenUp(float time, bool prompt) { for (float t = 0f; t < time; t += Time.deltaTime) { Engulf(1f, Mathf.Pow(t / time, 0.8f)); yield return null; } Engulf(0f, 1f); if (prompt) Prompt(true); }

        private void Clear()
        {
            playing = false; pulseFloor = 0f; haul = fall = 0f; haulTilt = Vector3.zero; if (ringing != null) ringing.Stop();
            if (player) { Release(director != null && director.CurrentBeat is NightmareBeat.Corridor or NightmareBeat.TheChase); Prompt(true); }
            Hide(); Unhush(); Engulf(0f, 1f); pulseLevel = 0f; if (pulse) pulse.weight = 0f; if (cam != null && fovKick > 0f) cam.fieldOfView = baseFov; fovKick = 0f;
        }
        private void OnDisable() { StopAllCoroutines(); Clear(); }

        // ------------------------------------------------------------------ pose e câmera
        private void LateUpdate()
        {
            if (player == null) return; float dt = Mathf.Min(Time.deltaTime, 0.04f); engulfClock += dt; var t = entity.transform;
            if (mode == Mode.Down)
            {   // no chão: os olhos seguem a cabeça dela, com atraso
                t.SetPositionAndRotation(Flat(floorEye) + downDir * 0.80f + Vector3.up * maze.Path[0].y, Quaternion.LookRotation(-downDir)); Vector3 up60 = downDir * 0.5f + Vector3.up * 0.866f;
                aim = Quaternion.Slerp(aim, Quaternion.LookRotation((head.position + Vector3.up * 0.03f - floorEye).normalized * 0.8f + up60 * 0.2f) * Quaternion.Euler(0f, 0f, 7f), 1f - Mathf.Exp(-8f * dt)); Eye.rotation = aim;
            }
            kickVel += (-kick * 95f - kickVel * 11f) * dt; kick += kickVel * dt; if (kick.sqrMagnitude > 1e-4f || haul > 0f) { eyeBase = Quaternion.Angle(Eye.localRotation, eyeSet) < 0.01f ? eyeBase : Eye.localRotation; eyeSet = eyeBase * Quaternion.Euler(kick + haulTilt); Eye.localRotation = eyeSet; }   // parada numa cena, ninguém repõe a rotação: não acumular
            if (cam == null) { cam = Eye.GetComponentInChildren<Camera>(); }
            if (cam != null && fovKick > 0f) { if (fovKick >= 1f) baseFov = cam.fieldOfView; fovKick = Mathf.Max(0f, fovKick - dt / 0.9f); cam.fieldOfView = baseFov + 9f * fovKick * fovKick * (fovKick > 0f ? 1f : 0f); }
            if (pulse) { pulseLevel = Mathf.Max(pulseFloor, Mathf.MoveTowards(pulseLevel, 0f, dt / 1.3f)); pulse.weight = pulseLevel * pulseLevel * (3f - 2f * pulseLevel); }
            if (mode == Mode.Off) return;

            Vector3 eye = Eye.position, view = Eye.forward;
            if (mode == Mode.Down) { if (reach > 0f) t.position += (eye + view * Mathf.Lerp(0.34f, 0.25f, press) - Eye.up * 0.07f - head.position) * reach; }
            else
            {
                Vector3 look = Vector3.Slerp(Flat(eye - strikeFrom).normalized, -Flat(view).normalized, reach); t.SetPositionAndRotation(strikeFrom + emerge * emerged, Quaternion.Slerp(Quaternion.LookRotation(look), Quaternion.LookRotation(-view, Eye.up), fall));   // na queda ela vem junto, colada
                Vector3 goal = eye + view * Mathf.Lerp(near + 0.26f, near, press) - Eye.up * 0.11f; if (reach > 1f) goal -= view * (reach - 1f) * 0.5f;
                t.position += (goal - head.position) * Mathf.Clamp01(reach);
                head.rotation = Quaternion.AngleAxis(-Mathf.Asin(Mathf.Clamp((eye - head.position).normalized.y, -0.7f, 0.7f)) * Mathf.Rad2Deg * Mathf.Clamp01(reach) * (1f - fall), t.right) * head.rotation;   // o rosto acompanha a câmera que recua
            }
            Vector3 now = head.position; smear = Vector3.Lerp(smear, haveLast ? Vector3.ClampMagnitude((lastHead - now) * 1.1f, mode == Mode.Down ? 0.16f : haul > 0f ? 0.10f : 0.42f) : Vector3.zero, 0.7f); lastHead = now; haveLast = true;   // rastro: a sombra não acompanha o próprio corpo
            body.GetPropertyBlock(mpb); mpb.SetFloat(FadeId, fade); mpb.SetVector(SmearId, smear); body.SetPropertyBlock(mpb);
        }
    }
}
