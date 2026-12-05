using System;
using System.Collections;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>
    /// Escada marinheiro da torre da estação (Ato 6, 2026-12-03). Pedido: "para obter sinal, a Clear deve LITERALMENTE
    /// subir a torre e ficar lá em cima". "Subir a torre" no pé da escada prende a Clear na escada: W sobe, S desce
    /// (degrau a degrau, com o som do pé no metal); ela pode olhar em volta. No topo o alçapão já está aberto, ela passa
    /// e sai para a plataforma de grade (20 m) e o alçapão fecha atrás dela — <see cref="OnTop"/> fica true enquanto ela
    /// estiver lá em cima. "Descer" no alçapão faz o caminho inverso.
    /// </summary>
    public sealed class Act6TowerClimb : MonoBehaviour
    {
        [Tooltip("Pés da Clear no pé da escada, de frente para a torre.")]
        [SerializeField] private Transform bottom;
        [Tooltip("Pés da Clear no topo da escada (dentro do alçapão), mesma vertical do pé.")]
        [SerializeField] private Transform top;
        [Tooltip("Onde ela fica na plataforma depois de sair do alçapão.")]
        [SerializeField] private Transform exit;
        [Tooltip("Tampa do alçapão (pivô na dobradiça).")]
        [SerializeField] private Transform hatch;
        [SerializeField] private Act6Usable upUse;
        [SerializeField] private Act6Usable downUse;
        [SerializeField] private AudioClip[] rungClips;
        [SerializeField] private float climbSpeed = 1.05f;
        [SerializeField] private float rungSpacing = 0.3f;
        [Header("Lá em cima (2026-12-03): balanço, ventania e a cidade")]
        [Tooltip("Vento forte em loop; sobe com a altura e com as rajadas.")]
        [SerializeField] private AudioClip windLoop;
        [Tooltip("Rangido de metal da torre nas rajadas fortes.")]
        [SerializeField] private AudioClip creakClip;
        [Tooltip("Densidade da névoa lá em cima (a névoa é rasteira: acima dela a cidade aparece).")]
        [SerializeField] private float topFogDensity = 0.0009f;
        [SerializeField] private float swayRollDeg = 1.4f;

        public bool OnTop { get; private set; }
        public bool Climbing { get; private set; }
        /// <summary>Altura dos pés acima do pé da escada (0 no chão).</summary>
        public float Height { get; private set; }
        /// <summary>Demos: +1 sobe, −1 desce, 0 parado; NaN (padrão) = input do jogador.</summary>
        public float ScriptedInput { get; set; } = float.NaN;
        public Act6Usable DownUse => downUse;
        public Act6Usable UpUse => upUse;
        public event Action ReachedTop, ReachedBottom;

        private PlayerController pc;
        private AudioSource src;
        private Quaternion hatchClosed;
        private float hatchOpen, hatchTarget;
        private int clipIdx;
        private bool hinted;
        private Transform viewPivot; private Camera cam; private float farClip0;
        private AudioSource windSrc, creakSrc;
        private float fog0 = -1f, up01, nextJolt, joltStart = -99f;

        private void Awake()
        {
            src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0f;
            if (hatch != null) hatchClosed = hatch.localRotation;
            if (upUse != null) upUse.Used += _ => Begin(true);
            if (downUse != null) { downUse.Used += _ => Begin(false); downUse.Usable = false; }
            windSrc = gameObject.AddComponent<AudioSource>(); windSrc.playOnAwake = false; windSrc.spatialBlend = 0f; windSrc.loop = true; windSrc.clip = windLoop; windSrc.volume = 0f;
            creakSrc = gameObject.AddComponent<AudioSource>(); creakSrc.playOnAwake = false; creakSrc.spatialBlend = 0f;
        }

        /// <summary>Altura → efeitos (0 no chão, 1 lá em cima): balanço da câmera como no navio (pivô próprio entre o
        /// CameraHolder e a câmera — não briga com o pitch nem com os diretores), ventania, rangidos e a névoa abrindo.</summary>
        private void LateUpdate()
        {
            float target = (Climbing || OnTop) ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 19f, Height)) : 0f;
            up01 = Mathf.MoveTowards(up01, target, Time.deltaTime * 0.35f);
            if (up01 <= 0.0001f && viewPivot == null && (windSrc == null || !windSrc.isPlaying)) return;
            float t = Time.time;
            float gust = Mathf.Clamp01(Mathf.PerlinNoise(t * 0.23f, 3.1f) * 1.5f - 0.25f);
            // rajada forte de vez em quando: tranco + rangido
            if (up01 > 0.6f && t > nextJolt)
            {
                nextJolt = t + UnityEngine.Random.Range(7f, 13f); joltStart = t;
                if (creakClip != null) { creakSrc.pitch = UnityEngine.Random.Range(1.25f, 1.6f); creakSrc.PlayOneShot(creakClip, 0.4f * up01); }
            }
            float age = t - joltStart, jolt = age < 2.6f ? Mathf.Exp(-2.0f * age) * Mathf.Sin(8f * age) : 0f;
            // balanço: o vai-e-vem lento da estrutura + o tremor da rajada + o tranco
            float phase = t * (2f * Mathf.PI / 5.5f);
            float roll = swayRollDeg * Mathf.Sin(phase) + 0.9f * gust * Mathf.Sin(t * 10.5f) * 0.35f + 1.8f * jolt;
            float pitch = 0.45f * Mathf.Sin(phase * 0.7f + 0.8f) + 0.6f * jolt;
            EnsurePivot();
            if (viewPivot != null)
            {
                float gain = Act5.ShipMotion.CameraComfort == Act5.ShipMotion.Comfort.Normal ? 1f : Act5.ShipMotion.CameraComfort == Act5.ShipMotion.Comfort.Reduced ? 0.35f : 0f;
                viewPivot.localRotation = Quaternion.Euler(pitch * gain * up01, 0f, roll * gain * up01);
            }
            // ventania
            if (windSrc != null && windSrc.clip != null)
            {
                float v = up01 * (0.5f + 0.5f * gust) * 0.95f;
                windSrc.volume = v; windSrc.pitch = 0.92f + 0.16f * gust;
                if (v > 0.001f && !windSrc.isPlaying) windSrc.Play(); else if (v <= 0.001f && windSrc.isPlaying) windSrc.Stop();
            }
            // a névoa é rasteira: acima de ~10 m ela abre e as luzes da cidade aparecem lá longe
            if (fog0 < 0f) fog0 = RenderSettings.fogDensity;
            float view = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, up01));
            RenderSettings.fogDensity = Mathf.Lerp(fog0, topFogDensity, view);
            if (cam != null) cam.farClipPlane = view > 0.01f ? Mathf.Max(farClip0, 2000f) : farClip0;
        }

        private void EnsurePivot()
        {
            if (viewPivot != null || up01 <= 0.0001f) return;
            pc = pc != null ? pc : FindAnyObjectByType<PlayerController>();
            cam = pc != null ? pc.GetComponentInChildren<Camera>() : Camera.main;
            if (cam == null) return;
            farClip0 = cam.farClipPlane;
            viewPivot = new GameObject("TowerViewPivot").transform;
            viewPivot.SetParent(cam.transform.parent, false);
            cam.transform.SetParent(viewPivot, true);
        }

        private void OnDisable()
        {
            if (viewPivot != null) viewPivot.localRotation = Quaternion.identity;
            if (fog0 >= 0f) RenderSettings.fogDensity = fog0;
            if (cam != null && farClip0 > 0f) cam.farClipPlane = farClip0;
        }

        private void Update()
        {
            hatchOpen = Mathf.MoveTowards(hatchOpen, hatchTarget, Time.deltaTime * 1.4f);
            if (hatch != null) hatch.localRotation = hatchClosed * Quaternion.Euler(-105f * Mathf.SmoothStep(0f, 1f, hatchOpen), 0f, 0f);
        }

        private void Begin(bool up)
        {
            if (Climbing) return;
            pc = pc != null ? pc : FindAnyObjectByType<PlayerController>();
            if (pc == null || bottom == null || top == null) return;
            StartCoroutine(Climb(up));
        }

        private float ReadInput()
        {
            if (!float.IsNaN(ScriptedInput)) return Mathf.Clamp(ScriptedInput, -1f, 1f);
            float v = pc != null ? pc.RawMoveInput.y : 0f;
            return Mathf.Abs(v) < 0.2f ? 0f : Mathf.Sign(v);
        }

        private IEnumerator Climb(bool goingUp)
        {
            Climbing = true;
            if (upUse != null) upUse.Usable = false;
            if (downUse != null) downUse.Usable = false;
            var cc = pc.GetComponent<CharacterController>();
            pc.CanMove = false; pc.CanLookOverride = true;
            if (cc != null) cc.enabled = false;
            Transform body = pc.transform;
            float total = Mathf.Max(0.5f, top.position.y - bottom.position.y);
            if (goingUp) yield return Glide(body, bottom.position, bottom.rotation, 0.7f);
            else { hatchTarget = 1f; OnTop = false; yield return Glide(body, top.position, top.rotation, 0.9f); }
            Height = goingUp ? 0f : total;
            if (!hinted) { hinted = true; Act6Subtitles.Show("", "<size=75%>[W] subir    [S] descer</size>", 4f); }
            int lastRung = Mathf.FloorToInt(Height / rungSpacing);
            float sway = 0f;
            while (true)
            {
                float inp = ReadInput();
                // ritmo de degrau: acelera e desacelera a cada degrau (mão, pé), não desliza
                float phase = Mathf.Repeat(Height / rungSpacing, 1f);
                float pace = Mathf.Lerp(0.55f, 1.25f, Mathf.Sin(phase * Mathf.PI));
                Height = Mathf.Clamp(Height + inp * climbSpeed * pace * Time.deltaTime, 0f, total);
                if (inp != 0f) sway += Time.deltaTime * climbSpeed / rungSpacing * Mathf.PI;
                Vector3 p = Vector3.Lerp(bottom.position, top.position, Height / total);
                p += bottom.right * (Mathf.Sin(sway * 0.5f) * 0.035f);
                body.position = p;
                int rung = Mathf.FloorToInt(Height / rungSpacing);
                if (rung != lastRung) { lastRung = rung; Rung(); }
                // o alçapão: abre quando ela chega perto subindo; fecha quando ela já desceu um pouco
                if (goingUp && total - Height < 2.2f) hatchTarget = 1f;
                if (!goingUp && total - Height > 2.5f) hatchTarget = 0f;
                if (inp > 0f && Height >= total - 0.001f) break;
                if (inp < 0f && Height <= 0.001f) break;
                yield return null;
            }
            if (Height > total * 0.5f)
            {
                // passa pelo alçapão e pisa na grade; o alçapão fecha atrás dela
                Rung();
                yield return Glide(body, exit != null ? exit.position : top.position, exit != null ? exit.rotation : top.rotation, 1.0f);
                yield return LevelView(3f, 0.8f);   // saiu do alçapão: o olhar sobe para o horizonte
                hatchTarget = 0f; OnTop = true; Height = total;
                if (downUse != null) downUse.Usable = true;
                ReachedTop?.Invoke();
            }
            else
            {
                Rung();
                yield return Glide(body, bottom.position - bottom.forward * 0.7f, bottom.rotation, 0.6f);
                hatchTarget = 0f; OnTop = false; Height = 0f;
                if (upUse != null) upUse.Usable = true;
                ReachedBottom?.Invoke();
            }
            if (cc != null) cc.enabled = true;
            pc.CanLookOverride = false; pc.CanMove = true;
            Climbing = false;
        }

        private void Rung()
        {
            if (rungClips == null || rungClips.Length == 0) return;
            clipIdx = (clipIdx + 1 + UnityEngine.Random.Range(0, rungClips.Length - 1)) % rungClips.Length;
            var c = rungClips[clipIdx]; if (c == null) return;
            src.pitch = UnityEngine.Random.Range(1.05f, 1.2f);
            src.PlayOneShot(c, 0.5f);
        }

        /// <summary>Leva o pitch da câmera até <paramref name="pitch"/> (graus, + = para baixo), suave.</summary>
        private IEnumerator LevelView(float pitch, float seconds)
        {
            var head = pc.CameraHolder; if (head == null) yield break;
            float p0 = pc.Pitch;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float p = Mathf.Lerp(p0, pitch, Mathf.SmoothStep(0f, 1f, t / seconds));
                head.localRotation = Quaternion.Euler(p, 0f, 0f); pc.SyncCameraState(p, pc.StandEyeHeight);
                yield return null;
            }
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f); pc.SyncCameraState(pitch, pc.StandEyeHeight);
        }

        private static IEnumerator Glide(Transform body, Vector3 to, Quaternion rot, float seconds)
        {
            Vector3 from = body.position; Quaternion r0 = body.rotation;
            Vector3 f = rot * Vector3.forward; f.y = 0f;
            Quaternion r1 = f.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(f) : r0;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                body.position = Vector3.Lerp(from, to, k); body.rotation = Quaternion.Slerp(r0, r1, k);
                yield return null;
            }
            body.position = to; body.rotation = r1;
        }
    }
}
