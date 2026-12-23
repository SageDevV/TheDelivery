using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Auditoria das texturas do Ato 1 (2026-12-23): todo material usado na Cafeteria, com mapas ligados, brilho, tiling,
    /// tamanho importado, densidade (px/m) e onde aparece. Só leitura.
    /// Marcador Temp/CafeTextureAudit.pending → Temp/CafeTextureAudit.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class CafeTextureAudit
    {
        private const string Marker = "Temp/CafeTextureAudit.pending";
        private const string ScenePath = "Assets/Scenes/Cafeteria.unity";

        static CafeTextureAudit() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try { File.WriteAllText("Temp/CafeTextureAudit.txt", Audit(scene)); }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static string Audit(UnityEngine.SceneManagement.Scene scene)
        {
            var use = new Dictionary<Material, List<(Renderer r, Mesh m, int sub)>>();
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)))
            {
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (!use.TryGetValue(mats[i], out var l)) use[mats[i]] = l = new List<(Renderer, Mesh, int)>();
                    l.Add((r, mesh, i));
                }
            }
            var sb = new StringBuilder();
            foreach (var kv in use.OrderBy(k => AssetDatabase.GetAssetPath(k.Key)))
            {
                var m = kv.Key;
                sb.AppendLine($"## {m.name} | {AssetDatabase.GetAssetPath(m)} | {m.shader.name}");
                string T(string p)
                {
                    if (!m.HasProperty(p)) return null;
                    var t = m.GetTexture(p);
                    return t == null ? null : $"{p}={Path.GetFileName(AssetDatabase.GetAssetPath(t))}({t.width})";
                }
                sb.AppendLine("   " + string.Join(" ", new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_DetailAlbedoMap", "_EmissionMap" }.Select(T).Where(x => x != null)));
                if (m.HasProperty("_Smoothness") && m.HasProperty("_Metallic"))
                    sb.AppendLine($"   liso {m.GetFloat("_Smoothness"):0.00} metal {m.GetFloat("_Metallic"):0.00} cor {(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("0.00") : "-")} tiling {(m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap").ToString() : "-")}");
                foreach (var g in kv.Value.GroupBy(v => v.m).Take(6))
                {
                    var (r, mesh, sub) = g.First();
                    sb.AppendLine($"   {g.Count()}x {r.name} [{(mesh ? mesh.name : "-")}] {r.bounds.size.ToString("0.00")} escala {r.transform.lossyScale.ToString("0.00")} ativo {r.enabled && r.gameObject.activeInHierarchy} estático {r.gameObject.isStatic} {Density(r, mesh, sub, m)}");
                }
            }
            return sb.ToString();
        }

        // densidade média (px por metro) e se a malha tem tangentes
        private static string Density(Renderer r, Mesh mesh, int sub, Material m)
        {
            if (mesh == null || !mesh.isReadable && !EditorUtility.IsPersistent(mesh) || sub >= mesh.subMeshCount) return "";
            var uv = mesh.uv; var v = mesh.vertices;
            if (uv.Length == 0) return "SEM UV";
            var tri = mesh.GetTriangles(sub);
            double a = 0, u = 0; var l2w = r.transform.localToWorldMatrix;
            int step = Mathf.Max(1, tri.Length / 3 / 20000) * 3;
            for (int i = 0; i + 2 < tri.Length; i += step)
            {
                Vector3 p0 = l2w.MultiplyPoint3x4(v[tri[i]]), p1 = l2w.MultiplyPoint3x4(v[tri[i + 1]]), p2 = l2w.MultiplyPoint3x4(v[tri[i + 2]]);
                Vector2 t0 = uv[tri[i]], t1 = uv[tri[i + 1]] - t0, t2 = uv[tri[i + 2]] - t0;
                a += Vector3.Cross(p1 - p0, p2 - p0).magnitude * 0.5; u += Mathf.Abs(t1.x * t2.y - t1.y * t2.x) * 0.5;
            }
            var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            var sc = m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap") : Vector2.one;
            double upm = a > 0 ? System.Math.Sqrt(u * sc.x * sc.y / a) : 0;
            return $"tris {tri.Length / 3} UV/m {upm:0.000} px/m {(tex ? upm * tex.width : 0):0} tang {(mesh.tangents.Length > 0 ? "sim" : "NAO")}";
        }
    }
}
