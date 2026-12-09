using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 (2026-12-08) — Cutscene do primeiro puzzle: quando a Clear corta o CIRC. 2 no quadro da oficina, a imagem
    /// corta para a camionete em chamas no cruzamento. A cabine estava vazia porque o Lenin tinha sido arremessado e
    /// estava caído no meio do fogo, do outro lado: ele se ergue das chamas (modelo novo, esquelético e carbonizado,
    /// soltando brasas), vem mancando na direção da câmera, que fecha no rosto, e a imagem volta para a Clear.
    /// Câmera própria (com AudioListener próprio para ouvir o fogo 3D), fades pelo Act7ConcussionFX.
    /// </summary>
    public sealed class Act7LeninEmergeCutscene : MonoBehaviour
    {
        [Header("Cena")]
        [SerializeField] private Camera cutsceneCamera;
        [SerializeField] private Transform lenin;               // cópia só da cutscene (inativa fora dela)
        [SerializeField] private Animator leninAnimator;
        [SerializeField] private Act7VehicleFireFX wreckFire;
        [SerializeField] private Act7ConcussionFX concussionFX;
        [Tooltip("Ponto aberto do asfalto para onde ele caminha ao sair do fogo (o lugar onde a Clear acordou).")]
        [SerializeField] private Vector3 walkTowards = new Vector3(2.05f, 0f, 7.65f);

        [Header("Brasas no corpo")]
        [SerializeField] private ParticleSystem[] bodyEmbers;
        [SerializeField] private Light bodyGlow;

        [Header("Áudio (reuso — nada sintetizado)")]
        [SerializeField] private AudioClip breathClip;
        [SerializeField] private AudioClip stingClip;
        [Range(0f, 1f)] [SerializeField] private float stingVolume = 0.62f;
        [Tooltip("Trilha sinistra (ElevenLabs) que entra quando ele começa a se levantar e cresce até o close.")]
        [SerializeField] private AudioClip riseScoreClip;
        [Range(0f, 1f)] [SerializeField] private float riseScoreVolume = 1f;
        [Tooltip("A mesma trilha invertida: cresce do silêncio até o pico no close (soma com a de cima, que entra forte e decai).")]
        [SerializeField] private AudioClip riseScoreSwellClip;
        [Range(0f, 1f)] [SerializeField] private float riseScoreSwellVolume = 1f;

        [Header("Levantar (Meshy text-to-motion: caído → se arrasta → agacha → em pé curvado)")]
        [SerializeField] private AnimationClip getUpClip;
        [Tooltip("Caminhada mancando (Meshy, no próprio esqueleto dele) — substitui a caminhada do AntagonistFSM na cutscene.")]
        [SerializeField] private AnimationClip limpWalkClip;

        [Header("Foley do levantar (ElevenLabs: ossos estalando, pele carbonizada rachando, brasas)")]
        [SerializeField] private AudioClip getUpFoleyClip;
        [Range(0f, 1f)] [SerializeField] private float getUpFoleyVolume = 1f;

        [Header("Tempo")]
        [SerializeField] private float riseSeconds = 2.6f;
        [SerializeField] private float walkSeconds = 4.2f;
        [SerializeField] private float holdSeconds = 2.0f;

        public bool HasPlayed { get; private set; }

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int ChasingId = Animator.StringToHash("IsChasing");

        private void Awake()
        {
            if (lenin != null) lenin.gameObject.SetActive(false);
            if (cutsceneCamera != null) cutsceneCamera.gameObject.SetActive(false);
        }

        public IEnumerator Play(Camera playerCamera, System.Action onRiseStart = null)
        {
            HasPlayed = true;
            if (wreckFire == null || lenin == null || cutsceneCamera == null) yield break;

            if (concussionFX != null) yield return concussionFX.FadeBlackout(1f, 0.45f);

            // geometria do plano: o fogo do motor, a direção de saída e a câmera baixa no asfalto
            Vector3 fire = wreckFire.transform.position; fire.y = Ground(fire);
            Vector3 dir = walkTowards - fire; dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 start = fire + dir * 2.2f; start.y = Ground(start);   // caído à frente da camionete, no clarão do fogo
            Vector3 end = fire + dir * 4.6f; end.y = Ground(end);
            Vector3 camA = fire + dir * 6.0f + side * 1.3f; camA.y = Ground(camA) + 0.55f;
            Vector3 camB = fire + dir * 6.6f + side * 0.45f; camB.y = Ground(camB) + 1.35f;

            if (!wreckFire.IsBurning) wreckFire.SetBurning(true, immediate: true, resetWheelSpin: false);

            AudioListener playerListener = playerCamera != null ? playerCamera.GetComponent<AudioListener>() : null;
            if (playerListener == null) playerListener = FindAnyObjectByType<AudioListener>();
            if (playerListener != null) playerListener.enabled = false;
            if (playerCamera != null) playerCamera.enabled = false;
            cutsceneCamera.gameObject.SetActive(true);
            var camListener = cutsceneCamera.GetComponent<AudioListener>();
            if (camListener != null) camListener.enabled = true;

            lenin.gameObject.SetActive(true);
            Quaternion face = Quaternion.LookRotation(dir, Vector3.up);
            // o clipe de levantar toca num PlayableGraph misturado ao AntagonistFSM, para emendar sem "pulo" na caminhada
            bool useClip = getUpClip != null && leninAnimator != null && leninAnimator.runtimeAnimatorController != null;
            PlayableGraph graph = default;
            AnimationMixerPlayable mix = default;
            AnimatorControllerPlayable ctrl = default;
            AnimationClipPlayable clipP = default, holdP = default, limpP = default;
            AnimationLayerMixerPlayable layers = default;
            if (leninAnimator != null) { leninAnimator.applyRootMotion = false; leninAnimator.Rebind(); }
            if (useClip)
            {
                graph = PlayableGraph.Create("LeninGetUp");
                graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                var output = AnimationPlayableOutput.Create(graph, "LeninGetUp", leninAnimator);
                mix = AnimationMixerPlayable.Create(graph, 2);
                clipP = AnimationClipPlayable.Create(graph, getUpClip);
                clipP.SetApplyFootIK(true);
                ctrl = AnimatorControllerPlayable.Create(graph, leninAnimator.runtimeAnimatorController);
                graph.Connect(clipP, 0, mix, 0);
                if (limpWalkClip != null)
                {
                    limpP = AnimationClipPlayable.Create(graph, limpWalkClip);
                    limpP.SetApplyFootIK(true);
                    limpP.Pause();   // só começa a andar quando a mistura começa
                    graph.Connect(limpP, 0, mix, 1);
                }
                else graph.Connect(ctrl, 0, mix, 1);
                mix.SetInputWeight(0, 1f); mix.SetInputWeight(1, 0f);
                // camada só do tronco/cabeça/braços com a pose final do levantar (curvado, cabeça tombada):
                // ele continua corcunda ao andar, em vez de "endireitar" de uma vez na caminhada padrão
                holdP = AnimationClipPlayable.Create(graph, getUpClip);
                holdP.SetTime(getUpClip.length - 0.02f); holdP.Pause();
                layers = AnimationLayerMixerPlayable.Create(graph, 2);
                graph.Connect(mix, 0, layers, 0);
                graph.Connect(holdP, 0, layers, 1);
                layers.SetInputWeight(0, 1f); layers.SetInputWeight(1, 0f);
                layers.SetLayerMaskFromAvatarMask(1, UpperBodyMask());
                output.SetSourcePlayable(layers);
                graph.Play();
            }
            void SetSpeed(float v)
            {
                if (useClip && ctrl.IsValid()) { ctrl.SetFloat(SpeedId, v); ctrl.SetBool(ChasingId, false); }
                else if (leninAnimator != null) { leninAnimator.SetFloat(SpeedId, v); leninAnimator.SetBool(ChasingId, false); }
            }
            SetSpeed(0f);
            float rise = useClip ? getUpClip.length : riseSeconds;
            const float blendIn = 1.6f;      // pose final do levantar → caminhada, já andando devagar
            const float hunch = 0.55f;       // quanto da corcunda fica no tronco durante a caminhada
            lenin.SetPositionAndRotation(useClip ? start : start + Vector3.down * 1.15f, face);
            foreach (var smr in lenin.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            if (bodyEmbers != null) foreach (var ps in bodyEmbers) if (ps != null) ps.Play(true);

            // fonte própria: o som segue o corpo sem arrastar o objeto da cutscene (pai do Lenin)
            var breathGo = new GameObject("LeninBreath"); breathGo.transform.SetParent(transform.parent, false);
            var breath = breathGo.AddComponent<AudioSource>();
            // trilha: 2D, começa junto com o primeiro movimento dele no chão
            // trilha: quem chama (Act7Director) assume e mantém até o fim do ato; sem callback, toca só aqui
            AudioSource score = null, swell = null;
            if (onRiseStart != null) onRiseStart();
            else
            {
                score = PlayScore(breathGo, riseScoreClip, riseScoreVolume);
                swell = PlayScore(breathGo, riseScoreSwellClip, riseScoreSwellVolume);
            }
            breath.clip = breathClip; breath.loop = true; breath.spatialBlend = 1f; breath.minDistance = 1.5f; breath.maxDistance = 20f;
            breath.volume = 0f;
            if (breathClip != null) breath.Play();
            // ossos estalando e pele rachando enquanto ele se ergue (quase 2D: é o plano dele, em close)
            if (getUpFoleyClip != null)
            {
                var foley = breathGo.AddComponent<AudioSource>();
                foley.clip = getUpFoleyClip; foley.loop = false; foley.spatialBlend = 0.35f; foley.volume = getUpFoleyVolume;
                foley.minDistance = 3f; foley.maxDistance = 25f; foley.playOnAwake = false;
                foley.Play();
            }

            PlaceCamera(camA, start + Vector3.up * 0.35f);
            if (concussionFX != null) concussionFX.FadeBlackout(0f, 0.8f);

            // 1) caído no meio do fogo, se arrasta e se levanta
            for (float t = 0f; t < rise; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / rise);
                if (useClip) SnapToGround(start.y);
                if (!useClip) lenin.position = Vector3.Lerp(start + Vector3.down * 1.15f, start, k);
                breath.transform.position = lenin.position + Vector3.up * Mathf.Lerp(0.4f, 1.6f, k);
                breath.volume = Mathf.Lerp(0.35f, 0.9f, k);
                Glow(t);
                // a câmera acompanha a cabeça dele subindo
                Vector3 look = Vector3.Lerp(lenin.position + Vector3.up * 0.35f, HeadPos() + Vector3.down * 0.25f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / rise * 1.2f)));
                PlaceCamera(camA, look);
                yield return null;
            }
            Vector3 lookS = HeadPos() + Vector3.down * 0.25f;
            // altura acumulada pelo encosta-no-chão do levantar: a caminhada PARTE dela e converge suave
            // (antes a caminhada voltava direto para "chão + 0" e ele dava um pulo para cima)
            float yOff = lenin.position.y - start.y;
            if (useClip)
            {
                // congela no último quadro (em pé, curvado) e liga a camada da corcunda — ainda sem mudar nada na tela
                clipP.SetTime(getUpClip.length - 0.02f); clipP.Pause();
                layers.SetInputWeight(1, hunch);
                if (limpP.IsValid()) { limpP.SetTime(0.0); limpP.Play(); }
            }

            // 2) sai do fogo mancando na direção da câmera
            for (float t = 0f; t < walkSeconds; t += Time.deltaTime)
            {
                float k = t / walkSeconds;
                // arranque: a velocidade sobe junto com a mistura (o corpo não "desliza" antes das pernas andarem)
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / blendIn));
                if (useClip) { mix.SetInputWeight(0, 1f - w); mix.SetInputWeight(1, w); }
                Vector3 p = Vector3.Lerp(start, end, EaseInPath(k, blendIn / walkSeconds)); p.y = Ground(p);
                if (useClip)
                {
                    float err = GroundError(p.y);   // pés da pose atual em relação ao chão
                    if (err < float.MaxValue) yOff += err * (1f - Mathf.Exp(-4f * Time.deltaTime));
                }
                else yOff = Mathf.Lerp(yOff, 0f, 1f - Mathf.Exp(-4f * Time.deltaTime));
                p.y += yOff;
                lenin.SetPositionAndRotation(p, face);
                SetSpeed(Mathf.Lerp(0.15f, 0.9f, w));
                if (limpP.IsValid()) limpP.SetSpeed(Mathf.Lerp(0.45f, 1f, w));
                breath.transform.position = p + Vector3.up * 1.6f;
                Glow(t + rise);
                float c = Mathf.SmoothStep(0f, 1f, k);
                // a câmera segue a cabeça com amortecimento (sem salto entre os planos)
                Vector3 target = Vector3.Lerp(HeadPos() + Vector3.down * 0.25f, p + Vector3.up * 1.5f, c * 0.5f);
                lookS = Vector3.Lerp(lookS, target, 1f - Mathf.Exp(-5f * Time.deltaTime));
                PlaceCamera(Vector3.Lerp(camA, camB, c), lookS);
                yield return null;
            }

            // 3) para e encara — a câmera fecha no rosto, susto
            SetSpeed(0f);
            if (limpP.IsValid()) limpP.SetSpeed(0.25f);   // para arrastando o pé, sem congelar seco
            Vector3 head = HeadPos();
            Vector3 camC = head + (camB - head).normalized * 1.25f;
            if (stingClip != null) AudioSource.PlayClipAtPoint(stingClip, camC, stingVolume);
            for (float t = 0f; t < holdSeconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.55f));
                head = HeadPos();
                PlaceCamera(Vector3.Lerp(camB, camC, k), Vector3.Lerp(lookS, head + Vector3.down * 0.05f, k));
                Glow(t + rise + walkSeconds);
                yield return null;
            }

            if (score != null) StartCoroutine(FadeOutAndStop(score, 0.9f));
            if (swell != null) StartCoroutine(FadeOutAndStop(swell, 0.9f));
            if (concussionFX != null) yield return concussionFX.FadeBlackout(1f, 0.25f);

            // volta para a Clear: ele some daqui (o Lenin de patrulha assume no Cortiço)
            breath.Stop(); Destroy(breathGo, 1.2f);   // espera a trilha terminar o fade
            if (graph.IsValid()) graph.Destroy();
            if (bodyEmbers != null) foreach (var ps in bodyEmbers) if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            lenin.gameObject.SetActive(false);
            cutsceneCamera.gameObject.SetActive(false);
            if (playerCamera != null) playerCamera.enabled = true;
            if (playerListener != null) playerListener.enabled = true;

            if (concussionFX != null) yield return concussionFX.FadeBlackout(0f, 0.7f);
        }

        private Vector3 HeadPos()
        {
            var h = leninAnimator != null && leninAnimator.isHuman ? leninAnimator.GetBoneTransform(HumanBodyBones.Head) : null;
            return h != null ? h.position + Vector3.up * 0.05f : lenin.position + Vector3.up * 1.6f;
        }

        static readonly HumanBodyBones[] LowBones = { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm };

        /// <summary>Quanto o corpo precisa subir (+) ou descer (−) para o osso mais baixo encostar no chão (MaxValue se não der para medir).</summary>
        private float GroundError(float groundY)
        {
            if (leninAnimator == null || !leninAnimator.isHuman) return float.MaxValue;
            float min = float.MaxValue;
            foreach (var b in LowBones) { var t = leninAnimator.GetBoneTransform(b); if (t != null) min = Mathf.Min(min, t.position.y); }
            return min == float.MaxValue ? float.MaxValue : (groundY + 0.07f) - min;
        }

        /// <summary>Clipe de levantar: o osso mais baixo (pose do quadro anterior) encosta no chão — ele não afunda nem flutua deitado.</summary>
        private void SnapToGround(float groundY)
        {
            if (leninAnimator == null || !leninAnimator.isHuman) return;
            float min = float.MaxValue;
            foreach (var b in LowBones) { var t = leninAnimator.GetBoneTransform(b); if (t != null) min = Mathf.Min(min, t.position.y); }
            if (min == float.MaxValue) return;
            Vector3 p = lenin.position; p.y += (groundY + 0.07f) - min; lenin.position = p;
        }

        private static AudioSource PlayScore(GameObject host, AudioClip clip, float volume)
        {
            if (clip == null) return null;
            var src = host.AddComponent<AudioSource>();
            src.clip = clip; src.loop = false; src.spatialBlend = 0f; src.volume = volume; src.playOnAwake = false;
            src.Play();
            return src;
        }

        private static IEnumerator FadeOutAndStop(AudioSource src, float seconds)
        {
            float v0 = src.volume;
            for (float t = 0f; t < seconds && src != null; t += Time.deltaTime) { src.volume = Mathf.Lerp(v0, 0f, t / seconds); yield return null; }
            if (src != null) src.Stop();
        }

        /// <summary>Progresso no caminho com a velocidade subindo de 0 ao valor de cruzeiro na fração a do tempo.</summary>
        private static float EaseInPath(float k, float a)
        {
            a = Mathf.Clamp(a, 0.01f, 0.95f);
            float total = 1f - a * 0.5f;
            return (k < a ? k * k / (2f * a) : k - a * 0.5f) / total;
        }

        private static AvatarMask UpperBodyMask()
        {
            var m = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) m.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            return m;
        }

        private void Glow(float t)
        {
            if (bodyGlow == null) return;
            bodyGlow.intensity = 1.9f + Mathf.PerlinNoise(t * 6.5f, 3.1f) * 1.5f;
            // a brasa acompanha o rosto (inclusive caído no chão), sempre do lado da câmera
            Vector3 h = HeadPos();
            Vector3 toCam = cutsceneCamera.transform.position - h; toCam.y = 0f;
            bodyGlow.transform.position = h + (toCam.sqrMagnitude > 1e-4f ? toCam.normalized : Vector3.forward) * 0.75f + Vector3.up * 0.1f;
        }

        private void PlaceCamera(Vector3 pos, Vector3 look)
        {
            cutsceneCamera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
        }

        private static float Ground(Vector3 p)
        {
            // o chão é o acerto MAIS BAIXO (o raio de cima pode bater na camionete capotada antes)
            var hits = Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits) if (h.point.y < best) best = h.point.y;
            return best < float.MaxValue ? best : p.y;
        }
    }
}
