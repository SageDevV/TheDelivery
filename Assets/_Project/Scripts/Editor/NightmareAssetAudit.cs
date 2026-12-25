using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
namespace TheDelivery.EditorTools
{
    /// <summary>Mede cada malha visível do Nightmare: triângulos, pixels por metro e textura. Temp/NightmareAssetAudit.pending → .txt.</summary>
    [InitializeOnLoad]
    static class NightmareAssetAudit
    {
        static NightmareAssetAudit() => EditorApplication.update += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/NightmareAssetAudit.pending")) return;
            File.Delete("Temp/NightmareAssetAudit.pending");
            if (EditorSceneManager.GetActiveScene().name != "Nightmare") { if (EditorSceneManager.GetActiveScene().isDirty) { File.WriteAllText("Temp/NightmareAssetAudit.txt", "cena suja"); return; } EditorSceneManager.OpenScene("Assets/Scenes/Nightmare.unity"); }
            var rows = new Dictionary<Mesh, (int n, float scale, Renderer r)>(); long total = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null); if (!m || !r.enabled) continue;
                var s = r.transform.lossyScale; var k = (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f; rows.TryGetValue(m, out var o);
                rows[m] = (o.n + 1, Mathf.Max(o.scale, k), o.r ? o.r : r); for (var i = 0; i < m.subMeshCount; i++) total += m.GetIndexCount(i) / 3;
            }
            var b = new StringBuilder($"cena: {total} tri em {rows.Values.Sum(v => v.n)} peças, {rows.Count} malhas\nMALHA|TRI|xN|TAM(m)|TRI/m2|PX/m|MATERIAL:TEX(normal)|ARQUIVO|PAI\n");
            foreach (var kv in rows.OrderBy(k => AssetDatabase.GetAssetPath(k.Key)).ThenBy(k => k.Key.name))
            {
                var m = kv.Key; var v = m.vertices; var uv = m.uv; float area = 0; long tri = 0; var mats = kv.Value.r.sharedMaterials; var tx = new List<string>(); var dens = new List<string>();
                for (var i = 0; i < m.subMeshCount; i++)
                {
                    if (m.GetTopology(i) != MeshTopology.Triangles) continue; var t = m.GetTriangles(i); tri += t.Length / 3; double a = 0, ua = 0;
                    for (var j = 0; j < t.Length; j += 3) { a += Vector3.Cross(v[t[j + 1]] - v[t[j]], v[t[j + 2]] - v[t[j]]).magnitude / 2; if (uv.Length == v.Length) { var p = uv[t[j + 1]] - uv[t[j]]; var q = uv[t[j + 2]] - uv[t[j]]; ua += Mathf.Abs(p.x * q.y - p.y * q.x) / 2; } }
                    a *= kv.Value.scale * kv.Value.scale; area += (float)a; var mt = i < mats.Length ? mats[i] : null; if (!mt) { tx.Add("sem"); continue; }
                    var bt = mt.HasProperty("_BaseMap") ? mt.GetTexture("_BaseMap") : mt.mainTexture; var nt = mt.HasProperty("_BumpMap") ? mt.GetTexture("_BumpMap") : null; var sc = mt.HasProperty("_BaseMap") ? mt.GetTextureScale("_BaseMap") : Vector2.one;
                    tx.Add($"{mt.name}:{(bt ? bt.width.ToString() : "-")}({(nt ? nt.width.ToString() : "-")})"); if (bt && a > 0) dens.Add(System.Math.Sqrt(ua * Mathf.Abs(sc.x * sc.y) * bt.width * bt.height / a).ToString("F0"));
                }
                var z = m.bounds.size * kv.Value.scale; var tr = kv.Value.r.transform;
                b.AppendLine($"{m.name}|{tri}|{kv.Value.n}|{z.x:F2}x{z.y:F2}x{z.z:F2}|{(area > 0 ? tri / area : 0):F0}|{string.Join(",", dens)}|{string.Join(",", tx)}|{Path.GetFileName(AssetDatabase.GetAssetPath(m))}|{tr.root.name}/{(tr.parent ? tr.parent.name : "")}");
            }
            File.WriteAllText("Temp/NightmareAssetAudit.txt", b.ToString());
        };
    }
}
