using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    internal sealed class DrivingHandImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPostprocessModel(GameObject model)
        {
            const string folder = "Assets/_Project/Models/Clear/";
            if (assetPath != folder + "ClearLeftHand.fbx" && assetPath != folder + "ClearRightHand.fbx") return;

            // Fingers travel with the rim. The sleeve bends back toward the driver's elbow.
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = skin.sharedMesh;
            var vertices = mesh.vertices;
            var grip = new Vector3[vertices.Length];
            mesh.GetBlendShapeFrameVertices(mesh.GetBlendShapeIndex("WheelGrip"), 0, grip, null, null);
            var weights = new BoneWeight[vertices.Length];
            Vector3 wristCentre = Vector3.zero, elbowCentre = Vector3.zero;
            int wristCount = 0, elbowCount = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 point = vertices[i] + grip[i];
                float distance = skin.transform.TransformVector(point).magnitude;
                if (distance >= .10f && distance <= .15f) { wristCentre += point; wristCount++; }
                if (distance >= .38f && distance <= .48f) { elbowCentre += point; elbowCount++; }
                float sleeve = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .17f, distance));
                weights[i] = new BoneWeight { boneIndex0=0, weight0=1f-sleeve, boneIndex1=1, weight1=sleeve };
            }
            var palm = new GameObject("Palm").transform;
            var forearm = new GameObject("Forearm").transform;
            var elbow = new GameObject("ElbowGuide").transform;
            palm.SetParent(skin.transform, false);
            forearm.SetParent(skin.transform, false);
            elbow.SetParent(skin.transform, false);
            forearm.localPosition = wristCentre / wristCount;
            elbow.localPosition = elbowCentre / elbowCount;
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.Translate(-forearm.localPosition) };
            mesh.boneWeights = weights;
            skin.bones = new[] { palm, forearm };
            skin.rootBone = skin.transform;
        }
    }
}
