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
    /// 2026-12-19 (só leitura): densidade real de textura (px por metro) de cada material numa região do Finale.
    /// Marcador Temp/Act7TexelProbe.pending com "cx cy cz sx sy sz" (caixa no mundo; vazio = delegacia) →
    /// Temp/Act7TexelProbe.txt: por material, área no mundo, px/m médio (área de UV × textura × tiling ÷ área),
    /// a textura base e o tamanho importado, e de onde vêm as malhas.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7TexelProbe
    {
        private const string Marker = "Temp/Act7TexelProbe.pending";

        static Act7TexelProbe() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string arg = File.ReadAllText(Marker).Trim();
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(arg, log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7TexelProbe.txt", log.ToString());
        }

        private class Stat
        {
            public double area, uvArea; public int renderers; public float minD = float.MaxValue, maxD;
            public readonly Dictionary<string, int> meshes = new Dictionary<string, int>();
            public readonly Dictionary<string, int> groups = new Dictionary<string, int>();
        }

        private static string Group(Transform t, int depth)
        {
            var parts = new List<string>();
            for (var x = t; x != null; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return string.Join("/", parts.Take(depth));
        }

        private static void Run(string arg, StringBuilder log)
        {
            var scene = EditorSceneManager.GetSceneByPath("Assets/Scenes/Finale.unity");
            bool opened = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {   // só leitura: abre o Finale ao lado da cena atual e fecha sem salvar
                scene = EditorSceneManager.OpenScene("Assets/Scenes/Finale.unity", OpenSceneMode.Additive);
                opened = true;
            }
            try { Probe(scene, arg, log); }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void Probe(UnityEngine.SceneManagement.Scene scene, string arg, StringBuilder log)
        {
            var v = arg.Split(new[] { ' ', '\t', '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries)
                .Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var region = v.Length >= 6 ? new Bounds(new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]))
                                       : new Bounds(new Vector3(50f, 8f, 418f), new Vector3(40f, 20f, 40f));
            log.AppendLine($"cena {scene.name} região {region.min}..{region.max}");
            var stats = new Dictionary<Material, Stat>();
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (!r.bounds.Intersects(region)) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                Vector3[] vs; Vector2[] uv;
                try { vs = mesh.vertices; uv = mesh.uv; } catch { continue; }
                if (uv == null || uv.Length != vs.Length) continue;
                var M = r.transform.localToWorldMatrix;
                var w = vs.Select(p => M.MultiplyPoint3x4(p)).ToArray();
                var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = mats.Length == 0 ? null : mats[Mathf.Min(s, mats.Length - 1)];
                    if (mat == null) continue;
                    var tri = mesh.GetTriangles(s);
                    double A = 0, U = 0;
                    for (int i = 0; i + 2 < tri.Length; i += 3)
                    {
                        int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                        A += Vector3.Cross(w[b] - w[a], w[c] - w[a]).magnitude * 0.5;
                        Vector2 e1 = uv[b] - uv[a], e2 = uv[c] - uv[a];
                        U += Mathf.Abs(e1.x * e2.y - e1.y * e2.x) * 0.5;
                    }
                    if (A <= 1e-6) continue;
                    if (!stats.TryGetValue(mat, out var st)) stats[mat] = st = new Stat();
                    st.area += A; st.uvArea += U; st.renderers++;
                    float d = (float)System.Math.Sqrt(U / A);
                    st.minD = Mathf.Min(st.minD, d); st.maxD = Mathf.Max(st.maxD, d);
                    st.meshes[mesh.name] = st.meshes.TryGetValue(mesh.name, out int k) ? k + 1 : 1;
                    string g = Group(r.transform, 4);
                    st.groups[g] = st.groups.TryGetValue(g, out int q) ? q + 1 : 1;
                }
            }
            foreach (var kv in stats.OrderByDescending(x => x.Value.area))
            {
                var m = kv.Key; var st = kv.Value;
                var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") as Texture2D : null;
                Vector2 tl = m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap") : Vector2.one;
                double uvPerM = System.Math.Sqrt(st.uvArea / st.area);   // unidades de UV por metro (média por área)
                double px = tex != null ? uvPerM * System.Math.Sqrt(tex.width * tex.height * Mathf.Abs(tl.x * tl.y)) : 0;
                string tp = tex != null ? AssetDatabase.GetAssetPath(tex) : "-";
                var ti = tex != null ? AssetImporter.GetAtPath(tp) as TextureImporter : null;
                string imp = ti != null ? $" max {ti.maxTextureSize} {ti.textureCompression}" : "";
                log.AppendLine($"{m.name} | área {st.area:F0} m² | {st.renderers} rend | {px:F0} px/m (uv/m {uvPerM:F3}, faixa {st.minD:F3}..{st.maxD:F3}) | " +
                               $"tiling {tl.x:F2}x{tl.y:F2} | {tp} {(tex != null ? tex.width + "x" + tex.height : "")}{imp}");
                log.AppendLine("    malhas: " + string.Join(", ", st.meshes.OrderByDescending(x => x.Value).Take(5).Select(x => $"{x.Key}×{x.Value}")));
                log.AppendLine("    grupos: " + string.Join(", ", st.groups.OrderByDescending(x => x.Value).Take(3).Select(x => $"{x.Key}×{x.Value}")));
            }
        }
    }
}
