using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>Sonda de região (Temp/Act7Probe.pending com "x0 x1 z0 z1 [filtro]"): lista renderers e a altura do chão sob cada um.</summary>
    [InitializeOnLoad]
    public static class Act7Probe
    {
        private const string Marker = "Temp/Act7Probe.pending";
        private static double next;
        static Act7Probe() { EditorApplication.update += Poll; }
        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Marker)) return;
            var a = File.ReadAllText(Marker).Trim().Split(' ');
            File.Delete(Marker);
            if (a[0] == "kit")
            {
                var kb = new StringBuilder();
                Act7BakedKit.LoadAll(null);
                foreach (var n in Act7BakedKit.Names.OrderBy(x => x)) { var m = Act7BakedKit.GetMesh(n); kb.AppendLine($"{n} size {m.bounds.size:F2} min {m.bounds.min:F2} max {m.bounds.max:F2}"); }
                File.WriteAllText("Temp/Act7Probe.txt", kb.ToString());
                return;
            }
            float x0 = float.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), x1 = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture);
            float z0 = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture), z1 = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture);
            string filt = a.Length > 4 ? a[4] : null;
            var sb = new StringBuilder();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var b = r.bounds; var c = b.center;
                if (c.x < x0 || c.x > x1 || c.z < z0 || c.z > z1) continue;
                string path = GetPath(r.transform);
                if (filt != null && !path.Contains(filt)) continue;
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
                string src = root != null ? PrefabUtility.GetCorrespondingObjectFromSource(root)?.name : "-";
                sb.AppendLine($"{path} [{src}] min {b.min:F2} max {b.max:F2} pivot {r.transform.position:F2}");
            }
            File.WriteAllText("Temp/Act7Probe.txt", sb.ToString());
        }
        private static string GetPath(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    }
}
