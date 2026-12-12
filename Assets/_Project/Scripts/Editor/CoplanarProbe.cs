using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Caça z-fighting de piso: Temp/CoplanarProbe.pending com "x0 x1 z0 z1 [y0 y1]" → Temp/CoplanarProbe.txt.
    /// Para cada renderer na região, junta os triângulos virados para cima (normal.y &gt; 0,97) por altura (1 mm) e
    /// lista os pares de renderers diferentes com faces horizontais na mesma altura (±4 mm) cujas áreas se sobrepõem.
    /// </summary>
    [InitializeOnLoad]
    public static class CoplanarProbe
    {
        private const string Marker = "Temp/CoplanarProbe.pending";
        private const string Out = "Temp/CoplanarProbe.txt";

        static CoplanarProbe()
        {
            EditorApplication.update += () =>
            {
                if (!File.Exists(Marker) || EditorApplication.isCompiling) return;
                string arg = File.ReadAllText(Marker).Trim();
                File.Delete(Marker);
                try { File.WriteAllText(Out, Run(arg)); }
                catch (System.Exception e) { File.WriteAllText(Out, "ERRO " + e); }
            };
        }

        private sealed class Patch { public Renderer r; public float y; public Rect rect; public float area; public int tris; }

        private static string Run(string arg)
        {
            var a = arg.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            float x0 = a[0], x1 = a[1], z0 = a[2], z1 = a[3];
            float y0 = a.Length > 4 ? a[4] : -1f, y1 = a.Length > 5 ? a[5] : 1.2f;
            var region = new Rect(x0, z0, x1 - x0, z1 - z0);
            var patches = new List<Patch>();
            var sb = new StringBuilder();
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!mr.enabled) continue;
                var b = mr.bounds;
                if (b.max.y < y0 || b.min.y > y1) continue;
                if (!region.Overlaps(new Rect(b.min.x, b.min.z, b.size.x, b.size.z))) continue;
                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                var v = mesh.vertices; var t = mesh.triangles;
                var m = mr.transform.localToWorldMatrix;
                var w = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) w[i] = m.MultiplyPoint3x4(v[i]);
                var byH = new Dictionary<int, Patch>();
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 p0 = w[t[i]], p1 = w[t[i + 1]], p2 = w[t[i + 2]];
                    Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
                    float ar = n.magnitude * 0.5f;
                    if (ar < 1e-5f) continue;
                    n /= ar * 2f;
                    if (n.y < 0.97f) continue;
                    float yy = (p0.y + p1.y + p2.y) / 3f;
                    if (yy < y0 || yy > y1) continue;
                    float mnx = Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)), mxx = Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x));
                    float mnz = Mathf.Min(p0.z, Mathf.Min(p1.z, p2.z)), mxz = Mathf.Max(p0.z, Mathf.Max(p1.z, p2.z));
                    if (!region.Overlaps(new Rect(mnx, mnz, mxx - mnx, mxz - mnz))) continue;
                    int key = Mathf.RoundToInt(yy * 1000f);
                    if (!byH.TryGetValue(key, out var pt)) { pt = new Patch { r = mr, y = yy, rect = new Rect(mnx, mnz, mxx - mnx, mxz - mnz) }; byH[key] = pt; }
                    else pt.rect = Rect.MinMaxRect(Mathf.Min(pt.rect.xMin, mnx), Mathf.Min(pt.rect.yMin, mnz), Mathf.Max(pt.rect.xMax, mxx), Mathf.Max(pt.rect.yMax, mxz));
                    pt.area += ar; pt.tris++;
                }
                patches.AddRange(byH.Values.Where(p => p.area > 0.02f));
            }
            sb.AppendLine($"região x {x0}..{x1} z {z0}..{z1} y {y0}..{y1}: {patches.Count} faces horizontais");
            int found = 0;
            for (int i = 0; i < patches.Count; i++)
                for (int j = i + 1; j < patches.Count; j++)
                {
                    var p = patches[i]; var q = patches[j];
                    if (p.r == q.r || Mathf.Abs(p.y - q.y) > 0.004f) continue;
                    var ov = Rect.MinMaxRect(Mathf.Max(p.rect.xMin, q.rect.xMin), Mathf.Max(p.rect.yMin, q.rect.yMin), Mathf.Min(p.rect.xMax, q.rect.xMax), Mathf.Min(p.rect.yMax, q.rect.yMax));
                    if (ov.width <= 0.01f || ov.height <= 0.01f) continue;
                    found++;
                    sb.AppendLine($"y {p.y:0.000}/{q.y:0.000}  sobreposição x {ov.xMin:0.00}..{ov.xMax:0.00} z {ov.yMin:0.00}..{ov.yMax:0.00} ({ov.width * ov.height:0.00} m²)");
                    sb.AppendLine($"   A {Path(p.r)} [{p.tris} tri, {p.area:0.00} m²]");
                    sb.AppendLine($"   B {Path(q.r)} [{q.tris} tri, {q.area:0.00} m²]");
                }
            sb.AppendLine($"{found} pares coplanares");
            sb.AppendLine("--- faces por altura");
            foreach (var p in patches.OrderBy(p => p.y)) sb.AppendLine($"  y {p.y:0.000} {p.rect.xMin:0.0}..{p.rect.xMax:0.0} × {p.rect.yMin:0.0}..{p.rect.yMax:0.0} {p.area:0.0} m²  {Path(p.r)}");
            return sb.ToString();
        }

        private static string Path(Renderer r)
        {
            var t = r.transform; string s = t.name;
            for (int k = 0; k < 3 && t.parent != null; k++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }
    }
}
