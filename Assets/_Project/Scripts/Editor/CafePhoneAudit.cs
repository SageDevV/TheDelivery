using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>Auditoria (2026-11-30): o objeto "Phone" da Cafeteria, a mesa/spawn da Clear e o Act1Director.
    /// Marcador Temp/CafePhoneAudit.pending → Temp/CafePhoneAudit.txt. Não salva nada.</summary>
    [InitializeOnLoad]
    public static class CafePhoneAudit
    {
        private static double next;
        static CafePhoneAudit() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists("Temp/CafePhoneAudit.pending")) return;
            File.Delete("Temp/CafePhoneAudit.pending"); Run();
        };

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        public static void Run()
        {
            const string path = "Assets/Scenes/Cafeteria.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var sb = new StringBuilder();
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                foreach (var t in all.Where(t => t.name.ToLower().Contains("phone") || t.name.ToLower().Contains("celular")))
                {
                    var r = t.GetComponentInChildren<Renderer>(true);
                    sb.AppendLine($"{Path(t)} ativo={t.gameObject.activeInHierarchy} pos={t.position:F2} comps=[{string.Join(",", t.GetComponents<Component>().Select(c => c != null ? c.GetType().Name : "MISSING"))}] bounds={(r != null ? r.bounds.size.ToString("F2") : "-")}");
                }
                var dir = all.Select(t => t.GetComponent("Act1Director")).FirstOrDefault(c => c != null);
                if (dir != null)
                {
                    var so = new SerializedObject(dir);
                    foreach (var n in new[] { "spawnPoint", "marinaSitPoint", "marinaSpawnPoint", "sittableChair", "cafeChair", "chair" })
                    {
                        var p = so.FindProperty(n);
                        if (p != null && p.objectReferenceValue is Component c) sb.AppendLine($"Act1Director.{n} = {Path(c.transform)} pos={c.transform.position:F2}");
                    }
                    var it = so.GetIterator(); it.NextVisible(true);
                    while (it.NextVisible(false)) if (it.propertyType == SerializedPropertyType.ObjectReference) sb.AppendLine($"  campo {it.name} = {(it.objectReferenceValue != null ? it.objectReferenceValue.name : "null")}");
                }
                foreach (var t in all.Where(t => t.name.ToLower().Contains("table") || t.name.ToLower().Contains("mesa")).Take(15))
                    sb.AppendLine($"mesa? {Path(t)} pos={t.position:F2}");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            File.WriteAllText("Temp/CafePhoneAudit.txt", sb.ToString());
        }
    }
}
