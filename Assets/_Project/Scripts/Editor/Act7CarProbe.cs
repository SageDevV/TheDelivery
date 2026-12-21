using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-19: medição SÓ DE LEITURA das viaturas da frente da delegacia (Viatura_4DP_*) na Finale: para cada uma,
    /// a pose da raiz e, no espaço local da raiz, os limites de cada malha (corpo, rodas, giroflex, adesivos) e as luzes.
    /// Serve para encaixar a viatura nova da Meshy no mesmo volume. Marcador Temp/Act7CarProbe.pending → Temp/Act7CarProbe.txt.
    /// Não altera nem salva a cena.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7CarProbe
    {
        private const string Marker = "Temp/Act7CarProbe.pending";
        private const string ScenePath = "Assets/Scenes/Finale.unity";

        static Act7CarProbe() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7CarProbe.txt", log.ToString());
        }

        private static void Run(StringBuilder log)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (!t.name.StartsWith("Viatura_4DP")) continue;
                        log.AppendLine($"{t.name} pos {t.position.ToString("F3")} yaw {t.eulerAngles.y:F1}");
                        var all = new Bounds(); bool init = false;
                        foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                        {
                            if (mf.sharedMesh == null) continue;
                            var v = mf.sharedMesh.vertices;
                            var b = new Bounds(t.InverseTransformPoint(mf.transform.TransformPoint(v[0])), Vector3.zero);
                            foreach (var p in v) b.Encapsulate(t.InverseTransformPoint(mf.transform.TransformPoint(p)));
                            var r = mf.GetComponent<MeshRenderer>();
                            string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "-";
                            log.AppendLine($"  {Path(mf.transform, t)} | {mf.sharedMesh.name} {mf.sharedMesh.triangles.Length / 3} tri | mat {mat} | local {b.min.ToString("F3")}..{b.max.ToString("F3")}" +
                                           $" | pos {t.InverseTransformPoint(mf.transform.position).ToString("F3")} rot {(Quaternion.Inverse(t.rotation) * mf.transform.rotation).eulerAngles.ToString("F0")} escala {mf.transform.lossyScale.ToString("F3")}");
                            if (!mf.name.StartsWith("Giroflex") && !mf.name.StartsWith("Adesivo"))
                            { if (!init) { all = b; init = true; } else all.Encapsulate(b); }
                        }
                        log.AppendLine($"  CARRO (sem giroflex/adesivos) local {all.min.ToString("F3")}..{all.max.ToString("F3")} tamanho {all.size.ToString("F3")}");
                        foreach (var c in t.GetComponentsInChildren<Collider>(true))
                            log.AppendLine($"  collider {Path(c.transform, t)} {c.GetType().Name} {(c is BoxCollider bc ? bc.center.ToString("F2") + " " + bc.size.ToString("F2") : "")}");
                        foreach (var l in t.GetComponentsInChildren<Light>(true))
                            log.AppendLine($"  luz {l.name} local {t.InverseTransformPoint(l.transform.position).ToString("F2")}");
                    }
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static string Path(Transform t, Transform root)
        {
            string s = t.name;
            for (var p = t.parent; p != null && p != root; p = p.parent) s = p.name + "/" + s;
            return s;
        }
    }
}
