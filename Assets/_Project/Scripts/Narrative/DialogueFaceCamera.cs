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
        // 2026-12-20: a luz de rosto só completa o que falta — rosto já bem iluminado pela cena (atendente sob a luz do balcão)
        // recebe pouco ou nada dela, para não estourar.
        private float faceFill = 1f;

        [Tooltip("Antes do corte, testa (renderizando pequeno) se algo cobre o rosto — inclusive objeto sem colisor — e procura outro ângulo/distância/altura.")]
        [SerializeField] private bool avoidOcclusion = true;
        /// <summary>Gravação do "antes" (Temp/DialogueOcclusionOff.flag no Editor): só mede e registra, não desvia.</summary>
        public static bool OcclusionBypass;
        /// <summary>Último resultado da escolha do plano (os filmes de validação registram).</summary>
        public static string LastShotReport { get; private set; } = "";

        private Vector3 listenNormal;
        private float baseLift;
        // o segundo Aim (o do piscar) reaproveita a escolha do primeiro
        private Transform aimedSpeaker;
        private Vector3 aimedFrom, cachedNormal, cachedListen;
        private float aimedAt = -10f, cachedDist, cachedLift, cachedSide, cachedListenDist, listenDistance = 1f;
        // sonda de visibilidade
        private Camera probe;
        private RenderTexture probeRT;
        private Texture2D probeTex;
        private Material probeMat;
        private const int PW = 160, PH = 90;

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
            Vector3 fp = head != null ? head.position + Vector3.up * 0.07f : npc.position + Vector3.up * 1.6f;
            faceFill = Mathf.Clamp(1f - TheDelivery.FX.NpcFaceLightCap.FaceExposure(fp, npc) / 2f, 0.25f, 1f);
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
            if (clearIsSpeaking != listening) { push = 0f; guardPull = 0f; }   // corte: o plano novo começa do enquadramento base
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
                HidePlayer(false);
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
            HidePlayer(true);
            if (needsAim) Aim(natPos);

            Vector3 rawFace = FacePoint(aimUp) + aimFwd * 0.03f;
            faceSmooth = Vector3.Lerp(faceSmooth, rawFace, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
            Vector3 face = faceSmooth;

            // Lente longa: distância fixa do plano, e o FOV que dá o quadro desejado nessa distância.
            float frame = (medium ? mediumFrame : closeFrame) * (listening ? 1f + listenWiden : 1f) * (1f - push);
            float d = listening ? listenDistance : shotDistance;
            float fov = Mathf.Clamp(2f * Mathf.Atan(frame * 0.5f / d) * Mathf.Rad2Deg, 12f, 55f);

            float t = Time.time;
            Vector3 shotNormal = listening ? listenNormal : aimNormal;
            Vector3 shotPos = face + shotNormal * d
                              + Vector3.up * (Mathf.Sin(t * 0.9f) * 0.005f)
                              + Vector3.Cross(Vector3.up, aimFwd) * (Mathf.Sin(t * 0.6f + 1.3f) * 0.004f);

            // Parede/batente entre o rosto e a câmera (o NPC se mexeu e a câmera, que segue o rosto, entrou na parede —
            // vizinho do Ato 3 na porta): aproxima NA HORA até ficar na frente do obstáculo e volta devagar quando
            // libera. A lente compensa (o rosto fica do mesmo tamanho). Só se nem a 45 cm der é que sobe (abaixo).
            if (!OcclusionBypass)
            {
                Vector3 toCam = shotPos + Vector3.up * baseLift - face;
                float len0 = toCam.magnitude;
                if (len0 > 0.5f)
                {
                    Vector3 dirC = toCam / len0;
                    float hitD = ObstacleDistance(face, dirC, len0);
                    float want = Mathf.Clamp(len0 - (hitD - 0.1f), 0f, len0 - 0.45f);
                    guardPull = want > guardPull ? want : Mathf.Lerp(guardPull, want, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
                    shotPos -= dirC * guardPull;
                    d = Mathf.Max(0.45f, d - guardPull);
                    fov = Mathf.Clamp(2f * Mathf.Atan(frame * 0.5f / d) * Mathf.Rad2Deg, 12f, 55f);
                }
            }

            // Algo entre a câmera e o rosto? Sobe o mínimo para ver por cima (suavizado).
            float needLift = 0.6f;
            for (int k = 0; k <= 6; k++)
                if (!Blocked(face, shotPos + Vector3.up * (0.1f * k))) { needLift = 0.1f * k; break; }
            needLift = Mathf.Max(needLift, baseLift);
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
            Watch();
        }

        // ------------------------------------------------------------------ vigia durante o plano (2026-12-20)
        // O plano é escolhido no corte, mas alguém pode passar na frente depois (pedestre, o par da conversa que se
        // mexe, a Clear). A cada 0,75 s o plano atual é medido de novo; coberto em duas medidas seguidas → novo corte
        // com piscar, que procura outro ângulo. No máximo um corte destes a cada 3 s.
        private float watchNext, lastRecut = -10f;
        private Vis closeVis = new Vis { face = 1f, all = 1f }, listenVis = new Vis { face = 1f, all = 1f };
        private int watchBad;

        private void Watch()
        {
            if (weight < 0.99f || target < 1f || blinkRun != null || speaker == null) { watchBad = 0; return; }
            float now = Time.unscaledTime;
            if (now < watchNext) return;
            watchNext = now + 0.75f;
            var rends = new System.Collections.Generic.List<Renderer>();
            foreach (var r in speaker.GetComponentsInChildren<Renderer>())
                if (r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)) rends.Add(r);
            if (rends.Count == 0 || !EnsureProbe()) return;
            float dNow = Mathf.Max(0.45f, (listening ? listenDistance : shotDistance) - guardPull);   // onde a câmera está de fato
            Vis v = Measure(faceSmooth, listening ? listenNormal : aimNormal, dNow, lift, listening, sideSign, rends);
            Vis b = listening ? listenVis : closeVis;      // como estava no corte
            bool bad = (v.face < b.face - 0.12f && v.face < 0.9f) || v.all < b.all - 0.2f || v.clutter > b.clutter + 0.15f;
            watchBad = bad ? watchBad + 1 : 0;
            if (watchBad < 2 && !(bad && v.face < 0.3f)) return;   // rosto sumido: corta já
            watchBad = 0;
            bool avoid = avoidOcclusion && !OcclusionBypass;
            string msg = $"{speaker.name}: coberto no meio do plano ({(listening ? "reação" : "close")}): {v} — na frente: {WhatCovers(faceSmooth)}";
            if (avoid && now - lastRecut >= 3f)
            {
                lastRecut = now;
                aimedSpeaker = null;          // nada de reaproveitar o plano guardado
                if (blinkCut) Blink(1f); else needsAim = true;
                msg += " → novo corte";
            }
            LastShotReport = msg;
            if (Application.isEditor) Debug.Log("[DialogueFaceCamera] " + msg);
        }

        // ------------------------------------------------------------------ nada da Clear no quadro (2026-12-21)
        // A câmera do close É a câmera do jogador, deslocada para a frente do NPC: o que estiver preso nela ou no
        // Player (item na mão, celular, arma, corpo em 1ª pessoa) vem junto e, com o balanço da mão ou um gesto, entrava
        // na frente da lente (vizinho do Ato 3). Durante o close tudo do Player fica só sombra: quem projeta sombra
        // passa a ShadowsOnly; quem não projeta (o corpo de 1ª pessoa, que tem uma cópia só de sombra) some.
        private readonly System.Collections.Generic.List<Renderer> hiddenPlayer = new System.Collections.Generic.List<Renderer>();
        private readonly System.Collections.Generic.List<ShadowCastingMode> hiddenModes = new System.Collections.Generic.List<ShadowCastingMode>();
        private Transform playerRoot;

        private void HidePlayer(bool hide)
        {
            if (!hide || OcclusionBypass)
            {
                for (int i = 0; i < hiddenPlayer.Count; i++)
                {
                    var r = hiddenPlayer[i];
                    if (r == null) continue;
                    if (hiddenModes[i] == ShadowCastingMode.Off) r.forceRenderingOff = false;
                    else r.shadowCastingMode = hiddenModes[i];
                }
                hiddenPlayer.Clear(); hiddenModes.Clear();
                return;
            }
            if (playerRoot == null)
            {
                var pc = GetComponentInParent<TheDelivery.Player.PlayerController>();
                playerRoot = pc != null ? pc.transform : transform;
            }
            foreach (var r in playerRoot.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;  // já fora / já só sombra
                hiddenPlayer.Add(r); hiddenModes.Add(r.shadowCastingMode);
                if (r.shadowCastingMode == ShadowCastingMode.Off) r.forceRenderingOff = true;
                else r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        /// <summary>Para o log: o que está no quadro mais perto que o rosto (até 4 nomes, com o pai).</summary>
        private string WhatCovers(Vector3 face)
        {
            Vector3 o = transform.position;
            float dist = Vector3.Distance(o, face) - 0.3f;
            var sb = new System.Text.StringBuilder();
            int n = 0;
            Transform me = speaker;
            var planes = cam != null ? GeometryUtility.CalculateFrustumPlanes(cam) : null;
            foreach (var r in FindObjectsByType<Renderer>())
            {
                if (!r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (me != null && r.transform.IsChildOf(me)) continue;
                var b = r.bounds;
                b.Expand(0.05f);
                bool inView = planes != null ? GeometryUtility.TestPlanesAABB(planes, b) : b.IntersectRay(new Ray(o, (face - o).normalized));
                if (inView && Vector3.Distance(b.ClosestPoint(o), o) < dist)
                {
                    if (b.size.magnitude > 30f) continue;    // chão/prédio inteiro: os limites cobrem tudo
                    sb.Append(n == 0 ? "" : ", ").Append(r.transform.parent != null ? r.transform.parent.name + "/" : "").Append(r.name);
                    if (++n >= 4) break;
                }
            }
            return n == 0 ? "?" : sb.ToString();
        }

        private float guardPull;

        /// <summary>Distância do rosto até a primeira coisa sólida na direção da câmera (frente OU verso das faces).</summary>
        private float ObstacleDistance(Vector3 face, Vector3 dir, float len)
        {
            const float start = 0.2f;
            if (len <= start) return len;
            Transform me = transform.root;
            bool prevBack = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            float best = len;
            try
            {
                foreach (var h in Physics.SphereCastAll(face + dir * start, 0.05f, dir, len - start, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (speaker != null && h.collider.transform.IsChildOf(speaker)) continue;
                    if (h.collider.transform.IsChildOf(me)) continue;
                    float dist = h.distance <= 0f ? start : start + h.distance;
                    if (dist < best) best = dist;
                }
            }
            finally { Physics.queriesHitBackfaces = prevBack; }
            return best;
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
            sideSign = SideFor(aimNormal);
            listenNormal = Quaternion.AngleAxis(-sideSign * listenOrbit, Vector3.up) * aimNormal;
            listenDistance = shotDistance;
            baseLift = 0f;
            guardPull = 0f;
            ChooseShot(natPos);
            lift = Mathf.Max(lift, baseLift);   // o corte já entra na altura escolhida, sem subir depois
        }

        private float SideFor(Vector3 normal)
        {
            Vector3 camRight = Vector3.Cross(Vector3.up, -normal).normalized;
            float side = Vector3.Dot(Vector3.ProjectOnPlane(speaker.forward, Vector3.up).normalized, camRight);
            return Mathf.Abs(side) < 0.12f ? 1f : Mathf.Sign(side);
        }

        // ------------------------------------------------------------------ nada na frente do rosto (2026-12-20)
        // O teste antigo era um raio só, contra colisores: objeto sem colisor (luminária, planta, máquina, prateleira) ou
        // que cobre só a beira do rosto passava. Agora cada plano candidato é renderizado pequeno (160×90, sem pós) duas
        // vezes, com o personagem pintado de magenta: sozinho (silhueta) e com a cena (o que sobra dele). A fração que
        // sobra — no rosto e no corpo enquadrado — decide. Só é testado o plano original; se algo cobre, procura
        // girando em volta dele, aproximando e subindo, e fica com o primeiro limpo (ou o melhor). Roda no preto do piscar.

        /// <summary>Resultado da sonda: quanto do rosto e do corpo enquadrado aparece, e quanto do quadro tem coisa entre a câmera e ele.</summary>
        private struct Vis
        {
            public float face, all, clutter;
            public override string ToString() => $"rosto {face:P0} corpo {all:P0} frente {clutter:P0}";
        }

        // limpo: rosto inteiro, corpo quase inteiro e quase nada entre a câmera e ele (cabeça de outro, pilastra, máquina)
        private static bool Good(Vis v) => v.face >= 0.98f && v.all >= 0.93f && v.clutter <= 0.06f;
        private static float Score(Vis v) => v.face * 0.55f + v.all * 0.25f + (1f - Mathf.Clamp01(v.clutter / 0.3f)) * 0.2f;

        private void ChooseShot(Vector3 natPos)
        {
            if (speaker == aimedSpeaker && Time.unscaledTime - aimedAt < 4f && (natPos - aimedFrom).sqrMagnitude < 0.04f)
            {
                aimNormal = cachedNormal; listenNormal = cachedListen; shotDistance = cachedDist; listenDistance = cachedListenDist; baseLift = cachedLift; sideSign = cachedSide;
                return;
            }
            aimedSpeaker = speaker; aimedFrom = natPos; aimedAt = Time.unscaledTime;
            var rends = new System.Collections.Generic.List<Renderer>();
            foreach (var r in speaker.GetComponentsInChildren<Renderer>())
                if (r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)) rends.Add(r);
            if (rends.Count > 0 && EnsureProbe())
            {
                Vector3 face = faceSmooth;
                Vis v0 = Measure(face, aimNormal, shotDistance, 0f, false, sideSign, rends);
                closeVis = v0;
                var sb = new System.Text.StringBuilder($"{speaker.name}: close original {v0}");
                bool avoid = avoidOcclusion && !OcclusionBypass;
                if (!Good(v0) && avoid)
                {
                    Vis bv = v0;
                    float best = Score(v0), byaw = 0f, bd = shotDistance, bl = 0f;
                    Vector3 bn = aimNormal;
                    int evals = 1;
                    // primeiro GIRA mantendo a lente longa; só depois aproxima (perto demais a lente abre e deforma o rosto)
                    float[] yaws = { 0f, 15f, -15f, 30f, -30f, 45f, -45f };
                    float[] lifts = { 0f, 0.2f };
                    bool done = false;
                    for (int k = 0; k < 3 && !done; k++)
                    {
                        float d = shotDistance - 0.25f * k;
                        if (k > 0 && d < 0.6f) break;
                        foreach (float yaw in yaws)
                        {
                            Vector3 n = Quaternion.AngleAxis(yaw, Vector3.up) * aimNormal;
                            foreach (float lv in lifts)
                            {
                                if (k == 0 && yaw == 0f && lv == 0f) continue;
                                Vector3 pos = face + n * d + Vector3.up * lv;
                                if (Blocked(face, pos) || InsideSomething(pos)) continue;
                                Vis v = Measure(face, n, d, lv, false, SideFor(n), rends);
                                evals++;
                                float sc = Score(v) - 0.04f * k;
                                if (sc > best + 0.01f) { best = sc; bv = v; bn = n; byaw = yaw; bd = d; bl = lv; }
                                if (Good(v) || evals >= 42) { done = true; break; }
                            }
                            if (done) break;
                        }
                    }
                    if (best > Score(v0) + 0.01f)
                    {
                        aimNormal = bn; shotDistance = bd; baseLift = bl; sideSign = SideFor(bn);
                        closeVis = bv;
                        sb.Append($" → desvio {byaw:+0;-0;0}° {bd:0.00} m +{bl:0.00} m: {bv}");
                    }
                    else sb.Append(" → nenhum plano melhor");
                    sb.Append($" ({evals} testes)");
                }

                // plano de reação (Clear falando): gira para o outro lado, ou menos, se algo cobrir; se nenhum giro
                // limpa, tenta mais perto
                float baseOrbit = -sideSign * listenOrbit;
                float[] orbits = { baseOrbit, -baseOrbit, baseOrbit * 0.5f, -baseOrbit * 0.5f, 0f };
                float lb = -1f; Vector3 ln = Quaternion.AngleAxis(baseOrbit, Vector3.up) * aimNormal; Vis lv0 = new Vis(); float lo = baseOrbit;
                float ld = shotDistance;
                bool lgood = false;
                for (int k = 0; k < 3 && !lgood; k++)
                {
                    float d = shotDistance - 0.25f * k;
                    if (k > 0 && (d < 0.6f || !avoid)) break;
                    for (int i = 0; i < orbits.Length; i++)
                    {
                        Vector3 n = Quaternion.AngleAxis(orbits[i], Vector3.up) * aimNormal;
                        Vector3 pos = face + n * d + Vector3.up * baseLift;
                        if ((i > 0 || k > 0) && (Blocked(face, pos) || InsideSomething(pos))) continue;
                        Vis v = Measure(face, n, d, baseLift, true, sideSign, rends);
                        float sc = Score(v) - 0.04f * k;
                        if (sc > lb + 0.01f) { lb = sc; ln = n; lv0 = v; lo = orbits[i]; ld = d; }
                        if (Good(v)) { lgood = true; break; }
                        if (!avoid) { lgood = true; break; }
                    }
                }
                listenNormal = ln;
                listenDistance = ld;
                listenVis = lv0;
                sb.Append($" | reação {lo:+0;-0;0}° {ld:0.00} m: {lv0}");
                LastShotReport = sb.ToString();
                if (Application.isEditor) Debug.Log("[DialogueFaceCamera] " + LastShotReport);
            }
            cachedNormal = aimNormal; cachedListen = listenNormal; cachedDist = shotDistance; cachedListenDist = listenDistance; cachedLift = baseLift; cachedSide = sideSign;
        }

        private bool InsideSomething(Vector3 p)
        {
            Transform me = transform.root;
            foreach (var c in Physics.OverlapSphere(p, 0.1f, ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(speaker) && !c.transform.IsChildOf(me)) return true;
            return false;
        }

        /// <summary>Mesmo enquadramento do LateUpdate (sem o balanço), para a sonda.</summary>
        private void ShotPose(Vector3 face, Vector3 normal, float d, float lv, bool listen, float side, out Vector3 pos, out Quaternion rot, out float fov)
        {
            float frame = (medium ? mediumFrame : closeFrame) * (listen ? 1f + listenWiden : 1f);
            fov = Mathf.Clamp(2f * Mathf.Atan(frame * 0.5f / d) * Mathf.Rad2Deg, 12f, 55f);
            pos = face + normal * d + Vector3.up * lv;
            if (!tiltAllowed) pos.y = Mathf.Max(pos.y, faceStartY + (medium ? 0.3f : 0f));
            Vector3 f = (face - pos).normalized;
            Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
            Vector3 u = Vector3.Cross(f, r);
            float aspect = cam != null ? cam.aspect : 16f / 9f;
            float H = 2f * d * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            Vector3 aimPoint = face - u * (H / 6f) + r * (side * H * aspect * 0.09f);
            rot = Quaternion.LookRotation(aimPoint - pos, Vector3.up);
        }

        private bool EnsureProbe()
        {
            if (probe != null) return probeMat != null;
            var go = new GameObject("DialogueOcclusionProbe");
            go.transform.SetParent(transform, false);
            probe = go.AddComponent<Camera>();
            probe.enabled = false;
            probe.clearFlags = CameraClearFlags.SolidColor;
            probe.backgroundColor = Color.black;
            probe.nearClipPlane = cam != null ? cam.nearClipPlane : 0.05f;
            probe.farClipPlane = 60f;
            probe.allowMSAA = false;
            probe.allowHDR = false;
            var pd = probe.GetUniversalAdditionalCameraData();
            pd.renderPostProcessing = false;
            pd.antialiasing = AntialiasingMode.None;
            pd.renderShadows = false;
            probeRT = new RenderTexture(PW, PH, 24, RenderTextureFormat.ARGB32);
            probe.targetTexture = probeRT;
            probeTex = new Texture2D(PW, PH, TextureFormat.RGB24, false);
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null)
            {
                probeMat = new Material(sh);
                probeMat.SetColor("_BaseColor", Color.magenta);
            }
            else if ((sh = Shader.Find("Hidden/Internal-Colored")) != null)
            {
                probeMat = new Material(sh);
                probeMat.SetColor("_Color", Color.magenta);
            }
            return probeMat != null;
        }

        private static int TempLayer()
        {
            for (int l = 31; l > 7; l--) if (string.IsNullOrEmpty(LayerMask.LayerToName(l))) return l;
            return 31;
        }

        /// <summary>
        /// Quanto do personagem aparece no plano: no rosto (círculo da cabeça) e no corpo enquadrado; e quanto do quadro
        /// tem alguma coisa ENTRE a câmera e ele (mais de 30 cm à frente dele: outra pessoa, pilastra, máquina, o corpo da Clear).
        /// </summary>
        private Vis Measure(Vector3 face, Vector3 normal, float d, float lv, bool listen, float side,
                            System.Collections.Generic.List<Renderer> rends)
        {
            ShotPose(face, normal, d, lv, listen, side, out Vector3 pos, out Quaternion rot, out float fov);
            probe.transform.SetPositionAndRotation(pos, rot);
            probe.fieldOfView = fov;
            probe.aspect = (float)PW / PH;
            float dist = Vector3.Distance(pos, face);
            int tmp = TempLayer();
            int sceneMask = cam != null ? cam.cullingMask : ~0;
            var layers = new int[rends.Count];
            var mats = new Material[rends.Count][];
            for (int i = 0; i < rends.Count; i++)
            {
                layers[i] = rends[i].gameObject.layer;
                mats[i] = rends[i].sharedMaterials;
                rends[i].gameObject.layer = tmp;
                var m = new Material[mats[i].Length];
                for (int k = 0; k < m.Length; k++) m[k] = probeMat;
                rends[i].sharedMaterials = m;
            }
            Color32[] solo, full, front;
            try
            {
                probe.farClipPlane = 60f;
                probe.cullingMask = 1 << tmp;
                solo = Grab(Color.black);
                probe.cullingMask = sceneMask | (1 << tmp);
                full = Grab(Color.black);
                probe.cullingMask = sceneMask & ~(1 << tmp);
                probe.farClipPlane = Mathf.Max(probe.nearClipPlane + 0.05f, dist - 0.3f);
                front = Grab(Color.green);
            }
            finally
            {
                probe.farClipPlane = 60f;
                for (int i = 0; i < rends.Count; i++)
                {
                    if (rends[i] == null) continue;
                    rends[i].gameObject.layer = layers[i];
                    rends[i].sharedMaterials = mats[i];
                }
            }
            Vector3 vp = probe.WorldToViewportPoint(face);
            float headPx = 0.12f / Mathf.Max(0.01f, 2f * dist * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) * PH;
            float cx = vp.x * PW, cy = vp.y * PH, r2 = headPx * headPx;
            int nAll = 0, okAll = 0, nFace = 0, okFace = 0, nFront = 0;
            for (int y = 0; y < PH; y++)
                for (int x = 0; x < PW; x++)
                {
                    int i = y * PW + x;
                    var g = front[i];
                    if (g.r > 8 || g.g < 247 || g.b > 8) nFront++;
                    var c = solo[i];
                    int lo = Mathf.Min(c.r, c.b);
                    if (lo < 60 || c.g > lo * 0.55f) continue;     // não é silhueta (magenta, mesmo com névoa por cima)
                    var o = full[i];
                    bool ok = Mathf.Abs(o.r - c.r) < 24 && Mathf.Abs(o.g - c.g) < 24 && Mathf.Abs(o.b - c.b) < 24;
                    nAll++; if (ok) okAll++;
                    float dx = x - cx, dy = y - cy;
                    if (vp.z > 0f && dx * dx + dy * dy <= r2) { nFace++; if (ok) okFace++; }
                }
            var v = new Vis();
            // sem silhueta medível (névoa densa, breu): não dá para julgar — conta como livre
            v.all = nAll >= 30 ? (float)okAll / nAll : 1f;
            v.face = nFace >= 6 ? (float)okFace / nFace : v.all;
            v.clutter = (float)nFront / (PW * PH);
            if (v.clutter > 0.9f) v.clutter = 0f;   // névoa de tela inteira pintou o fundo: medida não serve
            return v;
        }

        private Color32[] Grab(Color bg)
        {
            probe.backgroundColor = bg;
            var prev = RenderTexture.active;
            probe.Render();
            RenderTexture.active = probeRT;
            probeTex.ReadPixels(new Rect(0, 0, PW, PH), 0, 0);
            probeTex.Apply(false);
            RenderTexture.active = prev;
            return probeTex.GetPixels32();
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
                faceLight.GetUniversalAdditionalLightData().renderingLayers = 1u | TheDelivery.FX.NpcFaceLightCap.FaceLayer;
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
                faceLight.intensity = faceLightIntensity * s * faceFill;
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

        private void OnDisable() => HidePlayer(false);

        private void OnDestroy()
        {
            HidePlayer(false);
            if (probeRT != null) probeRT.Release();
            if (probeMat != null) Destroy(probeMat);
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
