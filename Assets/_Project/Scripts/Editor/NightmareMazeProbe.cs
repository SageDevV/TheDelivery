using System.IO; using System.Linq; using System.Text; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
namespace TheDelivery.EditorTools
{
    /// <summary>Levantamento do corredor do pesadelo para o labirinto. Marcador Temp/NightmareMazeProbe.pending → .txt.</summary>
    [InitializeOnLoad]
    static class NightmareMazeProbe
    {
        static NightmareMazeProbe() => EditorApplication.update += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/NightmareMazeProbe.pending")) return;
            File.Delete("Temp/NightmareMazeProbe.pending"); var b = new StringBuilder(); var sc = EditorSceneManager.GetActiveScene(); b.AppendLine(sc.path + " dirty " + sc.isDirty);
            string D(Transform t) { var rs = t.GetComponentsInChildren<Renderer>(true); var s = $"{t.name} p{t.position:F2} act{t.gameObject.activeSelf} ch{t.childCount} [{string.Join(",", t.GetComponents<Component>().Skip(1).Select(c => c ? c.GetType().Name : "null"))}]"; if (rs.Length > 0) { var bd = rs[0].bounds; foreach (var r in rs) bd.Encapsulate(r.bounds); s += $" b{bd.min:F2}..{bd.max:F2}"; } return s; }
            foreach (var g in sc.GetRootGameObjects()) { b.AppendLine("ROOT " + D(g.transform)); if (g.name == "NightmareFinish") continue; if (g.transform.childCount < 40) foreach (Transform c in g.transform) b.AppendLine("   " + D(c)); }
            var fin = sc.GetRootGameObjects().First(o => o.name == "NightmareFinish").transform;
            foreach (Transform grp in fin) { b.AppendLine("== " + D(grp)); foreach (var c in grp.Cast<Transform>().GroupBy(c => new string(c.name.TakeWhile(ch => !char.IsDigit(ch)).ToArray())).Select(q => (q.First(), q.Count()))) { b.AppendLine($"   x{c.Item2} " + D(c.Item1)); if (grp.name == "Realism") foreach (var c2 in c.Item1.Cast<Transform>().GroupBy(q => q.name)) b.AppendLine($"        x{c2.Count()} " + D(c2.First())); if (grp.name == "Lights" || grp.name == "Doors") foreach (Transform k in c.Item1) b.AppendLine("        " + D(k)); } }
            foreach (var p in new[] { "Assets/_Project/Models/Nightmare/NightmareArch.fbx", "Assets/_Project/Models/Nightmare/NightmareAbyss.fbx", "Assets/_Project/Models/Doors/Doors.fbx" }) { b.AppendLine("## " + p); foreach (var m in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>()) b.AppendLine($"   {m.name} {m.bounds.min:F2}..{m.bounds.max:F2} v{m.vertexCount}"); }
            var dir = Object.FindFirstObjectByType<Narrative.NightmareDirector>(); var so = new SerializedObject(dir); foreach (var f in new[] { "spawnPoint", "growlPoint", "creatureSpawnPoint", "abyssPoint", "grabSpawnPoint", "creatureObject", "playerController" }) { var o = so.FindProperty(f).objectReferenceValue as Component; var t = o ? o.transform : (so.FindProperty(f).objectReferenceValue as GameObject)?.transform; b.AppendLine($"{f}: {(t ? t.name + " " + t.position.ToString("F2") + " rot " + t.eulerAngles.ToString("F0") + " pai " + (t.parent ? t.parent.name : "-") : "null")}"); }
            File.WriteAllText("Temp/NightmareMazeProbe.txt", b.ToString());
        };
    }
}
