using UnityEngine;

namespace TheDelivery.Characters
{
    /// <summary>
    /// A xícara não entra no rosto (2026-12-21). O senhor da Cafeteria toma café numa animação Mixamo em que a mão, depois de
    /// levar a borda da xícara à boca (~31% do ciclo), continua subindo: a xícara (presa por <see cref="BoneAttachment"/>)
    /// escorregava pelo rosto e entrava até 6,8 cm entre os olhos. Aqui, depois do Animator e ANTES do BoneAttachment:
    /// 1) no primeiro toque na boca, aquele ponto da borda fica PRESO ao lábio enquanto durar o gole (a xícara ainda inclina
    ///    como a animação manda, mas em volta da boca); quando a animação afasta a xícara, ela se solta em 0,3 s;
    /// 2) o que ainda entrar na pele (o corpo da xícara contra o nariz) sai para fora.
    /// Tudo girando o braço no ombro: a pega na mão não muda. A pele vem de um mapa de profundidade do rosto, montado da malha
    /// dele no Editor (CupFaceGuardSetup), no espaço da cabeça.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class CupFaceGuard : MonoBehaviour
    {
        [Tooltip("O encaixe da xícara na mão (o objeto 'Hand').")]
        [SerializeField] private BoneAttachment attachment;
        [SerializeField] private Transform head;
        [Tooltip("O osso que gira para afastar a mão: o braço (ombro).")]
        [SerializeField] private Transform arm;

        [Header("Rosto (espaço da cabeça, sem escala)")]
        [SerializeField] private Vector3 faceForward = Vector3.forward;
        [SerializeField] private Vector3 faceUp = Vector3.up;
        [SerializeField] private Vector2 gridMin;
        [SerializeField] private float cell = 0.008f;
        [SerializeField] private int nx, ny;
        [Tooltip("Profundidade da pele (ao longo de faceForward) em cada célula; -1 = sem rosto ali.")]
        [SerializeField] private float[] surface;

        [Header("Xícara (espaço do 'Hand', sem escala)")]
        [SerializeField] private Vector3[] cupPoints;

        [Header("Ajuste")]
        [Tooltip("Folga entre a borda da xícara e os lábios.")]
        [SerializeField] private float margin = 0.003f;
        [Tooltip("Mais fundo que isso atrás da pele é a nuca, não o rosto: ignora.")]
        [SerializeField] private float depthLimit = 0.12f;
        [SerializeField] private float maxPush = 0.14f;

        /// <summary>Desliga a correção (gravação de ANTES).</summary>
        public static bool Bypass;

        /// <summary>Quanto a xícara entraria no rosto neste quadro (m) e quanto o braço recuou.</summary>
        public float LastPenetration { get; private set; }
        public float LastPush { get; private set; }
        public float PenetrationAfter { get; private set; }


        public bool Ready => attachment != null && attachment.Bone != null && head != null && arm != null
                             && surface != null && surface.Length == nx * ny && nx > 0 && cupPoints != null && cupPoints.Length > 0;

        public void Configure(BoneAttachment att, Transform headBone, Transform armBone, Vector3 fwd, Vector3 up,
            Vector2 min, float cellSize, int cx, int cy, float[] depth, Vector3[] cup)
        {
            attachment = att; head = headBone; arm = armBone; faceForward = fwd; faceUp = up;
            gridMin = min; cell = cellSize; nx = cx; ny = cy; surface = depth; cupPoints = cup;
        }

        /// <summary>Quanto a xícara (na pose atual do bone) entra no rosto, em metros.</summary>
        public float Penetration()
        {
            attachment.Predict(out var cp, out var cr);
            Quaternion ih = Quaternion.Inverse(head.rotation);
            Vector3 hp = head.position;
            Vector3 f = faceForward, u = faceUp, r = Vector3.Cross(u, f);
            float pen = 0f;
            foreach (var p in cupPoints)
            {
                Vector3 l = ih * (cp + cr * p - hp);
                int ix = Mathf.FloorToInt((Vector3.Dot(l, r) - gridMin.x) / cell);
                int iy = Mathf.FloorToInt((Vector3.Dot(l, u) - gridMin.y) / cell);
                if (ix < 0 || iy < 0 || ix >= nx || iy >= ny) continue;
                float s = surface[iy * nx + ix];
                if (s < -0.5f) continue;
                float d = s - Vector3.Dot(l, f);
                if (d > 0f && d < depthLimit && d > pen) pen = d;
            }
            return pen;
        }

        public Vector4 Closest() => Closest(out _);

        /// <summary>O ponto da xícara mais perto da pele (r, u, f no espaço do rosto, em m), a folga dele (w; negativa = dentro) e qual ponto é.</summary>
        public Vector4 Closest(out int index)
        {
            attachment.Predict(out var cp, out var cr);
            Quaternion ih = Quaternion.Inverse(head.rotation);
            Vector3 f = faceForward, u = faceUp, r = Vector3.Cross(u, f);
            var best = new Vector4(0f, 0f, 0f, 9f);
            index = -1;
            for (int i = 0; i < cupPoints.Length; i++)
            {
                Vector3 l = ih * (cp + cr * cupPoints[i] - head.position);
                float lr = Vector3.Dot(l, r), lu = Vector3.Dot(l, u), lf = Vector3.Dot(l, f);
                int ix = Mathf.FloorToInt((lr - gridMin.x) / cell), iy = Mathf.FloorToInt((lu - gridMin.y) / cell);
                if (ix < 0 || iy < 0 || ix >= nx || iy >= ny) continue;
                float s = surface[iy * nx + ix];
                if (s < -0.5f) continue;
                float gap = lf - s;
                if (gap > -depthLimit && gap < best.w) { best = new Vector4(lr, lu, lf, gap); index = i; }
            }
            return best;
        }

        [Header("Gole")]
        [Tooltip("Faixa da boca (altura no espaço do rosto, m): o primeiro toque da xícara aqui prende aquele ponto da borda no lábio.")]
        [SerializeField] private Vector2 mouthBand = new Vector2(-0.01f, 0.045f);
        [Tooltip("Folga (m) abaixo da qual a xícara conta como encostada na boca.")]
        [SerializeField] private float touchGap = 0.004f;
        [Tooltip("Folga (m) da animação original acima da qual o gole acabou e a xícara se solta.")]
        [SerializeField] private float leaveGap = 0.008f;
        [Tooltip("Tempo (s) para a xícara voltar ao movimento original depois do gole.")]
        [SerializeField] private float releaseTime = 0.3f;

        private int pinned = -1;
        private Vector3 pinFace;
        private float hold;
        private bool releasing;

        /// <summary>Se a borda está presa ao lábio neste quadro.</summary>
        public bool Sipping => pinned >= 0;

        private Vector3 Face(Vector3 world)
        {
            Vector3 l = Quaternion.Inverse(head.rotation) * (world - head.position);
            return new Vector3(Vector3.Dot(l, Vector3.Cross(faceUp, faceForward)), Vector3.Dot(l, faceUp), Vector3.Dot(l, faceForward));
        }

        private Vector3 World(Vector3 faceDelta) =>
            head.rotation * (faceDelta.x * Vector3.Cross(faceUp, faceForward) + faceDelta.y * faceUp + faceDelta.z * faceForward);

        private Vector3 CupPoint(int i)
        {
            attachment.Predict(out var cp, out var cr);
            return cp + cr * cupPoints[i];
        }

        private void Reset0() { pinned = -1; hold = 0f; releasing = false; LastPenetration = LastPush = PenetrationAfter = 0f; }

        private void LateUpdate()
        {
            if (Bypass || !Ready) { Reset0(); return; }
            if ((attachment.Bone.position - head.position).sqrMagnitude > 0.45f * 0.45f) { Reset0(); return; }

            // a animação como veio: onde a xícara encosta (ou entra) no rosto
            var raw = Closest(out int idx);
            LastPenetration = Mathf.Max(0f, -raw.w);
            Vector3 handBefore = attachment.Bone.position;

            if (pinned < 0)
            {
                // primeiro toque na boca: aquele ponto da borda fica no lábio enquanto durar o gole
                if (idx >= 0 && raw.w < touchGap && raw.y > mouthBand.x && raw.y < mouthBand.y)
                {
                    pinned = idx;
                    pinFace = new Vector3(raw.x, raw.y, raw.z - raw.w + margin);
                    hold = 1f; releasing = false;
                }
            }
            else if (raw.w > leaveGap) releasing = true;   // a animação já afastou a xícara: fim do gole

            if (pinned >= 0 && releasing)
            {
                hold = Mathf.MoveTowards(hold, 0f, Time.deltaTime / Mathf.Max(0.01f, releaseTime));
                if (hold <= 0f) { pinned = -1; releasing = false; }
            }
            if (pinned >= 0)
                for (int it = 0; it < 3; it++)
                {
                    Vector3 k = CupPoint(pinned);
                    Vector3 d = World((pinFace - Face(k)) * hold);
                    if (d.sqrMagnitude < 1e-8f) break;
                    Shift(k, d);
                }

            // o que ainda entrar no rosto (o corpo da xícara inclinando contra o nariz): para fora
            float pen = Penetration();
            Vector3 away = head.rotation * faceForward;
            for (int it = 0; it < 2 && pen > 0f; it++)
            {
                Shift(attachment.Bone.position, away * Mathf.Min(pen + margin, maxPush));
                pen = Penetration();
            }
            PenetrationAfter = pen;
            LastPush = Vector3.Distance(handBefore, attachment.Bone.position);
        }

        /// <summary>Gira o braço no ombro para o ponto <paramref name="point"/> (preso à mão) andar <paramref name="delta"/>.</summary>
        private void Shift(Vector3 point, Vector3 delta)
        {
            Vector3 sh = arm.position;
            Vector3 a = point - sh, b = point + delta - sh;
            if (a.sqrMagnitude < 1e-6f) return;
            arm.rotation = Quaternion.FromToRotation(a, b) * arm.rotation;
        }
    }
}
