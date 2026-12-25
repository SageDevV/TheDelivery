using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.FX
{
    /// <summary>
    /// O fim do pesadelo (2026-12-24, refeito a pedido). A última porta abre e a criatura está ali. Ela ergue o braço, aponta o
    /// indicador, e a Clear sai do chão; ela arma o corpo inteiro, chicoteia o braço, e a Clear voa de costas até o meio do pentagrama. Silêncio. As velas
    /// acendem sozinhas, uma a uma; as TVs voltam cada vez mais fortes; ela se debate e grita; a visão dela vira chuvisco e
    /// desliga como uma TV. O NightmareDirector (beat TheRitual) chama <see cref="Play"/> e depois corta para a cafeteria.
    /// Desde 2026-12-25 o Casulo está suspenso em cima dela: os cabos o energizam, ele pulsa vermelho claro e, lá dentro, a sombra de gente vira a da criatura.
    /// O arremesso (refeito em 2026-12-25) é uma coreografia só, dos dois, em Blender/ritual_throw.py: o voo, a batida e o deslize vêm no quadril do clipe.
    /// Tudo sai de um relógio só (<see cref="T"/>, segundos desde a porta), o mesmo dos clipes: quem mexer nos tempos do golpe mexe lá também. Montado pelo NightmareWakeSetup.
    /// </summary>
    public sealed partial class NightmareRitual : MonoBehaviour
    {
        [SerializeField] private NightmareWake wake;
        [Header("Os dois")]
        [SerializeField] private Animator creature; [SerializeField] private Transform finger, creatureHead;
        [SerializeField] private Animator clear; [SerializeField] private Transform hips, chest, head;
        [Header("Velas")]
        [SerializeField] private Renderer[] wax = new Renderer[0];
        [SerializeField] private Renderer[] flames = new Renderer[0]; [Tooltip("De qual vela é cada chama.")] [SerializeField] private int[] flameOf = new int[0];
        [SerializeField] private Light[] candleLights = new Light[0]; [SerializeField, ColorUsage(false, true)] private Color waxGlow = new Color(1.5f, 0.52f, 0.13f);
        [Header("O que sai do chão")]
        [SerializeField] private Transform[] bits = new Transform[0];
        [Header("Efeitos")]
        [SerializeField] private Renderer strands;
        [SerializeField] private ParticleSystem lift, blast, land, drops, ceiling;
        [SerializeField] private Light back, front, rim, key, tipLight;
        [SerializeField] private Shader lens; [Tooltip("O Receptor, símbolo da ordem.")] [SerializeField] private Texture2D sigil;
        [Header("Sons (todos já pagos)")]
        [SerializeField] private AudioSource voice; [SerializeField] private AudioSource fx, ring, rumble, hiss, breath, flameLoop; [Tooltip("A música pesada: entra com a criatura, no lugar de qualquer golpe de susto.")] [SerializeField] private AudioSource score; [Tooltip("Segundo da faixa em que ela entra.")] [SerializeField] private float scoreFrom; private AudioClip breathing; private int cues; [Tooltip("Segundo da faixa em que ela volta com as velas: a segunda subida termina no último grito.")] [SerializeField] private float scoreAgain; [SerializeField] private float scorePitch = 1f, scoreVolume = 0.95f;
        [SerializeField] [Tooltip("O corpo dela no piso de pedra: um som só, seco, sem estrondo de cinema.")] private AudioClip impact; [SerializeField, Tooltip("O golpe da telecinese.")] private AudioClip blow; [SerializeField, Tooltip("O sofrimento dela suspensa: UMA tomada só, contínua, do instante em que sai do chão até o golpe. Nenhum outro som de voz dela toca junto.")] private AudioClip strangle; [SerializeField] private AudioClip gasp, joints, flick, flickLow, flyScream, thud, shut; [SerializeField, Tooltip("O rugido dele quando arma o golpe e quando avança.")] private AudioClip roar; [SerializeField, Tooltip("Ossos da mão dele, a cada fechada da garra (nunca o clique do aperto antigo: parecia o isqueiro do Ato 7).")] private AudioClip[] bones = new AudioClip[0]; [SerializeField, Tooltip("O corpo raspando na pedra até parar.")] private AudioSource slide; [SerializeField] private AudioClip[] ignite = new AudioClip[0]; [SerializeField] private AudioClip[] screams = new AudioClip[0];
        [Header("Tempos (s desde a porta)")]
        [SerializeField] private float flickAt = 10.15f; [SerializeField] private float landAt = 10.86f, candlesAt = 16f, tvAt = 17.6f, screamAt = 21.2f, eyesAt = 24f, offAt = 33.6f;
        /// <summary>O clipe "Arremesso" dos dois: começa quando a câmera sai dos olhos dela; duração do da criatura e do dela.</summary>
        private const float InAt = 5.6f, CreatureLen = 28.2f, ClearLen = 11.5f, Fallen = 4.39f, CreatureZ = 12.3f, CreatureU = -0.35f;

        public bool Running { get; private set; }
        /// <summary>Segundos desde que a última porta começou a abrir.</summary>
        public float T { get; private set; }

        private Transform door; private Vector3 fwd, side, centre; private Camera cam, dream; private Volume volume; private VolumeProfile profile; private DepthOfField dof; private ChromaticAberration ca; private LensDistortion bend; private Vignette vig; private ColorAdjustments col; private MotionBlur blur;
        private Vector3 eyePos; private Quaternion eyeRot; private float eyeFov, kick, seed; private System.Action<float> shot; private float shotAt; private Vector3 look, shotFrom; private bool lookSet; private string shotName;
        private Vector3[] bitHome, bitVel; private Quaternion[] bitTurn; private Vector3[] bitSpin; private int state; private readonly List<Ringlet> rings = new List<Ringlet>(); private struct Ringlet { public Vector3 at; public float born, speed, width, power, life, start; }
        private MaterialPropertyBlock mpb; private Material strandMat; private LensPass pass; private readonly List<ParticleSystemRenderer> hidden = new List<ParticleSystemRenderer>(); private float[] candleOn, candlePower; private float backPower, frontPower, rimPower, keyPower, tipPower; private float nextRing, slow = 1f; private Color rimColor, frontColor; private float haze = -1f;
        private static readonly int On = Shader.PropertyToID("_On"), Seed = Shader.PropertyToID("_Seed"), Wind = Shader.PropertyToID("_Wind"), Emission = Shader.PropertyToID("_EmissionColor");

        /// <summary>Segundos antes do fim em que o Receptor pisca dentro do chuvisco dela.</summary>
        private static readonly float[] omens = { 1.55f, 0.72f, 0.20f };
        private Vector3 At(float u, float z, float y = 0f) => centre + side * u + fwd * z + Vector3.up * y;
        private static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        private void Awake()
        {
            mpb = new MaterialPropertyBlock(); candleOn = new float[wax.Length]; candlePower = new float[candleLights.Length]; for (int i = 0; i < candleLights.Length; i++) candlePower[i] = candleLights[i].intensity; backPower = back.intensity; frontPower = front.intensity; rimPower = rim.intensity; rimColor = rim.color; frontColor = front.color; keyPower = key.intensity; keyBeam = new Vector2(key.spotAngle, key.innerSpotAngle); backBeam = new Vector2(back.spotAngle, back.innerSpotAngle); tipPower = tipLight.intensity;
            bitHome = new Vector3[Bits.Count]; bitTurn = new Quaternion[Bits.Count]; bitVel = new Vector3[Bits.Count]; bitSpin = new Vector3[Bits.Count]; for (int i = 0; i < Bits.Count; i++) { bitHome[i] = Bits[i].position; bitTurn[i] = Bits[i].rotation; }
            for (int i = 0; i < flames.Length; i++) { flames[i].GetPropertyBlock(mpb); mpb.SetFloat(Seed, i * 0.77f); mpb.SetFloat(On, 0f); flames[i].SetPropertyBlock(mpb); flames[i].enabled = false; }
            if (strands != null) { strands.GetComponent<MeshFilter>().sharedMesh = StrandMesh(); strandMat = strands.material; } PsiAwake(); Rest();
        }
        private List<Transform> all; private List<Transform> Bits { get { if (all == null) { all = new List<Transform>(bits); if (wake != null && wake.Tvs != null) all.AddRange(wake.Tvs.Loose); } return all; } }
        private void OnDestroy() { if (pass != null) RenderPipelineManager.beginCameraRendering -= Lens; if (profile != null) Destroy(profile); }

        /// <summary>Tudo no lugar e apagado (as velas ficam na sala, sem chama).</summary>
        private void Rest()
        {
            Mend(); PsiRest(); creature.gameObject.SetActive(false); clear.gameObject.SetActive(false); if (strands != null) strands.enabled = false; foreach (var l in new[] { back, front, rim, key, tipLight }) l.enabled = false; if (keyBeam.x > 0f) { Beam(keyBeam.x, keyBeam.y); back.spotAngle = backBeam.x; back.innerSpotAngle = backBeam.y; } foreach (var l in candleLights) l.enabled = false;
            for (int i = 0; i < candleOn.Length; i++) { candleOn[i] = 0f; Wax(i, 0f); } foreach (var f in flames) f.enabled = false; for (int i = 0; i < Bits.Count; i++) Bits[i].SetPositionAndRotation(bitHome[i], bitTurn[i]);
            foreach (var p in new[] { lift, blast, land, drops, ceiling }) if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); foreach (var a in new[] { voice, fx, ring, rumble, hiss, breath, flameLoop, score, slide }) if (a != null) a.Stop();
        }

        /// <summary>Da porta abrindo até a tela preta. A câmera começa onde estão os olhos dela.</summary>
        public IEnumerator Play(Camera eyes)
        {
            Begin(eyes); while (T < offAt + 1.9f) { yield return null; T += Time.deltaTime * Pace; Step(); }
        }

        /// <summary>Desfaz tudo e devolve a câmera (salto de debug ou teste sem GameManager).</summary>
        public void End()
        {
            if (!Running) return; Running = false; if (wake != null && Cocoon != null) Cocoon.Quiet(); Time.timeScale = 1f; RenderPipelineManager.beginCameraRendering -= Lens; pass = null; if (dream != null) dream.enabled = true; if (cam != null) Destroy(cam.gameObject); if (volume != null) Destroy(volume.gameObject); foreach (var r in hidden) if (r != null) r.enabled = true; hidden.Clear(); shot = null; if (haze >= 0f) Haze(-1f); Rest();
        }

        private void Begin(Camera eyes)
        {
            Running = true; T = 0f; state = 0; cues = 0; again = false; trail = 0f; beatAge = 99f; if (Cocoon != null) Cocoon.Driven = false; kick = 0f; seed = Random.value * 40f; rings.Clear(); nextRing = 0f; slow = 1f; door = wake.Exit.transform; centre = wake.Centre.position; fwd = door.forward; side = door.right; wake.Handover();
            dream = eyes; eyePos = eyes.transform.position; eyeRot = eyes.transform.rotation; eyeFov = eyes.fieldOfView; var go = new GameObject("RitualCamera"); cam = go.AddComponent<Camera>(); cam.CopyFrom(eyes); var a = eyes.GetUniversalAdditionalCameraData(); var b = cam.GetUniversalAdditionalCameraData(); b.renderPostProcessing = a.renderPostProcessing; b.antialiasing = a.antialiasing; b.antialiasingQuality = a.antialiasingQuality; b.volumeLayerMask = a.volumeLayerMask; b.volumeTrigger = go.transform; b.requiresColorOption = CameraOverrideOption.On; b.requiresDepthOption = CameraOverrideOption.On; cam.depth = eyes.depth + 5f; cam.nearClipPlane = 0.04f; cam.tag = "Untagged"; go.transform.SetPositionAndRotation(eyePos, eyeRot); eyes.enabled = false;
            foreach (var f in FindObjectsByType<DreamFog>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) foreach (var r in f.GetComponentsInChildren<ParticleSystemRenderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            var vg = new GameObject("RitualVolume") { layer = gameObject.layer }; volume = vg.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 1000f; profile = ScriptableObject.CreateInstance<VolumeProfile>(); volume.sharedProfile = profile; dof = profile.Add<DepthOfField>(); dof.mode.Override(DepthOfFieldMode.Gaussian); dof.gaussianStart.Override(6f); dof.gaussianEnd.Override(24f); dof.gaussianMaxRadius.Override(1f); ca = profile.Add<ChromaticAberration>(); ca.intensity.Override(0.1f); bend = profile.Add<LensDistortion>(); bend.intensity.Override(0f); vig = profile.Add<Vignette>(); vig.intensity.Override(0.32f); vig.smoothness.Override(0.55f); vig.color.Override(Color.black); col = profile.Add<ColorAdjustments>(); col.postExposure.Override(0f); col.saturation.Override(0f); col.contrast.Override(6f); blur = profile.Add<MotionBlur>(); blur.mode.Override(MotionBlurMode.CameraAndObjects); blur.quality.Override(MotionBlurQuality.High); blur.clamp.Override(0.032f); blur.clamp.Override(0.07f); blur.intensity.Override(0f);
            pass = new LensPass(CoreUtils.CreateEngineMaterial(lens)); RenderPipelineManager.beginCameraRendering += Lens;
            // a criatura do outro lado, curvada para caber no vão
            creature.gameObject.SetActive(true); creature.transform.SetPositionAndRotation(door.position + fwd * 2.05f - Vector3.up * 0.52f, Quaternion.LookRotation(-fwd)); creature.speed = 1f; creature.Play("Telecinese", 0, 0f); if (tipRange <= 0f) tipRange = tipLight.range; tipLight.range = tipRange;
            back.enabled = true; back.transform.SetPositionAndRotation(door.position + fwd * 3.7f + Vector3.up * 2.75f + side * 0.35f, Quaternion.LookRotation(-fwd - Vector3.up * 0.22f)); rim.color = rimColor; front.color = frontColor; front.enabled = true; front.transform.position = Glow(); Warm(); Debug.Log($"[Ritual] olhos a {Vector3.Dot(eyePos - door.position, fwd):F2} m da porta, {Vector3.Dot(eyePos - door.position, side):F2} de lado, {eyePos.y - door.position.y:F2} de altura, campo {eyeFov:F0}");
            wake.Room(1f, 0.30f, 0.55f, 0f, 0f, 0f); breath.transform.position = door.position + fwd * 1.8f + Vector3.up * 2f; if (breathing == null) breathing = breath.clip; breath.clip = breathing; breath.loop = true; breath.pitch = 1f; breath.spatialBlend = 1f; Loop(breath, 0.0f); Cut(Eyes, "olhos"); if (strands != null) { strandMat.SetFloat("_Power", 0f); strands.enabled = true; } Step();
        }

        /// <summary>O facho da lâmpada na névoa: de cima, a cena vira leite; do pouso em diante ele quase some.</summary>
        private void Haze(float s) { var l = wake.Spot; if (l == null || !l.TryGetComponent<VolumetricAdditionalLight>(out var v)) return; if (haze < 0f) haze = v.Scattering; v.Scattering = s < 0f ? haze : s; }
        private NightmareCocoon Cocoon => wake.Cocoon;
        private void Cut(System.Action<float> s, string name) { shot = s; shotAt = T; lookSet = false; shotName = name; cutFrame = Time.frameCount; Debug.Log($"[Ritual] {T:F2} s: {name}"); }
        private bool again; private float beatAge, trail, tipRange; private Vector2 keyBeam, backBeam; private int cutFrame;
        private bool Once(int n, float at) { if (state != n || T < at) return false; state++; return true; }
        /// <summary>Sons soltos, fora da fila dos planos: cada um dispara uma vez por ritual.</summary>
        private bool Cue(int n, float at) { if ((cues & (1 << n)) != 0 || T < at) return false; cues |= 1 << n; return true; }
        private static void Loop(AudioSource a, float v) { if (a == null || a.clip == null) return; a.volume = v; a.loop = true; a.Play(); }
        private void Say(AudioClip c, float v, float pitch = 1f) { if (c == null) return; if (Mathf.Approximately(pitch, 1f)) { fx.PlayOneShot(c, v); return; } var g = new GameObject("Sfx_" + c.name); var s = g.AddComponent<AudioSource>(); s.spatialBlend = 0f; s.pitch = pitch; s.PlayOneShot(c, v); Destroy(g, c.length / pitch + 0.2f); }
        private void Scream(int i, float v, float pitch) { if (screams.Length == 0) return; voice.Stop(); voice.clip = screams[i % screams.Length]; voice.volume = v; voice.pitch = pitch; voice.loop = false; voice.Play(); }

        // As fechadas da garra: os mesmos instantes estão em Blender/ritual_throw.py (GRIPS). A mão fecha, ela convulsiona, o som aperta.
        private static readonly float[] Grips = { 6.80f, 7.42f, 7.92f, 8.42f, 9.30f };
        /// <summary>A garganta dele: a mesma fonte respira na porta e ruge no golpe.</summary>
        private void Throat(AudioClip c, float v, float pitch, float from) { if (c == null) return; var g = new GameObject("Rugido"); var s = g.AddComponent<AudioSource>(); s.spatialBlend = 0f; s.priority = 0; s.clip = c; s.volume = v; s.pitch = pitch; s.time = Mathf.Min(from, c.length * 0.9f); s.Play(); Destroy(g, (c.length - s.time) / pitch + 0.3f); }
        // ------------------------------------------------------------------------------------------------ o roteiro, em ordem
        private void Step()
        {
            if (Once(0, 0.12f)) { breath.volume = 0.35f; if (score != null && score.clip != null) { Loop(score, 0f); score.pitch = scorePitch; score.time = Mathf.Min(scoreFrom, score.clip.length * 0.9f); } }   // sem golpe: só a música, que cresce com a porta abrindo
            Grab();
            if (Once(1, 2.55f)) Say(joints, 0.55f, 0.74f);
            if (Once(2, 4.36f)) { Ring(finger.position, 3.2f, 0.05f, 0.030f, 1.1f); Say(flickLow, 0.55f, 0.7f); Loop(ring, 0f); Loop(rumble, 0f); Kick(0.35f); if (lift != null) lift.Play(); if (drops != null) drops.Play(); tipLight.enabled = true; foreach (var o in wake.ExitLamp) if (o != null) o.SetActive(true); for (int i = 0; i < Bits.Count; i++) bitSpin[i] = Random.insideUnitSphere * (i < bits.Length ? 90f : 22f); }
            if (Once(3, 4.95f)) { if (strangle == null) Say(gasp, 1f, 1.05f); else { voice.Stop(); voice.clip = strangle; voice.volume = 0.85f; voice.pitch = 1f; voice.loop = false; voice.Play(); } }   // um som só, contínuo: no golpe a mesma fonte vira o grito
            if (Once(4, InAt))
            {   // corta para fora: ele já dentro da sala, ela saindo do chão
                creature.transform.SetPositionAndRotation(At(CreatureU, CreatureZ), Quaternion.LookRotation(-fwd)); clear.gameObject.SetActive(true); clear.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(fwd)); creature.speed = clear.speed = 0f; Scrub();
                rim.enabled = key.enabled = true; rim.color = rimColor; Set(back, At(0.60f, 14.15f, 4.75f), At(-0.2f, 9.4f, 1.1f)); Stage(); Cut(Feet, "os pés saem do chão"); Kick(0.35f);
            }
            if (Cue(0, 6.47f)) { Say(thud, 0.42f, 0.62f); Kick(0.30f); }   // o pé dele entra na sala
            for (int i = 0; i < Grips.Length; i++) if (Cue(1 + i, Grips[i])) { if (bones.Length > 0) { Say(bones[i % bones.Length], 0.62f + 0.07f * i, 0.80f + 0.03f * ((i * 2) % 5)); Say(bones[(i + 1) % bones.Length], 0.40f, 0.66f); } Kick(0.12f + 0.03f * i); if (strangle == null && (i == 0 || i == 3)) Say(gasp, 0.55f, 1.12f + 0.02f * i); }
            if (Once(5, 7.15f)) Cut(Shoulder, "por cima do ombro dele");
            if (Once(6, 8.75f)) { Cut(Finger, "o dedo"); Set(key, At(-2.1f, 9.7f, 4.5f), At(-0.4f, 11.6f, 3.4f)); front.transform.position = At(1.0f, 10.1f, 3.0f); }
            if (Once(7, 9.42f)) { Say(joints, 0.6f, 1.15f); Stage(); front.transform.position = At(-1.75f, 7.5f, 2.0f); Cut(Strike, "o golpe"); }
            if (Cue(6, 9.80f)) Throat(roar, 0.50f, 1f, 0.12f);   // arma o corpo e ruge na cara dela
            if (Once(8, flickAt - 0.26f)) { ring.volume *= 0.25f; rumble.volume *= 0.2f; }   // o som some um instante antes do golpe
            if (Once(9, flickAt))
            {
                if (blow != null) Say(blow, 0.60f); else { Say(flick, 0.85f, 1.12f); Say(flickLow, 1f); } voice.clip = flyScream; voice.volume = 0.58f; voice.pitch = 1f; voice.Play(); Kick(0.8f); Ring(finger.position, 11f, 0.10f, 0.045f, 0.55f); Blast(); if (blast != null) { blast.transform.position = At(0f, 8.9f, 0.5f); blast.Play(); } if (lift != null) lift.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                for (int i = 0; i < Bits.Count; i++) { Vector3 d = Bits[i].position - finger.position; bitVel[i] = (-fwd * Random.Range(4f, 8.5f) + d.normalized * 2.2f + Vector3.up * Random.Range(0.4f, 2.6f)) * (i < bits.Length ? 1f : 0.62f); bitSpin[i] *= 5f; }
            }
            if (Once(10, flickAt + 0.17f)) { Cut(Flight, "o voo"); rim.color = new Color(0.62f, 0.78f, 1f); }
            if (Once(11, landAt - 0.13f)) { Cut(Fall, "a queda"); Set(rim, At(1.9f, 4.4f, 3.1f), At(0f, 0.9f, 0.2f)); Set(key, At(-2.7f, 0.5f, 2.7f), At(0f, 1.0f, 0.3f)); Set(back, At(-0.30f, 12.75f, 2.75f), At(-0.30f, 14.5f, 2.85f)); back.spotAngle = 158f; back.innerSpotAngle = 0f; front.transform.position = At(-1.15f, 2.5f, 1.35f); foreach (var o in wake.ExitLamp) if (o != null) o.SetActive(false); }   // a contraluz vira um halo macio nas costas dele: só a silhueta
            if (Once(12, landAt))
            {   // as TVs morrem com a pancada; ele fica só como silhueta na contraluz
                voice.Stop(); Say(impact != null ? impact : thud, 1.05f); Kick(1f); ring.Stop(); rumble.Stop(); wake.Snap(0f, false); Puff(11, 2.6f); if (ceiling != null) ceiling.Play(); Ring(At(0f, 2.6f, 0.1f), 6f, 0.10f, 0.06f, 0.7f); tipLight.enabled = false; Haze(0.05f); if (slide != null) Loop(slide, 0f); if (drops != null) { var m = drops.main; m.gravityModifier = 1.2f; }
            }
            if (Once(13, landAt + 0.42f)) { Say(impact != null ? impact : thud, 0.30f, 1.22f); Kick(0.22f); }   // as pernas chegam depois do corpo
            // não fica olhando: vem. Quatro passos e o rugido, inteiro; depois ele se ergue e fica de pé, olhando para ela, até o fim do ritual
            if (Cue(7, 11.21f)) { Say(thud, 0.40f, 0.58f); Kick(0.24f); } if (Cue(8, 11.71f)) { Say(thud, 0.52f, 0.60f); Kick(0.34f); Throat(roar, 0.70f, 0.88f, 0.20f); } if (Cue(9, 12.34f)) { Say(thud, 0.44f, 0.58f); Kick(0.26f); } if (Cue(10, 12.90f)) { Say(thud, 0.34f, 0.56f); Kick(0.18f); }
            if (Once(14, landAt + 1.60f)) foreach (var o in wake.ExitLamp) if (o != null) o.SetActive(false);
            if (Once(15, landAt + Fallen)) { front.enabled = false; Cut(Above, "do lado do casulo, ela lá embaixo"); if (Cocoon != null) { Cocoon.Hush(); Cocoon.Near = true; Cocoon.Creak(); } rim.enabled = false; Beam(keyBeam.x, keyBeam.y); Set(key, At(2.3f, 1.7f, 2.3f), At(0f, -0.1f, 0.1f)); }
            if (Once(16, landAt + Fallen + 0.22f)) Say(joints, 0.34f, 0.82f);   // uma força a estica sobre o símbolo
            if (Once(17, InAt + ClearLen - 0.1f)) { clear.speed = 1f; clear.CrossFadeInFixedTime("Lie", 0.25f, 0, 0f); }
            if (Once(18, tvAt)) { wake.Snap(1f, true); Loop(hiss, 0f); Say(gasp, 0.8f, 0.94f); if (Cocoon != null) { Cocoon.Driven = Cocoon.Near = true; Cocoon.Surge(); } beatAge = 0.4f; Cut(Rise, "a energia sobe e o casulo acende"); }
            if (Once(19, screamAt)) { clear.CrossFadeInFixedTime("Scream", 0.12f, 0, 0f); Scream(0, 1f, 1f); front.enabled = key.enabled = true; front.color = new Color(1f, 0.55f, 0.24f); front.transform.position = At(1.15f, -1.75f, 0.42f); key.transform.position = At(-2.4f, 1.2f, 2.0f); key.transform.rotation = Quaternion.LookRotation(chest.position - key.transform.position); Cut(Low, "ela se debate"); Kick(0.35f); if (ceiling != null) ceiling.Play(); }
            if (Once(20, eyesAt)) { Cut(Pov, "pelos olhos dela"); clear.gameObject.SetActive(false); front.enabled = false; }
            if (Once(21, screamAt + 5.2f)) Scream(1, 1f, 1.04f);
            if (Once(22, eyesAt + 3.1f)) { clear.gameObject.SetActive(true); clear.Play("Scream", 0, 4.2f / 8f); Cut(Over, "o casulo pulsa sobre ela"); Kick(0.3f); } if (Once(23, eyesAt + 4.6f)) { Cut(Facing, "o casulo de frente, no auge"); if (Cocoon != null) Cocoon.Creak(1.2f); Scream(2, 1f, 1.02f); beatAge = 9f; } if (Once(24, eyesAt + 6.9f)) { clear.gameObject.SetActive(false); Cut(Pov, "pelos olhos dela"); }
            if (Once(25, eyesAt + 7.9f)) Scream(0, 1f, 1.10f);
            if (Once(26, offAt)) { voice.Stop(); hiss.Stop(); rumble.Stop(); ring.Stop(); flameLoop.Stop(); fx.Stop(); if (Cocoon != null) Cocoon.Hush(); if (score != null) score.Stop(); wake.Room(0f, 0f, 0f, 0f, 0f, 0f); Say(shut, 0.9f); }
            if (!again && T >= candlesAt - 0.35f && T < offAt && score != null && score.clip != null) { again = true; score.volume = 0f; score.time = Mathf.Min(scoreAgain, score.clip.length * 0.9f); if (!score.isPlaying) score.Play(); }
            if (T < InAt && creature.gameObject.activeSelf) creature.speed = Pace; Scrub(); Light(); Candles(); Loose(); Trail(); Sound();
        }

        /// <summary>Os dois clipes presos ao relógio: a câmera lenta e os cortes nunca os separam.</summary>
        private void Scrub()
        {
            if (T < InAt || state < 5) return; if (creature.gameObject.activeSelf) creature.Play("Arremesso", 0, Mathf.Clamp01((T - InAt) / CreatureLen)); if (T < InAt + ClearLen - 0.1f) clear.Play("Arremesso", 0, Mathf.Clamp01((T - InAt) / ClearLen));
        }
        private static void Set(Light l, Vector3 at, Vector3 to) => l.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
        /// <summary>A luz da cena dos dois: fria e de lado nele, vermelha nela, vinda da mão dele.</summary>
        private void Stage() { Beam(118f, 6f); Set(key, At(-2.5f, 9.5f, 3.9f), At(-0.3f, 11.9f, 2.9f)); Set(rim, At(-1.45f, 10.5f, 3.1f), At(0f, 8.8f, 1.6f)); front.transform.position = At(-1.3f, 7.4f, 1.3f); }
        /// <summary>A abertura da luz principal: larga e sem borda nesses planos, para não riscar um círculo de teatro na parede.</summary>
        private void Beam(float outer, float inner) { key.spotAngle = outer; key.innerSpotAngle = inner; }
        /// <summary>Poeira de onde o corpo encosta, e o rastro dela enquanto desliza.</summary>
        private void Puff(int n, float z)
        {
            if (land == null) return; if (!land.isPlaying) { var e = land.emission; e.enabled = false; land.Play(); } for (int i = 0; i < n; i++) { Vector2 d = Random.insideUnitCircle.normalized; land.Emit(new ParticleSystem.EmitParams { position = At(d.x * 0.35f, z + d.y * 0.35f, 0.07f), velocity = (side * d.x + fwd * d.y) * Random.Range(0.7f, 2.6f) + Vector3.up * Random.Range(0.02f, 0.22f), startSize = Random.Range(0.28f, 0.58f), startLifetime = Random.Range(1.1f, 2.1f), applyShapeToPosition = false }, 1); }
        }
        private void Trail()
        {
            float v = T > landAt && T < landAt + 0.87f ? 1f - (T - landAt) / 0.87f : 0f; if (slide != null && slide.isPlaying) { slide.volume = 0.75f * v * S(landAt + 0.03f, landAt + 0.12f, T); if (T > landAt + 1f) slide.Stop(); }
            if (v <= 0.05f) return; trail += Time.deltaTime * 20f * v; if (trail >= 1f) { trail -= 1f; Puff(1, Vector3.Dot(hips.position - centre, fwd) + 0.35f); }
        }

        private void Light()
        {
            float psi = S(4.36f, 5.3f, T) * (T < flickAt ? 1f : 0f), rage = S(tvAt + 0.6f, offAt - 1.2f, T); rage = rage * rage * 0.35f + rage * 0.65f; float flick = 0.82f + 0.18f * Mathf.PerlinNoise(T * 11f, seed);
            if (T < landAt) wake.Room(1f, Mathf.Lerp(0.30f, 0.10f, psi), Mathf.Lerp(0.55f, 0.30f, psi), 0f, psi, 0f); else if (T < tvAt) wake.Room(0f, Mathf.Lerp(0.44f, 0.14f, S(candlesAt, candlesAt + 2.4f, T)), 0.25f, 0f, 0f, 0f); else if (T < offAt) wake.Room(1f, T < screamAt ? 0.16f : 0.30f * (1f - S(screamAt, eyesAt, T)) * (Mathf.PerlinNoise(T * 17f, 3f) > 0.4f ? 1f : 0.15f), 0.6f + 0.7f * rage, rage, 0f, rage);
            if (T < InAt) front.transform.position = Glow(); back.intensity = backPower * S(0.05f, 0.5f, T) * flick * (T < InAt ? 1f : T < landAt - 0.13f ? 0.62f : 0.30f * (T < landAt + Fallen ? 0.8f + 0.3f * Mathf.PerlinNoise(T * 6f, 9f) : Mathf.Lerp(0.55f, 0.16f, S(tvAt + 1f, screamAt, T)))); front.intensity = frontPower * Brownout() * (1f + 0.40f * OnHand) * S(0.35f, 0.9f, T) * (T < landAt || T >= screamAt ? 1f : Mathf.Pow(Mathf.Clamp01(1f - (T - landAt) / 0.9f), 1.6f)) * (0.55f + 0.7f * Mathf.PerlinNoise(T * 16f, 4f)); key.intensity = keyPower * (T > eyesAt + 4.6f ? 0.05f : T > screamAt ? 0.34f : T > landAt + Fallen ? 0.30f : T > landAt - 0.13f ? 0.80f : shotName == "o voo" ? 0.34f : 1f) * (0.8f + 0.35f * Mathf.PerlinNoise(T * 13f, 8f)); rim.intensity = rimPower * (0.75f + 0.5f * Mathf.PerlinNoise(T * 7f, 2f)) * (T < 9.42f ? 0.26f : T < flickAt + 0.17f ? 0.42f : shotName == "o voo" ? 0.40f : 1f);
            if (T > landAt) { float k = S(11.2f, 13.4f, T); Set(back, At(-0.30f, 12.75f, 2.75f + 2.1f * k), At(-0.22f, 14.5f, 2.85f + 2.3f * k)); }   // o halo sobe com o avanço dele: fica atrás do peito e da cabeça, nunca das pernas
            tipLight.transform.position = finger.position - fwd * 0.12f; tipLight.intensity = tipPower * psi * (0.4f + 1.1f * Mathf.PerlinNoise(T * 23f, 5f));
            if (T > landAt + 0.25f && T < offAt) { tipLight.enabled = creature.gameObject.activeSelf; tipLight.range = 1.55f; tipLight.transform.position = creatureHead.position - fwd * 0.80f - Vector3.up * 0.42f; tipLight.intensity = tipPower * 1.5f * S(landAt + 0.25f, landAt + 0.7f, T) * Mathf.Lerp(1f, 0.45f, S(14.6f, 15.6f, T)) * (0.55f + 0.6f * Mathf.PerlinNoise(T * 19f, 5f)); }   // o que sobrou da força brilha por baixo da cara: os dentes e as garras saem do escuro
            float wv = (T - flickAt) * 17f, gr = T - gripAt; if (T < flickAt) wake.Tvs.Pulse(T < InAt ? finger.position : chest.position, gr < 0.8f ? gr * 13f : -10f, gr < 0.8f ? 2.0f * (1f - gr / 0.8f) : 0f); else wake.Tvs.Pulse(finger.position, wv, T < flickAt + 1.4f ? 3.2f : 0f);
            if (T > tvAt && T < offAt)
            {   // o casulo marca o compasso: cada batida dele corre pelas TVs, do centro para as paredes
                beatAge += Time.deltaTime; float every = Mathf.Lerp(1.5f, 0.55f, rage); if (beatAge > every) { beatAge = Mathf.Min(beatAge - every, every); if (Cocoon != null) Cocoon.Throb(0.85f + 0.5f * rage); } wake.Tvs.Pulse(At(0f, 0f, 1f), beatAge * 13f, 0.7f + 1.6f * rage);
            }
            if (psi > 0.3f && T > nextRing) { nextRing = T + Mathf.Lerp(0.50f, 0.22f, S(5f, flickAt, T)); Ring(finger.position, 2.6f, 0.035f, 0.016f + 0.010f * psi, 0.9f); }
        }

        /// <summary>Os fios que ligam o dedo a ela.</summary>
        private void Strands()
        {
            float psi = S(4.36f, 5.3f, T) * (T < flickAt ? 1f : 0f); if (strandMat != null) { Vector3 to = T < InAt ? cam.transform.position - Vector3.up * 0.35f + cam.transform.forward * 0.1f : shotName == "o dedo" ? chest.position - side * 0.7f + Vector3.up * 1.9f : chest.position; strandMat.SetVector("_From", finger.position); strandMat.SetVector("_To", to); strandMat.SetFloat("_Reach", S(4.40f, 5.0f, T)); strandMat.SetFloat("_Hold", T < InAt ? 0f : 1f); float w = T > flickAt ? Mathf.Clamp01(1f - (T - flickAt) / 0.22f) * 2f : psi * (0.7f + 0.3f * Mathf.PerlinNoise(T * 5f, 1f)); strandMat.SetFloat("_Power", w); strands.enabled = w > 0.01f; }
        }

        private void Candles()
        {
            if (T < candlesAt) return; float gust = Mathf.Max(0f, S(tvAt + 1f, offAt, T)); int lit = 0; float at = candlesAt;
            for (int i = 0; i < candleOn.Length; i++)
            {   // a primeira demora, as outras vêm em corrida pelo círculo
                float was = candleOn[i], age = T - at; at += (i < 3 ? 0.44f - 0.08f * i : Mathf.Lerp(0.10f, 0.035f, i / 20f)); if (age < 0f) continue; if (was <= 0f && ignite.Length > 0) Say(ignite[i % ignite.Length], i < 4 ? 1f : Mathf.Lerp(0.55f, 0.26f, i / 20f), 0.84f + 0.24f * ((i * 5) % 7) / 6f);
                float on = age < 0.10f ? age / 0.10f * 1.7f : Mathf.Lerp(1.7f, 1f, S(0.10f, 0.55f, age)); candleOn[i] = Mathf.Max(on, 0.01f); Wax(i, Mathf.Min(on, 1.3f) * (0.86f + 0.14f * Mathf.PerlinNoise(T * 8f, i * 3.1f))); lit++;
            }
            for (int i = 0; i < flames.Length; i++) { float on = candleOn[flameOf[i]]; if (on <= 0f) continue; flames[i].enabled = true; flames[i].GetPropertyBlock(mpb); mpb.SetFloat(On, on * (1f + 0.35f * gust)); float g = gust * 0.05f; mpb.SetVector(Wind, new Vector4((Mathf.PerlinNoise(T * 6f, i) - 0.5f) * g * 2f, 0f, (Mathf.PerlinNoise(i, T * 6f) - 0.5f) * g * 2f, 0f)); flames[i].SetPropertyBlock(mpb); }
            float all_ = lit / Mathf.Max(1f, candleOn.Length); for (int i = 0; i < candleLights.Length; i++) { float k = Mathf.Clamp01(all_ * candleLights.Length - i); candleLights[i].enabled = k > 0f && T < offAt; candleLights[i].intensity = candlePower[i] * k * (0.80f + 0.30f * Mathf.PerlinNoise(T * (7f + 6f * gust), i * 5.3f)); } if (!flameLoop.isPlaying && T < offAt) Loop(flameLoop, 0f); flameLoop.volume = all_ * 0.45f;
        }
        private void Wax(int i, float k) { wax[i].GetPropertyBlock(mpb); mpb.SetColor(Emission, waxGlow * k); wax[i].SetPropertyBlock(mpb); }

        /// <summary>Cacos e TVs soltas: sobem devagar, cada um no seu tempo, e no golpe voam para longe dele.</summary>
        private void Loose()
        {
            float dt = Time.deltaTime; if (T < 4.36f || dt <= 0f) return;
            for (int i = 0; i < Bits.Count; i++)
            {
                Transform b = Bits[i]; bool tv = i >= bits.Length; float r = Mathf.Repeat(i * 0.618f, 1f);
                if (T < flickAt) { float t = T - 4.36f - r * 1.3f; if (t < 0f) { b.rotation = bitTurn[i] * Quaternion.Euler(Mathf.Sin(T * 31f + i) * 1.2f, 0f, Mathf.Cos(T * 27f + i) * 1.2f); continue; } float h = (tv ? 0.35f + 0.75f * r : 0.5f + 1.7f * r) * S(0f, 2.4f, t) + 0.05f * Mathf.Sin(T * 1.7f + i); b.position = bitHome[i] + Vector3.up * h + new Vector3(Mathf.Sin(T * 0.8f + i), 0f, Mathf.Cos(T * 0.7f + i * 2f)) * 0.06f * Mathf.Min(1f, t); if (T > InAt && T < 7.15f) { Vector3 eye = cam.transform.position, line = finger.position - eye; float s = Vector3.Dot(b.position - eye, line) / line.sqrMagnitude; Vector3 on = eye + line * s, off = b.position - on; if (s > 0.1f && s < 1f && off.magnitude < 0.5f) b.position = on + off.normalized * 0.5f; }   // nenhum caco passa na frente da garra
                    b.rotation = Quaternion.Euler(bitSpin[i] * t * 0.35f) * bitTurn[i]; }
                else
                {
                    Vector3 p = b.position; if (bitVel[i] == Vector3.zero) continue; bitVel[i] += Physics.gravity * dt; p += bitVel[i] * dt; float floor = centre.y + (tv ? 0.22f : 0.03f); Vector3 q = p - centre; float u = Vector3.Dot(q, side), z = Vector3.Dot(q, fwd), lim = 3.7f; if (Mathf.Abs(u) > 1.75f && Mathf.Sqrt(u * u + z * z) > lim) { p -= side * (Mathf.Sign(u) * (Mathf.Abs(u) - 1.75f)) * 0.5f; bitVel[i] -= side * Vector3.Dot(bitVel[i], side) * 1.3f; }
                    if (p.y < floor) { p.y = floor; if (bitVel[i].y < -1f) { bitVel[i] = new Vector3(bitVel[i].x * 0.5f, -bitVel[i].y * 0.28f, bitVel[i].z * 0.5f); bitSpin[i] *= 0.45f; } else { bitVel[i] = Vector3.zero; bitSpin[i] = Vector3.zero; } } b.position = p; b.rotation = Quaternion.Euler(bitSpin[i] * dt) * b.rotation;
                }
            }
        }

        private void Sound()
        {
            if (T > landAt - 0.10f && T < landAt) voice.volume = Mathf.MoveTowards(voice.volume, 0f, Time.deltaTime * 14f);   // o ar some um instante antes: a pancada do corpo fica sozinha
            if (breath.isPlaying && T > 4.9f && T <= 9.7f) breath.volume = Mathf.MoveTowards(breath.volume, 0.10f, Time.deltaTime * 0.6f);   // enquanto ela sufoca, a respiração dele recua: só se ouve o sofrimento dela
            if (breath.isPlaying && T > 9.7f)
            {   // o rugido tem fonte própria e toca inteiro; por baixo dele a respiração recua, e volta quando ele fica de pé
                breath.transform.position = creatureHead.position; breath.spatialBlend = 0.35f; breath.volume = Mathf.MoveTowards(breath.volume, T < 14.3f ? 0.05f : T < offAt ? 0.42f * (1f - 0.75f * S(tvAt, tvAt + 2f, T)) : 0f, Time.deltaTime * 0.9f);
            }
            if (score != null && score.isPlaying)
            {   // sobe com a criatura até o golpe do dedo, prende o ar um instante antes, some quando ela cai e volta do começo da subida com as velas
                float m = 0.80f * S(0.12f, 1.7f, T) + 0.20f * S(4.4f, 9.2f, T); if (T > flickAt - 0.27f) m = T < flickAt ? 0.30f : 0.74f; if (T > landAt - 0.10f) m = 0.28f * (1f - S(landAt, landAt + 1.5f, T)); if (T > candlesAt - 0.35f) m = 0.90f * S(candlesAt - 0.35f, candlesAt + 1.3f, T); if (T > screamAt) m = 0.82f;
                score.volume = Mathf.MoveTowards(score.volume, m * scoreVolume, Time.deltaTime * (T > flickAt - 0.27f && T < flickAt ? 6f : T >= flickAt && T < landAt + 0.25f ? 12f : 1.6f));
            }
            float psi = S(4.36f, 5.6f, T); if (T < flickAt - 0.27f && ring.isPlaying) { ring.volume = 0.62f * psi + 0.38f * S(8.3f, 9.8f, T); ring.pitch = Mathf.Lerp(0.82f, 1.25f, S(5f, 9.9f, T)); rumble.volume = 0.8f * psi; }
            if (T > tvAt && T < offAt) { float k = S(tvAt, offAt - 1.5f, T); hiss.volume = 0.08f + 0.62f * k * k; hiss.pitch = 0.92f + 0.22f * k; if (T > screamAt && !rumble.isPlaying) Loop(rumble, 0f); rumble.volume = k * 0.9f; }
        }

        // ------------------------------------------------------------------------------------------------ os planos
        private void LateUpdate()
        {
            if (!Running || cam == null) return; float dt = Time.deltaTime; kick = Mathf.MoveTowards(kick, 0f, Time.unscaledDeltaTime * (kick > 0.4f ? 1.5f : 0.6f)); Point(); shot?.Invoke(T - shotAt); Strands(); Power();
            float t = Time.unscaledTime + seed, h = 0.010f + kick * 0.055f, r = 0.28f + kick * 3.4f, f = kick > 0.02f ? 17f : 1.1f; Vector3 sp = new Vector3(Mathf.PerlinNoise(t * f, 1.1f) - 0.5f, Mathf.PerlinNoise(2.3f, t * f) - 0.5f, Mathf.PerlinNoise(t * f, 5.7f) - 0.5f) * 2f * h; cam.transform.position += cam.transform.rotation * sp; cam.transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t * f, 9.1f) - 0.5f) * 2f * r, (Mathf.PerlinNoise(3.3f, t * f) - 0.5f) * 2f * r, (Mathf.PerlinNoise(t * f * 0.8f, 7.7f) - 0.5f) * r);
            Grade(); Feed();
        }

        /// <summary>Na porta o clipe ergue o braço e a mira é daqui: o indicador aponta para os olhos dela. Dentro da sala tudo já vem no clipe.</summary>
        private void Point()
        {
            if (T >= InAt || !creature.gameObject.activeSelf) return; float w = S(4.02f, 4.40f, T); if (w <= 0f) return; Transform i1 = finger.parent.parent.parent, hand = i1.parent; Vector3 to = cam.transform.position - Vector3.up * 0.30f;
            hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(finger.position - i1.position, to - i1.position), 0.10f * w) * hand.rotation; i1.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(finger.position - i1.position, to - i1.position), w * 0.35f) * i1.rotation;
        }

        private void Aim(Vector3 at, float ease) { look = lookSet ? Vector3.Lerp(look, at, 1f - Mathf.Exp(-ease * Time.deltaTime)) : at; lookSet = true; }
        private void Pose(Vector3 p, Vector3 at, float fov, float roll = 0f) { cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(at - p, Vector3.up) * Quaternion.Euler(0f, 0f, roll)); cam.fieldOfView = fov; }
        private void Focus(float near, float far, float radius = 1f) { dof.gaussianStart.Override(near); dof.gaussianEnd.Override(far); dof.gaussianMaxRadius.Override(radius); }

        // Todos do mesmo lado do eixo: ele à esquerda do quadro, ela à direita, e o arremesso corre da esquerda para a direita.
        /// <summary>Rente ao chão, atrás dela: os tênis largam a pedra e ele aparece inteiro, enorme, ao fundo.</summary>
        private void Feet(float t) { float k = S(-0.2f, 1.7f, t); Pose(At(-0.62f, Mathf.Lerp(7.62f, 7.50f, k), Mathf.Lerp(0.13f, 0.30f, k)), Vector3.Lerp(At(-0.12f, 11f, 1.05f), At(-0.14f, 11f, 2.10f), S(0.10f, 0.80f, t)), Mathf.Lerp(57f, 55f, k), 3f); Focus(8f, 22f, 0.8f); }
        /// <summary>Por cima do ombro dele: o braço leva até ela, e atrás dela esperam o símbolo e o casulo.</summary>
        private void Shoulder(float t) { float k = S(-0.5f, 2.1f, t); Pose(Vector3.Lerp(At(-1.22f, 13.72f, 3.30f), At(-1.06f, 13.52f, 3.42f), k), Vector3.Lerp(At(-0.42f, 8.6f, 2.12f), At(-0.30f, 8.6f, 2.25f), k), Mathf.Lerp(47f, 43f, k), -2f); Focus(16f, 34f, 0.5f); }
        /// <summary>A garra aberta na cara dela: os dedos fecham um a um, o indicador por último, e a boca abre por trás da mão.</summary>
        private void Finger(float t) { float k = S(0f, 0.9f, t); Aim(Vector3.Lerp(creatureHead.position, finger.position, 0.38f), 6f); Pose(At(-0.52f, 8.95f, 2.34f), look, Mathf.Lerp(42f, 35f, k), 4f); Focus(3.4f, 8f, 0.9f); }
        /// <summary>Os dois no mesmo quadro: ela puxada em primeiro plano, ele arma o corpo todo e solta. A câmera faz um arco para a esquerda enquanto ele arma, para o braço dele não passar atrás dela.</summary>
        private void Strike(float t) { float k = S(0.05f, 0.76f, t); Aim(Vector3.Lerp(At(-0.10f, 10.2f, 2.25f), At(-0.20f, 10.2f, 2.20f), k), 9f); Pose(Vector3.Lerp(At(-1.42f, 6.85f, 0.92f), At(-1.74f, 7.38f, 0.86f), k), look, 46f + 3f * k, -3f); Focus(8f, 20f, 0.7f); }
        /// <summary>A câmera corre ao lado dela, rente às TVs.</summary>
        private void Flight(float t)
        {
            Vector3 h = hips.position; float z = Vector3.Dot(h - centre, fwd); Aim(h + fwd * 0.15f + Vector3.up * 0.10f, 30f); Pose(At(-1.72f, z - 0.55f + 0.9f * S(flickAt + 0.10f, landAt, T), 1.25f), look, 56f, 5f); Set(key, At(-1.9f, z - 1.9f, 2.7f), h); Set(rim, At(1.5f, z + 1.7f, 2.9f), h); Focus(3.0f, 9f, 0.8f);
        }
        /// <summary>No chão do símbolo: ela vem de lá, bate, desliza até quase tocar a lente e para. Ele fica olhando ao fundo.</summary>
        private void Fall(float t) { Vector3 h = hips.position - centre; float z = Vector3.Dot(h, fwd); float up = S(11.9f, 13.6f, T); Aim(At(Vector3.Dot(h, side) * 0.6f, Mathf.Max(z, 0.2f) * 0.8f, Mathf.Max(0.42f, h.y * 0.7f) + 0.26f * up), 9f); Pose(At(-0.62f, -2.40f, 0.20f), look, Mathf.Lerp(29f, 34f, S(landAt + 0.02f, landAt + 0.85f, T)) + 5f * up, 2f); Focus(6f + 5f * up, 19f + 9f * up, 0.7f); }
        /// <summary>Primeiro perto, enquanto a força puxa os braços e as pernas dela para as pontas; depois a grua sobe e mostra o casulo que espera em cima e as velas em volta.</summary>
        private void Above(float t) { float k = S(0.7f, 2.4f, t); Pose(Vector3.Lerp(At(-1.35f, -1.62f, 2.75f - 0.10f * t), At(-1.75f, -2.35f, 5.1f), k), Vector3.Lerp(At(-0.02f, 0.02f, 0.10f), At(0f, 0.25f, 1.2f), k), Mathf.Lerp(43f, 56f, k), Mathf.Lerp(-7f, 3f, k)); Focus(12f, 24f, 0.6f); }
        /// <summary>Do chão: a estática corre pelos cabos, a câmera sobe com ela, e o casulo pega.</summary>
        private void Rise(float t) { float k = S(0.05f, 1.15f, t), q = t / 3.6f; Vector3 p = At(Mathf.Lerp(1.95f, 1.70f, q), Mathf.Lerp(-2.75f, -2.35f, q), 0.42f); Pose(p, Vector3.Lerp(At(0f, 0f, 0.5f), At(0f, 0.05f, 4.35f), k), Mathf.Lerp(54f, 47f, S(0.9f, 3.4f, t)), Mathf.Lerp(3f, -3f, q)); Focus(9f, 26f, 0.6f); }
        /// <summary>De frente e na altura dele, no auge: só o casulo e a luz vermelha que bate dentro.</summary>
        private void Facing(float t) { float k = t / 2.3f; Vector3 p = At(Mathf.Lerp(0.75f, 0.35f, k), Mathf.Lerp(-3.05f, -2.60f, k), Mathf.Lerp(3.05f, 3.35f, k)); Pose(p, At(0f, 0f, Mathf.Lerp(4.45f, 4.15f, k)), Mathf.Lerp(54f, 48f, k), Mathf.Lerp(-4f, 3f, k)); kick = Mathf.Max(kick, 0.10f + 0.14f * S(0.5f, 1.4f, t)); Focus(12f, 24f, 0.6f); }
        /// <summary>Do lado da ponta de baixo, olhando para o chão: o casulo em cima, ela embaixo, na luz dele.</summary>
        private void Over(float t) { Vector3 p = At(0.40f, -1.42f, 4.50f - 0.10f * t); Pose(p, At(0.02f, 0.04f, 2.38f), 52f - 2f * t, 5f - 6f * t); kick = Mathf.Max(kick, 0.12f); Focus(12f, 24f, 0.6f); }
        private void Low(float t) { float k = t / 2.8f; Vector3 p = At(Mathf.Lerp(2.74f, 2.70f, k), Mathf.Lerp(-2.22f, -2.32f, k), 0.17f); Aim(chest.position + Vector3.up * 0.10f - fwd * 0.12f, 6f); kick = Mathf.Max(kick, 0.10f + 0.10f * k); Pose(p, look, Mathf.Lerp(31f, 27f, k), -2f); float d = Vector3.Distance(p, head.position); Focus(d + 0.7f, d + 7f); }
        /// <summary>Deitada embaixo do casulo: ele pulsa bem em cima dela, com a antena de cinco pontas em volta. A cabeça foge para os lados, para as torres de TVs, e volta.</summary>
        private void Pov(float t)
        {
            float g = S(eyesAt, offAt - 1f, T), n = T * 1.25f * 2f * Mathf.PI, flee = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((T - eyesAt) * 1.55f - 1.9f)), 2f) * (1f - 0.55f * g), up = 71f + 5f * Mathf.Sin(T * 3.1f) - 34f * flee; Quaternion q = Quaternion.AngleAxis((9f + 9f * g) * Mathf.Sin(n * 0.62f + 0.7f * Mathf.Sin(T * 2.3f)) + 38f * flee * Mathf.Sign(Mathf.Sin(T * 0.9f)), Vector3.up) * Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(-up, 0f, 7f * Mathf.Sin(n * 0.5f));
            cam.transform.SetPositionAndRotation(At(0f, -0.72f, 0.24f + 0.05f * Mathf.Sin(T * 7f)), q); cam.fieldOfView = 54f - 12f * g + 3f * Mathf.Sin(T * 9f); kick = Mathf.Max(kick, 0.14f + 0.22f * g); Focus(9f, 30f, 0.6f);
        }

        // ------------------------------------------------------------------------------------------------ lente
        private void Kick(float k) => kick = Mathf.Max(kick, k);
        private void Ring(Vector3 at, float speed, float width, float power, float life) => rings.Add(new Ringlet { at = at, born = T, speed = speed, width = width, power = power, life = life });
        private void Grade()
        {
            float psi = S(4.36f, 5.4f, T) * (T < flickAt ? 1f : Mathf.Clamp01(1f - (T - flickAt) / 0.5f)), v = Vision(), throb = 0.5f + 0.5f * Mathf.Sin(T * 7.5f); bool pov = shotName == "pelos olhos dela" || shotName == "olhos";
            ca.intensity.Override((0.08f + (T < InAt ? 0.26f : 0.12f) * psi + 0.14f * kick) * (1f - 0.85f * v)); bend.intensity.Override(pov ? -0.32f * psi * (0.6f + 0.4f * throb) + 0f : -0.10f * psi * throb); vig.intensity.Override(0.32f + 0.16f * psi * (0.6f + 0.4f * throb)); col.saturation.Override(-28f * psi); col.contrast.Override(6f + 10f * psi); col.postExposure.Override(0f);
            // o tempo prende no golpe, solta, prende de novo com ela no ar e solta para a pancada
            float want = T > flickAt - 0.05f && T < flickAt + 0.07f ? 0.35f : T > flickAt + 0.30f && T < flickAt + 0.50f ? 0.28f : T > landAt && T < landAt + 0.05f ? 0.45f : 1f; // o desfoque liga um pouco antes, em quase nada: no primeiro quadro o motor ainda não sabe onde os corpos estavam e os esticaria pela tela
            bool warm = T > 9.10f && T < landAt + 1f; blur.active = warm; blur.intensity.Override(!warm ? 0f : T < 9.42f || Time.frameCount <= cutFrame ? 0.0005f : shotName == "o voo" ? 0.45f : T > landAt ? 0.22f : 0.38f); slow = Mathf.MoveTowards(slow, want, Time.unscaledDeltaTime * 9f); if (Time.timeScale > 0f) Time.timeScale = slow;
        }
        /// <summary>Quanto da visão dela já é chuvisco.</summary>
        private float Vision() { if (T < eyesAt) return 0f; float k = Mathf.InverseLerp(eyesAt, offAt - 0.9f, T), surge = Mathf.PerlinNoise(T * 2.6f, 11f) > 0.55f ? 0.14f : 0f; return Mathf.Clamp01(0.07f + 0.93f * Mathf.Pow(k, 2.5f) + surge * Mathf.Min(1f, k * 3f) * (1f - k)); }

        private readonly Vector4[] ringV = new Vector4[6], ringK = new Vector4[6];
        private Vector3 Screen(Vector3 w) { Vector3 v = cam.WorldToViewportPoint(w); return new Vector3(v.x * cam.aspect, v.y, v.z); }
        private void Feed()
        {
            if (pass == null) return; Material m = pass.Mat; float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f; int n = 0; for (int i = rings.Count - 1; i >= 0; i--) { var r = rings[i]; float age = T - r.born; if (age > r.life) { rings.RemoveAt(i); continue; } if (n == 6) continue; Vector3 s = Screen(r.at); if (s.z < 0.05f) continue; float w = 1f / (s.z * half); ringV[n] = new Vector4(s.x, s.y, (r.start + r.speed * age) * w, r.power * Mathf.Pow(1f - age / r.life, 1.5f) * Mathf.Min(1.4f, w * 2.2f)); ringK[n] = new Vector4(Mathf.Clamp(r.width * w * (1f + age * 3f), 0.012f, 0.16f), s.z, 0f, 0f); n++; }
            for (int i = n; i < 6; i++) ringV[i] = Vector4.zero; m.SetVectorArray("_Ring", ringV); m.SetVectorArray("_RingK", ringK); float psi = S(4.40f, 5.2f, T) * (T < flickAt ? 1f : 0f); bool outside = shotName == "os pés saem do chão" || shotName == "por cima do ombro dele" || shotName == "o golpe"; Vector3 a = Screen(finger.position), b = outside ? Screen(chest.position) : a;
            m.SetVector("_BeamAB", new Vector4(a.x, a.y, b.x, b.y)); m.SetVector("_BeamK", new Vector4(outside && a.z > 0.1f && b.z > 0.1f ? psi : 0f, 0.11f / Mathf.Max(0.6f, (a.z + b.z) * 0.5f * half * 0.5f), a.z, b.z)); m.SetVector("_Field", outside ? new Vector4(b.x, b.y, 0.95f / Mathf.Max(0.3f, b.z * half), psi) : new Vector4(a.x, a.y, 0.55f / Mathf.Max(0.3f, a.z * half), psi * 0.9f)); m.SetVector("_FieldK", new Vector4(outside ? b.z : a.z, 0f, 0f, 0f));
            bool eyes = shotName == "pelos olhos dela"; m.SetFloat("_Static", eyes ? Vision() : T > eyesAt ? Vision() * 0.22f : tear); m.SetFloat("_Shut", Mathf.Clamp01((T - offAt) / 0.42f)); m.SetFloat("_Black", T > offAt + 0.42f ? 1f : 0f);
            if (sigil != null) { m.SetTexture("_Sigil", sigil); float fl = 0f; foreach (float at in omens) if (T >= offAt - at && T < offAt - at + 0.085f) fl = 1f; m.SetFloat("_SigilK", eyes ? fl : 0f); float ash = T - offAt - 0.46f; m.SetFloat("_Burn", ash > 0f ? 0.62f * Mathf.Exp(-ash * 2.3f) * S(0f, 0.05f, ash) * (1f - S(1.0f, 1.4f, ash)) : 0f); }
        }
        private void Lens(ScriptableRenderContext _, Camera c) { if (c == cam && pass != null) c.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass); }

        private sealed class LensPass : ScriptableRenderPass
        {
            public readonly Material Mat; public LensPass(Material m) { Mat = m; renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 5; ConfigureInput(ScriptableRenderPassInput.Depth); requiresIntermediateTexture = true; }
            public override void RecordRenderGraph(RenderGraph g, ContextContainer f)
            {
                var res = f.Get<UniversalResourceData>(); if (res.isActiveTargetBackBuffer) return; var src = res.activeColorTexture; var d = g.GetTextureDesc(src); d.name = "RitualLens"; d.clearBuffer = false; d.msaaSamples = MSAASamples.None; d.depthBufferBits = DepthBits.None; var dst = g.CreateTexture(d); g.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(src, dst, Mat, 0), "Lente do ritual"); res.cameraColor = dst;
            }
        }

        /// <summary>5 fios do dedo até ela e 6 voltas em torno do corpo; a posição nasce no PsiStrand.shader.</summary>
        private static Mesh StrandMesh()
        {
            const int N = 72; var v = new List<Vector3>(); var u = new List<Vector2>(); var k = new List<Vector2>(); var t = new List<int>(); for (int s = 0; s < 12; s++) for (int i = 0; i <= N; i++) { for (int q = -1; q <= 1; q += 2) { v.Add(Vector3.zero); u.Add(new Vector2(i / (float)N, q)); k.Add(new Vector2(s, s < 6 ? 0 : 1)); } if (i == N) continue; int b = v.Count - 2; t.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 }); }
            var m = new Mesh { name = "PsiStrands" }; m.SetVertices(v); m.SetUVs(0, u); m.SetUVs(1, k); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 500f); return m;
        }
    }
}
