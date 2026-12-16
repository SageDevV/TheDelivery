using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// Enquadramento de cinema para o diálogo PRESENCIAL (2026-12-12/13). Vai na Main Camera (criado sob
    /// demanda por <see cref="For"/>) e só age enquanto há um foco: a cada LateUpdate mistura a pose "natural"
    /// da câmera (CameraHolder/cadeira/PlayerController continuam rodando por baixo, intocados) com o plano do
    /// rosto. Ao soltar, a mistura volta a 0 e a câmera devolve a pose local original — sem salto.
    ///
    /// O plano (rodada 2, "mais profissional"):
    /// <list type="bullet">
    /// <item><b>Lente longa</b>: a câmera recua o quanto o espaço deixa (até a posição da Clear) e fecha o FOV
    ///   para manter o rosto do mesmo tamanho — rosto sem distorção, fundo comprimido.</item>
    /// <item><b>Regra dos terços</b>: olhos na linha do terço superior, rosto deslocado para deixar espaço
    ///   do lado para onde o corpo dele está virado.</item>
    /// <item><b>Olhar</b>: o NPC vira cabeça/pescoço para a câmera (<see cref="DialogueGaze"/>) — olha nos olhos da Clear.</item>
    /// <item><b>Profundidade de campo</b> (URP Bokeh, foco no rosto), <b>barras de cinema</b> e uma
    ///   <b>luz de rosto</b> fraca (brilho nos olhos) — todas entram e saem junto com o close.</item>
    /// <item><b>Plano de reação</b>: quando a Clear fala (<see cref="SetListening"/>), CORTE seco para um plano mais
    ///   aberto e de outro ângulo (~22° para o lado); quando ele volta a falar, corte de volta ao close.</item>
    /// <item><b>Ângulo por intenção</b> (rodada 3): cada personagem tem um ângulo vertical — negativo = câmera baixa
    ///   (ameaça), positivo = alta (fragilidade), 0 = altura dos olhos (amigo).</item>
    /// <item><b>Aproximação</b>: durante a fala dele o plano fecha devagar; em fala pesada (com "...") fecha mais.</item>
    /// <item><b>Corte com piscar</b>: entrar e sair do close é um piscar rápido (preto ~0,1 s), não um deslize.</item>
    /// </list>
    /// Não usar em ligações nem em pensamentos — só conversa cara a cara.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class DialogueFaceCamera : MonoBehaviour
    {
        [Tooltip("Altura (m) do quadro no rosto no close: ~cabeça + começo dos ombros.")]
        [SerializeField] private float closeFrame = 0.50f;
        [Tooltip("Altura (m) do quadro no plano médio (quem gesticula muito: rosto + ombros + mãos).")]
        [SerializeField] private float mediumFrame = 0.95f;
        [Tooltip("Quanto o quadro abre no plano de reação (Clear falando).")]
        [SerializeField] private float listenWiden = 0.45f;
        [Tooltip("Giro (graus) do plano de reação em volta dele.")]
        [SerializeField] private float listenOrbit = 22f;
        [Tooltip("Entrar/sair do close com um piscar (corte) em vez do deslize.")]
        [SerializeField] private bool blinkCut = true;
        [Tooltip("Distância máxima da câmera ao rosto (lente longa).")]
        [SerializeField] private float maxDistance = 1.6f;
        [Tooltip("Distância mínima (espaço apertado).")]
        [SerializeField] private float minDistance = 0.75f;
        [Tooltip("Duração (s) da ida e da volta.")]
        [SerializeField] private float blendTime = 1.1f;
        [Tooltip("Altura de cada barra de cinema (fração da tela).")]
        [SerializeField] private float letterbox = 0.11f;
        [Tooltip("Intensidade da luz de rosto.")]
        [SerializeField] private float faceLightIntensity = 1.4f;

        private Camera cam;
        private Transform speaker;
        private Transform head;
        private Transform neck;
        private DialogueGaze gaze;
        private bool needsAim;
        private bool medium;
        private bool tiltAllowed = true;
        private float lift, faceStartY, shotDistance, sideSign, angle, push, pushRate;
        private bool listening;
        private Canvas blinkCanvas;
        private Image blinkImage;
        private Coroutine blinkRun;
        private Vector3 aimFwd, aimUp, aimNormal, faceSmooth;
        private float weight;      // 0 = pose do jogador, 1 = close (linear)
        private float target;
        private float baseFov;
        private Vector3 restLocalPos;
        private Quaternion restLocalRot;
        private bool captured;

        // efeitos
        private Volume volume;
        private DepthOfField dof;
        private Light faceLight;
        private RectTransform barTop, barBottom;
        private Canvas barCanvas;

        /// <summary>True enquanto a câmera não voltou totalmente ao jogador.</summary>
        public bool Busy => weight > 0f || target > 0f;

        /// <summary>Mistura atual do close (0..1, suavizada) — a legenda usa para descer para a barra.</summary>
        public float Weight => weight * weight * (3f - 2f * weight);

        /// <summary>Altura de cada barra de cinema, em fração da tela, com o close todo dentro.</summary>
        public float LetterboxFraction => letterbox;

        /// <summary>O controlador da câmera dada (criado na primeira chamada).</summary>
        /// <summary>O último controlador que fez um close (a legenda do Ato 6 usa para descer para a barra).</summary>
        public static DialogueFaceCamera Current { get; private set; }

        public static DialogueFaceCamera For(Camera camera)
        {
            if (camera == null) return null;
            var f = camera.GetComponent<DialogueFaceCamera>();
            return f != null ? f : camera.gameObject.AddComponent<DialogueFaceCamera>();
        }

        /// <summary>Começa a ir para o rosto de <paramref name="npc"/> (raiz do personagem).</summary>
        /// <param name="mediumShot">Plano médio (rosto + ombros + mãos) para quem gesticula muito.</param>
        /// <param name="allowTilt">false = câmera nunca desce abaixo da altura inicial do rosto.</param>
        /// <param name="shotAngle">Ângulo vertical (graus): negativo = de baixo (ameaça), positivo = de cima.</param>
        /// <param name="lookAtCamera">false = ele NÃO vira a cabeça para a câmera (o olhar dele é da cena).</param>
        public void Focus(Transform npc, bool mediumShot = false, bool allowTilt = true, float shotAngle = 0f, bool lookAtCamera = true)
        {
            Current = this;
            if (npc == null) return;
            if (cam == null) cam = GetComponent<Camera>();
            if (!captured)
            {
                restLocalPos = transform.localPosition;
                restLocalRot = transform.localRotation;
                baseFov = cam != null ? cam.fieldOfView : 60f;
                captured = true;
            }
            if (gaze != null && speaker != npc) gaze.Active = false;
            speaker = npc;
            medium = mediumShot;
            tiltAllowed = allowTilt;
            head = FindHead(npc, out neck);
            gaze = head != null && lookAtCamera ? DialogueGaze.For(npc, head, neck) : null;
            angle = shotAngle;
            if (gaze != null) { gaze.Target = transform; gaze.Active = true; }
            needsAim = true;
            lift = 0f;
            listening = false;
            push = 0f; pushRate = 0.012f;
            target = 1f;
            EnsureEffects();
            if (blinkCut) Blink(1f);
        }

        /// <summary>Volta suavemente para a câmera do jogador.</summary>
        public void Release()
        {
            if (target <= 0f) return;
            target = 0f;
            if (gaze != null) gaze.Active = false;
            if (blinkCut) Blink(0f);
        }

        /// <summary>
        /// A cada fala: <paramref name="clearIsSpeaking"/> = corte para o plano de reação (ou de volta ao close);
        /// <paramref name="heavy"/> = fala pesada, a aproximação fica mais rápida.
        /// </summary>
        public void SetListening(bool clearIsSpeaking, bool heavy = false)
        {
            if (clearIsSpeaking != listening) push = 0f;   // corte: o plano novo começa do enquadramento base
            listening = clearIsSpeaking;
            pushRate = heavy ? 0.045f : 0.012f;
        }

        // Corte com piscar: o preto cobre ~0,1 s, o plano troca por inteiro escondido, e abre de novo.
        private void Blink(float snapTo)
        {
            EnsureBlink();
            if (blinkRun != null) StopCoroutine(blinkRun);
            blinkRun = StartCoroutine(BlinkRun(snapTo));
        }

        private System.Collections.IEnumerator BlinkRun(float snapTo)
        {
            float a = blinkImage.color.a;
            blinkCanvas.enabled = true;
            for (; a < 1f; a += Time.unscaledDeltaTime / 0.09f) { SetBlink(a); yield return null; }
            SetBlink(1f);
            weight = snapTo;
            if (snapTo > 0f) needsAim = true;   // mira de novo já da pose final
            yield return null;
            yield return null;
            for (a = 1f; a > 0f; a -= Time.unscaledDeltaTime / 0.16f) { SetBlink(a); yield return null; }
            SetBlink(0f);
            blinkCanvas.enabled = false;
            blinkRun = null;
        }

        private void SetBlink(float a) => blinkImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));

        private void EnsureBlink()
        {
            if (blinkCanvas != null) return;
            var go = new GameObject("DialogueBlink");
            DontDestroyOnLoad(go);
            blinkCanvas = go.AddComponent<Canvas>();
            blinkCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            blinkCanvas.sortingOrder = 120;
            var ig = new GameObject("Preto", typeof(RectTransform));
            ig.transform.SetParent(go.transform, false);
            blinkImage = ig.AddComponent<Image>();
            blinkImage.raycastTarget = false;
            var rt = (RectTransform)ig.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            SetBlink(0f);
            blinkCanvas.enabled = false;
        }

        private void LateUpdate()
        {
            if (!captured) return;

            if (!blinkCut || blinkRun == null)
                weight = Mathf.MoveTowards(weight, target, Time.deltaTime / Mathf.Max(0.01f, blendTime));
            if (speaker == null) { weight = 0f; target = 0f; }

            if (weight <= 0f && target <= 0f)
            {
                transform.localPosition = restLocalPos;
                transform.localRotation = restLocalRot;
                if (cam != null) cam.fieldOfView = baseFov;
                ApplyEffects(0f, 1f, 50f);
                captured = false;
                speaker = null;
                return;
            }

            float s = Weight;
            push = Mathf.Min(0.22f, push + pushRate * Time.deltaTime);

            Transform parent = transform.parent;
            Vector3 natPos = parent != null ? parent.TransformPoint(restLocalPos) : restLocalPos;
            Quaternion natRot = parent != null ? parent.rotation * restLocalRot : restLocalRot;

            // A DIREÇÃO do plano é decidida uma vez, no início do close; depois só a posição da cabeça é
            // seguida, com suavização — quem gesticula não sacode nem vira a câmera.
            if (needsAim) Aim(natPos);

            Vector3 rawFace = FacePoint(aimUp) + aimFwd * 0.03f;
            faceSmooth = Vector3.Lerp(faceSmooth, rawFace, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
            Vector3 face = faceSmooth;

            // Lente longa: distância fixa do plano, e o FOV que dá o quadro desejado nessa distância.
            float frame = (medium ? mediumFrame : closeFrame) * (listening ? 1f + listenWiden : 1f) * (1f - push);
            float d = shotDistance;
            float fov = Mathf.Clamp(2f * Mathf.Atan(frame * 0.5f / d) * Mathf.Rad2Deg, 12f, 55f);

            float t = Time.time;
            Vector3 shotNormal = listening
                ? Quaternion.AngleAxis(-sideSign * listenOrbit, Vector3.up) * aimNormal : aimNormal;
            Vector3 shotPos = face + shotNormal * d
                              + Vector3.up * (Mathf.Sin(t * 0.9f) * 0.005f)
                              + Vector3.Cross(Vector3.up, aimFwd) * (Mathf.Sin(t * 0.6f + 1.3f) * 0.004f);

            // Algo entre a câmera e o rosto? Sobe o mínimo para ver por cima (suavizado).
            float needLift = 0.6f;
            for (int k = 0; k <= 6; k++)
                if (!Blocked(face, shotPos + Vector3.up * (0.1f * k))) { needLift = 0.1f * k; break; }
            lift = Mathf.Lerp(lift, needLift, 1f - Mathf.Exp(-4f * Time.deltaTime));
            shotPos += Vector3.up * lift;
            // Sem inclinação (quem está atrás de balcão/mesa e se debruça): câmera um pouco acima do rosto,
            // olhando de leve para baixo — o móvel some do quadro em vez de ocupar a metade de baixo.
            if (!tiltAllowed) shotPos.y = Mathf.Max(shotPos.y, faceStartY + (medium ? 0.3f : 0f));

            // Regra dos terços: olhos no terço superior; rosto deslocado para o lado oposto ao que o corpo aponta.
            Vector3 f = (face - shotPos).normalized;
            Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
            Vector3 u = Vector3.Cross(f, r);
            float aspect = cam != null ? cam.aspect : 16f / 9f;
            float H = 2f * d * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            Vector3 aimPoint = face - u * (H / 6f) + r * (sideSign * H * aspect * 0.09f);
            Quaternion shotRot = Quaternion.LookRotation(aimPoint - shotPos, Vector3.up);

            transform.SetPositionAndRotation(Vector3.Lerp(natPos, shotPos, s), Quaternion.Slerp(natRot, shotRot, s));
            if (cam != null) cam.fieldOfView = Mathf.Lerp(baseFov, fov, s);
            ApplyEffects(s, Vector3.Distance(transform.position, face), cam != null ? cam.fieldOfView : fov);
        }

        private void Aim(Vector3 natPos)
        {
            needsAim = false;
            Vector3 f = Vector3.ProjectOnPlane(speaker.forward, Vector3.up);
            Vector3 toCam = Vector3.ProjectOnPlane(natPos - speaker.position, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = toCam;
            f.Normalize();
            if (toCam.sqrMagnitude > 1e-4f && Vector3.Dot(f, toCam.normalized) < -0.2f) f = -f; // de costas: filma pelo lado dela
            aimFwd = f;
            // Cabeça BAIXA (pendendo para a frente, ex.: o estranho): câmera na normal do rosto, de baixo.
            aimUp = Vector3.up;
            if (tiltAllowed && head != null && neck != null)
            {
                Vector3 axis = head.position - neck.position;
                if (axis.sqrMagnitude > 1e-4f && Vector3.Dot(axis.normalized, f) > 0.45f)
                    aimUp = Vector3.Slerp(Vector3.up, axis.normalized, 0.85f);
            }
            aimNormal = Vector3.ProjectOnPlane(f, aimUp);
            if (aimNormal.sqrMagnitude < 1e-4f) aimNormal = f;
            aimNormal.Normalize();
            if (Mathf.Abs(angle) > 0.01f)
            {
                // ângulo por intenção: gira a câmera para cima/baixo em volta do rosto
                Vector3 tiltAxis = Vector3.Cross(Vector3.up, aimNormal);
                if (tiltAxis.sqrMagnitude > 1e-4f) aimNormal = Quaternion.AngleAxis(-angle, tiltAxis.normalized) * aimNormal;
            }
            faceSmooth = FacePoint(aimUp) + f * 0.03f;
            faceStartY = faceSmooth.y;

            // Lente longa: recua até perto de onde a Clear está (sem entrar nela).
            float room = Vector3.Dot(natPos - faceSmooth, aimNormal) - 0.2f;
            float max = medium ? maxDistance * 1.5f : maxDistance;
            shotDistance = Mathf.Clamp(room, minDistance, max);
            // Algo no caminho (portão, batente, móvel)? Aproxima a câmera até o rosto ficar livre — a lente
            // compensa o FOV, então o rosto fica do mesmo tamanho. Só se nem perto der é que sobe (lift).
            for (float dd = shotDistance; dd >= 0.5f; dd -= 0.1f)
                if (!Blocked(faceSmooth, faceSmooth + aimNormal * dd)) { shotDistance = dd; break; }

            // Lado do espaço de olhar: para onde o corpo dele aponta, visto da câmera.
            Vector3 camRight = Vector3.Cross(Vector3.up, -aimNormal).normalized;
            float side = Vector3.Dot(Vector3.ProjectOnPlane(speaker.forward, Vector3.up).normalized, camRight);
            sideSign = Mathf.Abs(side) < 0.12f ? 1f : Mathf.Sign(side);
        }

        // ------------------------------------------------------------------ efeitos

        private void EnsureEffects()
        {
            if (volume == null)
            {
                var go = new GameObject("DialogueCloseVolume");
                go.transform.SetParent(transform, false);
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 50f;
                volume.weight = 0f;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "DialogueClose (Runtime)";
                dof = profile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Bokeh);
                dof.focusDistance.Override(1.2f);
                dof.aperture.Override(2.0f);
                dof.focalLength.Override(55f);
                dof.bladeCount.Override(6);
                volume.sharedProfile = profile;
            }
            if (faceLight == null)
            {
                var lgo = new GameObject("DialogueFaceLight");
                lgo.transform.SetParent(transform, false);
                lgo.transform.localPosition = new Vector3(0.35f, 0.22f, 0f);
                faceLight = lgo.AddComponent<Light>();
                faceLight.type = LightType.Spot;
                faceLight.spotAngle = 38f;
                faceLight.innerSpotAngle = 18f;
                faceLight.color = new Color(1f, 0.94f, 0.86f);
                faceLight.shadows = LightShadows.None;
                faceLight.intensity = 0f;
                faceLight.enabled = false;
            }
            if (barCanvas == null)
            {
                var cgo = new GameObject("DialogueLetterbox");
                DontDestroyOnLoad(cgo);
                barCanvas = cgo.AddComponent<Canvas>();
                barCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                barCanvas.sortingOrder = -5; // abaixo da legenda e da HUD
                barTop = MakeBar(cgo.transform, true);
                barBottom = MakeBar(cgo.transform, false);
            }
        }

        private static RectTransform MakeBar(Transform parent, bool top)
        {
            var go = new GameObject(top ? "Cima" : "Baixo", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private void ApplyEffects(float s, float focus, float fov)
        {
            if (volume != null)
            {
                volume.weight = s;
                dof.focusDistance.value = Mathf.Max(0.3f, focus);
                dof.focalLength.value = Mathf.Clamp(12f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), 20f, 120f);
            }
            if (faceLight != null)
            {
                faceLight.enabled = s > 0.01f;
                faceLight.intensity = faceLightIntensity * s;
                faceLight.range = focus + 1.5f;
                if (speaker != null) faceLight.transform.LookAt(faceSmooth);
            }
            if (barTop != null)
            {
                float h = letterbox * s;
                barTop.anchorMin = new Vector2(0f, 1f - h);
                barTop.anchorMax = Vector2.one;
                barBottom.anchorMin = Vector2.zero;
                barBottom.anchorMax = new Vector2(1f, h);
                barCanvas.enabled = s > 0.001f;
            }
        }

        private void OnDestroy()
        {
            if (barCanvas != null) Destroy(barCanvas.gameObject);
            if (blinkCanvas != null) Destroy(blinkCanvas.gameObject);
            if (Current == this) Current = null;
        }

        // ------------------------------------------------------------------ apoio

        /// <summary>True se há geometria (fora do NPC e da própria Clear) entre o rosto e a câmera.</summary>
        private bool Blocked(Vector3 face, Vector3 camPos)
        {
            Vector3 dv = camPos - face;
            float len = dv.magnitude;
            if (len < 0.2f) return false;
            Transform me = transform.root;
            var hits = Physics.RaycastAll(face + dv / len * 0.12f, dv / len, len - 0.12f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
                if (!h.collider.transform.IsChildOf(speaker) && !h.collider.transform.IsChildOf(me)) return true;
            return false;
        }

        /// <summary>Altura dos olhos: osso da cabeça (humanoide ou por nome) um pouco acima do pivô.</summary>
        private Vector3 FacePoint(Vector3 up)
        {
            if (head != null) return head.position + up * 0.07f;
            var rr = speaker.GetComponentInChildren<Renderer>();
            return rr != null ? new Vector3(rr.bounds.center.x, rr.bounds.max.y - 0.12f, rr.bounds.center.z)
                              : speaker.position + Vector3.up * 1.2f;
        }

        private static Transform FindHead(Transform root, out Transform neck)
        {
            neck = null;
            foreach (var a in root.GetComponentsInChildren<Animator>(true))
                if (a.isHuman && a.avatar != null)
                {
                    var h = a.GetBoneTransform(HumanBodyBones.Head);
                    if (h != null)
                    {
                        neck = a.GetBoneTransform(HumanBodyBones.Neck);
                        if (neck == null) neck = h.parent;
                        return h;
                    }
                }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n.EndsWith("head") && !n.Contains("top") && !n.Contains("end")) { neck = t.parent; return t; }
            }
            return null;
        }
    }

    /// <summary>
    /// Olhar do NPC para a câmera durante o diálogo presencial: depois da animação (LateUpdate), gira pescoço
    /// (35%) e cabeça (o resto) na direção do alvo, limitado a 50°, entrando e saindo suave. Não mexe na
    /// animação em si — só soma a virada por cima, então o gesto continua o mesmo.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class DialogueGaze : MonoBehaviour
    {
        public Transform Target;
        public bool Active;
        private Transform head, neck;
        private Vector3 localFacing;
        private float w;
        private const float MaxAngle = 50f;

        public static DialogueGaze For(Transform npc, Transform head, Transform neck)
        {
            var g = npc.GetComponent<DialogueGaze>();
            if (g == null) g = npc.gameObject.AddComponent<DialogueGaze>();
            if (g.head != head)
            {
                g.head = head; g.neck = neck;
                // Eixo local da cabeça que aponta para a frente do personagem (os rigs variam: +Z, +Y...).
                Vector3 fwd = npc.forward;
                Vector3[] axes = { Vector3.forward, Vector3.back, Vector3.up, Vector3.down, Vector3.right, Vector3.left };
                float best = -2f;
                foreach (var ax in axes)
                {
                    float dot = Vector3.Dot(head.rotation * ax, fwd);
                    if (dot > best) { best = dot; g.localFacing = ax; }
                }
            }
            return g;
        }

        private void LateUpdate()
        {
            w = Mathf.MoveTowards(w, Active && Target != null ? 1f : 0f, Time.deltaTime / 0.8f);
            if (w <= 0f || head == null || Target == null) return;
            float sw = w * w * (3f - 2f * w);

            if (neck != null && neck != head)
                neck.rotation = Partial(0.35f * sw) * neck.rotation;
            head.rotation = Partial(sw) * head.rotation;
        }

        private Quaternion Partial(float amount)
        {
            Vector3 facing = head.rotation * localFacing;
            Vector3 want = Target.position - head.position;
            if (want.sqrMagnitude < 1e-4f) return Quaternion.identity;
            Quaternion delta = Quaternion.FromToRotation(facing, want.normalized);
            delta.ToAngleAxis(out float ang, out Vector3 axis);
            if (ang > 180f) ang -= 360f;
            ang = Mathf.Clamp(ang, -MaxAngle, MaxAngle) * amount;
            return Quaternion.AngleAxis(ang, axis);
        }
    }
}
