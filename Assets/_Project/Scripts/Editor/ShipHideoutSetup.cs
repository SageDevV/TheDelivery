using System.Collections.Generic;
using System.Linq;
using TheDelivery.Act5;
using TheDelivery.AI;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    internal static class ShipHideoutSetup
    {
        const string Models = "Assets/_Project/Models/Ship/";

        internal static void Dress(Transform housing)
        {
            var model = housing.Find("Model");
            var spot = housing.GetComponentInChildren<HideSpot>();
            if (housing.name.StartsWith("Container")) AddCargo(housing, spot);
            else FitDoor(model, spot);
        }

        static void AddCargo(Transform housing, HideSpot spot)
        {
            float side = housing.name.EndsWith("B") ? -1f : 1f;
            Transform Add(string group, string name, Vector3 center, Vector3 size, float yaw)
            {
                var mesh = AssetDatabase.LoadAllAssetsAtPath(Models + group + ".fbx").OfType<Mesh>().First(m => m.name == name);
                var bounds = mesh.bounds;
                var item = new GameObject(name).transform;
                item.SetParent(housing, false);
                item.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
                item.localRotation = Quaternion.Euler(0f, yaw, 0f);
                item.localPosition = center - item.localRotation * Vector3.Scale(bounds.center, item.localScale);
                item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                item.gameObject.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Models + group + "_Mat.mat");
                var collider = item.gameObject.AddComponent<BoxCollider>();
                collider.center = bounds.center;
                collider.size = bounds.size;
                return item;
            }
            Add("Cargo", "Crate", new Vector3(side * .51f, .54f, -.95f), new Vector3(1.12f,.9f,1.12f), 0f);
            Add("Cargo", "Crate", new Vector3(side * .52f, 1.43f, -.97f), new Vector3(1.02f,.88f,1f), side * 4f);
            if (housing.name.EndsWith("A"))
                Add("Deck","SackPile",new Vector3(side*.61f,.35f,.35f),new Vector3(.86f,.52f,1.2f), 5f);
            else
                Add("Cargo","Barrel",new Vector3(side*.7f,.54f,.55f),new Vector3(.58f,.9f,.58f), 0f);
            var corner = new GameObject("PassagemLateral").transform;
            corner.SetParent(housing,false);
            var hide = spot.GetHidePosition();
            var position = housing.InverseTransformPoint(hide.position);
            corner.localPosition = new Vector3(-side*.63f, position.y, -2.25f);
            hide.position = housing.TransformPoint(new Vector3(side*.51f, position.y, -2.25f));
            var serialized = new SerializedObject(spot);
            serialized.FindProperty("interiorWaypoint").objectReferenceValue = corner;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void FitDoor(Transform model, HideSpot spot)
        {
            var filter = model.GetComponent<MeshFilter>();
            var original = filter.sharedMesh;
            var vertices = original.vertices;
            var frame = new List<int>();
            var leaf = new List<int>();
            var indices = original.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var target = vertices[indices[i]].z > .36f && vertices[indices[i+1]].z > .36f && vertices[indices[i+2]].z > .36f ? leaf : frame;
                target.Add(indices[i]); target.Add(indices[i+1]); target.Add(indices[i+2]);
            }
            if (leaf.Count == 0 || frame.Count == 0) throw new System.InvalidOperationException("Locker mesh does not match its authored hinge.");
            Mesh Part(string name, List<int> triangles)
            {
                string path = Models + "Meshes/" + name + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (asset != null) return asset;
                asset = Object.Instantiate(original);
                asset.name = name;
                asset.triangles = triangles.ToArray();
                asset.RecalculateBounds();
                AssetDatabase.CreateAsset(asset,path);
                return asset;
            }
            filter.sharedMesh = Part("LockerFrame",frame);
            model.GetComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            float side = Mathf.Sign(vertices[leaf[0]].x);
            var pivot = new GameObject("Dobradica").transform;
            pivot.SetParent(model,false);
            pivot.localPosition = new Vector3(side*.46f, 0f,.36f);
            var door = new GameObject("Porta").transform;
            door.SetParent(pivot,false);
            door.localPosition = -pivot.localPosition;
            door.gameObject.AddComponent<MeshFilter>().sharedMesh = Part("LockerDoor",leaf);
            door.gameObject.AddComponent<MeshRenderer>().sharedMaterial = model.GetComponent<MeshRenderer>().sharedMaterial;
            var motion = pivot.gameObject.AddComponent<ShipLockerDoor>();
            motion.spot = spot;
            motion.closedAngle = -side * 90f;
        }
    }
}
