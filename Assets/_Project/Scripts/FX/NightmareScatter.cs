using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.FX
{
    /// <summary>
    /// As miudezas espalhadas pelo chão da sala do ritual: a cena guarda só onde cada uma está; ao ligar, viram uma malha por material.
    /// Montado pelo NightmareWakeSetup (Room) com as peças do build_ritual_litter.py e do build_ritual_stone.py.
    /// </summary>
    [ExecuteAlways]
    public sealed class NightmareScatter : MonoBehaviour
    {
        [System.Serializable] public struct Item { public byte mesh; public Vector3 at; public Quaternion turn; public float scale; }
        [Tooltip("Precisam de leitura ligada.")] [SerializeField] private Mesh[] meshes = new Mesh[0];
        [Tooltip("Material de cada malha.")] [SerializeField] private Material[] materials = new Material[0];
        [SerializeField] private Item[] items = new Item[0]; [SerializeField] private bool shadows = true; [Tooltip("Mais longe que isto do centro, nem existem: são miudezas.")] [SerializeField] private float far = 24f; private float next;
        private readonly List<GameObject> made = new List<GameObject>(); private readonly List<Mesh> madeMeshes = new List<Mesh>();
        public int Triangles { get; private set; }

        private void OnEnable() { Clear(); Triangles = 0; if (items.Length > 0) Build(); }
        private void OnDisable() => Clear();
        private void Update()
        {
            if (!Application.isPlaying || Time.unscaledTime < next) return; next = Time.unscaledTime + 0.2f; var cam = Camera.main; if (cam == null) return;
            bool see = (cam.transform.position - transform.position).sqrMagnitude < far * far; foreach (var g in made) if (g.activeSelf != see) g.SetActive(see);
        }
        private void Clear() { foreach (var g in made) Kill(g); foreach (var m in madeMeshes) Kill(m); made.Clear(); madeMeshes.Clear(); for (int i = transform.childCount - 1; i >= 0; i--) if (transform.GetChild(i).name.StartsWith("~")) Kill(transform.GetChild(i).gameObject); }
        private static void Kill(Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        private void Build()
        {
            var by = new Dictionary<Material, List<CombineInstance>>(); foreach (var it in items) { var mat = materials[it.mesh]; if (mat == null || meshes[it.mesh] == null) continue; if (!by.TryGetValue(mat, out var l)) by[mat] = l = new List<CombineInstance>(); l.Add(new CombineInstance { mesh = meshes[it.mesh], transform = Matrix4x4.TRS(it.at, it.turn, Vector3.one * it.scale) }); }
            foreach (var g in by)
            {
                var m = new Mesh { name = "~Miudezas", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave }; m.CombineMeshes(g.Value.ToArray(), true, true); m.RecalculateBounds(); m.RecalculateUVDistributionMetrics(); Triangles += (int)(m.GetIndexCount(0) / 3); m.UploadMeshData(true); madeMeshes.Add(m);
                var o = new GameObject(m.name + "_" + g.Key.name) { layer = gameObject.layer, hideFlags = HideFlags.DontSave }; o.transform.SetParent(transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = g.Key; r.shadowCastingMode = shadows && m.vertexCount < 400000 && g.Key.shader.name.EndsWith("RitualProp") ? ShadowCastingMode.On : ShadowCastingMode.Off; made.Add(o);
            }
        }
    }
}
