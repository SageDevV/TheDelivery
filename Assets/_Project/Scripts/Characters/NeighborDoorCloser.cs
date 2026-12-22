using System.Collections;
using TheDelivery.Interaction;
using UnityEngine;

namespace TheDelivery.Characters
{
    /// <summary>
    /// O vizinho Rafael (Ato 3) fecha a porta COM A MÃO — animação feita do zero em cima da porta 303 da cena
    /// (2026-12-21: Blender/build_neighbor_closedoor.py → Animation/NeighborCloseDoor.fbx, no estado "Closing").
    /// A mão esquerda pega a borda da porta aberta em gancho (palma na face que dá para a Clear, dedos na quina), ele
    /// contorna o arco da folha por fora levando a porta, encarando a Clear, e solta a ~34°: a porta bate na cara dela.
    /// <list type="bullet">
    /// <item>a abertura da porta segue a curva gravada junto com o clipe (<see cref="doorCurve"/>), no tempo do estado
    /// Closing — a folha anda com a mão, quadro a quadro;</item>
    /// <item>um IK leve na mão esquerda (<see cref="gripWeight"/>) leva o pulso ao ponto exato em que ele estava no
    /// Blender (<see cref="wristX"/>/<see cref="wristH"/>/<see cref="wristZ"/>), corrigindo o pouco que o retarget do
    /// Humanoid desvia;</item>
    /// <item>no começo ele se acomoda no ponto e na direção em que a animação foi feita (<see cref="standLocal"/>,
    /// <see cref="faceDirClosed"/>, referencial da porta fechada: x para dentro do apartamento, z ao longo da folha,
    /// origem na dobradiça).</item>
    /// </list>
    /// Fica no mesmo objeto do Animator (OnAnimatorIK só é chamado ali; o IK Pass da camada está ligado). Quem chama é o
    /// Act3Director.PlayNeighborClosing, logo depois do trigger "Closing". Configurado pelo NeighborCloseDoorSetup.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class NeighborDoorCloser : MonoBehaviour
    {
        /// <summary>Gravações de comparação: volta ao fechamento antigo (porta sozinha) mesmo com o componente na cena.</summary>
        public static bool Bypass;
        /// <summary>Diagnóstico: desliga o ajuste fino do IK para medir o clipe puro.</summary>
        public static bool IkAssistOff;

        [SerializeField] private Door door;
        [Tooltip("Raiz do vizinho (a que o roteiro posiciona e vira para a Clear).")]
        [SerializeField] private Transform body;
        [SerializeField] private string closingState = "Closing";

        [Header("Onde a animação foi feita (referencial da porta fechada)")]
        [SerializeField] private Vector3 standLocal = new Vector3(1.15f, 0f, 0.30f);
        [SerializeField] private Vector3 faceDirClosed = new Vector3(-0.972f, 0f, 0.234f);
        [Tooltip("Tempo (s) para ele se acomodar no ponto/direção da animação (cabe na transição para o clipe).")]
        [SerializeField] private float settleTime = 0.25f;

        [Header("Porta seguindo o clipe")]
        [Tooltip("Abertura da porta (graus) × tempo do clipe (s), gravada junto com a animação.")]
        [SerializeField] private AnimationCurve doorCurve = new AnimationCurve();
        [Tooltip("Tempo do clipe (s) em que a folha bate no batente (clique).")]
        [SerializeField] private float clickTime = 2.42f;

        [Header("Mão esquerda na borda (ajuste fino)")]
        [Tooltip("Peso do IK da mão esquerda × tempo do clipe (s): 1 enquanto ela segura a borda.")]
        [SerializeField] private AnimationCurve gripWeight = new AnimationCurve();
        [Tooltip("Pulso esquerdo no Blender × tempo (referencial fechado; H = altura acima do chão dele).")]
        [SerializeField] private AnimationCurve wristX = new AnimationCurve();
        [SerializeField] private AnimationCurve wristH = new AnimationCurve();
        [SerializeField] private AnimationCurve wristZ = new AnimationCurve();

        private Animator anim;
        private bool running, clicked, entered;
        private float clipTime;
        private int lastDriveFrame = -1;
        private Quaternion closedRot = Quaternion.identity;

        /// <summary>Diagnóstico das gravações.</summary>
        public bool Running => running;
        public float ClipTime => clipTime;
        public float GripWeight { get; private set; }
        public Vector3 GripTarget { get; private set; }

        public void Configure(Door d, Transform b, Vector3 stand, Vector3 face, AnimationCurve curve, float click,
                              AnimationCurve grip, AnimationCurve wx, AnimationCurve wh, AnimationCurve wz)
        {
            door = d; body = b; standLocal = stand; faceDirClosed = face.normalized; doorCurve = curve; clickTime = click;
            gripWeight = grip; wristX = wx; wristH = wh; wristZ = wz;
        }

        private void Awake() { anim = GetComponent<Animator>(); }

        /// <summary>Roda o fechamento e só devolve com a porta fechada (o trigger "Closing" já foi dado).</summary>
        public IEnumerator Run()
        {
            if (door == null || !door.IsOpen || doorCurve == null || doorCurve.length == 0) yield break;
            if (anim == null) anim = GetComponent<Animator>();
            var cull = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // OnAnimatorIK precisa rodar mesmo fora da tela
            Transform root = body != null ? body : transform;
            closedRot = door.ClosedWorldRotation;
            Vector3 pos = door.transform.position + closedRot * new Vector3(standLocal.x, 0f, standLocal.z);
            pos.y = root.position.y;
            Vector3 face = closedRot * faceDirClosed; face.y = 0f;
            Quaternion rot = Quaternion.LookRotation(face.normalized, Vector3.up);
            Vector3 fromPos = root.position; Quaternion fromRot = root.rotation;

            running = true; clicked = false; entered = false; clipTime = 0f;
            door.BeginDrive();
            float t0 = Time.time, giveUp = Time.time + 12f;
            while (!clicked && Time.time < giveUp)
            {
                float s = Mathf.Clamp01((Time.time - t0) / Mathf.Max(0.01f, settleTime));
                s = s * s * (3f - 2f * s);
                root.SetPositionAndRotation(Vector3.Lerp(fromPos, pos, s), Quaternion.Slerp(fromRot, rot, s));
                yield return null;
            }
            if (!clicked) { door.EndDrive(false); clicked = true; }   // segurança: nunca deixa a porta presa em "fechando"
            running = false;
            GripWeight = 0f;
            anim.cullingMode = cull;
        }

        /// <summary>Tempo (s) dentro do estado Closing, inclusive durante a transição para ele.</summary>
        private float StateTime()
        {
            var cur = anim.GetCurrentAnimatorStateInfo(0);
            if (cur.IsName(closingState)) { entered = true; return cur.normalizedTime * cur.length; }
            if (anim.IsInTransition(0))
            {
                var nxt = anim.GetNextAnimatorStateInfo(0);
                if (nxt.IsName(closingState)) { entered = true; return nxt.normalizedTime * nxt.length; }
            }
            return entered ? clipTime : 0f;
        }

        /// <summary>Porta no ângulo do clipe; no clique, fecha de vez e toca o som da batida.</summary>
        private void Drive()
        {
            if (lastDriveFrame == Time.frameCount) return;
            lastDriveFrame = Time.frameCount;
            clipTime = StateTime();
            if (clipTime >= clickTime)
            {
                door.PlayCloseSound();
                door.EndDrive(false);
                clicked = true;
                return;
            }
            door.DriveOpenDegrees(Mathf.Max(0f, doorCurve.Evaluate(clipTime)));
        }

        // Dentro do passo do Animator: a porta anda no mesmo tempo da pose, e o IK usa a folha deste quadro.
        private void OnAnimatorIK(int layerIndex)
        {
            if (!running || clicked || door == null) { GripWeight = 0f; return; }
            Drive();
            if (clicked) { GripWeight = 0f; return; }
            float w = IkAssistOff ? 0f : Mathf.Clamp01(gripWeight.Evaluate(clipTime));
            GripWeight = w;
            if (w <= 0.001f) return;
            Transform root = body != null ? body : transform;
            Vector3 p = door.transform.position + closedRot * new Vector3(wristX.Evaluate(clipTime), 0f, wristZ.Evaluate(clipTime));
            p.y = root.position.y + wristH.Evaluate(clipTime);
            GripTarget = p;
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
            anim.SetIKPosition(AvatarIKGoal.LeftHand, p);
        }

        // Sem IK Pass (ou se o Animator não chamar OnAnimatorIK), a porta segue mesmo assim.
        private void LateUpdate()
        {
            if (running && !clicked && door != null) Drive();
        }
    }
}
