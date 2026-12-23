using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// IK de braço direto nos OSSOS (2026-12-22, estudo do Ato 1), aplicada no LateUpdate por cima da pose do
    /// Animator. Substitui a IK humanoide nas mãos: com ela a posição do pulso e o giro da mão saem exatos (a
    /// convenção de rotação do alvo humanoide não é a mesma em todo rig), e o giro do pulso é repartido com o
    /// antebraço para a manga não torcer.
    /// </summary>
    public static class ArmIK
    {
        /// <summary>Leva <paramref name="end"/> (o pulso) até o alvo, dobrando o cotovelo para o lado do polo.</summary>
        public static void Solve(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole, float weight, bool alignHinge = true)
        {
            if (weight <= 0f || upper == null || lower == null || end == null) return;
            Vector3 a = upper.position;
            float lab = (lower.position - a).magnitude, lbc = (end.position - lower.position).magnitude;
            if (lab < 1e-4f || lbc < 1e-4f) return;
            Vector3 t = Vector3.Lerp(end.position, target, weight);
            Vector3 at = t - a;
            float lat = Mathf.Clamp(at.magnitude, Mathf.Abs(lab - lbc) + 1e-3f, (lab + lbc) * 0.9995f);
            Vector3 dir = at.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(pole - a, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(lower.position - a, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            float cosA = Mathf.Clamp((lab * lab + lat * lat - lbc * lbc) / (2f * lab * lat), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 elbow = a + (dir * cosA + bend * sinA) * lab;
            Vector3 wrist = a + dir * lat;
            // a dobradiça do cotovelo na pose animada (no referencial do braço): o cotovelo continua dobrando nela
            Vector3 hinge0 = Vector3.Cross(lower.position - a, end.position - lower.position);
            bool hasHinge = alignHinge && hinge0.sqrMagnitude > 1e-6f * lab * lbc;
            Vector3 hingeLocal = hasHinge ? Quaternion.Inverse(upper.rotation) * hinge0.normalized : Vector3.zero;
            upper.rotation = Quaternion.FromToRotation(lower.position - a, elbow - a) * upper.rotation;
            if (hasHinge)
            {
                // gira o braço em torno do próprio eixo até a dobradiça ficar no plano ombro-cotovelo-pulso
                Vector3 axisU = (elbow - a).normalized;
                Vector3 want = Vector3.Cross(elbow - a, wrist - elbow);
                Vector3 have = upper.rotation * hingeLocal;
                Vector3 w1 = Vector3.ProjectOnPlane(want, axisU), h1 = Vector3.ProjectOnPlane(have, axisU);
                if (w1.sqrMagnitude > 1e-8f && h1.sqrMagnitude > 1e-8f)
                    upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(h1, w1, axisU), axisU) * upper.rotation;
            }
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, wrist - lower.position) * lower.rotation;
        }

        /// <summary>Põe a mão no giro <paramref name="hand"/> (mundo), passando a parte do giro em torno do antebraço
        /// (fração <paramref name="forearmShare"/>) para o próprio antebraço — o pulso não fica torcido.</summary>
        public static void SetHand(Transform lower, Transform end, Quaternion hand, float weight, float forearmShare = 0.55f)
        {
            if (weight <= 0f || lower == null || end == null) return;
            Quaternion want = Quaternion.Slerp(end.rotation, hand, weight);
            Vector3 axis = (end.position - lower.position).normalized;
            Quaternion delta = want * Quaternion.Inverse(end.rotation);
            Vector3 proj = Vector3.Project(new Vector3(delta.x, delta.y, delta.z), axis);
            var twist = new Quaternion(proj.x, proj.y, proj.z, delta.w);
            float n = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            if (n > 1e-6f && forearmShare > 0f)
            {
                twist = new Quaternion(twist.x / n, twist.y / n, twist.z / n, twist.w / n);
                twist.ToAngleAxis(out float ang, out Vector3 ax);
                if (ang > 180f) ang -= 360f;
                if (!float.IsNaN(ax.x)) lower.rotation = Quaternion.AngleAxis(ang * forearmShare, ax) * lower.rotation;
            }
            end.rotation = want;
        }

        /// <summary>O giro da mão (mundo) que põe os dedos em <paramref name="fingers"/> e a palma virada para
        /// <paramref name="palm"/>, dados os eixos da mão no referencial do próprio osso.</summary>
        public static Quaternion HandRotation(Vector3 fingers, Vector3 palm, Vector3 fingersLocal, Vector3 palmLocal)
        {
            Vector3 pl = Vector3.ProjectOnPlane(palmLocal, fingersLocal);
            Vector3 pw = Vector3.ProjectOnPlane(palm, fingers);
            if (pl.sqrMagnitude < 1e-8f || pw.sqrMagnitude < 1e-8f || fingers.sqrMagnitude < 1e-8f) return Quaternion.identity;
            return Quaternion.LookRotation(fingers, pw) * Quaternion.Inverse(Quaternion.LookRotation(fingersLocal, pl));
        }

        /// <summary>Inclina o tronco de quem está sentado: parte no quadril (as coxas ficam onde estão) e o resto
        /// repartido pela coluna (lombar → peito). <paramref name="axis"/> = Cross(cima, frente) inclina para a frente.</summary>
        public static void LeanSeated(Transform hips, Transform leftUpLeg, Transform rightUpLeg, Transform spine, Transform chest, Transform upperChest,
                                      Vector3 axis, float deg, float hipShare = 0.5f)
        {
            if (Mathf.Abs(deg) < 1e-3f) return;
            if (hips != null && hipShare > 0f)
            {
                Quaternion lq = leftUpLeg != null ? leftUpLeg.rotation : Quaternion.identity;
                Quaternion rq = rightUpLeg != null ? rightUpLeg.rotation : Quaternion.identity;
                hips.rotation = Quaternion.AngleAxis(deg * hipShare, axis) * hips.rotation;
                if (leftUpLeg != null) leftUpLeg.rotation = lq;
                if (rightUpLeg != null) rightUpLeg.rotation = rq;
            }
            float rest = deg * (1f - hipShare);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(rest * 0.45f, axis) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(rest * 0.35f, axis) * chest.rotation;
            if (upperChest != null) upperChest.rotation = Quaternion.AngleAxis(rest * 0.2f, axis) * upperChest.rotation;
        }

        /// <summary>Palma para baixo, girada <paramref name="rollDeg"/> graus para o lado <paramref name="toward"/>
        /// (ex.: a mão que escreve apoiada no dedinho).</summary>
        public static Vector3 RolledPalm(Vector3 fingers, Vector3 toward, float rollDeg)
        {
            float r = rollDeg * Mathf.Deg2Rad;
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, fingers).normalized;
            Vector3 side = Vector3.ProjectOnPlane(toward, fingers).normalized;
            return (down * Mathf.Cos(r) + side * Mathf.Sin(r)).normalized;
        }
    }
}
