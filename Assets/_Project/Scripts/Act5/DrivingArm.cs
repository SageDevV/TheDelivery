using UnityEngine;

namespace TheDelivery.Act5
{
    /// <summary>IK de dois ossos (antebraço/braço) das mãos da Clear (ClearLeftHand/ClearRightHand.fbx) no volante.
    /// Extraído do <see cref="EscapeCar"/> para o carro do Ato 6 usar a mesma pose.</summary>
    internal sealed class DrivingArm
    {
        private readonly Transform skin, forearm, upperArm;
        private readonly Vector3 elbowBind, shoulderBind;
        private readonly Quaternion forearmBindRot, upperArmBindRot;

        public DrivingArm(Transform skin)
        {
            this.skin = skin;
            forearm = skin.Find("Forearm");
            upperArm = skin.Find("UpperArm");
            elbowBind = upperArm.localPosition;
            shoulderBind = skin.Find("ShoulderGuide").localPosition;
            forearmBindRot = forearm.localRotation;
            upperArmBindRot = upperArm.localRotation;
        }

        public void ResetToBind()
        {
            if (forearm != null) forearm.localRotation = forearmBindRot;
            if (upperArm != null)
            {
                upperArm.localPosition = elbowBind;
                upperArm.localRotation = upperArmBindRot;
            }
        }

        public void Pose(Quaternion undoTurn, Vector3 column)
        {
            Vector3 wrist = forearm.position;
            Vector3 fore = undoTurn * skin.TransformVector(elbowBind - forearm.localPosition);
            Vector3 upper = undoTurn * skin.TransformVector(shoulderBind - elbowBind);
            Vector3 restWrist = column + undoTurn * (wrist - column);
            Vector3 shoulder = restWrist + fore + upper + .18f * (wrist - restWrist);
            Vector3 reach = shoulder - wrist;
            Vector3 axis = reach.normalized;
            float a = fore.magnitude, b = upper.magnitude;
            // Allow a little shoulder travel before locking or folding the elbow.
            float distance = Mathf.Clamp(reach.magnitude,
                Mathf.Sqrt(a*a + b*b + .52f*a*b), Mathf.Sqrt(a*a + b*b + 1.73f*a*b));
            shoulder = wrist + axis * distance;
            float along = (a*a - b*b + distance*distance) / (2f*distance);
            Vector3 bend = Vector3.ProjectOnPlane(fore, (fore + upper).normalized);
            bend = Vector3.ProjectOnPlane(bend, axis).normalized;
            Vector3 elbow = wrist + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, a*a - along*along));
            Quaternion rest = undoTurn * skin.rotation;
            forearm.rotation = Quaternion.FromToRotation(fore, elbow - wrist) * rest;
            upperArm.SetPositionAndRotation(elbow, Quaternion.FromToRotation(upper, shoulder - elbow) * rest);
        }
    }
}
