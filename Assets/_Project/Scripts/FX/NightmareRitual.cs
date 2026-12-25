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
    /// indicador, e a Clear sai do chão; com um golpe do dedo é arremessada de costas até o meio do pentagrama. Silêncio. As velas
    /// acendem sozinhas, uma a uma; as TVs voltam cada vez mais fortes; ela se debate e grita; a visão dela vira chuvisco e
    /// desliga como uma TV. O NightmareDirector (beat TheRitual) chama <see cref="Play"/> e depois corta para a cafeteria.
    /// Tudo sai de um relógio só (<see cref="T"/>, segundos desde a porta), o mesmo do clipe da criatura. Montado pelo NightmareWakeSetup.
    /// </summary>
    public sealed class NightmareRitual : MonoBehaviour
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
        [SerializeField] private AudioSource voice; [SerializeField] private AudioSource fx, ring, rumble, hiss, breath, flameLoop; [Tooltip("A música pesada: entra com a criatura, no lugar de qualquer golpe de susto.")] [SerializeField] private AudioSource score; [Tooltip("Segundo da faixa em que ela entra.")] [SerializeField] private float scoreFrom; [Tooltip("Segundo da faixa em que ela volta com as velas: a segunda subida termina no último grito.")] [SerializeField] private float scoreAgain; [SerializeField] private float scorePitch = 1f, scoreVolume = 0.95f;
        [SerializeField] [Tooltip("O corpo dela no piso de pedra: um som só, seco, sem estrondo de cinema.")] private AudioClip impact; [SerializeField, Tooltip("O golpe da telecinese.")] private AudioClip blow; [SerializeField] private AudioClip gasp, joints, flick, flickLow, flyScream, thud, shut; [SerializeField] private AudioClip[] ignite = new AudioClip[0]; [SerializeField] private AudioClip[] screams = new AudioClip[0];
        [Header("Tempos (s desde a porta)")]
        [SerializeField] private float flickAt = 8.44f; [SerializeField] private float landAt = 9.39f, candlesAt = 12.0f, tvAt = 13.6f, screamAt = 15.4f, eyesAt = 18.2f, offAt = 26.4f;

        public bool Running { get; private set; }
        /// <summary>Segundos desde que a última porta começou a abrir.</summary>
        public float T { get; private set; }

        private Transform door; private Vector3 fwd, side, centre; private Camera cam, dream; private Volume volume; private VolumeProfile profile; private DepthOfField dof; private ChromaticAberration ca; private LensDistortion bend; private Vignette vig; private ColorAdjustments col;
        private Vector3 eyePos; private Quaternion eyeRot; private float eyeFov, kick, seed; private System.Action<float> shot; private float shotAt; private Vector3 look, shotFrom; private bool lookSet; private string shotName;
        private Vector3[] bitHome, bitVel; private Quaternion[] bitTurn; private Vector3[] bitSpin; private int state; private readonly List<Ringlet> rings = new List<Ringlet>(); private struct Ringlet { public Vector3 at; public float born, speed, width, power, life; }
        private MaterialPropertyBlock mpb; private Material strandMat; private LensPass pass; private readonly List<ParticleSystemRenderer> hidden = new List<ParticleSystemRenderer>(); private float[] candleOn, candlePower; private float backPower, frontPower, rimPower, keyPower, tipPower; private float nextRing, slow = 1f; private Color rimColor, frontColor; private float haze = -1f;
        private static readonly int On = Shader.PropertyToID("_On"), Seed = Shader.PropertyToID("_Seed"), Wind = Shader.PropertyToID("_Wind"), Emission = Shader.PropertyToID("_EmissionColor");

        /// <summary>Segundos antes do fim em que o Receptor pisca dentro do chuvisco dela.</summary>
        private static readonly float[] omens = { 1.55f, 0.72f, 0.20f };
        private Vector3 At(float u, float z, float y = 0f) => centre + side * u + fwd * z + Vector3.up * y;
        private static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        private void Awake()
        {
            mpb = new MaterialPropertyBlock(); candleOn = new float[wax.Length]; candlePower = new float[candleLights.Length]; for (int i = 0; i < candleLights.Length; i++) candlePower[i] = candleLights[i].intensity; backPower = back.intensity; frontPower = front.intensity; rimPower = rim.intensity; rimColor = rim.color; frontColor = front.color; keyPower = key.intensity; tipPower = tipLight.intensity;
            bitHome = new Vector3[Bits.Count]; bitTurn = new Quaternion[Bits.Count]; bitVel = new Vector3[Bits.Count]; bitSpin = new Vector3[Bits.Count]; for (int i = 0; i < Bits.Count; i++) { bitHome[i] = Bits[i].position; bitTurn[i] = Bits[i].rotation; }
            for (int i = 0; i < flames.Length; i++) { flames[i].GetPropertyBlock(mpb); mpb.SetFloat(Seed, i * 0.77f); mpb.SetFloat(On, 0f); flames[i].SetPropertyBlock(mpb); flames[i].enabled = false; }
            if (strands != null) { strands.GetComponent<MeshFilter>().sharedMesh = StrandMesh(); strandMat = strands.material; } Rest();
        }
        private List<Transform> all; private List<Transform> Bits { get { if (all == null) { all = new List<Transform>(bits); if (wake != null && wake.Tvs != null) all.AddRange(wake.Tvs.Loose); } return all; } }
        private void OnDestroy() { if (pass != null) RenderPipelineManager.beginCameraRendering -= Lens; if (profile != null) Destroy(profile); }

        /// <summary>Tudo no lugar e apagado (as velas ficam na sala, sem chama).</summary>
        private void Rest()
        {
            creature.gameObject.SetActive(false); clear.gameObject.SetActive(false); if (strands != null) strands.enabled = false; foreach (var l in new[] { back, front, rim, key, tipLight }) l.enabled = false; foreach (var l in candleLights) l.enabled = false;
            for (int i = 0; i < candleOn.Length; i++) { candleOn[i] = 0f; Wax(i, 0f); } foreach (var f in flames) f.enabled = false; for (int i = 0; i < Bits.Count; i++) Bits[i].SetPositionAndRotation(bitHome[i], bitTurn[i]);
            foreach (var p in new[] { lift, blast, land, drops, ceiling }) if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); foreach (var a in new[] { voice, fx, ring, rumble, hiss, breath, flameLoop, score }) if (a != null) a.Stop();
        }

        /// <summary>Da porta abrindo até a tela preta. A câmera começa onde estão os olhos dela.</summary>
        public IEnumerator Play(Camera eyes)
        {
            Begin(eyes); while (T < offAt + 1.9f) { yield return null; T += Time.deltaTime; Step(); }
        }

        /// <summary>Desfaz tudo e devolve a câmera (salto de debug ou teste sem GameManager).</summary>
        public void End()
        {
            if (!Running) return; Running = false; Time.timeScale = 1f; RenderPipelineManager.beginCameraRendering -= Lens; pass = null; if (dream != null) dream.enabled = true; if (cam != null) Destroy(cam.gameObject); if (volume != null) Destroy(volume.gameObject); foreach (var r in hidden) if (r != null) r.enabled = true; hidden.Clear(); shot = null; if (haze >= 0f) Haze(-1f); Rest();
        }

        private void Begin(Camera eyes)
        {
            Running = true; T = 0f; state = 0; again = false; kick = 0f; seed = Random.value * 40f; rings.Clear(); nextRing = 0f; slow = 1f; door = wake.Exit.transform; centre = wake.Centre.position; fwd = door.forward; side = door.right; wake.Handover();
            dream = eyes; eyePos = eyes.transform.position; eyeRot = eyes.transform.rotation; eyeFov = eyes.fieldOfView; var go = new GameObject("RitualCamera"); cam = go.AddComponent<Camera>(); cam.CopyFrom(eyes); var a = eyes.GetUniversalAdditionalCameraData(); var b = cam.GetUniversalAdditionalCameraData(); b.renderPostProcessing = a.renderPostProcessing; b.antialiasing = a.antialiasing; b.antialiasingQuality = a.antialiasingQuality; b.volumeLayerMask = a.volumeLayerMask; b.volumeTrigger = go.transform; b.requiresColorOption = CameraOverrideOption.On; b.requiresDepthOption = CameraOverrideOption.On; cam.depth = eyes.depth + 5f; cam.nearClipPlane = 0.04f; cam.tag = "Untagged"; go.transform.SetPositionAndRotation(eyePos, eyeRot); eyes.enabled = false;
            foreach (var f in FindObjectsByType<DreamFog>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) foreach (var r in f.GetComponentsInChildren<ParticleSystemRenderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            var vg = new GameObject("RitualVolume") { layer = gameObject.layer }; volume = vg.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 1000f; profile = ScriptableObject.CreateInstance<VolumeProfile>(); volume.sharedProfile = profile; dof = profile.Add<DepthOfField>(); dof.mode.Override(DepthOfFieldMode.Gaussian); dof.gaussianStart.Override(6f); dof.gaussianEnd.Override(24f); dof.gaussianMaxRadius.Override(1f); ca = profile.Add<ChromaticAberration>(); ca.intensity.Override(0.1f); bend = profile.Add<LensDistortion>(); bend.intensity.Override(0f); vig = profile.Add<Vignette>(); vig.intensity.Override(0.32f); vig.smoothness.Override(0.55f); vig.color.Override(Color.black); col = profile.Add<ColorAdjustments>(); col.postExposure.Override(0f); col.saturation.Override(0f); col.contrast.Override(6f);
            pass = new LensPass(CoreUtils.CreateEngineMaterial(lens)); RenderPipelineManager.beginCameraRendering += Lens;
            // a criatura do outro lado, curvada para caber no vão
            creature.gameObject.SetActive(true); creature.transform.SetPositionAndRotation(door.position + fwd * 2.05f - Vector3.up * 0.52f, Quaternion.LookRotation(-fwd)); creature.speed = 1f; creature.Play("Telecinese", 0, 0f);
            back.enabled = true; back.transform.SetPositionAndRotation(door.position + fwd * 3.7f + Vector3.up * 2.75f + side * 0.35f, Quaternion.LookRotation(-fwd - Vector3.up * 0.22f)); rim.color = rimColor; front.color = frontColor; front.enabled = true; front.transform.position = door.position - fwd * 1.5f - side * 0.7f + Vector3.up * 1.1f;
            wake.Room(1f, 0.30f, 0.55f, 0f, 0f, 0f); breath.transform.position = door.position + fwd * 1.8f + Vector3.up * 2f; Loop(breath, 0.0f); Cut(Eyes, "olhos"); if (strands != null) { strandMat.SetFloat("_Power", 0f); strands.enabled = true; } Step();
        }

        /// <summary>O facho da lâmpada na névoa: de cima, a cena vira leite; do pouso em diante ele quase some.</summary>
        private void Haze(float s) { var l = wake.Spot; if (l == null || !l.TryGetComponent<VolumetricAdditionalLight>(out var v)) return; if (haze < 0f) haze = v.Scattering; v.Scattering = s < 0f ? haze : s; }
        private void Cut(System.Action<float> s, string name) { shot = s; shotAt = T; lookSet = false; shotName = name; Debug.Log($"[Ritual] {T:F2} s: {name}"); }
        private bool again;
        private bool Once(int n, float at) { if (state != n || T < at) return false; state++; return true; }
        private static void Loop(AudioSource a, float v) { if (a == null || a.clip == null) return; a.volume = v; a.loop = true; a.Play(); }
        private void Say(AudioClip c, float v, float pitch = 1f) { if (c == null) return; if (Mathf.Approximately(pitch, 1f)) { fx.PlayOneShot(c, v); return; } var g = new GameObject("Sfx_" + c.name); var s = g.AddComponent<AudioSource>(); s.spatialBlend = 0f; s.pitch = pitch; s.PlayOneShot(c, v); Destroy(g, c.length / pitch + 0.2f); }
        private void Scream(int i, float v, float pitch) { if (screams.Length == 0) return; voice.Stop(); voice.clip = screams[i % screams.Length]; voice.volume = v; voice.pitch = pitch; voice.loop = false; voice.Play(); }

        // ------------------------------------------------------------------------------------------------ o roteiro, em ordem
        private void Step()
        {
            if (Once(0, 0.12f)) { breath.volume = 0.35f; if (score != null && score.clip != null) { Loop(score, 0f); score.pitch = scorePitch; score.time = Mathf.Min(scoreFrom, score.clip.length * 0.9f); } }   // sem golpe: só a música, que cresce com a porta abrindo
            if (Once(1, 2.55f)) Say(joints, 0.55f, 0.74f);
            if (Once(2, 4.36f)) { Ring(finger.position, 3.2f, 0.05f, 0.030f, 1.1f); Say(flickLow, 0.55f, 0.7f); Loop(ring, 0f); Loop(rumble, 0f); Kick(0.35f); if (lift != null) lift.Play(); if (drops != null) drops.Play(); tipLight.enabled = true; foreach (var o in wake.ExitLamp) if (o != null) o.SetActive(true); for (int i = 0; i < Bits.Count; i++) bitSpin[i] = Random.insideUnitSphere * (i < bits.Length ? 90f : 22f); }
            if (Once(3, 4.95f)) Say(gasp, 1f, 1.05f);
            if (Once(4, 5.55f))
            {   // corta para fora: ele já dentro da sala, ela no ar
                creature.transform.SetPositionAndRotation(At(0f, 13.45f), Quaternion.LookRotation(-fwd)); clear.gameObject.SetActive(true); clear.transform.SetPositionAndRotation(At(0f, 10.15f, 0.35f), Quaternion.LookRotation(fwd)); clear.speed = 1f; clear.Play("Lift", 0, 2.10f / 5f); rim.enabled = key.enabled = true; front.transform.position = At(1.9f, 12.2f, 2.7f);
                rim.color = rimColor; key.transform.position = At(2.6f, 8.3f, 2.9f); key.transform.rotation = Quaternion.LookRotation(At(0f, 11.0f, 1.4f) - key.transform.position); rim.transform.position = At(-2.4f, 12.0f, 2.6f); rim.transform.rotation = Quaternion.LookRotation(At(0f, 10.2f, 1.5f) - rim.transform.position); Cut(Wide, "de fora: ela no ar"); Kick(0.25f);
            }
            if (Once(5, 7.30f)) Cut(Finger, "o dedo"); if (Once(6, 7.96f)) Say(joints, 0.5f, 1.25f);
            if (Once(7, flickAt - 0.26f)) { ring.volume *= 0.25f; rumble.volume *= 0.2f; }   // o som some um instante antes do golpe
            if (Once(8, flickAt))
            {
                clear.CrossFadeInFixedTime("Throw", 0.03f, 0, 0f); if (blow != null) Say(blow, 1f); else { Say(flick, 0.85f, 1.12f); Say(flickLow, 1f); } voice.clip = flyScream; voice.volume = 1f; voice.pitch = 1f; voice.Play(); Kick(1f); Ring(finger.position, 11f, 0.13f, 0.11f, 0.9f); Ring(finger.position, 7f, 0.07f, 0.07f, 1f); if (blast != null) { blast.transform.position = At(0f, 10.2f, 0.5f); blast.Play(); } if (lift != null) lift.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                for (int i = 0; i < Bits.Count; i++) { Vector3 d = Bits[i].position - finger.position; bitVel[i] = (-fwd * Random.Range(4f, 8.5f) + d.normalized * 2.2f + Vector3.up * Random.Range(0.4f, 2.6f)) * (i < bits.Length ? 1f : 0.62f); bitSpin[i] *= 5f; }
            }
            if (Once(9, flickAt + 0.10f)) { Cut(Impact, "o arremesso"); rim.color = new Color(0.62f, 0.78f, 1f); rim.transform.position = At(-2.4f, 3.2f, 3.4f); rim.transform.rotation = Quaternion.LookRotation(At(0f, 1.4f, 0.6f) - rim.transform.position); key.transform.position = At(3.2f, -1.5f, 2.6f); key.transform.rotation = Quaternion.LookRotation(At(0f, 2.2f, 0.7f) - key.transform.position); }
            if (Once(10, landAt))
            {
                clear.CrossFadeInFixedTime("Land", 0.03f, 0, 0f); voice.Stop(); Say(impact != null ? impact : thud, 1.4f); Kick(1f); ring.Stop(); rumble.Stop(); wake.Snap(0f, false); if (land != null) land.Play(); if (ceiling != null) ceiling.Play(); Ring(At(0f, 0f, 0.1f), 6f, 0.10f, 0.06f, 0.7f); tipLight.enabled = false; creature.gameObject.SetActive(false); breath.Stop(); front.enabled = false; Haze(0.05f); back.enabled = false; key.enabled = true; foreach (var o in wake.ExitLamp) if (o != null) o.SetActive(false); if (drops != null) { var m = drops.main; m.gravityModifier = 1.2f; }
            }
            if (Once(11, landAt + 1.25f)) { Cut(Above, "no meio do círculo"); rim.enabled = key.enabled = false; }
            if (Once(12, landAt + 2.4f)) clear.CrossFadeInFixedTime("Lie", 0.25f, 0, 0f);
            if (Once(13, tvAt)) { wake.Snap(1f, true); Loop(hiss, 0f); Say(gasp, 0.8f, 0.94f); }
            if (Once(14, screamAt)) { clear.CrossFadeInFixedTime("Scream", 0.12f, 0, 0f); Scream(0, 1f, 1f); front.enabled = key.enabled = true; front.color = new Color(1f, 0.55f, 0.24f); front.transform.position = At(1.15f, -1.75f, 0.42f); key.transform.position = At(-2.4f, 1.2f, 2.0f); key.transform.rotation = Quaternion.LookRotation(chest.position - key.transform.position); Cut(Low, "ela se debate"); Kick(0.35f); if (ceiling != null) ceiling.Play(); }
            if (Once(15, eyesAt)) { Cut(Pov, "pelos olhos dela"); clear.gameObject.SetActive(false); front.enabled = false; }
            if (Once(16, screamAt + 5.2f)) Scream(1, 1f, 1.04f);
            if (Once(17, eyesAt + 3.1f)) { Cut(Tube, "as TVs"); Kick(0.3f); } if (Once(18, eyesAt + 3.75f)) { clear.gameObject.SetActive(true); clear.Play("Scream", 0, 4.6f / 8f); Cut(Above2, "de cima, no auge"); } if (Once(19, eyesAt + 4.75f)) { clear.gameObject.SetActive(false); Cut(Pov, "pelos olhos dela"); Scream(2, 1f, 1.02f); }
            if (Once(20, eyesAt + 7.1f)) Scream(0, 1f, 1.10f);
            if (Once(21, offAt)) { voice.Stop(); hiss.Stop(); rumble.Stop(); ring.Stop(); flameLoop.Stop(); fx.Stop(); if (score != null) score.Stop(); wake.Room(0f, 0f, 0f, 0f, 0f, 0f); Say(shut, 0.9f); }
            if (!again && T >= candlesAt - 0.35f && T < offAt && score != null && score.clip != null) { again = true; score.volume = 0f; score.time = Mathf.Min(scoreAgain, score.clip.length * 0.9f); if (!score.isPlaying) score.Play(); }
            Light(); Candles(); Loose(); Sound();
        }

        private void Light()
        {
            float psi = S(4.36f, 5.3f, T) * (T < flickAt ? 1f : 0f), rage = S(tvAt + 0.6f, offAt - 1.2f, T); rage = rage * rage * 0.35f + rage * 0.65f; float flick = 0.82f + 0.18f * Mathf.PerlinNoise(T * 11f, seed);
            if (T < landAt) wake.Room(1f, Mathf.Lerp(0.30f, 0.10f, psi), Mathf.Lerp(0.55f, 0.30f, psi), 0f, psi, 0f); else if (T < tvAt) wake.Room(0f, Mathf.Lerp(0.44f, 0.14f, S(candlesAt, candlesAt + 2.4f, T)), 0.25f, 0f, 0f, 0f); else if (T < offAt) wake.Room(1f, T < screamAt ? 0.16f : 0.30f * (1f - S(screamAt, eyesAt, T)) * (Mathf.PerlinNoise(T * 17f, 3f) > 0.4f ? 1f : 0.15f), 0.6f + 0.7f * rage, rage, 0f, rage);
            back.intensity = backPower * S(0.05f, 0.5f, T) * flick; front.intensity = frontPower * S(0.35f, 0.9f, T) * (0.55f + 0.7f * Mathf.PerlinNoise(T * 16f, 4f)); key.intensity = keyPower * (T > screamAt ? 0.34f : 1f) * (0.8f + 0.35f * Mathf.PerlinNoise(T * 13f, 8f)); rim.intensity = rimPower * (0.75f + 0.5f * Mathf.PerlinNoise(T * 7f, 2f));
            tipLight.transform.position = finger.position - fwd * 0.12f; tipLight.intensity = tipPower * psi * (0.4f + 1.1f * Mathf.PerlinNoise(T * 23f, 5f)); float wv = (T - flickAt) * 17f; wake.Tvs.Pulse(finger.position, T > flickAt ? wv : -10f, T > flickAt && T < flickAt + 1.4f ? 3.2f : 0f);
            if (T > tvAt && T < offAt) { float beat = Mathf.Repeat(T - tvAt, Mathf.Lerp(1.5f, 0.55f, rage)) * 13f; wake.Tvs.Pulse(At(0f, 0f, 1f), beat, 0.7f + 1.6f * rage); }
            if (psi > 0.3f && T > nextRing) { nextRing = T + Mathf.Lerp(0.46f, 0.20f, S(5f, flickAt, T)); Ring(finger.position, 2.6f, 0.035f, 0.016f + 0.010f * psi, 0.9f); }
        }

        /// <summary>Os fios que ligam o dedo a ela.</summary>
        private void Strands()
        {
            float psi = S(4.36f, 5.3f, T) * (T < flickAt ? 1f : 0f); if (strandMat != null) { Vector3 to = T < 5.55f ? cam.transform.position - Vector3.up * 0.35f + cam.transform.forward * 0.1f : shotName == "o dedo" ? cam.transform.TransformPoint(1.45f, -0.55f, 1.0f) : chest.position; strandMat.SetVector("_From", finger.position); strandMat.SetVector("_To", to); strandMat.SetFloat("_Reach", S(4.40f, 5.0f, T)); strandMat.SetFloat("_Hold", T < 5.5f || shotName == "o dedo" ? 0f : 1f); float w = T > flickAt ? Mathf.Clamp01(1f - (T - flickAt) / 0.22f) * 2f : psi * (0.7f + 0.3f * Mathf.PerlinNoise(T * 5f, 1f)); strandMat.SetFloat("_Power", w); strands.enabled = w > 0.01f; }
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
                if (T < flickAt) { float t = T - 4.36f - r * 1.3f; if (t < 0f) { b.rotation = bitTurn[i] * Quaternion.Euler(Mathf.Sin(T * 31f + i) * 1.2f, 0f, Mathf.Cos(T * 27f + i) * 1.2f); continue; } float h = (tv ? 0.35f + 0.75f * r : 0.5f + 1.7f * r) * S(0f, 2.4f, t) + 0.05f * Mathf.Sin(T * 1.7f + i); b.position = bitHome[i] + Vector3.up * h + new Vector3(Mathf.Sin(T * 0.8f + i), 0f, Mathf.Cos(T * 0.7f + i * 2f)) * 0.06f * Mathf.Min(1f, t); b.rotation = Quaternion.Euler(bitSpin[i] * t * 0.35f) * bitTurn[i]; }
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
            if (score != null && score.isPlaying)
            {   // sobe com a criatura até o golpe do dedo, prende o ar um instante antes, some quando ela cai e volta do começo da subida com as velas
                float m = 0.80f * S(0.12f, 1.7f, T) + 0.20f * S(4.4f, 7.6f, T); if (T > flickAt - 0.27f) m = T < flickAt ? 0.30f : 1f; if (T > landAt - 0.10f) m = 0.28f * (1f - S(landAt, landAt + 1.5f, T)); if (T > candlesAt - 0.35f) m = 0.90f * S(candlesAt - 0.35f, candlesAt + 1.3f, T); if (T > screamAt) m = 0.82f;
                score.volume = Mathf.MoveTowards(score.volume, m * scoreVolume, Time.deltaTime * (T > flickAt - 0.27f && T < flickAt ? 6f : T >= flickAt && T < landAt ? 12f : 1.6f));
            }
            float psi = S(4.36f, 5.6f, T); if (T < flickAt - 0.27f && ring.isPlaying) { ring.volume = 0.62f * psi + 0.38f * S(6.8f, 8.1f, T); ring.pitch = Mathf.Lerp(0.82f, 1.25f, S(5f, 8.2f, T)); rumble.volume = 0.8f * psi; }
            if (T > tvAt && T < offAt) { float k = S(tvAt, offAt - 1.5f, T); hiss.volume = 0.08f + 0.62f * k * k; hiss.pitch = 0.92f + 0.22f * k; if (T > screamAt && !rumble.isPlaying) Loop(rumble, 0f); rumble.volume = k * 0.9f; }
        }

        // ------------------------------------------------------------------------------------------------ os planos
        private void LateUpdate()
        {
            if (!Running || cam == null) return; float dt = Time.deltaTime; kick = Mathf.MoveTowards(kick, 0f, Time.unscaledDeltaTime * (kick > 0.4f ? 1.5f : 0.6f)); Actors(); Point(); shot?.Invoke(T - shotAt); Strands();
            float t = Time.unscaledTime + seed, h = 0.010f + kick * 0.055f, r = 0.28f + kick * 3.4f, f = kick > 0.02f ? 17f : 1.1f; Vector3 sp = new Vector3(Mathf.PerlinNoise(t * f, 1.1f) - 0.5f, Mathf.PerlinNoise(2.3f, t * f) - 0.5f, Mathf.PerlinNoise(t * f, 5.7f) - 0.5f) * 2f * h; cam.transform.position += cam.transform.rotation * sp; cam.transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t * f, 9.1f) - 0.5f) * 2f * r, (Mathf.PerlinNoise(3.3f, t * f) - 0.5f) * 2f * r, (Mathf.PerlinNoise(t * f * 0.8f, 7.7f) - 0.5f) * r);
            Grade(); Feed();
        }

        /// <summary>O clipe ergue o braço; a mira é daqui: o indicador aponta para ELA, onde ela estiver.</summary>
        private void Point()
        {
            if (!creature.gameObject.activeSelf) return; float w = S(4.02f, 4.40f, T) * (1f - S(flickAt - 0.46f, flickAt - 0.24f, T)) + (T >= flickAt - 0.03f ? S(flickAt - 0.03f, flickAt + 0.03f, T) : 0f); if (w <= 0f) return; Transform i1 = finger.parent.parent.parent, hand = i1.parent; bool lensward = T < 5.55f || shotName == "o dedo"; Vector3 to = T < 5.55f ? cam.transform.position - Vector3.up * 0.30f : lensward ? cam.transform.position + Vector3.up * 0.22f + side * 0.12f : chest.position + Vector3.up * 0.12f;
            hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(finger.position - i1.position, to - i1.position), (lensward ? 0.05f : 0.25f) * w) * hand.rotation; i1.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(finger.position - i1.position, to - i1.position), w * (T < 5.55f ? 0.25f : lensward ? 0.45f : 1f)) * i1.rotation;
        }

        /// <summary>Onde ela está: suspensa, no arremesso, no chão.</summary>
        private void Actors()
        {
            if (!clear.gameObject.activeSelf) return; Transform c = clear.transform; Vector3 up = At(0f, 10.15f);
            if (T < flickAt) c.position = up + Vector3.up * (0.42f + 0.30f * S(5.4f, 7.6f, T) + 0.035f * Mathf.Sin(T * 2.1f) + 0.012f * Mathf.PerlinNoise(T * 9f, 1f)) + side * (0.03f * Mathf.Sin(T * 1.3f));
            else { float k = Mathf.Clamp01((T - flickAt) / (landAt - flickAt)), y = Mathf.Lerp(0.72f, 0f, k * k) + 0.55f * Mathf.Sin(k * Mathf.PI); c.position = Vector3.Lerp(up, centre, k) + Vector3.up * y; float skid = S(landAt, landAt + 0.42f, T); c.position += fwd * (0.42f * (1f - skid) * (k >= 1f ? 1f : k)); }
            c.rotation = Quaternion.LookRotation(fwd);
        }
        private void Aim(Vector3 at, float ease) { look = lookSet ? Vector3.Lerp(look, at, 1f - Mathf.Exp(-ease * Time.deltaTime)) : at; lookSet = true; }
        private void Pose(Vector3 p, Vector3 at, float fov, float roll = 0f) { cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(at - p, Vector3.up) * Quaternion.Euler(0f, 0f, roll)); cam.fieldOfView = fov; }
        private void Focus(float near, float far, float radius = 1f) { dof.gaussianStart.Override(near); dof.gaussianEnd.Override(far); dof.gaussianMaxRadius.Override(radius); }

        private void Eyes(float t)
        {   // recua sem tirar os olhos dele; quando o dedo aponta, os pés saem do chão
            Vector3 p = eyePos - fwd * (0.80f * S(0.45f, 1.5f, T) + 0.18f * S(3.0f, 4.4f, T)) + Vector3.up * (0.42f * S(4.75f, 5.6f, T)); p += Vector3.up * (0.012f * Mathf.Sin(T * 3.4f)); Vector3 face = creatureHead.position + Vector3.down * 0.12f, at = Vector3.Lerp(face, finger.position, 0.42f * S(3.4f, 4.3f, T) + 0.18f * S(4.4f, 4.8f, T));
            Quaternion q = Quaternion.LookRotation(at - p, Vector3.up); float k = S(0.18f, 0.62f, T); cam.transform.SetPositionAndRotation(p, Quaternion.Slerp(eyeRot, q, k) * Quaternion.Euler(0f, 0f, -5f * S(4.7f, 5.5f, T))); cam.fieldOfView = Mathf.Lerp(eyeFov, 48f, S(1.6f, 4.6f, T)) + 5f * S(4.45f, 5.4f, T); float d = Vector3.Distance(p, creatureHead.position); Focus(d + 1.2f, d + 10f);
        }
        private void Wide(float t) { float k = t / 1.8f; Vector3 p = At(Mathf.Lerp(4.35f, 3.95f, k), Mathf.Lerp(10.3f, 10.75f, k), Mathf.Lerp(1.05f, 1.25f, k)); Aim(At(0f, 11.75f, 1.80f), 4f); Pose(p, look, 50f, -1.5f); Focus(7f, 20f); }
        /// <summary>De frente: o indicador quase na lente, a cara dele atrás. No golpe, o dedo vem para cima de quem olha.</summary>
        private void Finger(float t) { if (!lookSet) shotFrom = finger.position; float k = S(0f, 1.3f, t); Vector3 p = shotFrom - fwd * Mathf.Lerp(0.86f, 0.70f, k) - side * Mathf.Lerp(0.34f, 0.28f, k) + Vector3.up * Mathf.Lerp(-0.02f, 0.03f, k); Aim(Vector3.Lerp(finger.position, creatureHead.position, 0.46f), 5f); Pose(p, look, Mathf.Lerp(46f, 41f, k), -4f); Focus(1.5f, 9f, 0.8f); }
        private void Impact(float t) { Vector3 p = At(1.30f, -2.45f, 0.42f + 0.10f * S(0.6f, 1.3f, t)); Aim(hips.position + Vector3.up * 0.06f, T < landAt ? 22f : 8f); Pose(p, look, Mathf.Lerp(46f, 50f, S(0f, 0.8f, t)), 2.5f); Focus(6f, 16f); }
        private void Above(float t) { float k = S(0f, 4.8f, t); Vector3 p = At(0f, 0.10f, Mathf.Lerp(6.34f, 4.75f, k)); cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.down, Quaternion.AngleAxis(Mathf.Lerp(-7f, 11f, k), Vector3.up) * fwd)); cam.fieldOfView = Mathf.Lerp(62f, 58f, k); Focus(12f, 24f, 0.6f); }
        private void Above2(float t) { cam.transform.SetPositionAndRotation(At(0f, -0.25f, 3.3f - 0.7f * t), Quaternion.LookRotation(Vector3.down, Quaternion.AngleAxis(-24f - 14f * t, Vector3.up) * fwd)); cam.fieldOfView = 56f; kick = Mathf.Max(kick, 0.22f); Focus(12f, 24f, 0.6f); }
        private void Low(float t) { float k = t / 2.8f; Vector3 p = At(Mathf.Lerp(2.74f, 2.70f, k), Mathf.Lerp(-2.22f, -2.32f, k), 0.17f); Aim(chest.position + Vector3.up * 0.10f - fwd * 0.12f, 6f); kick = Mathf.Max(kick, 0.10f + 0.10f * k); Pose(p, look, Mathf.Lerp(31f, 27f, k), -2f); float d = Vector3.Distance(p, head.position); Focus(d + 0.7f, d + 7f); }
        private void Tube(float t) { Vector3 p = At(-2.55f, 0.6f, 1.05f), at = At(-6f, 1.2f, 1.18f); p += (at - p).normalized * t * 1.1f; kick = Mathf.Max(kick, 0.2f); Pose(p, at, 44f, 5f); Focus(10f, 30f, 0.5f); }
        /// <summary>Deitada, olhando para cima e para os pés: as torres de TVs em volta, as velas na beira da vista. A cabeça não para.</summary>
        private void Pov(float t)
        {
            float g = S(eyesAt, offAt - 1f, T), n = T * 1.25f * 2f * Mathf.PI; Quaternion q = Quaternion.LookRotation(fwd * 0.98f + Vector3.up * 0.18f, Vector3.up) * Quaternion.Euler(6f * Mathf.Sin(T * 5.1f) - 5f, (15f + 17f * g) * Mathf.Sin(n * 0.62f + 0.7f * Mathf.Sin(T * 2.3f)), 9f * Mathf.Sin(n * 0.5f)); cam.transform.SetPositionAndRotation(At(0f, -0.72f, 0.24f + 0.05f * Mathf.Sin(T * 7f)), q); cam.fieldOfView = 58f - 8f * g + 3f * Mathf.Sin(T * 9f); kick = Mathf.Max(kick, 0.14f + 0.22f * g); Focus(9f, 30f, 0.6f);
        }

        // ------------------------------------------------------------------------------------------------ lente
        private void Kick(float k) => kick = Mathf.Max(kick, k);
        private void Ring(Vector3 at, float speed, float width, float power, float life) => rings.Add(new Ringlet { at = at, born = T, speed = speed, width = width, power = power, life = life });
        private void Grade()
        {
            float psi = S(4.36f, 5.4f, T) * (T < flickAt ? 1f : Mathf.Clamp01(1f - (T - flickAt) / 0.5f)), v = Vision(), throb = 0.5f + 0.5f * Mathf.Sin(T * 7.5f); bool pov = shotName == "pelos olhos dela" || shotName == "olhos";
            ca.intensity.Override((0.08f + 0.26f * psi + 0.22f * kick) * (1f - 0.85f * v)); bend.intensity.Override(pov ? -0.32f * psi * (0.6f + 0.4f * throb) + 0f : -0.10f * psi * throb); vig.intensity.Override(0.32f + 0.16f * psi * (0.6f + 0.4f * throb)); col.saturation.Override(-28f * psi); col.contrast.Override(6f + 10f * psi); col.postExposure.Override(0f);
            // o golpe do dedo em câmera lenta: o tempo prende e solta
            float want = T > flickAt - 0.10f && T < flickAt + 0.09f ? 0.32f : T >= flickAt + 0.09f && T < flickAt + 0.34f ? 0.62f : T > landAt && T < landAt + 0.10f ? 0.5f : 1f; slow = Mathf.MoveTowards(slow, want, Time.unscaledDeltaTime * 9f); if (Time.timeScale > 0f) Time.timeScale = slow;
        }
        /// <summary>Quanto da visão dela já é chuvisco.</summary>
        private float Vision() { if (T < eyesAt) return 0f; float k = Mathf.InverseLerp(eyesAt, offAt - 0.9f, T), surge = Mathf.PerlinNoise(T * 2.6f, 11f) > 0.55f ? 0.14f : 0f; return Mathf.Clamp01(0.07f + 0.93f * Mathf.Pow(k, 1.95f) + surge * Mathf.Min(1f, k * 3f) * (1f - k)); }

        private readonly Vector4[] ringV = new Vector4[6], ringK = new Vector4[6];
        private Vector3 Screen(Vector3 w) { Vector3 v = cam.WorldToViewportPoint(w); return new Vector3(v.x * cam.aspect, v.y, v.z); }
        private void Feed()
        {
            if (pass == null) return; Material m = pass.Mat; float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f; int n = 0; for (int i = rings.Count - 1; i >= 0; i--) { var r = rings[i]; float age = T - r.born; if (age > r.life) { rings.RemoveAt(i); continue; } if (n == 6) continue; Vector3 s = Screen(r.at); if (s.z < 0.05f) continue; float w = 1f / (s.z * half); ringV[n] = new Vector4(s.x, s.y, r.speed * age * w, r.power * Mathf.Pow(1f - age / r.life, 1.5f) * Mathf.Min(1.4f, w * 2.2f)); ringK[n] = new Vector4(Mathf.Clamp(r.width * w * (1f + age * 3f), 0.012f, 0.16f), s.z, 0f, 0f); n++; }
            for (int i = n; i < 6; i++) ringV[i] = Vector4.zero; m.SetVectorArray("_Ring", ringV); m.SetVectorArray("_RingK", ringK); float psi = S(4.40f, 5.2f, T) * (T < flickAt ? 1f : 0f); bool outside = shotName == "de fora: ela no ar"; Vector3 a = Screen(finger.position), b = outside ? Screen(chest.position) : a;
            m.SetVector("_BeamAB", new Vector4(a.x, a.y, b.x, b.y)); m.SetVector("_BeamK", new Vector4(outside && a.z > 0.1f && b.z > 0.1f ? psi : 0f, 0.11f / Mathf.Max(0.6f, (a.z + b.z) * 0.5f * half * 0.5f), a.z, b.z)); m.SetVector("_Field", outside ? new Vector4(b.x, b.y, 0.95f / Mathf.Max(0.3f, b.z * half), psi) : new Vector4(a.x, a.y, 0.55f / Mathf.Max(0.3f, a.z * half), psi * 0.9f)); m.SetVector("_FieldK", new Vector4(outside ? b.z : a.z, 0f, 0f, 0f));
            bool eyes = shotName == "pelos olhos dela"; m.SetFloat("_Static", eyes ? Vision() : T > eyesAt ? Vision() * 0.45f : 0f); m.SetFloat("_Shut", Mathf.Clamp01((T - offAt) / 0.42f)); m.SetFloat("_Black", T > offAt + 0.42f ? 1f : 0f);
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
