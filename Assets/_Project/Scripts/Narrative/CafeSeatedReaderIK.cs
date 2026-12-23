using System.Collections;
using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// O CORPO da Clear sentada lendo as anotações (2026-12-22, estudo do Ato 1). A Clear é vista em primeira pessoa:
    /// este é um modelo dela (avatar humanoide próprio, <c>ClearSeatedAvatar</c>) na pose sentada da Marina, com as
    /// mãos no colo (fora da vista; os braços nem são desenhados). Só para virar a página a direita sobe, passa por
    /// cima da borda da mesa e acompanha o canto da folha (<see cref="RightReach"/>, <see cref="RightHandFollow"/>).
    /// As mãos vão por <see cref="ArmIK"/> direto nos ossos (no LateUpdate), com os eixos de dedos e palma de cada
    /// mão medidos na malha pelo setup (o modelo da Clear não tem ossos de dedo).
    /// O pescoço é encaixado logo atrás e abaixo da câmera e a cabeça encolhida (a câmera fica nos olhos dela).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CafeSeatedReaderIK : MonoBehaviour
    {
        [Tooltip("Onde fica o pescoço em relação à câmera sentada: x direita, y cima, z frente (frente no plano).")]
        [SerializeField] private Vector3 neckFromCamera = new Vector3(0f, -0.16f, -0.13f);
        [Tooltip("A frente do assento (o ponto da câmera da cadeira): o corpo senta virado para ela, não para onde o olhar estava quando a leitura começou.")]
        [SerializeField] private Transform seatPoint;
        [Tooltip("Mão esquerda: ponto de apoio da palma (frente do alvo = para onde apontam os dedos).")]
        [SerializeField] private Transform leftPalm;
        [Tooltip("Mão direita: ponto de apoio da palma (na página da direita).")]
        [SerializeField] private Transform rightPalm;
        [Tooltip("Para onde o cotovelo dobra, a partir do OMBRO (x para fora, y para cima, z para a frente, no referencial do assento): aberto, abaixo, um pouco à frente — os antebraços deitam na mesa.")]
        [SerializeField] private Vector3 elbowHint = new Vector3(0.40f, -0.25f, 0.05f);
        [Tooltip("Quanto ela chega o corpo para a frente na cadeira ao ler (m): a cadeira fica longe da mesa e, sem isso, os braços iam esticados até o caderno.")]
        [SerializeField] private float scoot = 0.13f;
        [Tooltip("Respiração: inclinação extra (graus) para a frente e para trás, bem lenta.")]
        [SerializeField] private float breathDeg = 0.35f;
        [Tooltip("Quanto a mão direita anda devagar pela página (m) e a esquerda se acomoda.")]
        [SerializeField] private float handDrift = 0.012f;
        [Tooltip("Alcance máximo usado (fração do braço): acima disso a mão vem para trás, mais perto do corpo — braço esticado não é pose de quem lê.")]
        [SerializeField, Range(0.5f, 1f)] private float maxReach = 0.8f;
        [Tooltip("Pulso → meio da palma (m).")]
        [SerializeField] private float wristToPalm = 0.07f;
        [Tooltip("Altura do pulso sobre o ponto de apoio (m).")]
        [SerializeField] private float wristHeight = 0.025f;
        [Tooltip("Eixos de cada mão no referencial do osso (medidos na malha pelo CafeStudySetup).")]
        [SerializeField] private Vector3 leftFingersLocal = Vector3.up;
        [SerializeField] private Vector3 leftPalmLocal = Vector3.forward;
        [SerializeField] private Vector3 rightFingersLocal = Vector3.up;
        [SerializeField] private Vector3 rightPalmLocal = Vector3.forward;
        [Tooltip("Quanto do giro do pulso passa para o antebraço (0..1).")]
        [SerializeField, Range(0f, 1f)] private float forearmShare = 0.55f;
        [Tooltip("Inclinação do tronco sobre o caderno (graus); a câmera (os olhos) acompanha o pescoço.")]
        [SerializeField] private float leanDeg = 17f;
        [Tooltip("Quanto os dedos seguem a direção do antebraço (0..1): menos dobra de lado no pulso, a manga não estica.")]
        [SerializeField, Range(0f, 1f)] private float followForearm = 0.6f;
        [Tooltip("Quanto a palma fica no giro natural da pose (0 = toda para baixo, 1 = como a pose trouxe): menos torção no antebraço.")]
        [SerializeField, Range(0f, 1f)] private float keepNaturalRoll = 0.45f;
        [Tooltip("Plano de corte da câmera durante a leitura (m). O do jogador (0,3) cortava a manga rente aos olhos.")]
        [SerializeField] private float readingNearClip = 0.02f;
        [Tooltip("A borda da mesa à frente dela (no meio, na altura do tampo): as mãos descansam no colo atrás dela e, para virar a página, a direita passa por cima.")]
        [SerializeField] private Transform tableEdge;
        [Tooltip("Quanto acima do tampo a mão passa ao vir do colo (m).")]
        [SerializeField] private float edgeClear = 0.09f;
        private Camera eye; private float eyeNear;
        /// <summary>Torção (graus) que a mão pediu ao antebraço no último quadro: esquerda, direita (diagnóstico).</summary>
        public Vector2 LastTwist { get; private set; }
        private Quaternion[] rest;
        private static Quaternion Rest(Transform t) => t != null ? t.localRotation : Quaternion.identity;

        private Animator animator;
        private Transform head;
        private Transform seatFrame;
        private Transform lUp, lLow, lHand, rUp, rLow, rHand;
        private float weight;
        private Transform cam, spine, chest, upperChest, neckBone;
        private Transform hips, lUpLeg, rUpLeg;
        private Vector3 camSeatPos;

        /// <summary>Durante a virada: a palma direita segue este ponto (o canto da folha); 0..1.</summary>
        public Transform RightHandFollow { get; set; }
        public float RightFollowWeight { get; set; }
        /// <summary>Pedido de 22/12: os braços não ficam na mesa. 0 = mão direita no colo (fora da vista, os braços nem
        /// são desenhados); 1 = no caderno. A mão sobe do colo, passa por cima da borda da mesa e desce na folha.</summary>
        public float RightReach { get; set; }
        private Renderer[] meshes;
        private Transform lLowLeg, rLowLeg;
        public bool Ready { get; private set; }
        /// <summary>0 = debruçada no caderno, 1 = levantou os olhos (para a Marina, para a rua): o tronco endireita um pouco. Suave.</summary>
        public float Upright { get; set; }
        private float upright, life;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.applyRootMotion = false;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            lUp = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); lLow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rUp = animator.GetBoneTransform(HumanBodyBones.RightUpperArm); rLow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm); rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine); chest = animator.GetBoneTransform(HumanBodyBones.Chest); upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips); lUpLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg); rUpLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            lLowLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg); rLowLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            meshes = GetComponentsInChildren<Renderer>(true);
            // a pose de bind do modelo (o objeto entra na cena nela): os braços partem dela, sem a torção do retarget
            rest = new[] { Rest(lUp), Rest(lLow), Rest(lHand), Rest(rUp), Rest(rLow), Rest(rHand) };
        }

        /// <summary>Liga o corpo: encaixa o pescoço atrás da câmera (no referencial do assento) e entra com as mãos.</summary>
        public void Begin(Transform cameraAtSeat)
        {
            gameObject.SetActive(true);
            RightReach = 0f; ShowArms(false);   // as mãos começam no colo: nada dos braços na tela
            Ready = false;
            StartCoroutine(BeginRoutine(cameraAtSeat));
        }

        public void End()
        {
            StopAllCoroutines();
            if (cam != null) cam.position = camSeatPos;   // os olhos voltam para o assento
            if (eye != null) { eye.nearClipPlane = eyeNear; eye = null; }
            cam = null;
            Ready = false;
            weight = 0f;
            gameObject.SetActive(false);
        }

        private IEnumerator BeginRoutine(Transform cam)
        {
            // referencial do assento: a câmera com a frente no plano (ela ainda não baixou o olhar)
            this.cam = cam; camSeatPos = cam.position;
            Upright = 0f; upright = 0f;
            if (eye == null) { eye = cam.GetComponentInChildren<Camera>(); if (eye != null) eyeNear = eye.nearClipPlane; }
            if (eye != null) eye.nearClipPlane = Mathf.Min(eyeNear, readingNearClip);
            if (seatFrame == null) seatFrame = new GameObject("ReaderSeatFrame").transform;
            seatFrame.SetParent(transform.parent, false);
            Vector3 fwd = Vector3.ProjectOnPlane(seatPoint != null ? seatPoint.forward : cam.forward, Vector3.up).normalized;
            seatFrame.SetPositionAndRotation(cam.position, Quaternion.LookRotation(fwd, Vector3.up));
            transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            weight = 0f;
            yield return null;   // o Animator avalia a pose sentada uma vez
            yield return null;
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (neck != null)
                transform.position += seatFrame.TransformPoint(neckFromCamera) - neck.position;
            Ready = true;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime) { weight = Mathf.SmoothStep(0f, 1f, t / 0.8f); yield return null; }
            weight = 1f;
        }

        private void LateUpdate()
        {
            if (head != null) head.localScale = Vector3.one * 0.001f;   // a câmera fica nos olhos dela
            // os braços só aparecem quando a mão direita sai do colo (a virada de página)
            ShowArms(seatFrame != null && weight >= 0.999f && RightReach > 0.002f);
            if (seatFrame == null || weight <= 0f) return;
            // chega o corpo para a frente na cadeira e inclina o tronco sobre o caderno (da lombar ao peito);
            // a câmera vai junto com o pescoço. Ao levantar os olhos, endireita um pouco.
            Vector3 neck0 = neckBone != null ? neckBone.position : Vector3.zero;
            life += Time.deltaTime;
            upright = Mathf.Lerp(upright, Mathf.Clamp01(Upright), 1f - Mathf.Exp(-Time.deltaTime * 2.5f));
            if (hips != null) hips.position += seatFrame.forward * (scoot * weight * (1f - 0.25f * upright));
            float lean = (leanDeg * (1f - 0.4f * upright) + breathDeg * Mathf.Sin(life * 1.55f)) * weight;
            Vector3 axis = seatFrame.right;
            ArmIK.LeanSeated(hips, lUpLeg, rUpLeg, spine, chest, upperChest, axis, lean, 0.5f);
            if (cam != null && neckBone != null) cam.position = camSeatPos + (neckBone.position - neck0);
            // as mãos não ficam cravadas: a direita anda devagar pela página (acompanha a leitura), a esquerda se acomoda
            Vector3 dr = seatFrame.right * (handDrift * Mathf.Sin(life * 0.29f)) + seatFrame.forward * (handDrift * 0.8f * Mathf.Sin(life * 0.21f + 1.3f));
            Vector3 dl = seatFrame.right * (handDrift * 0.3f * Mathf.Sin(life * 0.17f + 2.1f)) + seatFrame.forward * (handDrift * 0.3f * Mathf.Sin(life * 0.13f));
            Place(lUp, lLow, lHand, leftPalm, null, 0f, -1f, leftFingersLocal, leftPalmLocal, 0, dl, 0f, lUpLeg, lLowLeg);
            Place(rUp, rLow, rHand, rightPalm, RightHandFollow, RightFollowWeight, 1f, rightFingersLocal, rightPalmLocal, 3, dr * Mathf.Clamp01(RightReach), Mathf.Clamp01(RightReach), rUpLeg, rLowLeg);
        }

        private void Place(Transform up, Transform low, Transform hand, Transform palm, Transform follow, float followWeight, float side,
                           Vector3 fingersLocal, Vector3 palmLocal, int restIndex, Vector3 drift, float reach, Transform upLeg, Transform lowLeg)
        {
            if (palm == null || hand == null || up == null || low == null) return;
            Quaternion aU = up.rotation, aL = low.rotation, aH = hand.rotation;   // a pose animada (para misturar pelo peso)
            up.localRotation = rest[restIndex]; low.localRotation = rest[restIndex + 1]; hand.localRotation = rest[restIndex + 2];
            Vector3 contact = palm.position + drift * (1f - followWeight);
            Vector3 fingers = Vector3.ProjectOnPlane(palm.forward, Vector3.up).normalized;
            if (follow != null && followWeight > 0f)
            {
                contact = Vector3.Lerp(contact, follow.position, followWeight);
                // os dedos apontam do ombro para a ponta (a frente da folha fica vertical no meio da virada)
                Vector3 toTip = Vector3.ProjectOnPlane(follow.position - up.position, Vector3.up);
                if (toTip.sqrMagnitude > 1e-6f) fingers = Vector3.Slerp(fingers, toTip.normalized, followWeight).normalized;
            }
            // a mão descansa no colo (na coxa, atrás da borda da mesa: fora da vista); para chegar ao caderno ela sobe,
            // passa por cima da borda e desce na folha
            if (reach < 1f && upLeg != null && lowLeg != null)
            {
                Vector3 lap = LapPoint(upLeg, lowLeg, side);
                Vector3 lapFingers = (seatFrame.forward - seatFrame.right * (side * 0.2f)).normalized;
                contact = ReachPath(lap, contact, reach);
                fingers = Vector3.Slerp(lapFingers, fingers, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.9f, reach))).normalized;
            }
            // dedos levemente para baixo (a palma encosta, o pulso fica um pouco acima)
            Vector3 f = (fingers - Vector3.up * 0.18f).normalized;
            Vector3 wrist = contact - f * wristToPalm + Vector3.up * wristHeight;
            {
                float armLen = Vector3.Distance(up.position, low.position) + Vector3.Distance(low.position, hand.position);
                Vector3 sw = wrist - up.position, hsw = Vector3.ProjectOnPlane(sw, Vector3.up);
                float lim = maxReach * armLen, want = Mathf.Sqrt(Mathf.Max(0f, lim * lim - sw.y * sw.y));
                if (sw.magnitude > lim && hsw.magnitude > want) wrist -= hsw.normalized * ((hsw.magnitude - want) * (1f - followWeight));
            }
            // o cotovelo dobra a partir do ombro: aberto e abaixo (os antebraços deitam na mesa, perto da borda)
            Vector3 pole = up.position + seatFrame.right * (side * elbowHint.x) + Vector3.up * elbowHint.y + seatFrame.forward * elbowHint.z;
            // no colo o cotovelo fica para baixo e para trás, junto do corpo
            Vector3 lapPole = up.position + seatFrame.right * (side * 0.22f) - Vector3.up * 0.35f - seatFrame.forward * 0.12f;
            pole = Vector3.Lerp(lapPole, pole, Mathf.SmoothStep(0f, 1f, reach));
            ArmIK.Solve(up, low, hand, wrist, pole, 1f, alignHinge: false);
            // os dedos seguem em parte o antebraço (já posto pela IK): o pulso quase não dobra de lado
            Vector3 fa = Vector3.ProjectOnPlane(hand.position - low.position, Vector3.up).normalized;
            Vector3 f2 = (Vector3.Slerp(fingers, fa, followForearm) - Vector3.up * 0.18f).normalized;
            // a palma: para baixo, mas guardando parte do giro natural (o antebraço não tem ossos de torção)
            Vector3 natural = hand.rotation * palmLocal;
            Vector3 palmDir = Vector3.Slerp(Vector3.down, Vector3.ProjectOnPlane(natural, f2).normalized, keepNaturalRoll);
            if (Vector3.Dot(palmDir, Vector3.down) < 0.2f) palmDir = Vector3.Slerp(Vector3.down, palmDir, 0.5f);
            Quaternion handRot = ArmIK.HandRotation(f2, palmDir, fingersLocal, palmLocal);
            float tw = Vector3.SignedAngle(Vector3.ProjectOnPlane(natural, f2), Vector3.ProjectOnPlane(handRot * palmLocal, f2), f2);
            LastTwist = side < 0f ? new Vector2(tw, LastTwist.y) : new Vector2(LastTwist.x, tw);
            ArmIK.SetHand(low, hand, handRot, 1f, forearmShare);
            if (weight < 1f)
            {
                Quaternion iU = up.rotation, iL = low.rotation, iH = hand.rotation;
                up.rotation = Quaternion.Slerp(aU, iU, weight); low.rotation = Quaternion.Slerp(aL, iL, weight); hand.rotation = Quaternion.Slerp(aH, iH, weight);
            }
        }

        /// <summary>A mão no colo: em cima da coxa, atrás da borda da mesa (sem passar por baixo do tampo, fora da vista).</summary>
        private Vector3 LapPoint(Transform upLeg, Transform lowLeg, float side)
        {
            Vector3 hip = upLeg.position, knee = lowLeg.position, fwd = seatFrame.forward;
            float f = 0.45f, dh = Vector3.Dot(knee - hip, fwd);
            if (tableEdge != null && dh > 1e-3f) f = Mathf.Clamp((Vector3.Dot(tableEdge.position - hip, fwd) - 0.08f) / dh, 0.15f, 0.6f);
            return Vector3.Lerp(hip, knee, f) + Vector3.up * 0.075f + seatFrame.right * (side * 0.015f);
        }

        /// <summary>Do colo ao caderno (0..1): sobe na frente do corpo, passa por cima da borda da mesa e desce na folha.</summary>
        private Vector3 ReachPath(Vector3 lap, Vector3 desk, float s)
        {
            if (s <= 0f) return lap;
            if (s >= 1f) return desk;
            Vector3 fwd = seatFrame.forward;
            float top = (tableEdge != null ? tableEdge.position.y : desk.y) + edgeClear;
            float past = tableEdge != null ? Vector3.Dot(tableEdge.position - lap, fwd) + 0.05f : 0.15f;   // logo à frente da borda
            Vector3 p1 = new Vector3(lap.x, top + 0.04f, lap.z);
            Vector3 p2 = Vector3.Lerp(lap + fwd * past, desk, 0.25f); p2.y = top;
            float u = 1f - s;
            return u * u * u * lap + 3f * u * u * s * p1 + 3f * u * s * s * p2 + s * s * s * desk;
        }

        private bool armsShown = true;
        private void ShowArms(bool on)
        {
            if (meshes == null || armsShown == on) return;
            armsShown = on;
            foreach (var r in meshes) if (r != null) r.enabled = on;
        }

        private void OnDisable()
        {
            if (head != null) head.localScale = Vector3.one;
            if (eye != null) { eye.nearClipPlane = eyeNear; eye = null; }
        }
    }
}
