using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace TheDelivery.Act7
{
    /// <summary>
    /// EFEITOS SENSORIAIS CINEMATOGRÁFICOS DE CONCUSSÃO, OFUSCAMENTO E DESPERTAR DO ATO 7:
    /// <list type="bullet">
    /// <item><b>Pós-processamento URP em runtime</b>: DepthOfField com onda dupla de foco instável + pulso de vertigem,
    /// Vignette pulsante no ritmo do coração, ChromaticAberration, LensDistortion e dessaturação.</item>
    /// <item><b>Pálpebras orgânicas com borda suave (feathered)</b>: simulam cílios/pálpebras fora de foco em vez de barras duras.</item>
    /// <item><b>Ofuscamento direcional de farol alto (Headlight Glare)</b>: lavagem quente assimétrica vinda da esquerda
    /// antes do choque lateral + flash curto translúcido de impacto que preserva visíveis os estilhaços e faíscas.</item>
    /// <item><b>Abafamento sonoro exponencial + Zumbido</b>: AudioLowPassFilter (420 Hz → 22 kHz) + tinnitus sem abafamento.</item>
    /// </list>
    /// </summary>
    public sealed class Act7ConcussionFX : MonoBehaviour
    {
        [Header("Pós-processamento URP (Concussão)")]
        [SerializeField] private Volume concussionVolume;
        [SerializeField] private float volumePriority = 20f;
        [SerializeField] private float peakGaussianStart = 0.30f;
        [SerializeField] private float peakGaussianEnd = 1.45f;
        [SerializeField] private float clearGaussianEnd = 42f;
        [SerializeField] private float peakVignette = 0.66f;
        [SerializeField] private float peakChromatic = 0.78f;
        [SerializeField] private float peakDistortion = -0.24f;
        [SerializeField] private float peakSaturation = -44f;
        [SerializeField] private float peakPostExposure = -0.78f;

        [Header("Oscilação de foco instável e pulso")]
        [SerializeField] private float focusWaveSpeed = 0.62f;
        [SerializeField] private float heartbeatHz = 0.95f;

        [Header("Áudio de concussão")]
        [SerializeField] private AudioClip tinnitusClip;
        [Range(0f, 1f)] [SerializeField] private float tinnitusMaxVolume = 0.42f;
        [SerializeField] private float minLowPassHz = 420f;
        [SerializeField] private float maxLowPassHz = 22000f;

        public float ConcussionLevel { get; private set; }
        public float MuffleLevel { get; private set; }
        public float LidsClosed { get; private set; }
        public float BlackoutAlpha { get; private set; }

        private VolumeProfile runtimeProfile;
        private DepthOfField dof;
        private Vignette vignette;
        private ChromaticAberration chromatic;
        private LensDistortion distortion;
        private ColorAdjustments colorAdj;

        private Canvas overlayCanvas;
        private Image blackoutImage;
        private Image flashImage;
        private RawImage leftGlareImage;
        private RectTransform upperLid;
        private RectTransform lowerLid;
        private Texture2D lidGradientTex;
        private Texture2D glareTex;

        private AudioLowPassFilter lowPass;
        private AudioSource tinnitusSource;
        private float tinnitusTarget;
        private float waveTime;
        private float vertigoPulse;
        private float glareLevel;
        private float shockChromatic;
        private float shockVignette;
        private float shockDistortion;

        private Coroutine rampRoutine;
        private Coroutine lidsRoutine;
        private Coroutine blackoutRoutine;
        private Coroutine flashRoutine;
        private Coroutine tinnitusRoutine;
        private Coroutine shockRoutine;

        private void Awake()
        {
            EnsureVolume();
            EnsureOverlay();
            EnsureTinnitusAudio();
            ApplyVisualState(0f);
            ApplyAudioMuffle(0f);
        }

        private void OnDisable()
        {
            RestoreCameraLowPass();
            if (tinnitusSource != null && tinnitusSource.isPlaying)
                tinnitusSource.Stop();
        }

        private void OnDestroy()
        {
            RestoreCameraLowPass();
            if (runtimeProfile != null) Destroy(runtimeProfile);
            if (lidGradientTex != null) Destroy(lidGradientTex);
            if (glareTex != null) Destroy(glareTex);
        }

        private void Update()
        {
            if (vertigoPulse > 0.001f)
                vertigoPulse = Mathf.MoveTowards(vertigoPulse, 0f, Time.deltaTime * 0.55f);

            if (ConcussionLevel <= 0.001f && vertigoPulse <= 0.001f && shockChromatic <= 0.001f && shockVignette <= 0.001f && Mathf.Abs(shockDistortion) <= 0.001f)
                return;

            waveTime += Time.deltaTime;
            ApplyVisualState(Mathf.Clamp01(ConcussionLevel + vertigoPulse * 0.35f));
        }

        // ------------------------------------------------------------------ API Pública

        public void SetConcussionLevel(float visual01, float muffle01 = -1f)
        {
            StopTracked(ref rampRoutine);
            ConcussionLevel = Mathf.Clamp01(visual01);
            MuffleLevel = muffle01 >= 0f ? Mathf.Clamp01(muffle01) : ConcussionLevel;
            ApplyVisualState(ConcussionLevel);
            ApplyAudioMuffle(MuffleLevel);
        }

        public void SetMuffleLevel(float muffle01)
        {
            MuffleLevel = Mathf.Clamp01(muffle01);
            ApplyAudioMuffle(MuffleLevel);
        }

        /// <summary>Garante o filtro passa-baixa pronto na câmera principal para abafar o áudio 3D do mundo na concussão.</summary>
        public void CollectWorldMuffleSources()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            if (lowPass == null || lowPass.gameObject != cam.gameObject)
            {
                lowPass = cam.GetComponent<AudioLowPassFilter>();
                if (lowPass == null)
                    lowPass = cam.gameObject.AddComponent<AudioLowPassFilter>();
            }
            if (MuffleLevel <= 0.002f)
            {
                lowPass.cutoffFrequency = maxLowPassHz;
                lowPass.lowpassResonanceQ = 1f;
                lowPass.enabled = false;
            }
        }

        /// <summary>Choque óptico instantâneo no impacto (aberração cromática, distorção de lente e aperto de vinheta).</summary>
        public void TriggerImpactOpticalShock(float peakChromaticBoost, float peakVignetteBoost, float peakDistortionBoost, float duration)
        {
            StopTracked(ref shockRoutine);
            shockRoutine = StartCoroutine(ImpactOpticalShockRoutine(peakChromaticBoost, peakVignetteBoost, peakDistortionBoost, duration));
        }

        /// <summary>Onda curta de tontura/vertigem (ex.: ao fazer força para apoiar o braço e se erguer do asfalto).</summary>
        public void PulseVertigo(float amount = 0.65f)
        {
            vertigoPulse = Mathf.Clamp01(Mathf.Max(vertigoPulse, amount));
        }

        /// <summary>Ofuscamento quente vindo da janela esquerda quando o farol alto do killer invade a cabine.</summary>
        public void SetHeadlightGlare(float amount01)
        {
            EnsureOverlay();
            glareLevel = Mathf.Clamp01(amount01);
            if (leftGlareImage == null) return;
            leftGlareImage.enabled = glareLevel > 0.005f;
            leftGlareImage.color = new Color(1f, 0.94f, 0.80f, glareLevel * 0.62f);
        }

        public Coroutine RampConcussion(float targetVisual, float duration, float targetMuffle = -1f)
        {
            StopTracked(ref rampRoutine);
            float endMuffle = targetMuffle >= 0f ? Mathf.Clamp01(targetMuffle) : Mathf.Clamp01(targetVisual);
            rampRoutine = StartCoroutine(RampRoutine(Mathf.Clamp01(targetVisual), endMuffle, duration));
            return rampRoutine;
        }

        public void SetLids(float closed01)
        {
            StopTracked(ref lidsRoutine);
            ApplyLids(closed01);
        }

        public Coroutine AnimateLids(float from, float to, float duration, bool heavyDrop)
        {
            StopTracked(ref lidsRoutine);
            lidsRoutine = StartCoroutine(AnimateLidsRoutine(from, to, duration, heavyDrop));
            return lidsRoutine;
        }

        public void SetBlackout(float alpha)
        {
            StopTracked(ref blackoutRoutine);
            ApplyBlackout(alpha);
        }

        public Coroutine FadeBlackout(float targetAlpha, float duration)
        {
            StopTracked(ref blackoutRoutine);
            blackoutRoutine = StartCoroutine(FadeBlackoutRoutine(Mathf.Clamp01(targetAlpha), duration));
            return blackoutRoutine;
        }

        /// <summary>Flash curto e translúcido no choque (preserva visíveis estilhaços e faíscas voando na cabine).</summary>
        public void TriggerImpactFlash(float peakAlpha = 0.52f, float holdSeconds = 0.025f, float fadeSeconds = 0.12f)
        {
            StopTracked(ref flashRoutine);
            flashRoutine = StartCoroutine(ImpactFlashRoutine(peakAlpha, holdSeconds, fadeSeconds));
        }

        public void SetTinnitus(float level01)
        {
            StopTracked(ref tinnitusRoutine);
            ApplyTinnitus(level01);
        }

        public Coroutine FadeTinnitus(float targetLevel01, float duration)
        {
            StopTracked(ref tinnitusRoutine);
            tinnitusRoutine = StartCoroutine(FadeTinnitusRoutine(Mathf.Clamp01(targetLevel01), duration));
            return tinnitusRoutine;
        }

        public void ResetAll()
        {
            StopTracked(ref rampRoutine);
            StopTracked(ref lidsRoutine);
            StopTracked(ref blackoutRoutine);
            StopTracked(ref flashRoutine);
            StopTracked(ref tinnitusRoutine);
            StopTracked(ref shockRoutine);
            ConcussionLevel = 0f;
            MuffleLevel = 0f;
            vertigoPulse = 0f;
            shockChromatic = 0f;
            shockVignette = 0f;
            shockDistortion = 0f;
            waveTime = 0f;
            SetHeadlightGlare(0f);
            ApplyVisualState(0f);
            ApplyAudioMuffle(0f);
            ApplyLids(0f);
            ApplyBlackout(0f);
            ApplyTinnitus(0f);
            if (flashImage != null)
            {
                flashImage.color = new Color(1f, 0.94f, 0.80f, 0f);
                flashImage.enabled = false;
            }
        }

        public void ApplyEditorPreview(float concussion01)
        {
            EnsureVolume();
            ConcussionLevel = Mathf.Clamp01(concussion01);
            waveTime = 0.7f;
            ApplyVisualState(ConcussionLevel);
        }

        // ------------------------------------------------------------------ Coroutines

        private IEnumerator RampRoutine(float targetVisual, float targetMuffle, float duration)
        {
            float startVisual = ConcussionLevel;
            float startMuffle = MuffleLevel;
            float dur = Mathf.Max(0.001f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                ConcussionLevel = Mathf.Lerp(startVisual, targetVisual, u);
                MuffleLevel = Mathf.Lerp(startMuffle, targetMuffle, u);
                ApplyVisualState(Mathf.Clamp01(ConcussionLevel + vertigoPulse * 0.35f));
                ApplyAudioMuffle(MuffleLevel);
                yield return null;
            }
            ConcussionLevel = targetVisual;
            MuffleLevel = targetMuffle;
            ApplyVisualState(ConcussionLevel);
            ApplyAudioMuffle(MuffleLevel);
            rampRoutine = null;
        }

        private IEnumerator AnimateLidsRoutine(float from, float to, float duration, bool heavyDrop)
        {
            float dur = Mathf.Max(0.001f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / dur);
                float k = heavyDrop ? 1f - (1f - u) * (1f - u) : Mathf.SmoothStep(0f, 1f, u);
                ApplyLids(Mathf.Lerp(from, to, k));
                yield return null;
            }
            ApplyLids(to);
            lidsRoutine = null;
        }

        private IEnumerator FadeBlackoutRoutine(float to, float duration)
        {
            float from = BlackoutAlpha;
            float dur = Mathf.Max(0.001f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                ApplyBlackout(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur))));
                yield return null;
            }
            ApplyBlackout(to);
            blackoutRoutine = null;
        }

        private IEnumerator ImpactFlashRoutine(float peakAlpha, float holdSeconds, float fadeSeconds)
        {
            EnsureOverlay();
            if (flashImage == null) yield break;
            Color warmFlash = new Color(1f, 0.94f, 0.80f, Mathf.Clamp01(peakAlpha));
            flashImage.enabled = true;
            flashImage.color = warmFlash;
            if (holdSeconds > 0f)
                yield return new WaitForSecondsRealtime(holdSeconds);
            float dur = Mathf.Max(0.01f, fadeSeconds);
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float a = Mathf.Lerp(peakAlpha, 0f, Mathf.Clamp01(t / dur));
                flashImage.color = new Color(warmFlash.r, warmFlash.g, warmFlash.b, a);
                yield return null;
            }
            flashImage.color = new Color(warmFlash.r, warmFlash.g, warmFlash.b, 0f);
            flashImage.enabled = false;
            flashRoutine = null;
        }

        private IEnumerator ImpactOpticalShockRoutine(float peakChromaticBoost, float peakVignetteBoost, float peakDistortionBoost, float duration)
        {
            float dur = Mathf.Max(0.05f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / dur);
                float k = Mathf.Pow(1f - u, 1.85f);
                shockChromatic = peakChromaticBoost * k;
                shockVignette = peakVignetteBoost * k;
                shockDistortion = peakDistortionBoost * k;
                ApplyVisualState(Mathf.Clamp01(ConcussionLevel + vertigoPulse * 0.35f));
                yield return null;
            }
            shockChromatic = 0f;
            shockVignette = 0f;
            shockDistortion = 0f;
            ApplyVisualState(Mathf.Clamp01(ConcussionLevel + vertigoPulse * 0.35f));
            shockRoutine = null;
        }

        private IEnumerator FadeTinnitusRoutine(float target, float duration)
        {
            float from = tinnitusTarget;
            float dur = Mathf.Max(0.001f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                ApplyTinnitus(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur))));
                yield return null;
            }
            ApplyTinnitus(target);
            tinnitusRoutine = null;
        }

        // ------------------------------------------------------------------ Internos

        private void EnsureVolume()
        {
            if (concussionVolume == null)
            {
                var go = new GameObject("Act7ConcussionVolume");
                go.transform.SetParent(transform, false);
                concussionVolume = go.AddComponent<Volume>();
            }
            concussionVolume.isGlobal = true;
            concussionVolume.priority = volumePriority;

            if (runtimeProfile == null)
            {
                runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                runtimeProfile.name = "Act7ConcussionProfile (Runtime)";

                dof = runtimeProfile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                dof.gaussianStart.Override(peakGaussianStart);
                dof.gaussianEnd.Override(clearGaussianEnd);
                dof.gaussianMaxRadius.Override(1.45f);

                vignette = runtimeProfile.Add<Vignette>(true);
                vignette.color.Override(Color.black);
                vignette.smoothness.Override(0.62f);
                vignette.intensity.Override(0f);

                chromatic = runtimeProfile.Add<ChromaticAberration>(true);
                chromatic.intensity.Override(0f);

                distortion = runtimeProfile.Add<LensDistortion>(true);
                distortion.intensity.Override(0f);
                distortion.scale.Override(1.03f);

                colorAdj = runtimeProfile.Add<ColorAdjustments>(true);
                colorAdj.saturation.Override(0f);
                colorAdj.postExposure.Override(0f);

                concussionVolume.profile = runtimeProfile;
            }
        }

        private void EnsureOverlay()
        {
            if (overlayCanvas != null)
                return;

            var go = new GameObject("Act7OverlayCanvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            overlayCanvas = go.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 29500;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            // Textura de gradiente suave para borda orgânica das pálpebras (sem corte duro de letterbox)
            lidGradientTex = BuildLidFeatherTexture();
            glareTex = BuildLeftGlareTexture();

            var glareGo = new GameObject("LeftHeadlightGlare", typeof(RectTransform), typeof(RawImage));
            glareGo.transform.SetParent(go.transform, false);
            leftGlareImage = glareGo.GetComponent<RawImage>();
            leftGlareImage.texture = glareTex;
            leftGlareImage.color = new Color(1f, 0.94f, 0.80f, 0f);
            leftGlareImage.raycastTarget = false;
            var grt = (RectTransform)glareGo.transform;
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = grt.offsetMax = Vector2.zero;
            leftGlareImage.enabled = false;

            upperLid = CreateFeatheredLid(go.transform, "UpperLid", isUpper: true);
            lowerLid = CreateFeatheredLid(go.transform, "LowerLid", isUpper: false);

            Image FullRect(string n, Color c)
            {
                var child = new GameObject(n, typeof(RectTransform), typeof(Image));
                child.transform.SetParent(go.transform, false);
                var img = child.GetComponent<Image>();
                img.color = c;
                img.raycastTarget = false;
                var rt = (RectTransform)child.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                img.enabled = false;
                return img;
            }

            flashImage = FullRect("ImpactFlash", new Color(1f, 0.94f, 0.80f, 0f));
            blackoutImage = FullRect("Blackout", new Color(0f, 0f, 0f, 0f));
        }

        private RectTransform CreateFeatheredLid(Transform parent, string n, bool isUpper)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<RawImage>();
            img.texture = lidGradientTex;
            img.color = Color.black;
            img.raycastTarget = false;
            // UpperLid: opaco no topo (v=1), suave na borda inferior (v=0). LowerLid: invertido.
            img.uvRect = isUpper ? new Rect(0f, 0f, 1f, 1f) : new Rect(0f, 1f, 1f, -1f);
            var rt = (RectTransform)go.transform;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.SetActive(false);
            return rt;
        }

        private static Texture2D BuildLidFeatherTexture()
        {
            const int H = 128;
            var tex = new Texture2D(2, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[2 * H];
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1); // 0 = borda do cílio (suave), 1 = base da pálpebra (preto sólido)
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.34f, v));
                byte ab = (byte)Mathf.RoundToInt(a * 255f);
                px[y * 2] = new Color32(0, 0, 0, ab);
                px[y * 2 + 1] = new Color32(0, 0, 0, ab);
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildLeftGlareTexture()
        {
            const int W = 128, H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H - 0.5f;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W; // 0 = borda esquerda (origem do farol), 1 = direita
                    float radial = Mathf.Sqrt((u * 1.15f) * (u * 1.15f) + (v * 1.35f) * (v * 1.35f));
                    float core = Mathf.Pow(Mathf.Clamp01(1f - radial), 2.1f);
                    float streak = Mathf.Pow(Mathf.Clamp01(1f - u * 0.95f), 1.6f) * Mathf.Exp(-v * v * 28f) * 0.55f;
                    float a = Mathf.Clamp01(core + streak);
                    px[y * W + x] = new Color32(255, 245, 215, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void EnsureTinnitusAudio()
        {
            if (tinnitusSource != null)
                return;
            var go = new GameObject("TinnitusAudio");
            go.transform.SetParent(transform, false);
            tinnitusSource = go.AddComponent<AudioSource>();
            tinnitusSource.playOnAwake = false;
            tinnitusSource.loop = true;
            tinnitusSource.spatialBlend = 0f;
            tinnitusSource.bypassListenerEffects = true;
            tinnitusSource.volume = 0f;
        }

        private void ApplyVisualState(float level)
        {
            if (concussionVolume == null || runtimeProfile == null)
                return;

            bool hasShock = shockChromatic > 0.001f || shockVignette > 0.001f || Mathf.Abs(shockDistortion) > 0.001f;
            bool active = level > 0.002f || hasShock;
            concussionVolume.enabled = active;
            if (!active)
            {
                concussionVolume.weight = 0f;
                return;
            }

            float focusWave = 0.5f + 0.35f * Mathf.Sin(waveTime * focusWaveSpeed * Mathf.PI * 2f)
                                   + 0.15f * Mathf.Sin(waveTime * focusWaveSpeed * 2.13f * Mathf.PI * 2f + 1.1f);
            float heartPulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(waveTime * heartbeatHz * Mathf.PI)), 6f);

            concussionVolume.weight = Mathf.Max(level, hasShock ? 1f : 0f);

            float unstableEnd = Mathf.Lerp(peakGaussianEnd, peakGaussianEnd + 4.8f, focusWave * (1f - level * 0.45f));
            dof.gaussianEnd.value = Mathf.Lerp(clearGaussianEnd, unstableEnd, Mathf.Pow(level, 0.72f));
            dof.gaussianStart.value = Mathf.Lerp(1.6f, peakGaussianStart, level);

            vignette.intensity.value = Mathf.Clamp01(peakVignette * level * (0.86f + 0.14f * heartPulse) + shockVignette);
            chromatic.intensity.value = Mathf.Clamp01(peakChromatic * level * (0.80f + 0.20f * focusWave) + shockChromatic);
            distortion.intensity.value = Mathf.Clamp(peakDistortion * level * (0.75f + 0.25f * Mathf.Sin(waveTime * 1.4f)) + shockDistortion, -0.65f, 0.65f);
            colorAdj.saturation.value = peakSaturation * level;
            colorAdj.postExposure.value = peakPostExposure * level;
        }

        private void ApplyAudioMuffle(float muffle)
        {
            if (muffle <= 0.002f)
            {
                RestoreCameraLowPass();
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            if (lowPass == null || lowPass.gameObject != cam.gameObject)
            {
                lowPass = cam.GetComponent<AudioLowPassFilter>();
                if (lowPass == null)
                    lowPass = cam.gameObject.AddComponent<AudioLowPassFilter>();
            }

            float logMin = Mathf.Log(Mathf.Max(80f, minLowPassHz));
            float logMax = Mathf.Log(Mathf.Max(minLowPassHz + 100f, maxLowPassHz));
            lowPass.enabled = true;
            // Q = 1.0 plano (sem pico ressonante!): evita o efeito "filtro de sintetizador" durante o abafamento da concussão
            lowPass.lowpassResonanceQ = 1.0f;
            lowPass.cutoffFrequency = Mathf.Exp(Mathf.Lerp(logMax, logMin, muffle));
        }

        private void RestoreCameraLowPass()
        {
            if (lowPass == null) return;
            lowPass.cutoffFrequency = maxLowPassHz;
            lowPass.lowpassResonanceQ = 1f;
            lowPass.enabled = false;
        }

        private void ApplyLids(float closed)
        {
            EnsureOverlay();
            LidsClosed = Mathf.Clamp01(closed);
            bool show = LidsClosed > 0.002f;
            upperLid.gameObject.SetActive(show);
            lowerLid.gameObject.SetActive(show);
            if (!show) return;

            // Extra overshoot quando fechado para compensar a borda suavizada e garantir 100% preto no closed = 1
            float half = Mathf.Lerp(0.08f, 0.72f, LidsClosed);
            upperLid.anchorMin = new Vector2(0f, Mathf.Clamp01(1f - half));
            upperLid.anchorMax = new Vector2(1f, 1f);
            lowerLid.anchorMin = new Vector2(0f, 0f);
            lowerLid.anchorMax = new Vector2(1f, Mathf.Clamp01(half));
        }

        private void ApplyBlackout(float alpha)
        {
            EnsureOverlay();
            BlackoutAlpha = Mathf.Clamp01(alpha);
            blackoutImage.enabled = BlackoutAlpha > 0.002f;
            blackoutImage.color = new Color(0f, 0f, 0f, BlackoutAlpha);
        }

        private void ApplyTinnitus(float level01)
        {
            EnsureTinnitusAudio();
            tinnitusTarget = Mathf.Clamp01(level01);
            if (tinnitusClip == null || tinnitusSource == null)
                return;

            if (tinnitusTarget <= 0.002f)
            {
                tinnitusSource.volume = 0f;
                if (tinnitusSource.isPlaying)
                    tinnitusSource.Stop();
                return;
            }

            if (tinnitusSource.clip != tinnitusClip)
                tinnitusSource.clip = tinnitusClip;
            tinnitusSource.volume = tinnitusTarget * tinnitusMaxVolume;
            if (!tinnitusSource.isPlaying)
                tinnitusSource.Play();
        }

        private void StopTracked(ref Coroutine routine)
        {
            if (routine == null) return;
            StopCoroutine(routine);
            routine = null;
        }
    }
}
