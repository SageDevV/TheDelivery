using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// A MARINA ESTUDANDO (2026-12-22, estudo do Ato 1): sentada, ela escreve no caderno dela. Por cima da pose
    /// sentada (o clipe Sitting), a mão direita — com a caneta entre o polegar e o indicador e os outros dedos
    /// fechados — escreve linha por linha na página da direita (letra cursiva: pequenos laços que andam para a
    /// direita, levanta entre as palavras, volta no fim da linha); a esquerda fica apoiada na página da esquerda e a
    /// cabeça olha a ponta da caneta. As mãos vão por <see cref="ArmIK"/> direto nos ossos (no LateUpdate), com a
    /// ponta da caneta como alvo exato; o olhar e a inclinação do tronco são o LookAt humanoide (IK Pass).
    /// <see cref="Weight"/> entra e sai suave; com 0 ela volta à pose sentada de sempre.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CafeWritingIK : MonoBehaviour
    {
        [Tooltip("O caderno dela (origem no centro da base). Quem escreve olha para -Z local (o alto da página); a direita dela é -X local.")]
        [SerializeField] private Transform notes;
        [Tooltip("A caneta (ponta na origem, corpo em +Y). Vira filha da mão direita ao começar.")]
        [SerializeField] private Transform pen;
        [Tooltip("Altura das páginas sobre a origem do caderno (m, já com a escala).")]
        [SerializeField] private float pageHeight = 0.0075f;
        [Tooltip("Região onde ela escreve, no referencial dela: x de/até (para a direita), z de/até (para a frente) (m).")]
        [SerializeField] private Vector4 writingArea = new Vector4(0.015f, 0.125f, 0.07f, -0.06f);
        [SerializeField] private float lineSpacing = 0.0105f;
        [Tooltip("Velocidade da escrita ao longo da linha (m/s).")]
        [SerializeField] private float writeSpeed = 0.018f;
        [Tooltip("Mão esquerda: meio da palma no referencial dela (x direita, z frente).")]
        [SerializeField] private Vector3 leftPalmOnNotes = new Vector3(-0.07f, 0f, -0.01f);
        [Tooltip("Cotovelos (no referencial do corpo dela: x para fora, y acima de 0,9 m, z frente).")]
        [SerializeField] private Vector3 elbowHint = new Vector3(0.34f, -0.05f, -0.12f);
        [Tooltip("Mão que escreve: quanto ela deita para o lado do dedinho (graus a partir da palma para baixo).")]
        [SerializeField] private float writingRoll = 55f;
        [Tooltip("Mão que escreve: dedos para a frente-esquerda e um pouco para baixo (x esquerda, y baixo, por 1 de frente).")]
        [SerializeField] private Vector2 writingFingers = new Vector2(0.75f, 0.35f);
        [Tooltip("Dedos fechados na caneta (graus por junta): indicador, médio, anelar, mínimo.")]
        [SerializeField] private Vector4 curl = new Vector4(22f, 48f, 56f, 60f);
        [Tooltip("Inclinação do tronco ao olhar a página (0..1).")]
        [SerializeField] private float bodyLean = 0.15f;
        [SerializeField, Range(0f, 1f)] private float forearmShare = 0.55f;
        [Tooltip("Inclinação do tronco sobre o caderno (graus, da lombar ao peito).")]
        [SerializeField] private float leanDeg = 28f;
        [Tooltip("Quanto da inclinação vem do quadril (0..1); o resto é da coluna.")]
        [SerializeField, Range(0f, 1f)] private float hipShare = 0.55f;
        [Tooltip("Quanto ela chega o quadril para a frente no assento ao escrever (m).")]
        [SerializeField] private float scoot = 0.08f;

        [Header("Pausas no estudo (gole de café, espreguiçar)")]
        [Tooltip("A xícara SEM o pires (a parte que ela levanta). Filha da xícara da mesa; volta para o mesmo lugar.")]
        [SerializeField] private Transform cupBody;
        [Tooltip("A alça e o centro da borda, no referencial da xícara (cupBody).")]
        [SerializeField] private Vector3 cupHandleLocal, cupRimCenterLocal;
        [SerializeField] private float cupRimRadius = 0.04f;
        [Tooltip("A boca a partir do osso da cabeça (m, no giro da cabeça, sem escala). Medida da malha no setup.")]
        [SerializeField] private Vector3 mouthOffset = new Vector3(0f, 0.02f, 0.1f);
        [SerializeField] private float sipTilt = 42f;

        private Animator animator;
        private Transform rUp, rLow, rHand, lUp, lLow, lHand;
        private Transform spine, chest, upperChest, neckBone;
        private Transform hips, lUpLeg, rUpLeg;
        private Vector3 rFingersLocal, rPalmLocal, lFingersLocal, lPalmLocal;
        private Transform[][] rFingers;
        private Vector3 tipInHand;          // ponta da caneta a partir do pulso, no giro da mão (sem escala)
        private bool penSeated, wantPen;    // penSeated: a caneta está NA MÃO
        private bool gripKnown;             // tipInHand/penRotInHand já medidos

        // --- a caneta na mesa (pedido de 22/12: ela não pode "voltar" para a mão sozinha). A caneta só anda presa à
        // mão: a mão a deita no papel e solta; para retomar, a mão vai até ela, fecha os dedos e só então a leva.
        // A mão deita a caneta como se faz: para na pose de escrever com a ponta no papel e abre os dedos; a caneta tomba
        // girando na ponta (a mão não pode tombar junto: o lado do dedinho já fica rente ao papel). Para pegar, a mão
        // volta à mesma pose sobre a ponta, fecha os dedos e a caneta sobe girando na ponta até a pegada.
        private const float PenRadius = 0.0048f, LayLift = 0.0015f, LayIn = 0.4f, FallTime = 0.24f, RiseTime = 0.2f;
        private Vector3 layTip;             // onde a ponta encosta no papel
        private bool wantLay, pickPending;
        private float u;                    // posição ao longo da linha
        private int line;
        private float lift;
        private float clock;

        /// <summary>0 = pose sentada normal; 1 = escrevendo.</summary>
        public float Weight { get; set; }
        /// <summary>A ponta da caneta encosta no papel agora (para o som da caneta).</summary>
        public bool PenDown => Weight > 0.9f && lift < 0.3f && act == Act.None;
        public Vector3 PenTip { get; private set; }
        /// <summary>A cabeça dela (para quem olha para ela).</summary>
        public Vector3 HeadPosition => head != null ? head.position : transform.position + Vector3.up * 1.2f;
        /// <summary>Está numa pausa (gole ou espreguiçar)?</summary>
        public bool Busy => act == Act.Sip || act == Act.Stretch;

        // --- pausas: tempo da ação e as poses guardadas (Pick = pegar a caneta da mesa antes de escrever)
        private enum Act { None, Sip, Stretch, Pick }
        private Act act;
        private float actT;
        private Transform head;
        private Vector3 penRestPos; private Quaternion penRestRot;     // a caneta deitada no caderno
        private Vector3 penLerpFromPos; private Quaternion penLerpFromRot;
        private bool penOnTable;
        private Transform cupParent; private Vector3 cupLocalPos; private Quaternion cupLocalRot; private Vector3 cupLocalScale;
        private bool cupInHand;
        private Vector3 grabWrist; private Quaternion grabRot;          // a mão na alça (no mundo)
        private Vector3 rimInHand;                                      // o ponto da borda que vai à boca, no giro da mão
        private Vector3 sipAxis;                                        // eixo do inclinar a xícara
        // pose de escrever (calculada todo quadro) e a da pausa, misturadas por fase
        private Vector3 wWrist, wLeftWrist; private Quaternion wRot, wLeftRot;

        /// <summary>Um gole de café (~7 s): deita a caneta, pega a xícara pela alça, bebe, devolve, pega a caneta, volta a escrever.</summary>
        public void PlaySip() { if (cupBody != null && act == Act.None && Weight > 0.5f) BeginAct(Act.Sip, 0f); }
        /// <summary>Espreguiça (~5 s): deita a caneta, braços para cima, tronco para trás, volta e pega a caneta.</summary>
        public void PlayStretch() { if (act == Act.None && Weight > 0.5f) BeginAct(Act.Stretch, 0f); }
        /// <summary>Para a fase <paramref name="t"/> da ação (fotos do setup; o tempo fica parado).</summary>
        public void DebugFreeze(bool sip, float t) { if (act != Act.None) FinishAct(); BeginAct(sip ? Act.Sip : Act.Stretch, t); frozen = true; }
        public bool HasCup => cupBody != null;
        public void DebugRelease() { EndPause(); }
        /// <summary>Termina a pausa já (a xícara volta ao pires, a caneta à mão).</summary>
        public void EndPause() { frozen = false; if (act != Act.None) FinishAct(); }
        private bool frozen;
        public const float SipLength = 7.1f, StretchLength = 5.0f, PickLength = 1.7f;
        /// <summary>Quando a mão, de volta à caneta deitada, fecha os dedos nela.</summary>
        private static float GrabAt(Act a) => a == Act.Sip ? 6.45f : a == Act.Stretch ? 4.35f : 1.0f;
        private static float LengthOf(Act a) => a == Act.Sip ? SipLength : a == Act.Stretch ? StretchLength : PickLength;

        private void BeginAct(Act a, float t)
        {
            act = a; actT = t; planned = false;
            if (a != Act.Pick && notes != null) layTip = WriteTip(u, line);   // deita a caneta onde estava escrevendo
        }

        /// <summary>A caneta deitada no caderno, onde ela começa a escrever (no próximo quadro). Também ao fim do estudo.</summary>
        public void LayPenOnNotes() { wantLay = true; pickPending = false; }

        /// <summary>A ponta da caneta na linha <paramref name="ln"/>, a <paramref name="along"/> do começo (no papel).</summary>
        private Vector3 WriteTip(float along, int ln) =>
            notes.position - notes.right * (writingArea.x + along) - notes.forward * (writingArea.z - ln * lineSpacing) + Vector3.up * pageHeight;

        /// <summary>O giro da mão que escreve (dedos para a frente-esquerda, deitada no dedinho).</summary>
        private Quaternion WriteRot()
        {
            Vector3 right = -notes.right, fwd = -notes.forward, upv = Vector3.up;
            Vector3 fingers = (fwd - right * writingFingers.x - upv * writingFingers.y).normalized;
            return ArmIK.HandRotation(fingers, ArmIK.RolledPalm(fingers, -right, writingRoll), rFingersLocal, rPalmLocal);
        }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            rUp = B(HumanBodyBones.RightUpperArm); rLow = B(HumanBodyBones.RightLowerArm); rHand = B(HumanBodyBones.RightHand);
            lUp = B(HumanBodyBones.LeftUpperArm); lLow = B(HumanBodyBones.LeftLowerArm); lHand = B(HumanBodyBones.LeftHand);
            head = B(HumanBodyBones.Head);
            spine = B(HumanBodyBones.Spine); chest = B(HumanBodyBones.Chest); upperChest = B(HumanBodyBones.UpperChest); neckBone = B(HumanBodyBones.Neck); hips = B(HumanBodyBones.Hips); lUpLeg = B(HumanBodyBones.LeftUpperLeg); rUpLeg = B(HumanBodyBones.RightUpperLeg);
            Axes(rHand, B(HumanBodyBones.RightMiddleProximal), B(HumanBodyBones.RightIndexProximal), B(HumanBodyBones.RightLittleProximal), true, out rFingersLocal, out rPalmLocal);
            Axes(lHand, B(HumanBodyBones.LeftMiddleProximal), B(HumanBodyBones.LeftIndexProximal), B(HumanBodyBones.LeftLittleProximal), false, out lFingersLocal, out lPalmLocal);
            rFingers = new[]
            {
                new[] { B(HumanBodyBones.RightIndexProximal), B(HumanBodyBones.RightIndexIntermediate), B(HumanBodyBones.RightIndexDistal) },
                new[] { B(HumanBodyBones.RightMiddleProximal), B(HumanBodyBones.RightMiddleIntermediate), B(HumanBodyBones.RightMiddleDistal) },
                new[] { B(HumanBodyBones.RightRingProximal), B(HumanBodyBones.RightRingIntermediate), B(HumanBodyBones.RightRingDistal) },
                new[] { B(HumanBodyBones.RightLittleProximal), B(HumanBodyBones.RightLittleIntermediate), B(HumanBodyBones.RightLittleDistal) },
            };
        }

        /// <summary>Dedos (do pulso ao nó do médio) e a palma (a face de dentro), no referencial do osso da mão.</summary>
        private static void Axes(Transform hand, Transform middle, Transform index, Transform little, bool right, out Vector3 fingers, out Vector3 palm)
        {
            fingers = Vector3.up; palm = Vector3.forward;
            if (hand == null || middle == null || index == null || little == null) return;
            Vector3 f = (middle.position - hand.position).normalized;
            Vector3 i2p = little.position - index.position;
            Vector3 p = right ? Vector3.Cross(i2p, f) : Vector3.Cross(f, i2p);
            fingers = hand.InverseTransformDirection(f).normalized;
            palm = hand.InverseTransformDirection(p).normalized;
        }

        /// <summary>Começa a escrever: se a caneta está deitada no caderno, a mão vai até ela e a pega; senão, ela já
        /// está na mão (entre o polegar e o indicador).</summary>
        public void SeatPen() { if (wantLay || penOnTable) pickPending = true; else wantPen = true; }

        private void DoSeatPen()
        {
            wantPen = false;
            if (pen == null || rHand == null) return;
            if (!gripKnown) ProbeGrip();
            pen.SetParent(rHand, true);
            pen.SetPositionAndRotation(rHand.position + rHand.rotation * tipInHand, rHand.rotation * penRotInHand);
            pen.gameObject.SetActive(true);
            penSeated = true; penOnTable = false;
        }

        /// <summary>Deita a caneta no caderno já (sem mão): antes do estudo e depois dele.</summary>
        private void LayPenNow()
        {
            wantLay = false;
            if (pen == null) return;
            if (!gripKnown) ProbeGrip();
            if (act != Act.None) FinishAct();
            layTip = WriteTip(u, line);
            LayPose(layTip, WriteRot(), out _, out _, out Vector3 p, out Quaternion r);
            pen.SetParent(notes, true);
            pen.SetPositionAndRotation(p, r);
            pen.gameObject.SetActive(true);
            penRestPos = penLerpFromPos = p; penRestRot = penLerpFromRot = r; penRelT = -1f;
            penOnTable = true; penSeated = false;
        }

        /// <summary>A mão que deita (ou vai pegar) a caneta: a pose de escrever com a ponta parada no papel. E a caneta
        /// deitada: o mesmo rumo, tombada na ponta até ficar plana.</summary>
        private void LayPose(Vector3 tipP, Quaternion wr, out Vector3 wrist, out Quaternion rot, out Vector3 restPos, out Quaternion restRot)
        {
            rot = wr;
            wrist = tipP + Vector3.up * LayLift - wr * tipInHand;
            Vector3 d = wr * penRotInHand * Vector3.up;                       // da ponta para trás, como escrevendo
            Vector3 h = Vector3.ProjectOnPlane(d, Vector3.up);
            h = h.sqrMagnitude > 1e-6f ? h.normalized : notes.forward;
            restPos = tipP + Vector3.up * PenRadius;
            restRot = Quaternion.FromToRotation(d, h) * wr * penRotInHand;
        }

        /// <summary>Onde a caneta fica na mão (entre o polegar e o indicador), no giro da mão: medido dos dedos agora.</summary>
        private void ProbeGrip()
        {
            var idx1 = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var idx3 = animator.GetBoneTransform(HumanBodyBones.RightIndexDistal);
            var th2 = animator.GetBoneTransform(HumanBodyBones.RightThumbIntermediate);
            Vector3 tip, rear;
            if (idx1 != null && idx3 != null && th2 != null)
            {
                Vector3 along = (idx3.position - idx1.position).normalized;
                Vector3 grip = Vector3.Lerp(idx3.position, th2.position, 0.35f);
                Vector3 palmW = rHand.rotation * rPalmLocal;
                tip = grip + along * 0.03f + palmW * 0.012f;
                rear = Vector3.Lerp(idx1.position, th2.position, 0.5f) - along * 0.05f - palmW * 0.02f;
            }
            else
            {
                tip = rHand.TransformPoint(new Vector3(0f, 0.1f, 0.02f));
                rear = rHand.position;
            }
            Quaternion inv = Quaternion.Inverse(rHand.rotation);
            tipInHand = inv * (tip - rHand.position);   // sem a escala do osso
            penRotInHand = inv * Quaternion.FromToRotation(Vector3.up, (rear - tip).normalized);
            gripKnown = true;
        }

        public void HidePen() { wantLay = false; pickPending = false; if (pen != null) pen.gameObject.SetActive(false); }

        private void Update()
        {
            if (Weight <= 0f) return;
            clock += Time.deltaTime;
            float lineLen = Mathf.Abs(writingArea.y - writingArea.x);
            // palavras: escreve ~0,9 s, levanta ~0,15 s
            float word = Mathf.Repeat(clock, 1.05f);
            bool up = word > 0.88f;
            lift = Mathf.MoveTowards(lift, up ? 1f : 0f, Time.deltaTime * 8f);
            if (act == Act.None) u += (up ? writeSpeed * 0.6f : writeSpeed) * Time.deltaTime;
            if (u > lineLen) { u = 0f; line = (line + 1) % 8; }
            if (act != Act.None && !frozen)
            {
                actT += Time.deltaTime;
                if (actT >= LengthOf(act)) FinishAct();
            }
        }

        private void FinishAct()
        {
            if (cupInHand) DropCup();
            if (penOnTable) GrabPen(1f);
            act = Act.None; actT = 0f; planned = false;
        }

        private static float Ramp(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        // o olhar anda suave (a cabeça não pula de um alvo para outro)
        private Vector3 lookPoint; private bool lookInit;

        private void OnAnimatorIK(int layerIndex)
        {
            if (notes == null || Weight <= 0f) { animator.SetLookAtWeight(0f); lookInit = false; return; }
            Vector3 want = PenTip;
            Vector3 fwd = -notes.forward;
            if (act == Act.Sip && cupBody != null)
            {
                if (actT < 1.7f || (actT > 4.4f && actT < 5.4f)) want = cupBody.position;
                else if (actT < 4.4f) want = HeadPosition + fwd * 0.8f + Vector3.up * 0.04f;   // bebendo: olha à frente
            }
            else if (act == Act.Stretch && actT > 0.3f && actT < 3.6f)
                want = HeadPosition + fwd * 0.5f + Vector3.up * 0.7f;                            // espreguiçando: olha para cima
            if (!lookInit) { lookPoint = want; lookInit = true; }
            lookPoint = Vector3.Lerp(lookPoint, want, 1f - Mathf.Exp(-Time.deltaTime * 5f));
            animator.SetLookAtPosition(lookPoint);
            animator.SetLookAtWeight(Weight, bodyLean, 0.9f, 0f, 0.6f);
        }

        private void LateUpdate()
        {
            if (notes == null || rHand == null) return;
            if (wantLay) LayPenNow();
            if (pickPending && penOnTable && act == Act.None) { pickPending = false; BeginAct(Act.Pick, 0f); }
            if (Weight <= 0f) return;
            // referencial de quem escreve: ela olha para -Z local do caderno (o alto da página); a direita dela é -X local
            Vector3 right = -notes.right, fwd = -notes.forward, upv = Vector3.up;
            // a letra: laços pequenos (2–3 mm) sobre a linha
            float loopX = Mathf.Sin(clock * 38f) * 0.0018f, loopZ = Mathf.Cos(clock * 38f) * 0.0024f;
            float x = writingArea.x + u + loopX;
            float z = writingArea.z - line * lineSpacing + loopZ;
            Vector3 tip = notes.position + right * x + fwd * z + upv * (pageHeight + lift * 0.006f);
            PenTip = tip;
            Transform body = transform;

            // as pausas: no gole ela se endireita; no espreguiçar o tronco vai para trás
            float t = actT;
            float upright = act == Act.Sip ? Ramp(t, 1.2f, 2.3f) * (1f - Ramp(t, 4.6f, 5.9f)) * 0.7f : 0f;
            float back = act == Act.Stretch ? Ramp(t, 0.5f, 1.5f) * (1f - Ramp(t, 3.0f, 4.3f)) : 0f;

            // chega o quadril para a frente no assento e inclina o tronco sobre o caderno antes de levar as mãos
            if (hips != null) hips.position += fwd * (scoot * Weight * (1f - 0.5f * back));
            Vector3 leanAxis = Vector3.Cross(upv, fwd).normalized;
            float lean = Mathf.Lerp(leanDeg * Weight * (1f - upright), -7f * Weight, back);
            ArmIK.LeanSeated(hips, lUpLeg, rUpLeg, spine, chest, upperChest, leanAxis, lean, hipShare);
            // o olhar (LookAt, antes da inclinação) continua no alvo: o pescoço devolve parte do giro
            if (neckBone != null) neckBone.rotation = Quaternion.AngleAxis(-lean * 0.5f, leanAxis) * neckBone.rotation;

            // a mão que escreve: dedos para a frente-esquerda e para baixo, deitada no dedinho
            Vector3 fingers = (fwd - right * writingFingers.x - upv * writingFingers.y).normalized;
            Vector3 palm = ArmIK.RolledPalm(fingers, -right, writingRoll);
            wRot = ArmIK.HandRotation(fingers, palm, rFingersLocal, rPalmLocal);
            wWrist = gripKnown ? tip - wRot * tipInHand : tip - fingers * 0.11f + upv * 0.04f;
            // a mão de apoio: palma na página da esquerda, dedos para a frente-direita
            Vector3 lf = (fwd * 0.8f + right * 0.6f - upv * 0.15f).normalized;
            Vector3 lc = notes.position + right * leftPalmOnNotes.x + fwd * leftPalmOnNotes.z + upv * pageHeight;
            wLeftWrist = lc - lf * 0.07f + upv * 0.025f;
            wLeftRot = ArmIK.HandRotation(lf, Vector3.down, lFingersLocal, lPalmLocal);

            Vector3 rw = wWrist, lw = wLeftWrist; Quaternion rr = wRot, lr = wLeftRot;
            Vector4 rc = curl;
            Vector3 rPole = body.TransformPoint(new Vector3(elbowHint.x, 0.9f + elbowHint.y, elbowHint.z));
            Vector3 lPole = body.TransformPoint(new Vector3(-elbowHint.x, 0.9f + elbowHint.y, elbowHint.z));
            Vector3 restPos = penRestPos; Quaternion restRot = penRestRot;
            float grabAt = GrabAt(act);
            if (act != Act.None && gripKnown)
            {
                // a base da pausa é a mão sobre a caneta deitada: ela deita a caneta (0 → LayIn), solta, faz a pausa,
                // volta ao mesmo ponto, fecha os dedos na caneta (grabAt) e só então volta a escrever
                LayPose(layTip, wRot, out Vector3 layW, out Quaternion layR, out restPos, out restRot);
                float layK = (act == Act.Pick ? 1f : Ramp(t, 0f, LayIn)) * (1f - Ramp(t, grabAt + RiseTime, grabAt + RiseTime + 0.45f));
                rw = Vector3.Lerp(rw, layW, layK); rr = Quaternion.Slerp(rr, layR, layK);
                // os dedos abrem enquanto a caneta está no papel
                float openK = (act == Act.Pick ? 1f : Ramp(t, LayIn, LayIn + 0.15f)) * (1f - Ramp(t, grabAt, grabAt + 0.15f));
                rc = Vector4.Lerp(curl, curl * 0.35f, openK);
            }
            if (act == Act.Sip) SipPose(t, fwd, rc, ref rw, ref rr, ref rc);
            else if (act == Act.Stretch) StretchPose(t, right, fwd, upv, rc, ref rw, ref rr, ref lw, ref lr, ref rc, ref rPole, ref lPole);
            ArmIK.Solve(rUp, rLow, rHand, rw, rPole, Weight);
            ArmIK.SetHand(rLow, rHand, rr, Weight, forearmShare);
            Curl(rc, Weight);
            // solta a caneta quando a mão já a deitou (com a mão onde ela ficou neste quadro)
            if ((act == Act.Sip || act == Act.Stretch) && !penOnTable && penSeated && pen != null && t >= LayIn && t < grabAt) ReleasePen(restPos, restRot);
            if (act == Act.None && (wantPen || (!penSeated && !penOnTable && pen != null))) DoSeatPen();
            if (act == Act.Sip && cupBody != null)
            {
                if (!cupInHand && t >= 1.6f && t < 5.3f) AttachCup(fwd);
                else if (cupInHand && t >= 5.3f) DropCup();
            }
            if (penOnTable) PenMotion(t);
            ArmIK.Solve(lUp, lLow, lHand, lw, lPole, Weight);
            ArmIK.SetHand(lLow, lHand, lr, Weight, forearmShare);
        }

        // --- o gole de café ----------------------------------------------------------------

        private bool planned;
        private Vector3 grabFingers;
        private static readonly Vector4 GripCurl = new Vector4(58f, 78f, 86f, 86f);   // dedos fechados na alça

        private Vector3 Mouth(Vector3 fwd) => head != null ? head.position + head.rotation * mouthOffset : transform.position + Vector3.up * 1.15f + fwd * 0.1f;

        /// <summary>Onde a mão pega a alça: os dedos passam pela alça para longe dela, a palma de frente para a xícara.</summary>
        private void PlanGrab(Vector3 fwd)
        {
            planned = true;
            Vector3 handle = cupBody.TransformPoint(cupHandleLocal);
            Vector3 center = cupBody.TransformPoint(cupRimCenterLocal);
            Vector3 radial = Vector3.ProjectOnPlane(handle - center, Vector3.up);
            radial = radial.sqrMagnitude > 1e-6f ? radial.normalized : -Vector3.Cross(Vector3.up, fwd);
            Vector3 tan = Vector3.Cross(Vector3.up, radial).normalized;
            if (Vector3.Dot(tan, fwd) < 0f) tan = -tan;
            grabFingers = tan;
            grabRot = ArmIK.HandRotation(tan, -radial, rFingersLocal, rPalmLocal);
            grabWrist = handle - tan * 0.085f + radial * 0.012f + Vector3.up * 0.004f;
        }

        private void SipPose(float t, Vector3 fwd, Vector4 baseCurl, ref Vector3 rw, ref Quaternion rr, ref Vector4 rc)
        {
            if (!planned) PlanGrab(fwd);
            Vector3 pre = grabWrist + Vector3.up * 0.07f - grabFingers * 0.05f;
            Vector3 mouth = Mouth(fwd);
            Quaternion Tilt(float deg) => Quaternion.AngleAxis(deg, sipAxis) * grabRot;
            Vector3 AtMouth(float deg) => mouth - Tilt(deg) * rimInHand;
            float b = Ramp(t, 0.5f, 1.25f) * (1f - Ramp(t, 5.7f, 6.4f));   // depois de deitar a caneta; termina sobre ela
            Vector3 aw; Quaternion ar;
            if (t < 1.2f || t >= 5.7f) { aw = pre; ar = grabRot; }
            else if (t < 1.6f) { aw = Vector3.Lerp(pre, grabWrist, Ramp(t, 1.2f, 1.6f)); ar = grabRot; }
            else if (!cupInHand) { aw = grabWrist; ar = grabRot; }
            else if (t < 2.7f)
            {
                float k = Ramp(t, 1.6f, 2.7f);
                aw = Vector3.Lerp(grabWrist, AtMouth(18f), k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.03f);
                ar = Quaternion.Slerp(grabRot, Tilt(18f), k);
            }
            else if (t < 4.3f)
            {
                float deg = t < 3.9f ? Mathf.Lerp(18f, sipTilt, Ramp(t, 2.7f, 3.4f)) : Mathf.Lerp(sipTilt, 12f, Ramp(t, 3.9f, 4.3f));
                aw = AtMouth(deg); ar = Tilt(deg);
            }
            else if (t < 5.3f)
            {
                float k = Ramp(t, 4.3f, 5.3f);
                aw = Vector3.Lerp(AtMouth(12f), grabWrist, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.03f);
                ar = Quaternion.Slerp(Tilt(12f), grabRot, k);
            }
            else { aw = Vector3.Lerp(grabWrist, pre, Ramp(t, 5.3f, 5.7f)); ar = grabRot; }
            rw = Vector3.Lerp(rw, aw, b);
            rr = Quaternion.Slerp(rr, ar, b);
            rc = Vector4.Lerp(baseCurl, GripCurl, Ramp(t, 1.3f, 1.6f) * (1f - Ramp(t, 5.3f, 5.6f)));
        }

        private void AttachCup(Vector3 fwd)
        {
            cupParent = cupBody.parent; cupLocalPos = cupBody.localPosition; cupLocalRot = cupBody.localRotation; cupLocalScale = cupBody.localScale;
            // a pose real da mão na alça (depois da IK) vira a referência do gole
            grabWrist = rHand.position; grabRot = rHand.rotation;
            Vector3 center = cupBody.TransformPoint(cupRimCenterLocal);
            Vector3 d = Vector3.ProjectOnPlane(Mouth(fwd) - center, Vector3.up);
            d = d.sqrMagnitude > 1e-6f ? d.normalized : -fwd;
            Vector3 rimW = center + d * cupRimRadius;                   // o ponto da borda do lado dela vai aos lábios
            rimInHand = Quaternion.Inverse(rHand.rotation) * (rimW - rHand.position);
            sipAxis = Vector3.Cross(Vector3.up, d).normalized;          // inclina o alto da xícara para ela
            cupBody.SetParent(rHand, true);
            cupInHand = true;
        }

        private void DropCup()
        {
            cupBody.SetParent(cupParent, false);
            cupBody.localPosition = cupLocalPos; cupBody.localRotation = cupLocalRot; cupBody.localScale = cupLocalScale;
            cupInHand = false;
        }

        // --- a caneta: deitada no caderno durante a pausa --------------------------------------

        private Quaternion penRotInHand = Quaternion.identity;
        private float penRelT;

        /// <summary>Os dedos abrem: a caneta, que a mão já deitou quase rente ao papel, assenta nele (sem andar sozinha).</summary>
        private void ReleasePen(Vector3 restPos, Quaternion restRot)
        {
            penOnTable = true; penSeated = false;
            penLerpFromPos = pen.position; penLerpFromRot = pen.rotation;
            pen.SetParent(notes, true);
            penRestPos = restPos; penRestRot = restRot;
            penRelT = frozen ? -1f : actT;
        }

        private void PenMotion(float t)
        {
            if (act == Act.None) return;                       // deitada, esperando a mão
            float g = GrabAt(act);
            if (t < g)
            {
                float x = penRelT < 0f ? 1f : Mathf.Clamp01((t - penRelT) / FallTime), k = x * x;   // cai acelerando, girando na ponta
                pen.position = Vector3.Lerp(penLerpFromPos, penRestPos, k);
                pen.rotation = Quaternion.Slerp(penLerpFromRot, penRestRot, k);
            }
            else GrabPen(Ramp(t, g, g + RiseTime));               // a mão está sobre ela: os dedos fecham e a levantam
        }

        private void GrabPen(float k)
        {
            Vector3 handTip = rHand.position + rHand.rotation * tipInHand;
            Quaternion handRot = rHand.rotation * penRotInHand;
            pen.position = Vector3.Lerp(penRestPos, handTip, k);
            pen.rotation = Quaternion.Slerp(penRestRot, handRot, k);
            if (k >= 0.999f) { pen.SetParent(rHand, true); pen.position = handTip; pen.rotation = handRot; penOnTable = false; penSeated = true; }
        }

        // --- espreguiçar -------------------------------------------------------------------

        private void StretchPose(float t, Vector3 right, Vector3 fwd, Vector3 upv, Vector4 baseCurl, ref Vector3 rw, ref Quaternion rr, ref Vector3 lw, ref Quaternion lr,
                                 ref Vector4 rc, ref Vector3 rPole, ref Vector3 lPole)
        {
            float b = Ramp(t, 0.5f, 1.5f) * (1f - Ramp(t, 3.0f, 4.3f));
            float extra = Mathf.Sin(Mathf.Clamp01(Mathf.InverseLerp(1.5f, 3.0f, t)) * Mathf.PI) * 0.025f;
            Vector3 hp = HeadPosition;
            Vector3 top = hp + upv * (0.25f + extra) + fwd * 0.02f;
            // as mãos se encontram em cima da cabeça, palmas para o teto
            Quaternion qR = ArmIK.HandRotation((-right * 0.85f + upv * 0.5f).normalized, upv, rFingersLocal, rPalmLocal);
            Quaternion qL = ArmIK.HandRotation((right * 0.85f + upv * 0.5f).normalized, upv, lFingersLocal, lPalmLocal);
            rw = Vector3.Lerp(rw, top + right * 0.06f, b); rr = Quaternion.Slerp(rr, qR, b);
            lw = Vector3.Lerp(lw, top - right * 0.06f, b); lr = Quaternion.Slerp(lr, qL, b);
            rc = Vector4.Lerp(baseCurl, new Vector4(8f, 10f, 12f, 14f), Ramp(t, 0.5f, 0.9f) * (1f - Ramp(t, 3.6f, 4.3f)));
            rPole = Vector3.Lerp(rPole, hp + right * 0.45f + upv * 0.05f + fwd * 0.05f, b);
            lPole = Vector3.Lerp(lPole, hp - right * 0.45f + upv * 0.05f + fwd * 0.05f, b);
        }

        /// <summary>Fecha os dedos da mão direita em volta da caneta (cada junta gira para o lado da palma).</summary>
        private void Curl(Vector4 c, float w)
        {
            if (rFingers == null) return;
            Vector3 palmW = rHand.rotation * rPalmLocal;
            for (int f = 0; f < rFingers.Length; f++)
            {
                float ang = c[f] * w;
                var chain = rFingers[f];
                for (int j = 0; j < chain.Length; j++)
                {
                    var bone = chain[j];
                    if (bone == null) continue;
                    Transform next = j + 1 < chain.Length ? chain[j + 1] : (bone.childCount > 0 ? bone.GetChild(0) : null);
                    if (next == null) continue;
                    Vector3 dir = (next.position - bone.position).normalized;
                    Vector3 axis = Vector3.Cross(dir, palmW);
                    if (axis.sqrMagnitude < 1e-8f) continue;
                    bone.rotation = Quaternion.AngleAxis(ang * (j == 0 ? 0.8f : 1f), axis.normalized) * bone.rotation;
                }
            }
        }
    }
}
