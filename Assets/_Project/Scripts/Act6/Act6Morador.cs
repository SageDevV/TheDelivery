using System.Collections;
using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>
    /// O MORADOR da casa 7 (pedidos 2026-12-02, rodadas 3–5).
    ///   • VARRE o quintal em loop (clipe "Sweep" da Meshy). A vassoura é encaixada nas duas palmas a cada quadro e as mãos
    ///     ficam FECHADAS no cabo (blend shape "Punho" da malha — o rig da Meshy não tem dedos).
    ///   • <see cref="StowBroom"/> (a Clear chegou perto): para de varrer, ANDA até a mureta com a vassoura na mão, encosta
    ///     a vassoura (ela sai da mão e se apoia no muro), volta uns passos na direção dela e fica de frente, parado.
    ///     <see cref="ReadyToTalk"/> vira true — só então a conversa é liberada.
    ///   • CONVERSA (<see cref="BeginTalk"/>): pose neutra, parado, só vira o corpo para ela (sem gesto: a câmera fecha no rosto).
    ///   • <see cref="EndTalk"/>: volta até a vassoura, pega e volta a varrer.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class Act6Morador : MonoBehaviour
    {
        public Transform broom;            // origem na pegada (1,17 m acima da ponta da piaçava), cabo em +Y local
        public Transform broomRest;        // a vassoura encostada na mureta
        public Transform stowPoint;        // onde ele fica de pé para encostar a vassoura (olhando para a mureta)
        public Transform talkPoint;        // onde ele para para conversar (à vista, atrás do portãozinho)
        [Tooltip("Acompanha o morador no chão (ex.: o ponto de interação \"Falar com o morador\").")]
        public Transform carry;
        public Vector3 sweepA, sweepB;
        public float walkSpeed = 0.95f;
        [Tooltip("Distância da ponta da piaçava até a mão de cima, ao longo do cabo (m).")]
        public float topHandFromTip = 1.22f;

        private const float OriginFromTip = 1.17f;

        private Animator an;
        private enum Mode { Sweep, Stowing, Ready, Talk, Retrieving }
        private Mode mode = Mode.Sweep;
        private Transform faceTarget, lHand, rHand, lFore, rFore, head;
        private float holdW = 1f, fist = 100f, fistTarget = 100f, groundY;
        private bool hasSweepClip, hasWalkClip, humanoid, carryOneHand;
        private SkinnedMeshRenderer smr; private int fistIdx = -1;
        private Vector3 sweepHome;
        private Quaternion sweepHomeRot = Quaternion.identity;   // (2026-12-21) giro de origem: depois de conversar ele volta de frente como estava
        private Coroutine job;
        private bool hasFaceIdle;
        /// <summary>Parado diante da Clear: o mesmo idle do vizinho do Ato 4 (Breathing Idle), em vez do idle da Meshy.</summary>
        private void PlayFaceIdle(float fade) => Play(hasFaceIdle ? "FaceIdle" : "Idle", fade);

        public bool ReadyToTalk => mode == Mode.Ready || mode == Mode.Talk;
        public bool Busy => mode == Mode.Stowing || mode == Mode.Retrieving;
        /// <summary>Ponto do rosto (para a câmera fechar nele).</summary>
        public Vector3 FacePoint => head != null ? head.position + transform.forward * 0.08f + Vector3.up * 0.11f : transform.position + Vector3.up * 1.62f;

        private void Awake()
        {
            an = GetComponent<Animator>();
            humanoid = an.avatar != null && an.avatar.isHuman;
            hasSweepClip = HasClip("Sweep"); hasWalkClip = HasClip("Walk"); hasFaceIdle = an.runtimeAnimatorController != null && an.HasState(0, Animator.StringToHash("FaceIdle"));
            groundY = transform.position.y; sweepHome = transform.position; sweepHomeRot = transform.rotation;
            if (humanoid)
            {
                lHand = an.GetBoneTransform(HumanBodyBones.LeftHand); rHand = an.GetBoneTransform(HumanBodyBones.RightHand);
                lFore = an.GetBoneTransform(HumanBodyBones.LeftLowerArm); rFore = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
                head = an.GetBoneTransform(HumanBodyBones.Head);
            }
            smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null && smr.sharedMesh != null) fistIdx = smr.sharedMesh.GetBlendShapeIndex("Punho");
        }

        private bool HasClip(string s)
        {
            if (an.runtimeAnimatorController == null) return false;
            foreach (var c in an.runtimeAnimatorController.animationClips) if (c != null && c.name.ToLowerInvariant().Contains(s.ToLowerInvariant())) return true;
            return false;
        }

        private void OnEnable() { mode = Mode.Sweep; holdW = 1f; carryOneHand = false; Play(hasSweepClip ? "Sweep" : "Idle", 0f); }

        private void Play(string st, float fade) { if (an != null && an.isActiveAndEnabled) an.CrossFadeInFixedTime(st, fade); }

        // ------------------------------------------------------------------ roteiro
        /// <summary>A Clear chegou: ele para, leva a vassoura até a mureta e volta de frente para ela.</summary>
        public void StowBroom(Transform clear)
        {
            if (mode != Mode.Sweep) return;
            faceTarget = clear;
            if (job != null) StopCoroutine(job);
            job = StartCoroutine(StowRoutine());
        }

        public void BeginTalk(Transform target)
        {
            faceTarget = target;
            bool wasFacing = mode == Mode.Ready;
            if (mode == Mode.Sweep) { if (job != null) StopCoroutine(job); holdW = 0f; PlaceOnRest(); }
            mode = Mode.Talk;
            if (!wasFacing) PlayFaceIdle(0.4f);
        }

        /// <summary>(Compatibilidade) sem gesto: no diálogo ele fica em pose neutra.</summary>
        public void Gesture(float seconds) { }

        public void EndTalk()
        {
            if (job != null) StopCoroutine(job);
            job = StartCoroutine(RetrieveRoutine());
        }

        private IEnumerator StowRoutine()
        {
            mode = Mode.Stowing;
            Play("Idle", 0.35f);
            yield return new WaitForSeconds(0.5f);                          // percebe alguém, para
            carryOneHand = true;                                             // vassoura na mão direita, de pé
            if (stowPoint != null) yield return WalkTo(stowPoint.position);
            yield return TurnTo(stowPoint != null ? stowPoint.forward : transform.forward, 0.5f);
            // encosta: a vassoura sai da mão e vai se apoiar no muro
            Play("Idle", 0.2f);
            yield return Blend(1f, 0f, 0.7f, false);
            fistTarget = 30f;
            yield return new WaitForSeconds(0.25f);
            // vai até o portãozinho (à vista dela) e para de frente
            if (talkPoint != null) yield return WalkTo(talkPoint.position, false);
            else if (faceTarget != null)
            {
                Vector3 to = faceTarget.position - transform.position; to.y = 0f;
                float step = Mathf.Clamp(to.magnitude - 2.2f, 0f, 1.6f);
                if (step > 0.3f) yield return WalkTo(transform.position + to.normalized * step, false);
            }
            // (2026-12-03) parou de frente para ela: assume na hora o idle do vizinho (Ato 4), com fade curto, sem corte
            PlayFaceIdle(0.35f);
            mode = Mode.Ready;
        }

        private IEnumerator RetrieveRoutine()
        {
            mode = Mode.Retrieving;
            yield return new WaitForSeconds(0.8f);
            if (stowPoint != null) { yield return WalkTo(stowPoint.position); yield return TurnTo(stowPoint.forward, 0.4f); }
            fistTarget = 100f; carryOneHand = true;
            yield return Blend(0f, 1f, 0.6f, true);
            yield return WalkTo(sweepHome);
            if (!SettleBypass) yield return SettleHome(0.55f);   // (2026-12-21, pedido) termina exatamente no ponto e no giro de origem
            carryOneHand = false;
            Play(hasSweepClip ? "Sweep" : "Idle", 0.5f);
            mode = Mode.Sweep;
        }

        private IEnumerator WalkTo(Vector3 target, bool idleAtEnd = true)
        {
            target.y = transform.position.y;
            if ((target - transform.position).sqrMagnitude < 0.04f) yield break;
            Play(hasWalkClip ? "Walk" : "Idle", 0.25f);
            while (true)
            {
                Vector3 to = target - transform.position; to.y = 0f;
                float d = to.magnitude;
                if (d < 0.06f) break;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 6f);
                transform.position += to / d * Mathf.Min(d, walkSpeed * Time.deltaTime);
                yield return null;
            }
            if (idleAtEnd) Play("Idle", 0.3f);
        }

        /// <summary>Os últimos centímetros da caminhada e o giro de volta para a frente de origem, juntos.</summary>
        private IEnumerator SettleHome(float seconds)
        {
            Vector3 a = transform.position, b = new Vector3(sweepHome.x, transform.position.y, sweepHome.z);
            Quaternion ra = transform.rotation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                transform.position = Vector3.Lerp(a, b, k);
                transform.rotation = Quaternion.Slerp(ra, sweepHomeRot, k);
                yield return null;
            }
            transform.position = b; transform.rotation = sweepHomeRot;
        }

        /// <summary>Para os testes: o ponto e o giro de origem (onde ele varre).</summary>
        public Vector3 HomePosition => sweepHome;
        public Quaternion HomeRotation => sweepHomeRot;
        /// <summary>Testes: grava o "antes" (Temp/NpcReturnHomeOff.flag).</summary>
        public static bool SettleBypass;

        private IEnumerator TurnTo(Vector3 fwd, float seconds)
        {
            fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) yield break;
            Quaternion a = transform.rotation, b = Quaternion.LookRotation(fwd);
            for (float t = 0f; t < seconds; t += Time.deltaTime) { transform.rotation = Quaternion.Slerp(a, b, Mathf.SmoothStep(0f, 1f, t / seconds)); yield return null; }
            transform.rotation = b;
        }

        /// <summary>Anima holdW (1 = na mão, 0 = encostada).</summary>
        private IEnumerator Blend(float from, float to, float seconds, bool oneHand)
        {
            carryOneHand = oneHand || carryOneHand;
            for (float t = 0f; t < seconds; t += Time.deltaTime) { holdW = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)); yield return null; }
            holdW = to;
        }

        private void PlaceOnRest() { if (broom != null && broomRest != null) { broom.position = broomRest.position; broom.rotation = broomRest.rotation; } }

        private void Update()
        {
            // parado (pronto/conversando): vira devagar para a Clear
            if ((mode == Mode.Ready || mode == Mode.Talk) && faceTarget != null)
            {
                Vector3 to = faceTarget.position - transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 2.5f);
            }
            fist = Mathf.MoveTowards(fist, fistTarget, Time.deltaTime * 220f);
            if (smr != null && fistIdx >= 0) smr.SetBlendShapeWeight(fistIdx, fist);
        }

        /// <summary>Pronto/conversando: a cabeça (e um pouco o tronco) olha para o rosto da Clear.</summary>
        private float lookW;
        private void OnAnimatorIK(int layer)
        {
            if (!humanoid) return;
            bool want = (mode == Mode.Ready || mode == Mode.Talk) && faceTarget != null;
            lookW = Mathf.MoveTowards(lookW, want ? 1f : 0f, Time.deltaTime * 1.5f);
            an.SetLookAtWeight(lookW, 0.15f, 0.85f, 1f, 0.55f);
            if (faceTarget != null)
            {
                var cam = faceTarget.GetComponentInChildren<Camera>();
                an.SetLookAtPosition(cam != null ? cam.transform.position : faceTarget.position + Vector3.up * 1.6f);
            }
        }

        private static Vector3 Palm(Transform hand, Transform fore)
        {
            if (hand == null) return Vector3.zero;
            Vector3 d = fore != null ? (hand.position - fore.position).normalized : Vector3.zero;
            return hand.position + d * 0.07f;
        }

        private void LateUpdate()
        {
            if (carry != null) carry.position = new Vector3(transform.position.x, carry.position.y, transform.position.z);
            if (broom == null) return;
            if (holdW <= 0.001f) { PlaceOnRest(); return; }

            Vector3 handPos = broom.position; Quaternion handRot = broom.rotation;
            if (lHand != null && rHand != null)
            {
                Vector3 axis, top;
                if (carryOneHand)
                {
                    // levando: cabo de pé na mão direita, piaçava para baixo, um pouco inclinado para a frente
                    top = Palm(rHand, rFore);
                    axis = (Vector3.up * 0.95f + transform.forward * 0.18f).normalized;
                    Vector3 grip = top;   // a mão segura ~0,75 m acima da ponta
                    Vector3 tip = grip - axis * 0.75f;
                    if (tip.y < groundY + 0.03f) tip += axis * ((groundY + 0.03f - tip.y) / axis.y);
                    handPos = tip + axis * OriginFromTip;
                }
                else
                {
                    Vector3 pl = Palm(lHand, lFore), pr = Palm(rHand, rFore);
                    top = pl.y >= pr.y ? pl : pr; Vector3 low = pl.y >= pr.y ? pr : pl;
                    axis = top - low;
                    if (axis.sqrMagnitude < 0.0025f) axis = transform.up * 0.3f + transform.forward * 0.2f;
                    axis.Normalize();
                    if (axis.y < 0.25f) { axis.y = 0.25f; axis.Normalize(); }
                    Vector3 tip = top - axis * topHandFromTip;
                    float floor = groundY + 0.01f;
                    if (tip.y < floor) tip += axis * ((floor - tip.y) / axis.y);
                    handPos = tip + axis * OriginFromTip;
                }
                Vector3 side = Vector3.ProjectOnPlane(transform.forward, axis);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.ProjectOnPlane(transform.right, axis);
                handRot = Quaternion.LookRotation(side.normalized, axis);
            }
            if (broomRest != null && holdW < 0.999f)
            {
                broom.position = Vector3.Lerp(broomRest.position, handPos, holdW);
                broom.rotation = Quaternion.Slerp(broomRest.rotation, handRot, holdW);
            }
            else { broom.position = handPos; broom.rotation = handRot; }
        }
    }
}
